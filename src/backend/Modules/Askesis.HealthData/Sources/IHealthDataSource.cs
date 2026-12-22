using System.Text.Json;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Sources;

/// <summary>Where wearable data comes from (ADR-0007). It translates the source's data to canonical metrics.</summary>
internal interface IHealthDataSource
{
    /// <summary>Identifies the source in every stored value. Changing it needs a data migration.</summary>
    string Name { get; }

    /// <summary>Reads the metrics of a period, both days included. A metric that did not arrive is left out.</summary>
    Task<MetricsReading> ReadMetricsAsync(LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken);

    /// <summary>Reads the activities of a period, both days included, except the ones already stored.</summary>
    IAsyncEnumerable<ActivityReading> ReadActivitiesAsync(
        LocalDay firstDay, LocalDay lastDay, IReadOnlySet<string> storedIds, CancellationToken cancellationToken);
}

internal sealed record MetricsReading(IReadOnlyList<MetricValue> Metrics, IReadOnlyList<Payload> Payloads);

internal sealed record MetricValue(LocalDay Day, Metric Metric, double Value);

internal sealed record ActivityReading(SourceActivity Activity, IReadOnlyList<Payload> Payloads);

/// <summary>
/// An activity from the source, already in canonical units and scales. The external ID identifies it in the source;
/// the other fields are the ones of <see cref="Activity"/>.
/// </summary>
internal sealed record SourceActivity(
    string ExternalId,
    DateTimeOffset StartedAt,
    ActivityCategory Category,
    string SourceType,
    TimeSpan Duration,
    int? AverageHeartRate = null,
    int? MaxHeartRate = null,
    HeartRateZones? TimeInZones = null,
    int? ReportedEffort = null,
    int? Feel = null,
    string? PlannedWorkout = null)
{
    public IReadOnlyList<StrengthSet> Sets { get; init; } = [];
}

/// <summary>An answer exactly as the source gave it: JSON or a file. It can have personal data, so never log it.</summary>
internal sealed record Payload
{
    private Payload(string endpoint, LocalDay firstDay, LocalDay lastDay, JsonDocument? json, byte[]? file) =>
        (Endpoint, FirstDay, LastDay, Json, File) = (endpoint, firstDay, lastDay, json, file);

    public string Endpoint { get; }

    public LocalDay FirstDay { get; }

    public LocalDay LastDay { get; }

    public JsonDocument? Json { get; }

    public byte[]? File { get; }

    public static Payload OfJson(string endpoint, LocalDay firstDay, LocalDay lastDay, JsonDocument json) =>
        new(endpoint, firstDay, lastDay, json, file: null);

    public static Payload OfFile(string endpoint, LocalDay firstDay, LocalDay lastDay, byte[] file) =>
        new(endpoint, firstDay, lastDay, json: null, file);

    public override string ToString() => $"Payload of {Endpoint}";
}
