using System.Net;
using System.Text.Json.Nodes;
using Askesis.HealthData.Sources;
using Askesis.HealthData.Sources.Garmin;
using Askesis.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Askesis.HealthData.Tests.Garmin;

public sealed class GarminSourceTests : IDisposable
{
    private readonly GarminSetup _setup = new();
    private readonly TestLog _log = new();
    private readonly LoggerFactory _loggers;
    private readonly GarminSource _source;

    public GarminSourceTests()
    {
        _loggers = new LoggerFactory([_log]);
        _source = new GarminSource(_setup.Client, HealthDataDatabase.SaoPaulo, _loggers.CreateLogger<GarminSource>());
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private FakeGarmin Garmin => _setup.Garmin;

    [Fact]
    public async Task Daily_answers_become_canonical_metrics()
    {
        Garmin.AddDay(new DateOnly(2026, 12, 1));

        var reading = await _source.ReadMetricsAsync(Day(1), Day(2), Cancellation);

        Assert.Equal(
            [
                new MetricValue(Day(1), Metric.SleepDuration, 450),
                new MetricValue(Day(1), Metric.SleepScore, 81),
                new MetricValue(Day(1), Metric.OvernightHrv, 58),
                new MetricValue(Day(1), Metric.RestingHeartRate, 51),
                new MetricValue(Day(1), Metric.Stress, 27),
                new MetricValue(Day(1), Metric.Energy, 88),
            ],
            reading.Metrics);
        Assert.Equal(3, reading.Payloads.Count);
        Assert.All(reading.Payloads, payload => Assert.Equal((Day(1), Day(2)), (payload.FirstDay, payload.LastDay)));
    }

    [Fact]
    public async Task Values_that_are_not_measurements_are_missing()
    {
        var day = new DateOnly(2026, 12, 1);
        Garmin.AddDay(day);
        Garmin.Sleep[day] = new() { ["sleepTimeSeconds"] = null };
        Garmin.Hrv.Clear();
        Garmin.DailySummaries[day]["heartRate"]!["restingValue"] = 46;
        Garmin.DailySummaries[day]["stress"]!["avgLevel"] = -1;
        Garmin.DailySummaries[day].Remove("bodyBattery");

        var reading = await _source.ReadMetricsAsync(Day(1), Day(1), Cancellation);

        Assert.Empty(reading.Metrics);
    }

    [Fact]
    public async Task Values_without_a_day_are_left_out_and_the_others_are_kept()
    {
        var (withoutDay, complete) = (new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2));
        Garmin.AddDay(withoutDay);
        Garmin.AddDay(complete);
        Garmin.Sleep[withoutDay]["calendarDate"] = null;
        Garmin.Hrv[withoutDay]["calendarDate"] = null;
        Garmin.DailySummaries[withoutDay]["calendarDate"] = null;

        var reading = await _source.ReadMetricsAsync(Day(1), Day(2), Cancellation);

        Assert.Equal(6, reading.Metrics.Count);
        Assert.All(reading.Metrics, value => Assert.Equal(Day(2), value.Day));
        Assert.Contains("null", reading.Payloads[0].Json!.RootElement[0].GetProperty("calendarDate").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_long_period_is_read_31_days_at_a_time()
    {
        for (var day = new DateOnly(2026, 10, 1); day.Year == 2026; day = day.AddDays(1))
        {
            Garmin.AddDay(day);
        }

        var first = new LocalDay(new DateOnly(2026, 10, 1));
        var reading = await _source.ReadMetricsAsync(first, Day(12), Cancellation);

        Assert.Equal(
            ["/hrv-service/hrv/daily/2026-10-01/2026-10-31", "/hrv-service/hrv/daily/2026-11-01/2026-12-01", "/hrv-service/hrv/daily/2026-12-02/2026-12-12"],
            Garmin.Requests.Where(request => request.Contains("hrv", StringComparison.Ordinal)));
        Assert.Equal(73, reading.Metrics.Count(value => value.Metric == Metric.SleepDuration));
    }

    [Fact]
    public async Task A_strength_training_has_its_effort_plan_and_sets()
    {
        Garmin.Activities.Add(new(1, new DateTime(2026, 12, 2, 1, 30, 0), "strength_training")
        {
            Effort = 80,
            Feel = 75,
            Plan = Plan(Step(0, "BENCH_PRESS", "BARBELL_BENCH_PRESS"), Step(1, null, null), Step(2, "PULL_UP", null)),
            File = new FitWriter()
                .Rest(5)
                .Set(40, 10, 60, category: 0, step: 0)
                .Rest(90)
                .Rest(10)
                .Set(35, 8, null, category: 21, step: 2)
                .Set(30, 12, 20, category: 7, step: 0)
                .Set(20, 15, 5, category: 999, step: null)
                .Zip(),
        });

        var (activity, payloads) = Assert.Single(await ReadActivitiesAsync());

        Assert.Equal(
            new SourceActivity(
                "1",
                new DateTimeOffset(2026, 12, 2, 1, 30, 0, TimeSpan.Zero),
                ActivityCategory.Strength,
                "strength_training",
                TimeSpan.FromSeconds(2700.5),
                141,
                172,
                new HeartRateZones(Seconds(100), Seconds(200), Seconds(300), Seconds(400), Seconds(500.25)),
                ReportedEffort: 8,
                Feel: 4,
                "Workout A")
            { Sets = activity.Sets },
            activity);
        Assert.Equal(
            [
                new StrengthSet("BARBELL_BENCH_PRESS", 10, 60, Seconds(40), Seconds(100), 0),
                new StrengthSet("PULL_UP", 8, null, Seconds(35), null, 2),
                // Another exercise in place of the planned one.
                new StrengthSet("CURL", 12, 20, Seconds(30), null, 0),
                new StrengthSet("UNKNOWN", 15, 5, Seconds(20), null, null),
            ],
            activity.Sets);

        // 22:30 on the 1st in São Paulo.
        Assert.All(payloads, payload => Assert.Equal(Day(1), payload.FirstDay));
        Assert.Equal([true, true, true, false], payloads.Select(payload => payload.Json is not null));
    }

    [Fact]
    public async Task An_activity_without_effort_plan_or_file_is_read()
    {
        Garmin.Activities.Add(new(1, new DateTime(2026, 12, 2, 12, 0, 0), "tennis_v2") { Effort = 0 });

        var (activity, payloads) = Assert.Single(await ReadActivitiesAsync());

        Assert.Equal(ActivityCategory.Racket, activity.Category);
        Assert.Null(activity.ReportedEffort);
        Assert.Null(activity.Feel);
        Assert.Null(activity.PlannedWorkout);
        Assert.Empty(activity.Sets);
        Assert.Equal(2, payloads.Count);
    }

    [Theory]
    [InlineData("trail_running", ActivityCategory.Running)]
    [InlineData("treadmill_running", ActivityCategory.Treadmill)]
    [InlineData("paddelball", ActivityCategory.Racket)]
    [InlineData("stair_climbing", ActivityCategory.CardioMachine)]
    [InlineData("a_type_from_the_future", ActivityCategory.Other)]
    public async Task Garmin_types_become_canonical_categories(string type, ActivityCategory category)
    {
        Garmin.Activities.Add(new(1, new DateTime(2026, 12, 2, 12, 0, 0), type));

        var (activity, _) = Assert.Single(await ReadActivitiesAsync());

        Assert.Equal((category, type), (activity.Category, activity.SourceType));
    }

    [Fact]
    public async Task Activities_come_from_every_page_oldest_first_and_without_the_stored_ones()
    {
        var start = new DateTime(2026, 12, 1, 12, 0, 0);
        Garmin.Activities.AddRange(Enumerable.Range(1, 120).Select(id => new GarminActivity(id, start.AddHours(id))));

        var readings = await ReadActivitiesAsync(storedIds: Enumerable.Range(1, 117).Select(id => $"{id}"));

        Assert.Equal(["118", "119", "120"], readings.Select(reading => reading.Activity.ExternalId));
        Assert.Equal(3, Garmin.Requests.Count(request => request.Contains("search", StringComparison.Ordinal)));
        Assert.Equal(3 + (3 * 3), Garmin.Requests.Count);
    }

    [Fact]
    public async Task An_activity_deleted_in_the_meantime_is_skipped()
    {
        var start = new DateTime(2026, 12, 1, 12, 0, 0);
        Garmin.Activities.AddRange([new(1, start), new(2, start.AddHours(1))]);
        Garmin.Interrupt = path => path == "/activity-service/activity/1" ? FakeGarmin.Status(HttpStatusCode.NotFound) : null;

        Assert.Equal("2", Assert.Single(await ReadActivitiesAsync()).Activity.ExternalId);
    }

    [Fact]
    public async Task A_failure_of_Garmin_is_not_taken_for_missing_data()
    {
        Garmin.Activities.Add(new(1, new DateTime(2026, 12, 2, 12, 0, 0)));
        Garmin.Interrupt = path => path.StartsWith("/download", StringComparison.Ordinal)
            ? FakeGarmin.Status(HttpStatusCode.BadGateway)
            : null;

        await Assert.ThrowsAsync<HttpRequestException>(() => ReadActivitiesAsync());
    }

    [Fact]
    public async Task An_activity_with_an_unreadable_file_is_kept_without_sets()
    {
        Garmin.Activities.Add(new(7, new DateTime(2026, 12, 2, 12, 0, 0), "strength_training") { File = [1, 2, 3] });

        var (activity, payloads) = Assert.Single(await ReadActivitiesAsync());

        Assert.Empty(activity.Sets);
        Assert.Equal([1, 2, 3], payloads[^1].File);
        Assert.Contains(_log.Lines, line => line.Contains("activity 7 could not be read", StringComparison.Ordinal));
    }

    public void Dispose()
    {
        _loggers.Dispose();
        _log.Dispose();
        _setup.Dispose();
    }

    private static LocalDay Day(int day) => new(new DateOnly(2026, 12, day));

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);

    private static JsonObject Plan(params JsonNode[] steps) =>
        new() { ["workoutName"] = "Workout A", ["steps"] = new JsonArray(steps) };

    private static JsonObject Step(int index, string? category, string? name) =>
        new() { ["stepIndex"] = index, ["exerciseCategory"] = category, ["exerciseName"] = name };

    private async Task<List<ActivityReading>> ReadActivitiesAsync(IEnumerable<string>? storedIds = null)
    {
        var readings = new List<ActivityReading>();
        await foreach (var reading in _source.ReadActivitiesAsync(
            Day(1), Day(31), storedIds?.ToHashSet() ?? [], Cancellation))
        {
            readings.Add(reading);
        }

        return readings;
    }
}
