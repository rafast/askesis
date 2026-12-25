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

/// <summary>The production host behind a fake Pocket ID: the tests sign the tokens and serve the keys.</summary>
public sealed class AccessTests : IDisposable
{
    private const string Issuer = "https://id.askesis.test";
    private const string Audience = "https://api.askesis.test";
    private const string LoopbackIssuer = "http://localhost:1411";

    // The endpoint answers 400 to an invalid day before it needs the database: past Access, but no further.
    private const string ProtectedPath = "/api/checkins/not-a-day";
    private const HttpStatusCode PastAccess = HttpStatusCode.BadRequest;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly RSA _pocketIdKey = RSA.Create(2048);
    private readonly FakePocketId _pocketId = new(Issuer);
    private readonly WebApplicationFactory<Program> _production;

    public AccessTests()
    {
        _pocketId.Publish("current", _pocketIdKey);
        _production = Host("Production", ("Access:Issuer", Issuer), ("Access:Audience", Audience));
    }

    [Fact]
    public async Task Valid_token_is_accepted() =>
        Assert.Equal(PastAccess, await GetAsync(ProtectedPath, Token()));

    [Fact]
    public async Task Token_whose_audience_lists_the_API_and_the_issuer_is_accepted() =>
        Assert.Equal(PastAccess, await GetAsync(ProtectedPath, Token(audiences: [Audience, Issuer])));

