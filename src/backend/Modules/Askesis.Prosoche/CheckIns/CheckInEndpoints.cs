using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Askesis.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Askesis.Prosoche.CheckIns;

internal sealed record CheckInResponse(DateOnly Day, CheckInAnswers Answers, DateTimeOffset UpdatedAt)
{
    public static CheckInResponse From(CheckIn checkIn) => new(checkIn.Day.Date, checkIn.Answers, checkIn.UpdatedAt);
}

internal static class CheckInEndpoints
{
    public static void MapCheckIns(this IEndpointRouteBuilder routes)
    {
        var checkIns = routes.MapGroup("/api/checkins").WithTags("Check-ins");

        checkIns.MapGet("/{day}", GetAsync)
            .WithName("GetCheckIn")
            .WithSummary("Reads the check-in of a local day.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        checkIns.MapPut("/{day}", SubmitAsync)
            .WithName("SubmitCheckIn")
            .WithSummary("Creates or edits the check-in of the current local day.")
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<Results<Ok<CheckInResponse>, ProblemHttpResult>> GetAsync(
        DateOnly day, ProsocheModule prosoche, CancellationToken cancellationToken)
    {
        var checkIn = await prosoche.GetCheckInAsync(new LocalDay(day), cancellationToken);

        return checkIn is null
            ? TypedResults.Problem($"There is no check-in for {day:O}.", statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(CheckInResponse.From(checkIn));
    }

    private static async Task<Results<Ok<CheckInResponse>, Created<CheckInResponse>, ValidationProblem, ProblemHttpResult>>
        SubmitAsync(DateOnly day, CheckInAnswers answers, ProsocheModule prosoche, CancellationToken cancellationToken)
    {
        if (Errors(answers) is { Count: > 0 } errors)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var (outcome, checkIn) = await prosoche.SubmitCheckInAsync(new LocalDay(day), answers, cancellationToken);

        return (outcome, checkIn) switch
        {
            (SubmitOutcome.Created, { } created) =>
                TypedResults.Created($"/api/checkins/{created.Day}", CheckInResponse.From(created)),
            (SubmitOutcome.Edited, { } edited) => TypedResults.Ok(CheckInResponse.From(edited)),
            _ => TypedResults.Problem(
                $"{day:O} is not the current day. A check-in can only be submitted or edited on its own day.",
                statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static Dictionary<string, string[]> Errors(CheckInAnswers answers)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(answers, new ValidationContext(answers), results, validateAllProperties: true);

        return results
            .SelectMany(result => result.MemberNames, (result, member) => (member, message: result.ErrorMessage ?? "Invalid."))
            .GroupBy(error => JsonNamingPolicy.CamelCase.ConvertName(error.member), error => error.message)
            .ToDictionary(field => field.Key, field => field.ToArray());
    }
}
