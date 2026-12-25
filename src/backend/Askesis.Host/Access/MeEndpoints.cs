namespace Askesis.Host.Access;

internal sealed record MeResponse(string TimeZone);

internal static class MeEndpoints
{
    public static void MapMe(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/me", (TimeZoneInfo userTimeZone) => TypedResults.Ok(new MeResponse(userTimeZone.Id)))
            .WithName("GetMe")
            .WithTags("Me")
            .WithSummary("Confirms that the signed-in user may use the API and returns the user's time zone.");
}
