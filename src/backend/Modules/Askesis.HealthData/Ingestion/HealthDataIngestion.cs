using Askesis.HealthData.Persistence;
using Askesis.HealthData.Sources;
using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Askesis.HealthData.Ingestion;

/// <summary>Stores what a data source returns. Reading the same period again creates no duplicates.</summary>
internal sealed class HealthDataIngestion(
    HealthDataDbContext database, TimeProvider timeProvider, TimeZoneInfo userTimeZone)
{
    /// <summary>Stores the metrics of a period. A new value replaces the stored one, because a day can still change.</summary>
    public async Task StoreMetricsAsync(
        IHealthDataSource source, LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken)
    {
        var reading = await source.ReadMetricsAsync(firstDay, lastDay, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var stored = await database.DailyMetrics
            .Where(row => row.Source == source.Name && row.LocalDay >= firstDay && row.LocalDay <= lastDay)
            .ToDictionaryAsync(row => (row.LocalDay, row.Metric), cancellationToken);

        foreach (var value in reading.Metrics)
        {
            if (!stored.TryGetValue((value.Day, value.Metric), out var row))
            {
                row = DailyMetricRow.Create(value.Day, value.Metric, source.Name, now);
                stored.Add((value.Day, value.Metric), row);
                database.DailyMetrics.Add(row);
            }

            row.Value = value.Value;
        }

        await StorePayloadsAsync(source, reading.Payloads, now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        database.ChangeTracker.Clear();
    }

    /// <summary>
    /// Stores the new activities of a period and returns how many there were. A stored activity never changes (ADR-0019).
    /// Each activity is saved on its own, so an interrupted import continues where it stopped.
    /// </summary>
    public async Task<int> StoreActivitiesAsync(
        IHealthDataSource source, LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken)
    {
        var storedIds = await database.Activities
            .Where(row => row.Source == source.Name)
            .Select(row => row.ExternalId)
            .ToHashSetAsync(cancellationToken);
        var added = 0;

        await foreach (var (activity, payloads) in source.ReadActivitiesAsync(firstDay, lastDay, storedIds, cancellationToken))
        {
            var now = timeProvider.GetUtcNow();
            var day = LocalDay.FromInstant(activity.StartedAt, userTimeZone);
            database.Activities.Add(ActivityRow.Create(activity, day, source.Name, now));
            await StorePayloadsAsync(source, payloads, now, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            database.ChangeTracker.Clear();
            added++;
        }

        return added;
    }

    /// <summary>Only the latest answer of each period is kept, because the same period is read many times (ADR-0020).</summary>
    private async Task StorePayloadsAsync(
        IHealthDataSource source, IReadOnlyList<Payload> payloads, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var payload in payloads)
        {
            var row = await database.RawPayloads.SingleOrDefaultAsync(
                row => row.Source == source.Name
                    && row.Endpoint == payload.Endpoint
                    && row.FirstDay == payload.FirstDay
                    && row.LastDay == payload.LastDay,
                cancellationToken);
            if (row is null)
            {
                row = RawPayloadRow.Create(payload, source.Name, now);
                database.RawPayloads.Add(row);
            }

            row.Replace(payload, now);
        }
    }
}
