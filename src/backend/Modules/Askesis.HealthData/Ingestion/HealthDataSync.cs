using Askesis.HealthData.Persistence;
using Askesis.HealthData.Sources;
using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Askesis.HealthData.Ingestion;

/// <summary>Decides which days to read from the data source and stores them (ADR-0019).</summary>
internal sealed partial class HealthDataSync(
    HealthDataDbContext database,
    HealthDataIngestion ingestion,
    IHealthDataSource source,
    IngestionSchedule schedule,
    TimeProvider timeProvider,
    ILogger<HealthDataSync> logger)
{
    private const int DaysPerImportStep = 31;

    // A night can stay missing forever, so looking for it has a limit.
    private const int LongestSearchForNights = 30;

    /// <summary>Reads what is due and then one step of the history.</summary>
    /// <returns>Whether there is more history to import.</returns>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        if (schedule.AreMetricsDue(await HasLastNightAsync(cancellationToken)))
        {
            await ReadRecentMetricsAsync(cancellationToken);
            schedule.MetricsWereRead();
        }

        if (schedule.AreActivitiesDue)
        {
            await ReadRecentActivitiesAsync(cancellationToken);
            schedule.ActivitiesWereRead();
        }

        return await ImportNextStepAsync(cancellationToken);
    }

    private async Task<bool> HasLastNightAsync(CancellationToken cancellationToken)
    {
        var today = schedule.Today;
        var arrived = await StoredMetrics
            .Where(row => row.LocalDay == today)
            .Select(row => row.Metric)
            .ToListAsync(cancellationToken);

        return arrived.Contains(Metric.SleepDuration) && arrived.Contains(Metric.OvernightHrv);
    }

    /// <summary>
    /// From the last night stored, so that late data is found. While last night is missing, that includes yesterday, which
    /// was not over when it was first read.
    /// </summary>
    private async Task ReadRecentMetricsAsync(CancellationToken cancellationToken)
    {
        var today = schedule.Today;
        var searchLimit = today.AddDays(-LongestSearchForNights);
        var lastDay = await StoredMetrics.MaxAsync(row => (LocalDay?)row.LocalDay, cancellationToken);
        var lastNight = await StoredMetrics
            .Where(row => row.Metric == Metric.SleepDuration)
            .MaxAsync(row => (LocalDay?)row.LocalDay, cancellationToken);

        // Without any data there is nothing to catch up with: the import reads the past.
        var firstDay = today.AddDays(-1);
        if (lastDay is { } last)
        {
            var searchStart = lastNight is { } night && night > searchLimit ? night : searchLimit;
            firstDay = last < searchStart ? last : searchStart;
        }

        await ingestion.StoreMetricsAsync(source, firstDay, today, cancellationToken);

        if (await HasLastNightAsync(cancellationToken))
        {
            LogLastNightArrived(today);
        }
    }

    private async Task ReadRecentActivitiesAsync(CancellationToken cancellationToken)
    {
        var today = schedule.Today;
        var yesterday = today.AddDays(-1);
        var lastDay = await database.Activities
            .Where(row => row.Source == source.Name)
            .MaxAsync(row => (LocalDay?)row.LocalDay, cancellationToken);

        var firstDay = lastDay is { } last && last < yesterday ? last : yesterday;
        var added = await ingestion.StoreActivitiesAsync(source, firstDay, today, cancellationToken);
        if (added > 0)
        {
            LogNewActivities(added);
        }
    }

    private async Task<bool> ImportNextStepAsync(CancellationToken cancellationToken)
    {
        var import = await database.HistoryImports.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Source == source.Name, cancellationToken)
            ?? await StartImportAsync(cancellationToken);
        if (import.IsComplete)
        {
            return false;
        }

        var longest = import.NextDay.AddDays(1 - DaysPerImportStep);
        var firstDay = longest > import.OldestDay ? longest : import.OldestDay;
        await ingestion.StoreMetricsAsync(source, firstDay, import.NextDay, cancellationToken);
        await ingestion.StoreActivitiesAsync(source, firstDay, import.NextDay, cancellationToken);

        var nextDay = firstDay.AddDays(-1);
        await database.HistoryImports
            .Where(row => row.Id == import.Id)
            .ExecuteUpdateAsync(row => row.SetProperty(value => value.NextDay, nextDay), cancellationToken);
        LogImported(firstDay, import.OldestDay);

        return nextDay >= import.OldestDay;
    }

    private async Task<HistoryImportRow> StartImportAsync(CancellationToken cancellationToken)
    {
        var today = schedule.Today;
        var import = new HistoryImportRow
        {
            Id = Guid.CreateVersion7(timeProvider.GetUtcNow()),
            Source = source.Name,
            OldestDay = new LocalDay(today.Date.AddYears(-1)),
            NextDay = today,
        };
        database.HistoryImports.Add(import);
        await database.SaveChangesAsync(cancellationToken);
        database.ChangeTracker.Clear();

        return import;
    }

    private IQueryable<DailyMetricRow> StoredMetrics => database.DailyMetrics.Where(row => row.Source == source.Name);

    [LoggerMessage(LogLevel.Information, "The data of last night, {Day}, is complete.")]
    private partial void LogLastNightArrived(LocalDay day);

    [LoggerMessage(LogLevel.Information, "Stored {Count} new activities.")]
    private partial void LogNewActivities(int count);

    [LoggerMessage(LogLevel.Information, "Imported the history back to {Day}. It goes back to {OldestDay}.")]
    private partial void LogImported(LocalDay day, LocalDay oldestDay);
}
