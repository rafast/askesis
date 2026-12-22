using System.Text.Json;
using Askesis.HealthData.Sources;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Tests;

public class SyntheticDataSourceTests
{
    private static readonly LocalDay First = new(new DateOnly(2025, 1, 1));
    private static readonly LocalDay Last = new(new DateOnly(2025, 12, 31));

    // Thursday the 1st of January 2026, 09:00 in São Paulo.
    private readonly TestClock _clock = new() { Now = DateTimeOffset.Parse("2026-01-01T12:00:00Z", null) };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private SyntheticDataSource Source => new(_clock, HealthDataDatabase.SaoPaulo);

    [Fact]
    public async Task A_day_has_the_same_data_whatever_the_period_read()
    {
        var day = new LocalDay(new DateOnly(2025, 6, 10));

        var alone = await Source.ReadMetricsAsync(day, day, Cancellation);
        var inTheYear = await Source.ReadMetricsAsync(First, Last, Cancellation);

        Assert.NotEmpty(alone.Metrics);
        Assert.Equal(alone.Metrics, inTheYear.Metrics.Where(value => value.Day == day));
        Assert.Equal(Json(await ActivitiesAsync(day, day)), Json((await ActivitiesAsync(First, Last))
            .Where(activity => activity.ExternalId.EndsWith("2025-06-10", StringComparison.Ordinal))));
    }

    [Fact]
    public async Task Metrics_stay_within_believable_limits()
    {
        var metrics = (await Source.ReadMetricsAsync(First, Last, Cancellation)).Metrics;

        Assert.All(metrics, value => Assert.True(
            value.Metric switch
            {
                Metric.SleepDuration => value.Value is > 300 and < 540,
                Metric.OvernightHrv => value.Value is > 35 and < 85,
                Metric.RestingHeartRate => value.Value is > 40 and < 65,
                _ => value.Value is >= 0 and <= 100,
            },
            value.ToString()));
    }

    [Fact]
    public async Task Some_nights_have_no_data()
    {
        var metrics = (await Source.ReadMetricsAsync(First, Last, Cancellation)).Metrics;

        Assert.InRange(365 - metrics.Count(value => value.Metric == Metric.SleepDuration), 5, 30);
    }

    [Fact]
    public async Task A_hard_session_makes_the_next_night_worse()
    {
        var hrv = (await Source.ReadMetricsAsync(First, Last, Cancellation)).Metrics
            .Where(value => value.Metric == Metric.OvernightHrv)
            .ToLookup(value => value.Day.Date.DayOfWeek, value => value.Value);

        // Tuesday has a hard run and Wednesday is a day off.
        Assert.True(hrv[DayOfWeek.Wednesday].Average() < hrv[DayOfWeek.Thursday].Average() - 2);
    }

    [Fact]
    public async Task Some_strength_trainings_have_no_reported_effort()
    {
        var strength = (await ActivitiesAsync(First, Last))
            .Where(activity => activity.Category == ActivityCategory.Strength)
            .ToList();

        Assert.InRange(strength.Count(activity => activity.ReportedEffort is null), 5, strength.Count / 2);
        Assert.All(strength, activity => Assert.NotEmpty(activity.Sets));
    }

    [Fact]
    public async Task Nothing_is_in_the_future()
    {
        var today = LocalDay.Today(_clock, HealthDataDatabase.SaoPaulo);
        var nextWeek = new LocalDay(today.Date.AddDays(7));

        var metrics = (await Source.ReadMetricsAsync(today, nextWeek, Cancellation)).Metrics;
        var before = await ActivitiesAsync(today, nextWeek);
        _clock.Now = _clock.Now.AddHours(14);
        var after = await ActivitiesAsync(today, nextWeek);

        Assert.All(metrics, value => Assert.Equal(today, value.Day));
        Assert.Empty(before);
        Assert.Single(after);
    }

    private static string Json(IEnumerable<SourceActivity> activities) => JsonSerializer.Serialize(activities);

    private async Task<List<SourceActivity>> ActivitiesAsync(LocalDay first, LocalDay last)
    {
        var activities = new List<SourceActivity>();
        await foreach (var reading in Source.ReadActivitiesAsync(first, last, new HashSet<string>(), Cancellation))
        {
            activities.Add(reading.Activity);
        }

        return activities;
    }
}
