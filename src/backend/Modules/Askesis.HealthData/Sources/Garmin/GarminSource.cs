using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Askesis.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Askesis.HealthData.Sources.Garmin;

/// <summary>
/// The Garmin Personal API as a data source (ADR-0008, ADR-0019). What its answers really have is in
/// docs/garmin-personal-api.md.
/// </summary>
internal sealed partial class GarminSource(
    GarminClient client, TimeZoneInfo userTimeZone, ILogger<GarminSource> logger) : IHealthDataSource
{
    private const string Sleep = "/sleep-service/sleep/dailySleepSummariesByDate";
    private const string Hrv = "/hrv-service/hrv/daily";
    private const string DailySummaries = "/usersummary-service/v2/dailysummaries";
    private const string ActivityList = "/activitylist-service/activities/search/activities";

    // The limit of the sleep request, the shortest of the three.
    private const int LongestPeriodInDays = 31;

    private const int ActivitiesPerPage = 50;

    public string Name => "garmin";

    public async Task<MetricsReading> ReadMetricsAsync(
        LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken)
    {
        var metrics = new List<MetricValue>();
        var payloads = new List<Payload>();

        for (var first = firstDay; first <= lastDay; first = first.AddDays(LongestPeriodInDays))
        {
            var longest = first.AddDays(LongestPeriodInDays - 1);
            var last = longest < lastDay ? longest : lastDay;
            var period = $"?startDate={first}&endDate={last}";

            await ReadAsync(Sleep, period, GarminMetrics.OfSleep);
            await ReadAsync(Hrv, $"/{first}/{last}", GarminMetrics.OfHrv);
            await ReadAsync(DailySummaries, period, GarminMetrics.OfDailySummaries);

            async Task ReadAsync(
                string endpoint, string parameters, Func<JsonElement, IEnumerable<MetricValue>> translate)
            {
                if (await client.GetAsync(endpoint + parameters, cancellationToken) is { } body)
                {
                    var json = JsonDocument.Parse(body);
                    payloads.Add(Payload.OfJson(endpoint, first, last, json));
                    metrics.AddRange(translate(json.RootElement)
                        .Where(value => value.Day >= first && value.Day <= last));
                }
            }
        }

        return new MetricsReading(metrics, payloads);
    }

    /// <summary>
    /// From the oldest to the newest, so that a read that fails in the middle leaves no older activity behind the last
    /// one stored, which is where the next read starts.
    /// </summary>
    public async IAsyncEnumerable<ActivityReading> ReadActivitiesAsync(
        LocalDay firstDay,
        LocalDay lastDay,
        IReadOnlySet<string> storedIds,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var summaries = await ListActivitiesAsync(firstDay, lastDay, cancellationToken);
        foreach (var summary in summaries
            .Where(summary => !storedIds.Contains(GarminActivities.IdOf(summary)))
            .OrderBy(GarminActivities.StartOf))
        {
            if (await ReadActivityAsync(summary, cancellationToken) is { } reading)
            {
                yield return reading;
            }
        }
    }

    private async Task<List<JsonElement>> ListActivitiesAsync(
        LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken)
    {
        // An activity that arrives between two pages moves the others, and one of them comes twice.
        var activities = new Dictionary<string, JsonElement>();
        for (var start = 0; ; start += ActivitiesPerPage)
        {
            var body = await client.GetAsync(
                $"{ActivityList}?start={start}&limit={ActivitiesPerPage}&startDate={firstDay}&endDate={lastDay}",
                cancellationToken);
            var page = body is null ? [] : JsonDocument.Parse(body).RootElement.List().ToList();
            foreach (var activity in page)
            {
                activities[GarminActivities.IdOf(activity)] = activity;
            }

            if (page.Count < ActivitiesPerPage)
            {
                return [.. activities.Values];
            }
        }
    }

    private async Task<ActivityReading?> ReadActivityAsync(JsonElement summary, CancellationToken cancellationToken)
    {
        var id = GarminActivities.IdOf(summary);
        var day = LocalDay.FromInstant(GarminActivities.StartOf(summary), userTimeZone);
        var detailsPath = $"/activity-service/activity/{id}";
        var planPath = $"/activity-service/activity/{id}/workouts";
        var filePath = $"/download-service/files/activity/{id}";

        if (await GetOrNullAsync(detailsPath, cancellationToken) is not { } detailsBody)
        {
            // The user deleted it after the list was read.
            return null;
        }

        var details = JsonDocument.Parse(detailsBody);
        var payloads = new List<Payload>
        {
            Payload.OfJson($"{ActivityList}/{id}", day, day, JsonDocument.Parse(summary.GetRawText())),
            Payload.OfJson(detailsPath, day, day, details),
        };

        JsonDocument? plans = null;
        if (await GetOrNullAsync(planPath, cancellationToken) is { } planBody)
        {
            plans = JsonDocument.Parse(planBody);
            payloads.Add(Payload.OfJson(planPath, day, day, plans));
        }

        IReadOnlyList<FitSet>? sets = [];
        if (await GetOrNullAsync(filePath, cancellationToken) is { } file)
        {
            payloads.Add(Payload.OfFile(filePath, day, day, file));
            sets = FitFile.ReadSets(file);
            if (sets is null)
            {
                LogUnreadableFile(id);
            }
        }

        return new ActivityReading(
            GarminActivities.Translate(summary, details.RootElement, plans?.RootElement, sets ?? []), payloads);
    }

    /// <summary>
    /// An activity typed by hand has no file, and most have no planned workout. Garmin does not document how it says so,
    /// so any answer that blames this one request counts, and it does not stop the other activities.
    /// </summary>
    private async Task<byte[]?> GetOrNullAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await client.GetAsync(path, cancellationToken);
        }
        catch (HttpRequestException exception) when (exception.StatusCode
            is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return null;
        }
    }

    [LoggerMessage(LogLevel.Warning, "The file of Garmin activity {ActivityId} could not be read. It is stored without its sets.")]
    private partial void LogUnreadableFile(string activityId);
}
