using Askesis.HealthData.Sources;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Persistence;

internal sealed class ActivityRow
{
    public required Guid Id { get; init; }

    public required string Source { get; init; }

    public required string ExternalId { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    public required LocalDay LocalDay { get; init; }

    public required ActivityCategory Category { get; init; }

    public required string SourceType { get; init; }

    public required TimeSpan Duration { get; init; }

    public int? AverageHeartRate { get; init; }

    public int? MaxHeartRate { get; init; }

    public HeartRateZones? TimeInZones { get; init; }

    public int? ReportedEffort { get; init; }

    public int? Feel { get; init; }

    public string? PlannedWorkout { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public List<StrengthSetRow> Sets { get; init; } = [];

    public static ActivityRow Create(SourceActivity activity, LocalDay day, string source, DateTimeOffset now)
    {
        var id = Guid.CreateVersion7(now);

        return new ActivityRow
        {
            Id = id,
            Source = source,
            ExternalId = activity.ExternalId,
            StartedAt = activity.StartedAt.ToUniversalTime(),
            LocalDay = day,
            // The user can give a workout another type, but only strength training has sets (ADR-0019).
            Category = activity.Sets.Count > 0 ? ActivityCategory.Strength : activity.Category,
            SourceType = activity.SourceType,
            Duration = activity.Duration,
            AverageHeartRate = activity.AverageHeartRate,
            MaxHeartRate = activity.MaxHeartRate,
            TimeInZones = activity.TimeInZones,
            ReportedEffort = activity.ReportedEffort,
            Feel = activity.Feel,
            PlannedWorkout = activity.PlannedWorkout,
            CreatedAt = now,
            Sets = [.. activity.Sets.Select((set, position) => StrengthSetRow.Create(set, id, position, now))],
        };
    }

    public Activity ToActivity() => new(
        Id,
        StartedAt,
        LocalDay,
        Category,
        SourceType,
        Duration,
        AverageHeartRate,
        MaxHeartRate,
        TimeInZones,
        ReportedEffort,
        Feel,
        PlannedWorkout,
        [.. Sets.Select(set => set.ToStrengthSet())],
        Source);
}
