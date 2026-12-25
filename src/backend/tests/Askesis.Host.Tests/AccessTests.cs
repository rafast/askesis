using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Askesis.Host.Tests;

/// <summary>The production host behind a fake Cloudflare Access: the tests sign the tokens and serve the keys.</summary>
public sealed class AccessTests : IDisposable
{
    private const string TeamDomain = "askesis-tests.cloudflareaccess.com";
    private const string Audience = "askesis-tests-audience";
    private const string TokenHeader = "Cf-Access-Jwt-Assertion";

    // The endpoint answers 400 to an invalid day before it needs the database: past Access, but no further.
    private const string ProtectedPath = "/api/checkins/not-a-day";
    private const HttpStatusCode PastAccess = HttpStatusCode.BadRequest;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly RSA _cloudflareKey = RSA.Create(2048);
    private readonly FakeCloudflare _cloudflare = new();
    private readonly WebApplicationFactory<Program> _production;

    public AccessTests()
    {
        _cloudflare.Publish("current", _cloudflareKey);
        _production = Host("Production", ("Access:TeamDomain", TeamDomain), ("Access:Audience", Audience));
    }

    [Fact]
    public async Task Valid_token_is_accepted() =>
        Assert.Equal(PastAccess, await GetAsync(ProtectedPath, Token()));

