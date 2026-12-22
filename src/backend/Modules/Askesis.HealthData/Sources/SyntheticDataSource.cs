using System.Runtime.CompilerServices;
using System.Text.Json;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Sources;

/// <summary>
/// Invents the data of a person who trains five days a week, for the tests and the public demo (ADR-0015).
/// The same day always has the same data, whatever the period read. A hard session makes the next night worse,
/// and some nights have no data, as when the watch is not worn.
/// </summary>
internal sealed class SyntheticDataSource(TimeProvider timeProvider, TimeZoneInfo userTimeZone) : IHealthDataSource
{
    private const string Endpoint = "synthetic";

    public string Name => "synthetic";

    public Task<MetricsReading> ReadMetricsAsync(LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken)
    {
        var metrics = Days(firstDay, lastDay).SelectMany(MetricsOf).ToList();
        var json = JsonSerializer.SerializeToDocument(
            metrics.Select(value => new { day = value.Day.ToString(), metric = value.Metric.ToString(), value.Value }));

        return Task.FromResult(new MetricsReading(metrics, [Payload.OfJson(Endpoint, firstDay, lastDay, json)]));
    }

    public async IAsyncEnumerable<ActivityReading> ReadActivitiesAsync(
        LocalDay firstDay,
        LocalDay lastDay,
        IReadOnlySet<string> storedIds,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        foreach (var day in Days(firstDay, lastDay))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (WorkoutOf(day) is { } activity
                && activity.StartedAt + activity.Duration <= timeProvider.GetUtcNow()
                && !storedIds.Contains(activity.ExternalId))
            {
                var json = JsonSerializer.SerializeToDocument(activity);
                yield return new ActivityReading(activity, [Payload.OfJson(Endpoint, day, day, json)]);
            }
        }
    }

    private IEnumerable<LocalDay> Days(LocalDay firstDay, LocalDay lastDay)
    {
        var today = LocalDay.Today(timeProvider, userTimeZone);
        for (var day = firstDay; day <= lastDay && day <= today; day = Shift(day, 1))
        {
            yield return day;
        }
    }

    private static IEnumerable<MetricValue> MetricsOf(LocalDay day)
    {
        var random = RandomOf(day, salt: 1);
        var isWatchWorn = random.NextDouble() > 0.04;

        // From about -1, a bad night, to about 1, a good one.
        var recovery = Between(random, -0.6, 0.8) - (IsHard(Shift(day, -1)) ? 0.5 : 0);
        MetricValue Value(Metric metric, double value) => new(day, metric, Math.Round(value));

        if (isWatchWorn)
        {
            yield return Value(Metric.SleepDuration, 435 + (45 * recovery) + Between(random, -25, 25));
            yield return Value(Metric.SleepScore, 76 + (13 * recovery) + Between(random, -5, 5));
            yield return Value(Metric.OvernightHrv, 58 + (9 * recovery) + Between(random, -3, 3));
        }

        yield return Value(Metric.RestingHeartRate, 52 - (3 * recovery) + Between(random, -1, 1));
        yield return Value(Metric.Stress, 30 - (8 * recovery) + Between(random, -4, 4));
        yield return Value(Metric.Energy, 78 + (15 * recovery) + Between(random, -4, 4));
    }

    private static bool IsHard(LocalDay day) =>
        day.Date.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday or DayOfWeek.Saturday;

    private SourceActivity? WorkoutOf(LocalDay day)
    {
        var random = RandomOf(day, salt: 2);

        return day.Date.DayOfWeek switch
        {
            DayOfWeek.Monday => Strength(day, random, "Workout A", effort: 6, ["SQUAT", "BENCH_PRESS", "PLANK"]),
            DayOfWeek.Tuesday => Cardio(day, random, ActivityCategory.Running, "running", minutes: 45, hardShare: 0.45),
            DayOfWeek.Thursday => Strength(day, random, "Workout B", effort: 8, ["DEADLIFT", "ROW", "PULL_UP"]),
            DayOfWeek.Friday => Cardio(day, random, ActivityCategory.Treadmill, "treadmill_running", minutes: 35, hardShare: 0.05),
            DayOfWeek.Saturday => Cardio(day, random, ActivityCategory.Racket, "tennis", minutes: 80, hardShare: 0.35),
            _ => null,
        };
    }

    private SourceActivity Cardio(
        LocalDay day, Random random, ActivityCategory category, string sourceType, int minutes, double hardShare)
    {
        var duration = TimeSpan.FromMinutes(minutes + random.Next(-5, 6));
        var averageHeartRate = 125 + (int)(60 * hardShare) + random.Next(-4, 5);

        return new SourceActivity(
            Id(day),
            StartOf(day, random),
            category,
            sourceType,
            duration,
            averageHeartRate,
            averageHeartRate + random.Next(15, 25),
            new HeartRateZones(
                Zone1: duration * 0.1,
                Zone2: duration * (0.9 - hardShare) * 0.6,
                Zone3: duration * (0.9 - hardShare) * 0.4,
                Zone4: duration * hardShare * 0.8,
                Zone5: duration * hardShare * 0.2));
    }

    private SourceActivity Strength(LocalDay day, Random random, string plan, int effort, string[] exercises)
    {
        // Some workouts have no answer about the effort, as when the user skips the question on the watch.
        var hasAnswer = random.NextDouble() > 0.2;
        var duration = TimeSpan.FromMinutes(55 + random.Next(-8, 9));

        return new SourceActivity(
            Id(day),
            StartOf(day, random),
            ActivityCategory.Strength,
            "strength_training",
            duration,
            AverageHeartRate: 108 + random.Next(-5, 6),
            MaxHeartRate: 145 + random.Next(-6, 7),
            new HeartRateZones(duration * 0.5, duration * 0.3, duration * 0.15, duration * 0.05, TimeSpan.Zero),
            ReportedEffort: hasAnswer ? effort + random.Next(-1, 2) : null,
            Feel: hasAnswer ? random.Next(2, 6) : null,
            plan)
        {
            Sets =
            [
                .. exercises.SelectMany((exercise, step) => Enumerable.Range(0, 3).Select(_ => new StrengthSet(
                    exercise,
                    Repetitions: random.Next(8, 13),
                    WeightKg: exercise is "PLANK" or "PULL_UP" ? null : 40 + (2.5 * random.Next(0, 9)),
                    Duration: TimeSpan.FromSeconds(random.Next(30, 50)),
                    RestAfter: TimeSpan.FromSeconds(random.Next(60, 120)),
                    PlannedStep: step))),
            ],
        };
    }

    private static string Id(LocalDay day) => $"synthetic-{day}";

    /// <summary>Between 17:00 and 19:00 in the user's time zone.</summary>
    private DateTimeOffset StartOf(LocalDay day, Random random)
    {
        var local = day.Date.ToDateTime(new TimeOnly(17, 0)).AddMinutes(random.Next(0, 121));
        return new DateTimeOffset(local, userTimeZone.GetUtcOffset(local)).ToUniversalTime();
    }

    /// <summary>A generator that depends only on the day.</summary>
    private static Random RandomOf(LocalDay day, int salt) =>
        // Seeds that are close give similar first values, so the multiplication spreads them.
        new(unchecked((day.Date.DayNumber * 0x5DEECE6) + (salt * 0x3C6EF35F)));

    private static double Between(Random random, double low, double high) => low + (random.NextDouble() * (high - low));

    private static LocalDay Shift(LocalDay day, int days) => new(day.Date.AddDays(days));
}
