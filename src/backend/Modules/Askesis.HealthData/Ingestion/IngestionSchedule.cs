using Askesis.SharedKernel;

namespace Askesis.HealthData.Ingestion;

/// <summary>
/// Says when to read from the data source, in the user's time zone (ADR-0019). The first read after a start is always
/// due, to catch up with what was missed. A read that failed is due again at the next step, within the same hours.
/// </summary>
internal sealed class IngestionSchedule(TimeProvider timeProvider, TimeZoneInfo userTimeZone)
{
    private static readonly TimeSpan Step = TimeSpan.FromMinutes(15);

    private static readonly TimeOnly FirstRead = new(5, 0);
    private static readonly TimeOnly LastMetricsRead = new(11, 0);
    private static readonly TimeOnly LastActivitiesRead = new(23, 0);

    private DateTime? _metricsReadAt;
    private DateTime? _activitiesReadAt;

    /// <summary>The start of the current quarter of an hour, in the user's time.</summary>
    private DateTime CurrentStep
    {
        get
        {
            var now = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), userTimeZone).DateTime;
            return now.AddTicks(-(now.Ticks % Step.Ticks));
        }
    }

    public LocalDay Today => LocalDay.Today(timeProvider, userTimeZone);

    public TimeSpan UntilNextStep => Step - new TimeSpan(timeProvider.GetUtcNow().Ticks % Step.Ticks);

    /// <summary>Every 15 minutes in the morning, until last night's data arrives.</summary>
    public bool AreMetricsDue(bool hasLastNight) =>
        _metricsReadAt is null
        || (!hasLastNight && _metricsReadAt != CurrentStep && IsWithin(FirstRead, LastMetricsRead));

    /// <summary>Every hour, from the morning to the night.</summary>
    public bool AreActivitiesDue =>
        _activitiesReadAt is not { } last
        || (HourOf(last) != HourOf(CurrentStep) && IsWithin(FirstRead, LastActivitiesRead));

    public void MetricsWereRead() => _metricsReadAt = CurrentStep;

    public void ActivitiesWereRead() => _activitiesReadAt = CurrentStep;

    private bool IsWithin(TimeOnly first, TimeOnly last) =>
        TimeOnly.FromDateTime(CurrentStep) is var time && time >= first && time <= last;

    private static DateTime HourOf(DateTime time) => time.Date.AddHours(time.Hour);
}
