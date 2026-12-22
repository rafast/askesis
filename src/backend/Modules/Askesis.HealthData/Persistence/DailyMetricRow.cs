using Askesis.SharedKernel;

namespace Askesis.HealthData.Persistence;

internal sealed class DailyMetricRow
{
    public required Guid Id { get; init; }

    public required LocalDay LocalDay { get; init; }

    public required Metric Metric { get; init; }

    public double Value { get; set; }

    public required string Unit { get; init; }

    public required string Source { get; init; }

    public static DailyMetricRow Create(LocalDay day, Metric metric, string source, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        LocalDay = day,
        Metric = metric,
        Unit = UnitOf(metric),
        Source = source,
    };

    public DailyMetric ToDailyMetric() => new(LocalDay, Metric, Value, Unit, Source);

    private static string UnitOf(Metric metric) => metric switch
    {
        Metric.SleepDuration => "min",
        Metric.OvernightHrv => "ms",
        Metric.RestingHeartRate => "bpm",
        Metric.SleepScore or Metric.Stress or Metric.Energy => "points",
        _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Give the new metric a unit."),
    };
}
