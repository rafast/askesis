using System.Net;
using System.Net.Http.Headers;

namespace Askesis.HealthData.Sources.Garmin;

/// <summary>
/// Sends requests to the Garmin Personal API (ADR-0008), one at a time and at most one per second, because Garmin does
/// not publish its limits. The access token stays in memory only. Only the ingestion worker may use it.
/// </summary>
internal sealed class GarminClient(IHttpClientFactory httpClients, GarminSettings settings, TimeProvider timeProvider)
{
    public const string HttpClientName = "garmin";

    private const string TokenPath = "/personalapitoken-service/personal-api/personal-api-key/token";

    private static readonly TimeSpan TimeBetweenRequests = TimeSpan.FromSeconds(1);

    // A token lasts 24 hours.
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(23);

    private string? _token;
    private DateTimeOffset _tokenExpiresAt;
    private DateTimeOffset _nextRequestAt;

    /// <summary>The body of the answer, or null when Garmin has no data to give.</summary>
    /// <exception cref="HttpRequestException">Garmin could not be reached or answered with an error.</exception>
    /// <exception cref="DataSourceException">Garmin refused the key or asked to wait.</exception>
    public async Task<byte[]?> GetAsync(string path, CancellationToken cancellationToken)
    {
        var hadToken = _token is not null;
        var response = await SendWithTokenAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized && hadToken)
        {
            // Garmin can end a token before its time. A new one that is also refused is an error.
            response.Dispose();
            _token = null;
            response = await SendWithTokenAsync(path, cancellationToken);
        }

        using (response)
        {
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return body.Length == 0 ? null : body;
        }
    }

    private async Task<HttpResponseMessage> SendWithTokenAsync(string path, CancellationToken cancellationToken)
    {
        if (_token is null || timeProvider.GetUtcNow() >= _tokenExpiresAt)
        {
            _token = await RequestTokenAsync(cancellationToken);
            _tokenExpiresAt = timeProvider.GetUtcNow() + TokenLifetime;
        }

        return await SendAsync(HttpMethod.Get, path, new AuthenticationHeaderValue("Bearer", _token), cancellationToken);
    }

    private async Task<string> RequestTokenAsync(CancellationToken cancellationToken)
    {
        var key = settings.ApiKey ?? throw new InvalidOperationException("Set Garmin:ApiKey.");
        using var response = await SendAsync(
            HttpMethod.Post, TokenPath, new AuthenticationHeaderValue("ApiKey", key), cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new DataSourceException(
                "Garmin refused the API key. Keys last 180 days: create a new one and set Garmin:ApiKey.");
        }

        response.EnsureSuccessStatusCode();

        // The token is the whole body, as plain text.
        var token = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();
        return token.Length > 0 && !token.Any(character => char.IsWhiteSpace(character) || character is '<' or '{')
            ? token
            : throw new DataSourceException("Garmin accepted the API key, but its answer is not an access token.");
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, AuthenticationHeaderValue authorization, CancellationToken cancellationToken)
    {
        var wait = _nextRequestAt - timeProvider.GetUtcNow();
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, timeProvider, cancellationToken);
        }

        using var http = httpClients.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = authorization;
        try
        {
            var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.TooManyRequests)
            {
                return response;
            }

            using (response)
            {
                throw new DataSourceException("Garmin asked to wait: too many requests.", RetryAfter(response));
            }
        }
        finally
        {
            _nextRequestAt = timeProvider.GetUtcNow() + TimeBetweenRequests;
        }
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta ?? (response.Headers.RetryAfter?.Date - timeProvider.GetUtcNow());
}
