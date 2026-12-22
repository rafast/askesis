using System.Text;
using System.Text.Json;
using Askesis.HealthData.Ingestion;
using Askesis.HealthData.Persistence;
using Askesis.HealthData.Sources;
using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Askesis.HealthData.Tests;

/// <summary>Each test works on its own month, so the tests share one database without touching each other.</summary>
[Trait("Category", "Integration")]
public sealed class IngestionTests(HealthDataDatabase database) : IClassFixture<HealthDataDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Metrics_are_stored_and_read_back_by_day()
    {
        var source = new FakeSource("metrics")
        {
            Metrics =
            [
                new(Day(1, 2), Metric.RestingHeartRate, 51),
                new(Day(1, 1), Metric.SleepDuration, 432.5),
                new(Day(1, 3), Metric.Stress, 28),
            ],
        };

        await StoreMetricsAsync(source, Day(1, 1), Day(1, 3));
        var metrics = await ReadMetricsAsync(Day(1, 1), Day(1, 2));

        Assert.Equal(
            [
                new DailyMetric(Day(1, 1), Metric.SleepDuration, 432.5, "min", "metrics"),
                new DailyMetric(Day(1, 2), Metric.RestingHeartRate, 51, "bpm", "metrics"),
            ],
            metrics);
    }

    [Fact]
    public async Task Reading_the_metrics_again_updates_them_and_keeps_what_did_not_arrive()
    {
        var source = new FakeSource("metrics-again")
        {
            Metrics = [new(Day(2, 1), Metric.Stress, 20), new(Day(2, 1), Metric.OvernightHrv, 60)],
        };
        await StoreMetricsAsync(source, Day(2, 1), Day(2, 1));

        source.Metrics.Clear();
        source.Metrics.Add(new(Day(2, 1), Metric.Stress, 35));
        await StoreMetricsAsync(source, Day(2, 1), Day(2, 1));
        var metrics = await ReadMetricsAsync(Day(2, 1), Day(2, 1));

        Assert.Equal(
            [(Metric.OvernightHrv, 60d), (Metric.Stress, 35d)],
            metrics.Select(metric => (metric.Metric, metric.Value)));
    }

    [Fact]
    public async Task Every_metric_has_a_unit()
    {
        var source = new FakeSource("units")
        {
            Metrics = [.. Enum.GetValues<Metric>().Select(metric => new MetricValue(Day(3, 1), metric, 50))],
        };

        await StoreMetricsAsync(source, Day(3, 1), Day(3, 1));

        Assert.Equal(Enum.GetValues<Metric>().Length, (await ReadMetricsAsync(Day(3, 1), Day(3, 1))).Count);
    }

    [Fact]
    public async Task An_activity_is_stored_and_read_back_whole()
    {
        var workout = Strength("whole", "2026-04-10T21:00:00Z");
        await StoreActivitiesAsync(new FakeSource("whole") { Activities = [workout] }, Day(4, 1), Day(4, 30));

        var activity = Assert.Single(await ReadActivitiesAsync(Day(4, 1), Day(4, 30)));

        Assert.Equal(workout.Sets, activity.Sets);
        Assert.Equal(
            new Activity(
                activity.Id,
                workout.StartedAt,
                Day(4, 10),
                ActivityCategory.Strength,
                "strength_training",
                TimeSpan.FromMinutes(50),
                110,
                150,
                new HeartRateZones(Minutes(20), Minutes(15), Minutes(10), Minutes(4), Minutes(1)),
                ReportedEffort: 8,
                Feel: 3,
                "Workout A",
                activity.Sets,
                "whole"),
            activity);
    }

    [Fact]
    public async Task An_activity_with_only_the_required_data_is_accepted()
    {
        var walk = new SourceActivity(
            "walk", Instant("2026-05-10T12:00:00Z"), ActivityCategory.Other, "walking", Minutes(30));

        await StoreActivitiesAsync(new FakeSource("walk") { Activities = [walk] }, Day(5, 1), Day(5, 31));
        var activity = Assert.Single(await ReadActivitiesAsync(Day(5, 1), Day(5, 31)));

        Assert.Equal(ActivityCategory.Other, activity.Category);
        Assert.Null(activity.TimeInZones);
        Assert.Null(activity.ReportedEffort);
        Assert.Empty(activity.Sets);
    }

    [Fact]
    public async Task A_stored_activity_never_changes()
    {
        var workout = Strength("once", "2026-06-10T21:00:00Z");
        var source = new FakeSource("once") { Activities = [workout] };
        var first = await StoreActivitiesAsync(source, Day(6, 1), Day(6, 30));

        source.Activities[0] = workout with { ReportedEffort = 1, Sets = [] };
        var second = await StoreActivitiesAsync(source, Day(6, 1), Day(6, 30));
        var activity = Assert.Single(await ReadActivitiesAsync(Day(6, 1), Day(6, 30)));

        Assert.Equal((1, 0), (first, second));
        Assert.Equal(["once"], source.StoredIds);
        Assert.Equal(8, activity.ReportedEffort);
        Assert.Equal(workout.Sets, activity.Sets);
    }

    [Fact]
    public async Task An_interrupted_import_continues_where_it_stopped()
    {
        var source = new FakeSource("interrupted")
        {
            Activities = [Strength("a", "2026-07-01T21:00:00Z"), Strength("b", "2026-07-02T21:00:00Z")],
            FailsAfter = 1,
        };

        await Assert.ThrowsAsync<HttpRequestException>(() => StoreActivitiesAsync(source, Day(7, 1), Day(7, 31)));
        source.FailsAfter = null;
        var added = await StoreActivitiesAsync(source, Day(7, 1), Day(7, 31));

        Assert.Equal(1, added);
        Assert.Equal([Day(7, 1), Day(7, 2)], (await ReadActivitiesAsync(Day(7, 1), Day(7, 31))).Select(a => a.Day));
    }

    [Fact]
    public async Task An_activity_with_sets_is_strength_training_whatever_its_type()
    {
        var renamed = Strength("renamed", "2026-08-10T21:00:00Z") with
        {
            Category = ActivityCategory.CardioMachine,
            SourceType = "fitness_equipment",
        };

        await StoreActivitiesAsync(new FakeSource("renamed") { Activities = [renamed] }, Day(8, 1), Day(8, 31));
        var activity = Assert.Single(await ReadActivitiesAsync(Day(8, 1), Day(8, 31)));

        Assert.Equal(ActivityCategory.Strength, activity.Category);
        Assert.Equal("fitness_equipment", activity.SourceType);
    }

    [Fact]
    public async Task The_local_day_of_an_activity_follows_the_time_zone_of_the_user()
    {
        // 22:30 on the 9th in São Paulo, already the 10th in UTC.
        var late = Strength("late", "2026-09-10T01:30:00Z");

        await StoreActivitiesAsync(new FakeSource("late") { Activities = [late] }, Day(9, 1), Day(9, 30));

        Assert.Equal(Day(9, 9), Assert.Single(await ReadActivitiesAsync(Day(9, 1), Day(9, 30))).Day);
    }

    [Theory]
    [InlineData(80, 3)]
    [InlineData(8, 75)]
    public async Task An_effort_or_a_feel_in_the_scale_of_the_source_is_rejected(int effort, int feel)
    {
        var wrong = Strength($"scale-{effort}", "2026-10-10T21:00:00Z") with { ReportedEffort = effort, Feel = feel };

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            StoreActivitiesAsync(new FakeSource("scale") { Activities = [wrong] }, Day(10, 1), Day(10, 31)));

        Assert.Empty(await ReadActivitiesAsync(Day(10, 1), Day(10, 31)));
    }

    [Fact]
    public async Task Raw_payloads_are_kept_as_they_came()
    {
        database.Shared.Clock.Now = Instant("2026-11-02T09:00:00Z");
        using var json = JsonDocument.Parse("""{ "unknownField": [1, 2.50] }""");
        var source = new FakeSource("raw")
        {
            Payloads =
            [
                Payload.OfJson("/sleep", Day(11, 1), Day(11, 2), json),
                Payload.OfFile("/file", Day(11, 1), Day(11, 1), Encoding.UTF8.GetBytes("FIT")),
            ],
        };

        await StoreMetricsAsync(source, Day(11, 1), Day(11, 2));
        var rows = await database.Shared.UseAsync<HealthDataDbContext, List<RawPayloadRow>>(context =>
            context.RawPayloads.Where(row => row.Source == "raw").OrderByDescending(row => row.Endpoint)
                .ToListAsync(Cancellation));

        Assert.Equal(["/sleep", "/file"], rows.Select(row => row.Endpoint));
        Assert.Equal((Day(11, 1), Day(11, 2)), (rows[0].FirstDay, rows[0].LastDay));
        Assert.Equal(database.Shared.Clock.Now, rows[0].FetchedAt);
        Assert.True(JsonElement.DeepEquals(json.RootElement, rows[0].Json!.RootElement));
        Assert.Equal("FIT", Encoding.UTF8.GetString(rows[1].File!));
    }

    [Fact]
    public async Task A_year_of_synthetic_data_is_stored()
    {
        database.Shared.Clock.Now = Instant("2025-12-31T23:30:00Z");
        var source = new SyntheticDataSource(database.Shared.Clock, HealthDataDatabase.SaoPaulo);
        var (first, last) = (new LocalDay(new DateOnly(2025, 1, 1)), new LocalDay(new DateOnly(2025, 12, 31)));

        await StoreMetricsAsync(source, first, last);
        await StoreMetricsAsync(source, first, last);
        var added = await StoreActivitiesAsync(source, first, last);
        var again = await StoreActivitiesAsync(source, first, last);
        var metrics = await ReadMetricsAsync(first, last);

        Assert.Equal(365, metrics.Count(metric => metric.Metric == Metric.RestingHeartRate));
        Assert.InRange(added, 250, 270);
        Assert.Equal(0, again);
        Assert.Equal(added, (await ReadActivitiesAsync(first, last)).Count);
    }

    private static LocalDay Day(int month, int day) => new(new DateOnly(2026, month, day));

    private static DateTimeOffset Instant(string value) => DateTimeOffset.Parse(value, null);

    private static TimeSpan Minutes(int minutes) => TimeSpan.FromMinutes(minutes);

    private static SourceActivity Strength(string id, string startedAt) => new(
        id,
        Instant(startedAt),
        ActivityCategory.Strength,
        "strength_training",
        Minutes(50),
        AverageHeartRate: 110,
        MaxHeartRate: 150,
        new HeartRateZones(Minutes(20), Minutes(15), Minutes(10), Minutes(4), Minutes(1)),
        ReportedEffort: 8,
        Feel: 3,
        "Workout A")
    {
        Sets =
        [
            new("SQUAT", 10, 60, TimeSpan.FromSeconds(40), TimeSpan.FromSeconds(90), PlannedStep: 0),
            new("PULL_UP", 8, null, TimeSpan.FromSeconds(30), RestAfter: null, PlannedStep: null),
            new("BENCH_PRESS", 12, 42.5, TimeSpan.FromSeconds(35), TimeSpan.FromSeconds(80), PlannedStep: 3),
        ],
    };

    private Task StoreMetricsAsync(IHealthDataSource source, LocalDay first, LocalDay last) =>
        database.Shared.UseAsync<HealthDataIngestion>(ingestion =>
            ingestion.StoreMetricsAsync(source, first, last, Cancellation));

    private Task<int> StoreActivitiesAsync(IHealthDataSource source, LocalDay first, LocalDay last) =>
        database.Shared.UseAsync<HealthDataIngestion, int>(ingestion =>
            ingestion.StoreActivitiesAsync(source, first, last, Cancellation));

    private Task<IReadOnlyList<DailyMetric>> ReadMetricsAsync(LocalDay first, LocalDay last) =>
        database.Shared.UseAsync<IHealthDataModule, IReadOnlyList<DailyMetric>>(module =>
            module.GetDailyMetricsAsync(first, last, Cancellation));

    private Task<IReadOnlyList<Activity>> ReadActivitiesAsync(LocalDay first, LocalDay last) =>
        database.Shared.UseAsync<IHealthDataModule, IReadOnlyList<Activity>>(module =>
            module.GetActivitiesAsync(first, last, Cancellation));
}
