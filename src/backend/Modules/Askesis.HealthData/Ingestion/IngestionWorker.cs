using Askesis.HealthData.Sources;
using Askesis.HealthData.Sources.Garmin;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Askesis.HealthData.Ingestion;

/// <summary>Keeps the wearable data up to date while the host runs. A failure is logged and tried again later.</summary>
internal sealed partial class IngestionWorker(
    IServiceScopeFactory scopes,
    GarminSettings settings,
    IngestionSchedule schedule,
    TimeProvider timeProvider,
    ILogger<IngestionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (settings.ApiKey is null)
        {
            LogOff();
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(await RunOnceAsync(stoppingToken), timeProvider, stoppingToken);
        }
    }

    /// <summary>Reads what is due.</summary>
    /// <returns>How long to wait before the next run.</returns>
    internal async Task<TimeSpan> RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var hasMore = await scope.ServiceProvider.GetRequiredService<HealthDataSync>().RunAsync(cancellationToken);
            return hasMore ? TimeSpan.Zero : schedule.UntilNextStep;
        }
        catch (DataSourceException exception)
        {
            LogRefused(exception.Message);
            return exception.RetryAfter is { } wait && wait > schedule.UntilNextStep ? wait : schedule.UntilNextStep;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The host also serves the API, so no failure here may stop it.
            LogFailed(exception);
            return schedule.UntilNextStep;
        }
    }

    [LoggerMessage(LogLevel.Warning, "The ingestion is off. Set Garmin:ApiKey to read wearable data.")]
    private partial void LogOff();

    [LoggerMessage(LogLevel.Error, "The data source gave no data and will be asked again. {Reason}")]
    private partial void LogRefused(string reason);

    [LoggerMessage(LogLevel.Error, "The ingestion failed and will run again.")]
    private partial void LogFailed(Exception exception);
}
