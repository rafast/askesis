using System.Globalization;
using Askesis.HealthData.Ingestion;

namespace Askesis.HealthData.Tests;

public class IngestionScheduleTests
{
    private readonly TestClock _clock = new();
    private readonly IngestionSchedule _schedule;

    public IngestionScheduleTests()
    {
        _schedule = new IngestionSchedule(_clock, HealthDataDatabase.SaoPaulo);
        SetTime("00:10");
    }

    [Fact]
    public void The_first_read_is_always_due()
    {
        Assert.True(_schedule.AreMetricsDue(hasLastNight: true));
        Assert.True(_schedule.AreActivitiesDue);
    }

    [Fact]
    public void Last_night_is_looked_for_every_15_minutes_in_the_morning()
    {
        var reads = ReadsInADay(() => _schedule.AreMetricsDue(hasLastNight: false), _schedule.MetricsWereRead);

        Assert.Equal(25, reads.Count);
        Assert.Equal(["05:00", "05:15", "05:30"], reads.Take(3));
        Assert.Equal("11:00", reads[^1]);
    }

    [Fact]
    public void Nothing_is_read_after_last_night_arrived()
    {
        Assert.Empty(ReadsInADay(() => _schedule.AreMetricsDue(hasLastNight: true), _schedule.MetricsWereRead));
    }

    [Fact]
    public void Activities_are_looked_for_every_hour_of_the_day()
    {
        var reads = ReadsInADay(() => _schedule.AreActivitiesDue, _schedule.ActivitiesWereRead);

        Assert.Equal(Enumerable.Range(5, 19).Select(hour => $"{hour:00}:00"), reads);
    }

    [Fact]
    public void A_read_that_failed_stays_due()
    {
        _schedule.ActivitiesWereRead();
        SetTime("22:00");
        Assert.True(_schedule.AreActivitiesDue);

        SetTime("22:15");
        Assert.True(_schedule.AreActivitiesDue);
    }

    [Fact]
    public void The_next_step_is_the_next_quarter_of_an_hour()
    {
        Assert.Equal(TimeSpan.FromMinutes(5), _schedule.UntilNextStep);
    }

    /// <summary>The times something was read on a day, when the schedule is checked every five minutes.</summary>
    private List<string> ReadsInADay(Func<bool> isDue, Action wasRead)
    {
        wasRead();
        var reads = new List<string>();
        for (var minutes = 15; minutes < 24 * 60; minutes += 5)
        {
            var time = TimeOnly.MinValue.AddMinutes(minutes).ToString("HH:mm", CultureInfo.InvariantCulture);
            SetTime(time);
            if (isDue())
            {
                reads.Add(time);
                wasRead();
            }
        }

        return reads;
    }

    private void SetTime(string time) =>
        _clock.Now = DateTimeOffset.Parse($"2026-12-22T{time}:00-03:00", CultureInfo.InvariantCulture);
}
