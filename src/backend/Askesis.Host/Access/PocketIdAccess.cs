using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Askesis.Host.Access;

/// <summary>
/// Validates the Pocket ID access token of every request (ADR-0026). A request without a valid
/// token is rejected, even when it reaches the API through an internal path. A valid token of
/// anyone other than the configured user is refused.
/// </summary>
internal static class PocketIdAccess
{
    /// <summary>The HTTP client that reads Pocket ID's discovery document and public keys.</summary>
    public const string MetadataClient = "pocket-id-metadata";

    /// <summary>
    /// Requires a valid token of the configured user on every endpoint, except those that allow
    /// anonymous requests explicitly. Only the Development environment can turn this off.
    /// </summary>
    public static void AddPocketIdAccess(this WebApplicationBuilder builder)
    {
        var authentication = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);
        var authorization = builder.Services.AddAuthorizationBuilder();

        if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Access:Disabled"))
        {
            return;
        }

        var issuer = Required(builder.Configuration, "Access:Issuer");
        var audience = Required(builder.Configuration, "Access:Audience");
        var userId = ParseUserId(Required(builder.Configuration, "Access:UserId"));
        var issuerUri = ParseIssuer(issuer, builder.Environment);
        // HttpDocumentRetriever refuses http by default. The only exception is the loopback issuer
        // that Development already accepted above.
        var allowHttpMetadata = builder.Environment.IsDevelopment()
            && issuerUri.Scheme == Uri.UriSchemeHttp;

        builder.Services.AddHttpClient(MetadataClient, client => client.Timeout = TimeSpan.FromSeconds(10));
        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IHttpClientFactory>((options, clients) => options.ConfigurationManager =
                new ConfigurationManager<OpenIdConnectConfiguration>(
                    $"{issuer}/.well-known/openid-configuration",
                    new OpenIdConnectConfigurationRetriever(),
                    new HttpDocumentRetriever(clients.CreateClient(MetadataClient))
                    {
                        RequireHttps = !allowHttpMetadata,
                    }));

        authentication.AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                // ValidIssuer also accepts the issuer of the discovery document. Only Access:Issuer may enter.
                IssuerValidator = (tokenIssuer, _, _) =>
                    string.Equals(tokenIssuer, issuer, StringComparison.Ordinal)
                        ? tokenIssuer
                        : throw new SecurityTokenInvalidIssuerException("The token issuer is not Access:Issuer.")
                        {
                            InvalidIssuer = tokenIssuer,
                        },
                ValidAudience = audience,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ValidTypes = ["at+jwt"],
                ClockSkew = TimeSpan.FromMinutes(1),
            };
        });

        // RequireAuthorization() uses the default policy; endpoints without metadata use the fallback.
        var policy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim("sub", userId)
            .Build();
        authorization.SetDefaultPolicy(policy);
        authorization.SetFallbackPolicy(policy);
    }

    private static string ParseUserId(string userId)
    {
        if (Guid.TryParseExact(userId, "D", out var id)
            && string.Equals(userId, id.ToString("D"), StringComparison.Ordinal))
        {
            return userId;
        }

        throw new InvalidOperationException(
            "Access:UserId must be the user's ID in Pocket ID, a UUID in lowercase with hyphens, not a username or an email.");
    }

    private static Uri ParseIssuer(string issuer, IHostEnvironment environment)
    {
        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var uri)
            || !string.Equals(issuer, uri.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal)
            || uri.UserInfo.Length > 0)
        {
            throw new InvalidOperationException(
                "Access:Issuer must be the scheme and host of Pocket ID, such as https://id.example.com, without a path or a trailing slash.");
        }

        var loopback = uri.Host is "localhost" or "127.0.0.1";
        if (uri.Scheme == Uri.UriSchemeHttps
            || (uri.Scheme == Uri.UriSchemeHttp && loopback && environment.IsDevelopment()))
        {
            return uri;
        }

        throw new InvalidOperationException(
            "Access:Issuer must use https. In development, http is allowed only for localhost or 127.0.0.1.");
    }

    private static string Required(ConfigurationManager configuration, string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Set {key}. Outside development, Askesis validates Pocket ID access tokens (ADR-0026).");
}
