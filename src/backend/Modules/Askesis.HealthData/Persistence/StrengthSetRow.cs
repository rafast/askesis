namespace Askesis.HealthData.Persistence;

internal sealed class StrengthSetRow
{
    public required Guid Id { get; init; }

    public required Guid ActivityId { get; init; }

    public required int Position { get; init; }

    public required string Exercise { get; init; }

    public required int Repetitions { get; init; }

    public double? WeightKg { get; init; }

    public required TimeSpan Duration { get; init; }

    public TimeSpan? RestAfter { get; init; }

    public int? PlannedStep { get; init; }

    public static StrengthSetRow Create(StrengthSet set, Guid activityId, int position, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        ActivityId = activityId,
        Position = position,
        Exercise = set.Exercise,
        Repetitions = set.Repetitions,
        WeightKg = set.WeightKg,
        Duration = set.Duration,
        RestAfter = set.RestAfter,
        PlannedStep = set.PlannedStep,
    };

    public StrengthSet ToStrengthSet() => new(Exercise, Repetitions, WeightKg, Duration, RestAfter, PlannedStep);
}
