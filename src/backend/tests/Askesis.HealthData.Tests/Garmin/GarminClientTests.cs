using System.Net;
using System.Net.Http.Headers;
using Askesis.HealthData.Sources;
using Askesis.HealthData.Sources.Garmin;

namespace Askesis.HealthData.Tests.Garmin;

public sealed class GarminClientTests : IDisposable
{
    private readonly GarminSetup _setup = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_key_is_used_only_to_get_a_token_and_the_token_is_reused()
    {
        await GetAsync();
        await GetAsync();

        Assert.Equal(
            ["ApiKey the-secret-key", "Bearer token-1", "Bearer token-1"],
            _setup.Garmin.Credentials.Select(request => request.Authorization));
        Assert.EndsWith("/token", _setup.Garmin.Credentials[0].Path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_token_is_renewed_before_it_expires()
    {
        await GetAsync();
        _setup.Clock.Now += TimeSpan.FromHours(23);
        await GetAsync();

        Assert.Equal("Bearer token-2", _setup.Garmin.Credentials[^1].Authorization);
    }

    [Fact]
    public async Task A_token_that_ends_early_is_renewed_once()
    {
        await GetAsync();
        _setup.Garmin.Interrupt = path => path.EndsWith("/token", StringComparison.Ordinal)
            ? null
            : FakeGarmin.Status(HttpStatusCode.Unauthorized);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(GetAsync);

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
        Assert.Equal(
            ["Bearer token-1", "ApiKey the-secret-key", "Bearer token-2"],
            _setup.Garmin.Credentials.Skip(2).Select(request => request.Authorization));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task A_refused_key_says_what_to_do_without_showing_it(HttpStatusCode status)
    {
        _setup.Garmin.Interrupt = _ => FakeGarmin.Status(status);

        var exception = await Assert.ThrowsAsync<DataSourceException>(GetAsync);

        Assert.Contains("create a new one", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("the-secret-key", exception.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<html>Maintenance</html>")]
    [InlineData("")]
    public async Task An_answer_that_is_not_a_token_is_refused(string body)
    {
        _setup.Garmin.Interrupt = _ => new(HttpStatusCode.OK) { Content = new StringContent(body) };

        await Assert.ThrowsAsync<DataSourceException>(GetAsync);
    }

    [Fact]
    public async Task A_rate_limit_says_how_long_to_wait()
    {
        await GetAsync();
        _setup.Garmin.Interrupt = _ =>
        {
            var answer = FakeGarmin.Status(HttpStatusCode.TooManyRequests);
            answer.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(40));
            return answer;
        };

        var exception = await Assert.ThrowsAsync<DataSourceException>(GetAsync);

        Assert.Equal(TimeSpan.FromMinutes(40), exception.RetryAfter);
    }

    [Fact]
    public async Task Requests_are_one_second_apart()
    {
        var start = _setup.Clock.Now;

        await GetAsync();
        await GetAsync();
        await GetAsync();

        // The token is a request too.
        Assert.Equal(TimeSpan.FromSeconds(3), _setup.Clock.Now - start);
    }

    [Fact]
    public async Task An_answer_without_a_body_is_null()
    {
        Assert.Null(await _setup.Client.GetAsync("/hrv-service/hrv/daily/2026-12-01/2026-12-02", Cancellation));
    }

    public void Dispose() => _setup.Dispose();

    private Task<byte[]?> GetAsync() => _setup.Client.GetAsync(
        "/usersummary-service/v2/dailysummaries?startDate=2026-12-01&endDate=2026-12-02", Cancellation);
}

/// <summary>The Garmin adapter without the module and its database.</summary>
internal sealed class GarminSetup : IHttpClientFactory, IDisposable
{
    public GarminSetup() => Client = new GarminClient(this, new GarminSettings(TestModule.ApiKey), Clock);

    public TestClock Clock { get; } = new();

    public FakeGarmin Garmin { get; } = new();

    public GarminClient Client { get; }

    public HttpClient CreateClient(string name) =>
        new(Garmin, disposeHandler: false) { BaseAddress = new Uri("https://personal.connectapi.garmin.com") };

    public void Dispose() => Garmin.Dispose();
}