    [Fact]
    public async Task Request_without_a_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, token: null));

    [Fact]
    public async Task Expired_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(expiresIn: TimeSpan.FromMinutes(-5))));

    [Fact]
    public async Task Token_of_another_application_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(audience: "https://another-api.askesis.test")));

    [Fact]
    public async Task Token_of_another_issuer_is_rejected() =>
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await GetAsync(ProtectedPath, Token(issuer: "https://another-id.askesis.test")));

    [Fact]
    public async Task Token_is_rejected_when_the_discovery_document_announces_another_issuer()
    {
        const string otherIssuer = "https://another-id.askesis.test";
        _pocketId.AnnouncedIssuer = otherIssuer;

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(issuer: otherIssuer)));
    }

    [Fact]
    public async Task Token_signed_by_another_key_is_rejected()
    {
        using var forged = RSA.Create(2048);

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(key: forged)));
    }

    [Fact]
    public async Task Unsigned_token_is_rejected()
    {
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"at+jwt"}""");
        var payload = Token().Split('.')[1];

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, $"{header}.{payload}."));
    }

    [Fact]
    public async Task Token_signed_with_the_public_key_as_a_secret_is_rejected()
    {
        var secret = Encoding.UTF8.GetBytes(_pocketIdKey.ExportSubjectPublicKeyInfoPem());
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(secret) { KeyId = "current" }, SecurityAlgorithms.HmacSha256);

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(credentials: credentials)));
    }

    [Fact]
    public async Task Token_with_typ_JWT_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token(tokenType: "JWT")));

    [Fact]
    public async Task Token_in_the_Cf_Access_Jwt_Assertion_header_is_not_accepted()
    {
        using var client = _production.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, ProtectedPath);
        request.Headers.Add("Cf-Access-Jwt-Assertion", Token());

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Requests_are_rejected_while_the_keys_cannot_be_read()
    {
        _pocketId.IsDown = true;

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, Token()));
    }

    [Fact]
    public async Task Token_signed_after_a_key_rotation_is_accepted()
    {
        Assert.Equal(PastAccess, await GetAsync(ProtectedPath, Token()));
        using var newKey = RSA.Create(2048);
        _pocketId.Publish("rotated", newKey);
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
            "Production", ("Access:Disabled", "true"), ("Access:Issuer", Issuer), ("Access:Audience", Audience));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, token: null, production));
    }

    [Fact]
    public async Task Valid_token_from_the_loopback_issuer_is_accepted_in_development()
    {
        _pocketId.Address = LoopbackIssuer;
        using var development = Host(
            "Development",
            ("Access:Disabled", "false"),
            ("Access:Issuer", LoopbackIssuer),
            ("Access:Audience", Audience));

        Assert.Equal(
            PastAccess,
            await GetAsync(ProtectedPath, Token(issuer: LoopbackIssuer), development));
    }

    [Fact]
    public async Task Development_refuses_a_request_without_a_token_when_Access_is_turned_on()
    {
        using var development = Host("Development", ("Access:Disabled", "false"));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(ProtectedPath, token: null, development));
    }

    [Fact]
    public async Task Development_accepts_a_valid_token_from_the_configured_loopback_issuer()
    {
        _pocketId.Address = LoopbackIssuer;
        using var development = Host("Development", ("Access:Disabled", "false"));

        Assert.Equal(
            PastAccess,
            await GetAsync(ProtectedPath, Token(issuer: LoopbackIssuer), development));
    }

    [Fact]
    public void Development_does_not_start_with_an_http_issuer_that_is_not_loopback()
    {
        using var development = Host(
            "Development",
            ("Access:Disabled", "false"),
            ("Access:Issuer", "http://id.example.com"),
            ("Access:Audience", Audience));

        var exception = Assert.Throws<InvalidOperationException>(() => development.CreateClient());

        Assert.Contains("Access:Issuer", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Production", "", Audience, "Access:Issuer")]
    [InlineData("Production", Issuer, "", "Access:Audience")]
    [InlineData("Staging", "", "", "Access:Issuer")]
    [InlineData("Production", "http://id.example.com", Audience, "Access:Issuer")]
    [InlineData("Production", LoopbackIssuer, Audience, "Access:Issuer")]
    [InlineData("Production", "https://id.askesis.test/realms", Audience, "Access:Issuer")]
    [InlineData("Production", "https://id.askesis.test/", Audience, "Access:Issuer")]
    [InlineData("Production", " https://id.askesis.test", Audience, "Access:Issuer")]
    [InlineData("Production", "https://id.askesis.test/.", Audience, "Access:Issuer")]
    [InlineData("Production", "HTTPS://ID.askesis.test", Audience, "Access:Issuer")]
    public void Host_does_not_start_without_valid_Access_settings(
        string environment, string issuer, string audience, string expectedMessage)
    {
        using var host = Host(
            environment, ("Access:Disabled", "true"), ("Access:Issuer", issuer), ("Access:Audience", audience));

        var exception = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Contains(expectedMessage, exception.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _production.Dispose();
        _pocketId.Dispose();
        _pocketIdKey.Dispose();
    }

    private string Token(
        RSA? key = null,
        string keyId = "current",
        string issuer = Issuer,
        string audience = Audience,
        string[]? audiences = null,
        TimeSpan? expiresIn = null,
        SigningCredentials? credentials = null,
        string tokenType = "at+jwt")
    {
        var expires = TimeProvider.System.GetUtcNow().UtcDateTime + (expiresIn ?? TimeSpan.FromMinutes(5));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Expires = expires,
            NotBefore = expires.AddHours(-1),
            IssuedAt = expires.AddHours(-1),
            TokenType = tokenType,
            Subject = new ClaimsIdentity([new Claim("email", "user@example.com"), new Claim("type", "app")]),
            SigningCredentials = credentials ?? new SigningCredentials(
                new RsaSecurityKey(key ?? _pocketIdKey) { KeyId = keyId }, SecurityAlgorithms.RsaSha256),
        };

        if (audiences is null)
        {
            descriptor.Audience = audience;
        }
        else
        {
            foreach (var value in audiences)
            {
                descriptor.Audiences.Add(value);
            }
        }

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private async Task<HttpStatusCode> GetAsync(
        string path, string? token, WebApplicationFactory<Program>? host = null)
    {
        using var client = (host ?? _production).CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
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
                clients.ConfigurePrimaryHttpMessageHandler(() => _pocketId)));
        });

    /// <summary>Serves the discovery document and the public keys of Pocket ID.</summary>
    private sealed class FakePocketId(string address) : HttpMessageHandler
    {
        private readonly List<string> _keys = [];

        public string Address { get; set; } = address;

        public string? AnnouncedIssuer { get; set; }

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
                throw new HttpRequestException("Pocket ID is unreachable.");
            }

            var uri = request.RequestUri;
            if (uri is null
                || !string.Equals(uri.GetLeftPart(UriPartial.Authority), Address, StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (uri.AbsolutePath == "/.well-known/openid-configuration")
            {
                var announced = AnnouncedIssuer ?? Address;
                return Json(HttpStatusCode.OK, $$"""
                    {
                      "issuer": "{{announced}}",
                      "jwks_uri": "{{Address}}/.well-known/jwks.json"
                    }
                    """);
            }

            if (uri.AbsolutePath == "/.well-known/jwks.json")
            {
                return Json(HttpStatusCode.OK, $$"""{ "keys": [{{string.Join(",", _keys)}}] }""");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static Task<HttpResponseMessage> Json(HttpStatusCode status, string body) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
    }
}
