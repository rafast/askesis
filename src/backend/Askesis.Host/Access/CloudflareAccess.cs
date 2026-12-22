using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Askesis.Host.Access;

/// <summary>
/// Validates the token Cloudflare Access adds to every request (ADR-0015), so a request that did not
/// come through the edge is rejected.
/// </summary>
internal static class CloudflareAccess
{
    public const string TokenHeader = "Cf-Access-Jwt-Assertion";

    /// <summary>The HTTP client that reads Cloudflare's public keys.</summary>
    public const string KeysClient = "cloudflare-access-keys";

    /// <summary>
    /// Requires a valid token on every endpoint, except those that allow anonymous requests explicitly.
    /// Only the Development environment can turn this off.
    /// </summary>
    public static void AddCloudflareAccess(this WebApplicationBuilder builder)
    {
        var authentication = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme);
        var authorization = builder.Services.AddAuthorizationBuilder();

        if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Access:Disabled"))
        {
            return;
        }

        var teamDomain = Required(builder.Configuration, "Access:TeamDomain");
        var audience = Required(builder.Configuration, "Access:Audience");
        if (Uri.CheckHostName(teamDomain) != UriHostNameType.Dns)
        {
            throw new InvalidOperationException(
                "Access:TeamDomain must be only the host name, such as my-team.cloudflareaccess.com.");
        }

        var issuer = $"https://{teamDomain}";

        builder.Services.AddHttpClient(KeysClient, client => client.Timeout = TimeSpan.FromSeconds(10));
        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IHttpClientFactory>((options, clients) => options.ConfigurationManager =
                new ConfigurationManager<OpenIdConnectConfiguration>(
                    $"{issuer}/cdn-cgi/access/certs",
                    new AccessKeysRetriever(),
                    new HttpDocumentRetriever(clients.CreateClient(KeysClient))));

        authentication.AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = issuer,
                ValidAudience = audience,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ClockSkew = TimeSpan.FromMinutes(1),
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    context.Token = context.Request.Headers[TokenHeader];
                    if (string.IsNullOrEmpty(context.Token))
                    {
                        // Without this, the handler would accept the token from the Authorization header.
                        context.NoResult();
                    }

                    return Task.CompletedTask;
                },
            };
        });

        authorization.SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    private static string Required(ConfigurationManager configuration, string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Set {key}. Outside development, Askesis runs only behind Cloudflare Access (ADR-0015).");
}
