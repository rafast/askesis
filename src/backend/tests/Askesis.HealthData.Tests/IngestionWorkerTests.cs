using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using Askesis.HealthData.Ingestion;
using Askesis.HealthData.Persistence;
using Askesis.HealthData.Tests.Garmin;
using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Askesis.HealthData.Tests;

/// <summary>The worker with the Garmin adapter and a real database, from the request to the public interface.</summary>
[Trait("Category", "Integration")]
public sealed class IngestionWorkerTests(HealthDataDatabase database) : IClassFixture<HealthDataDatabase>, IAsyncLifetime
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    private TestModule _module = null!;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private FakeGarmin Garmin => _module.Garmin;

    private IngestionWorker Worker => _module.Services.GetServices<IHostedService>().OfType<IngestionWorker>().Single();

    public async ValueTask InitializeAsync()
    {
        _module = await database.CreateModuleAsync();
        SetTime(Today, "12:00");
    }

    public ValueTask DisposeAsync() => _module.DisposeAsync();

    [Fact]
    public async Task The_first_runs_import_one_year_from_the_newest_day_to_the_oldest()
    {
        AddHistory(days: 500);

        var runs = await RunUntilIdleAsync();
        var metrics = await ReadMetricsAsync();
        var activities = await ReadActivitiesAsync();

        Assert.Equal(12, runs);
        Assert.Equal(new LocalDay(Today.AddYears(-1)), metrics[0].Day);
        Assert.Equal(366, metrics.Count(metric => metric.Metric == Metric.RestingHeartRate));
        Assert.Equal(new LocalDay(Today.AddYears(-1)), activities[0].Day);
        Assert.Equal(366, activities.Count);

        var periods = Garmin.Requests.Where(request => request.Contains("hrv", StringComparison.Ordinal)).Skip(1).ToList();
        Assert.Equal("/hrv-service/hrv/daily/2026-11-22/2026-12-22", periods[0]);
        Assert.Equal(periods.OrderDescending(StringComparer.Ordinal), periods);
    }

    [Fact]
    public async Task An_interrupted_import_continues_after_a_restart()
    {
        AddHistory(days: 100);
        Assert.Equal(TimeSpan.Zero, await RunAsync());
        Garmin.Interrupt = path => path == "/activity-service/activity/7040"
            ? FakeGarmin.Status(HttpStatusCode.BadGateway)
            : null;
        await RunUntilIdleAsync();
        var stored = (await ReadActivitiesAsync()).Count;

        // A new schedule is what a restart leaves in memory. The database is the same.
        Garmin.Interrupt = _ => null;
        Garmin.Requests.Clear();
        var restarted = ActivatorUtilities.CreateInstance<IngestionWorker>(
            _module.Services, new IngestionSchedule(_module.Clock, HealthDataDatabase.SaoPaulo));
        while (await restarted.RunOnceAsync(Cancellation) == TimeSpan.Zero)
        {
        }

        var activities = await ReadActivitiesAsync();

        // The 31 days of the first step, and the days of the second one from the oldest until the failure.
        Assert.Equal(31 + 21, stored);
        Assert.Equal(100, activities.Count);
        Assert.Equal(100, activities.Select(activity => activity.Day).Distinct().Count());
        Assert.Equal(
            100 - stored,
            Garmin.Requests.Count(request => request.EndsWith("/workouts", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task During_the_day_only_new_data_is_read()
    {
        AddHistory(days: 40);
        await RunUntilIdleAsync();
        var tomorrow = Today.AddDays(1);
        SetTime(tomorrow, "05:00");
        Garmin.Requests.Clear();

        // Yesterday was not over at the last read.
        Garmin.DailySummaries[Today]["stress"]!["avgLevel"] = 44;
        await RunUntilAsync(tomorrow, "07:00");
        Assert.DoesNotContain(await ReadMetricsAsync(), metric => metric.Day.Date == tomorrow);

        Garmin.AddDay(tomorrow);
        await RunUntilAsync(tomorrow, "18:00");
        Garmin.Activities.Add(new(9999, tomorrow.ToDateTime(new TimeOnly(20, 0))));
        await RunUntilAsync(tomorrow, "23:50");

        var metrics = await ReadMetricsAsync();
        Assert.Equal(6, metrics.Count(metric => metric.Day.Date == tomorrow));
        Assert.Equal(44, metrics.Single(metric => metric.Day.Date == Today && metric.Metric == Metric.Stress).Value);
        Assert.Equal(tomorrow, (await ReadActivitiesAsync())[^1].Day.Date);

        // Eight reads until 06:45, and the one at 07:00 that found the data.
        Assert.Equal(9, Garmin.Requests.Count(request => request.Contains("hrv", StringComparison.Ordinal)));
        Assert.Equal(19, Garmin.Requests.Count(request => request.Contains("search", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Days_missed_while_the_host_was_down_are_filled_in()
    {
        AddHistory(days: 40);
        await RunUntilIdleAsync();
        var back = Today.AddDays(50);
        for (var day = Today.AddDays(1); day <= back; day = day.AddDays(1))
        {
            Garmin.AddDay(day);
            Garmin.Activities.Add(new(5000 + day.DayNumber, day.ToDateTime(new TimeOnly(12, 0))));
        }

        SetTime(back, "14:00");
        var restarted = ActivatorUtilities.CreateInstance<HealthDataSync>(
            _module.Services.CreateScope().ServiceProvider,
            new IngestionSchedule(_module.Clock, HealthDataDatabase.SaoPaulo));
        await restarted.RunAsync(Cancellation);

        Assert.Equal(90, (await ReadMetricsAsync()).Count(metric => metric.Metric == Metric.SleepDuration));
        Assert.Equal(90, (await ReadActivitiesAsync()).Count);
    }

    [Fact]
    public async Task Nights_that_arrive_days_later_are_filled_in()
    {
        AddHistory(days: 40);
        await RunUntilIdleAsync();
        var late = Enumerable.Range(1, 4).Select(Today.AddDays).ToList();
        late.ForEach(Garmin.AddDay);
        late.ForEach(day => Garmin.Sleep.Remove(day));
        SetTime(late[^1], "05:00");
        await RunUntilAsync(late[^1], "08:00");
        Assert.Equal(40, (await ReadMetricsAsync()).Count(metric => metric.Metric == Metric.SleepDuration));

        late.ForEach(Garmin.AddDay);
        await RunUntilAsync(late[^1], "09:00");

        Assert.Equal(44, (await ReadMetricsAsync()).Count(metric => metric.Metric == Metric.SleepDuration));
    }

    [Fact]
    public async Task Reading_the_same_period_many_times_keeps_one_payload()
    {
        await RunUntilIdleAsync();
        var tomorrow = Today.AddDays(1);
        SetTime(tomorrow, "05:00");
        await RunUntilAsync(tomorrow, "11:00");

        var payloads = await _module.UseAsync<HealthDataDbContext, List<RawPayloadRow>>(context => context.RawPayloads
            .Where(row => row.Endpoint == "/sleep-service/sleep/dailySleepSummariesByDate")
            .Where(row => row.LastDay == new LocalDay(tomorrow))
            .ToListAsync(Cancellation));

        Assert.Equal(
            At(tomorrow, "10:45"),
            Assert.Single(payloads).FetchedAt,
            TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task A_rate_limit_is_respected()
    {
        Garmin.Interrupt = _ =>
        {
            var answer = FakeGarmin.Status(HttpStatusCode.TooManyRequests);
            answer.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromHours(2));
            return answer;
        };

        Assert.Equal(TimeSpan.FromHours(2), await RunAsync());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(null)]
    public async Task A_failure_never_stops_the_worker(HttpStatusCode? status)
    {
        AddHistory(days: 3);
        Garmin.Interrupt = _ => status is { } code
            ? FakeGarmin.Status(code)
            : throw new TaskCanceledException("The request timed out.");

        Assert.InRange(await RunAsync(), TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));

        Garmin.Interrupt = _ => null;
        await RunUntilIdleAsync();
        Assert.Equal(3, (await ReadActivitiesAsync()).Count);
    }

    [Fact]
    public async Task The_log_has_no_secrets_or_personal_data()
    {
        AddHistory(days: 40);
        Garmin.Activities.Add(new(9999, Today.ToDateTime(new TimeOnly(9, 0)), "strength_training") { File = [1] });
        await RunUntilIdleAsync();
        Garmin.Interrupt = _ => FakeGarmin.Status(HttpStatusCode.Unauthorized);
        SetTime(Today.AddDays(1), "05:00");
        await RunAsync();

        var log = string.Join('\n', _module.Log.Lines);

        Assert.Contains("Imported the history back to", log, StringComparison.Ordinal);
        Assert.Contains("Garmin refused the API key", log, StringComparison.Ordinal);
        Assert.DoesNotContain(TestModule.ApiKey, log, StringComparison.Ordinal);
        Assert.DoesNotContain("token-1", log, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeGarmin.OwnerName, log, StringComparison.Ordinal);
        Assert.DoesNotContain("Morning in the park", log, StringComparison.Ordinal);
    }

    private static DateTimeOffset At(DateOnly day, string time) =>
        DateTimeOffset.Parse($"{day:O}T{time}:00-03:00", CultureInfo.InvariantCulture).ToUniversalTime();

    private void SetTime(DateOnly day, string time) => _module.Clock.Now = At(day, time);

    /// <summary>One night and one run for each of the last days.</summary>
    private void AddHistory(int days)
    {
        for (var i = 0; i < days; i++)
        {
            var day = Today.AddDays(-i);
            Garmin.AddDay(day);
            Garmin.Activities.Add(new(7000 + i, day.ToDateTime(new TimeOnly(10, 0))));
        }
    }

    private Task<TimeSpan> RunAsync() => Worker.RunOnceAsync(Cancellation);

    private async Task<int> RunUntilIdleAsync()
    {
        var runs = 1;
        while (await RunAsync() == TimeSpan.Zero)
        {
            runs++;
        }

        return runs;
    }

    /// <summary>Runs as the worker does, without the last step at the given time.</summary>
    private async Task RunUntilAsync(DateOnly day, string time)
    {
        while (_module.Clock.Now < At(day, time))
        {
            _module.Clock.Now += await RunAsync();
        }
    }

    private Task<IReadOnlyList<DailyMetric>> ReadMetricsAsync() =>
        _module.UseAsync<IHealthDataModule, IReadOnlyList<DailyMetric>>(module =>
            module.GetDailyMetricsAsync(new LocalDay(DateOnly.MinValue), new LocalDay(DateOnly.MaxValue), Cancellation));

    private Task<IReadOnlyList<Activity>> ReadActivitiesAsync() =>
        _module.UseAsync<IHealthDataModule, IReadOnlyList<Activity>>(module =>
            module.GetActivitiesAsync(new LocalDay(DateOnly.MinValue), new LocalDay(DateOnly.MaxValue), Cancellation));
}