    [Fact]
    public async Task Request_without_a_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, token: null));

    [Fact]
    public async Task Expired_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(expiresIn: TimeSpan.FromMinutes(-5))));

    [Fact]
    public async Task Token_of_another_application_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(audience: "another-application")));

    [Fact]
    public async Task Token_of_another_team_is_rejected() =>
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await GetAsync(ProtectedPath, Token(issuer: "https://another-team.cloudflareaccess.com")));

    [Fact]
    public async Task Token_signed_by_another_key_is_rejected()
    {
        using var forged = RSA.Create(2048);

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(key: forged)));
    }

    [Fact]
    public async Task Unsigned_token_is_rejected()
    {
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var payload = Token().Split('.')[1];

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, $"{header}.{payload}."));
    }

    [Fact]
    public async Task Token_signed_with_the_public_key_as_a_secret_is_rejected()
    {
        var secret = Encoding.UTF8.GetBytes(_cloudflareKey.ExportSubjectPublicKeyInfoPem());
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(secret) { KeyId = "current" }, SecurityAlgorithms.HmacSha256);

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(credentials: credentials)));
    }

    [Fact]
    public async Task Token_in_the_Authorization_header_is_not_accepted()
    {
        using var client = _production.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token());

        using var response = await client.GetAsync(ProtectedPath, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Requests_are_rejected_while_the_keys_cannot_be_read()
    {
        _cloudflare.IsDown = true;

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token()));
    }

    [Fact]
    public async Task Token_signed_after_a_key_rotation_is_accepted()
    {
        Assert.Equal(PastAccess, await GetAsync(ProtectedPath, Token()));
        using var newKey = RSA.Create(2048);
        _cloudflare.Publish("rotated", newKey);
        var token = Token(key: newKey, keyId: "rotated");

        // The unknown key triggers a refresh in the background, so the first requests may be rejected.
        var status = await GetAsync(ProtectedPath, token);
        for (var attempt = 0; attempt < 50 && status != PastAccess; attempt++)
        {
            await Task.Delay(20, Cancellation);
            status = await GetAsync(ProtectedPath, token);
        }

        Assert.Equal(PastAccess, status);
    }

    [Fact]
    public void Only_the_health_endpoint_allows_anonymous_requests()
    {
        var anonymous = _production.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Cast<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText);

        Assert.Equal(["/health"], anonymous);
    }

    [Fact]
    public async Task Health_endpoint_needs_no_token() =>
        Assert.Equal(HttpStatusCode.OK, await GetAsync("/health", token: null));

    [Fact]
    public async Task OpenApi_document_is_not_served_in_production() =>
        Assert.Equal(HttpStatusCode.NotFound, await GetAsync("/openapi/v1.json", Token()));

    [Fact]
    public async Task Access_can_be_turned_off_in_development()
    {
        using var development = Host("Development", ("Access:Disabled", "true"));

        Assert.Equal(PastAccess, await GetAsync(ProtectedPath, token: null, development));
    }

    [Fact]
    public async Task Turning_Access_off_outside_development_has_no_effect()
    {
        using var production = Host(
            "Production", ("Access:Disabled", "true"), ("Access:TeamDomain", TeamDomain), ("Access:Audience", Audience));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, token: null, production));
    }

    [Theory]
    [InlineData("Production", "", Audience, "Access:TeamDomain")]
    [InlineData("Production", TeamDomain, "", "Access:Audience")]
    [InlineData("Staging", "", "", "Access:TeamDomain")]
    [InlineData("Production", $"https://{TeamDomain}", Audience, "only the host name")]
    public void Host_does_not_start_without_valid_Access_settings(
        string environment, string teamDomain, string audience, string expectedMessage)
    {
        using var host = Host(
            environment, ("Access:Disabled", "true"), ("Access:TeamDomain", teamDomain), ("Access:Audience", audience));

        var exception = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Contains(expectedMessage, exception.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _production.Dispose();
        _cloudflare.Dispose();
        _cloudflareKey.Dispose();
    }

    private string Token(
        RSA? key = null,
        string keyId = "current",
        string issuer = $"https://{TeamDomain}",
        string audience = Audience,
        TimeSpan? expiresIn = null,
        SigningCredentials? credentials = null)
    {
        var expires = TimeProvider.System.GetUtcNow().UtcDateTime + (expiresIn ?? TimeSpan.FromMinutes(5));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Expires = expires,
            NotBefore = expires.AddHours(-1),
            IssuedAt = expires.AddHours(-1),
            Subject = new ClaimsIdentity([new Claim("email", "user@example.com"), new Claim("type", "app")]),
            SigningCredentials = credentials ?? new SigningCredentials(
                new RsaSecurityKey(key ?? _cloudflareKey) { KeyId = keyId }, SecurityAlgorithms.RsaSha256),
        });
    }

    private async Task<HttpStatusCode> GetAsync(
        string path, string? token, WebApplicationFactory<Program>? host = null)
    {
        using var client = (host ?? _production).CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Add(TokenHeader, token);
        }

        using var response = await client.SendAsync(request, Cancellation);
        return response.StatusCode;
    }

    private WebApplicationFactory<Program> Host(string environment, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:Askesis", "Host=unused");
            builder.UseSetting("Database:MigrateOnStartup", "false");
            // A key in the developer's environment must not bring real data to a test.
            builder.UseSetting("Garmin:ApiKey", "");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services => services.ConfigureHttpClientDefaults(clients =>
                clients.ConfigurePrimaryHttpMessageHandler(() => _cloudflare)));
        });

    /// <summary>Serves the public keys at the address Cloudflare uses.</summary>
    private sealed class FakeCloudflare : HttpMessageHandler
    {
        private readonly List<string> _keys = [];

        public bool IsDown { get; set; }

        public void Publish(string keyId, RSA key)
        {
            var publicKey = key.ExportParameters(includePrivateParameters: false);
            _keys.Add($$"""
                {
                  "kid": "{{keyId}}", "kty": "RSA", "alg": "RS256", "use": "sig",
                  "e": "{{Base64UrlEncoder.Encode(publicKey.Exponent)}}",
                  "n": "{{Base64UrlEncoder.Encode(publicKey.Modulus)}}"
                }
                """);
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (IsDown)
            {
                throw new HttpRequestException("Cloudflare is unreachable.");
            }

            var found = request.RequestUri?.ToString() == $"https://{TeamDomain}/cdn-cgi/access/certs";
            return Task.FromResult(new HttpResponseMessage(found ? HttpStatusCode.OK : HttpStatusCode.NotFound)
            {
                Content = new StringContent($$"""{ "keys": [{{string.Join(",", _keys)}}], "public_certs": [] }"""),
            });
        }
    }
}
