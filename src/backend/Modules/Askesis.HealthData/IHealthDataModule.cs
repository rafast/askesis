using Askesis.SharedKernel;

namespace Askesis.HealthData;

/// <summary>
/// Public interface of the HealthData module: canonical metrics and activities.
/// Raw payloads have personal data and are not available here (ADR-0019).
/// </summary>
public interface IHealthDataModule
{
    /// <summary>The metrics of a period, both days included, by day.</summary>
    Task<IReadOnlyList<DailyMetric>> GetDailyMetricsAsync(
        LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken);

    /// <summary>The activities of a period, both days included, from the oldest to the newest.</summary>
    Task<IReadOnlyList<Activity>> GetActivitiesAsync(
        LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken);
}
