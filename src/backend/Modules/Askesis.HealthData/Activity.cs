using Askesis.SharedKernel;

namespace Askesis.HealthData;

/// <summary>A recorded workout. Whether it was a hard session is decided by the Readiness module (ADR-0019).</summary>
/// <param name="Id">Identifies the activity in Askesis.</param>
/// <param name="StartedAt">When it started, in UTC.</param>
/// <param name="Day">The local day it started on.</param>
/// <param name="Category">The canonical kind of activity.</param>
/// <param name="SourceType">The kind of activity in the source's own words.</param>
/// <param name="Duration">How long it took.</param>
/// <param name="AverageHeartRate">In beats per minute.</param>
/// <param name="MaxHeartRate">In beats per minute.</param>
/// <param name="TimeInZones">Null when the source has no heart rate zones for it.</param>
/// <param name="ReportedEffort">How hard the user says it was, from 0 to 10.</param>
/// <param name="Feel">How the user says they felt, from 1 to 5.</param>
/// <param name="PlannedWorkout">The name of the workout the user followed.</param>
/// <param name="Sets">The strength sets, in the order they were done.</param>
/// <param name="Source">The data source it came from.</param>
public sealed record Activity(
    Guid Id,
    DateTimeOffset StartedAt,
    LocalDay Day,
    ActivityCategory Category,
    string SourceType,
    TimeSpan Duration,
    int? AverageHeartRate,
    int? MaxHeartRate,
    HeartRateZones? TimeInZones,
    int? ReportedEffort,
    int? Feel,
    string? PlannedWorkout,
    IReadOnlyList<StrengthSet> Sets,
    string Source);
