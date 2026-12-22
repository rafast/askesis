using System.Runtime.CompilerServices;
using Askesis.HealthData.Sources;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Tests;

/// <summary>A source whose data the test sets. Each test uses its own name, so the tests share one database.</summary>
internal sealed class FakeSource(string name) : IHealthDataSource
{
    public string Name => name;

    public List<MetricValue> Metrics { get; init; } = [];

    public List<SourceActivity> Activities { get; init; } = [];

    public List<Payload> Payloads { get; init; } = [];

    /// <summary>The stored IDs the last read received.</summary>
    public IReadOnlySet<string> StoredIds { get; private set; } = new HashSet<string>();

    /// <summary>Fails after this many activities, as when the network drops.</summary>
    public int? FailsAfter { get; set; }

    public Task<MetricsReading> ReadMetricsAsync(
        LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken) =>
        Task.FromResult(new MetricsReading(Metrics, Payloads));

    public async IAsyncEnumerable<ActivityReading> ReadActivitiesAsync(
        LocalDay firstDay,
        LocalDay lastDay,
        IReadOnlySet<string> storedIds,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        StoredIds = storedIds;
        var read = 0;
        foreach (var activity in Activities.Where(activity => !storedIds.Contains(activity.ExternalId)))
        {
            if (read++ == FailsAfter)
            {
                throw new HttpRequestException("The network dropped.");
            }

            yield return new ActivityReading(activity, Payloads);
        }
    }
}
