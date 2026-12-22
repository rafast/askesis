using System.Globalization;
using System.Text.Json;

namespace Askesis.HealthData.Sources.Garmin;

/// <summary>Translates a Garmin activity to a canonical one.</summary>
internal static class GarminActivities
{
    public static string IdOf(JsonElement summary) =>
        summary.GetProperty("activityId").GetInt64().ToString(CultureInfo.InvariantCulture);

    /// <summary>Garmin sends the time in UTC without saying so.</summary>
    public static DateTimeOffset StartOf(JsonElement summary) => DateTimeOffset.Parse(
        summary.GetProperty("startTimeGMT").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    /// <param name="summary">The activity in the list, the only place with the heart rate zones.</param>
    /// <param name="details">The only place with the reported effort and the feel.</param>
    /// <param name="plans">The workouts the user followed, usually one or none.</param>
    /// <param name="sets">The sets recorded on the watch.</param>
    public static SourceActivity Translate(
        JsonElement summary, JsonElement details, JsonElement? plans, IReadOnlyList<FitSet> sets)
    {
        var type = summary.Text("activityType", "typeKey") ?? "unknown";
        var plan = plans?.List().Cast<JsonElement?>().FirstOrDefault();

        return new SourceActivity(
            IdOf(summary),
            StartOf(summary),
            CategoryOf(type),
            type,
            TimeSpan.FromSeconds(summary.GetProperty("duration").GetDouble()),
            HeartRate(summary.Number("averageHR")),
            HeartRate(summary.Number("maxHR")),
            ZonesOf(summary),
            EffortOf(details.Number("summaryDTO", "directWorkoutRpe")),
            FeelOf(details.Number("summaryDTO", "directWorkoutFeel")),
            plan?.Text("workoutName"))
        {
            Sets = SetsOf(sets, plan),
        };
    }

    /// <summary>
    /// The types are in Garmin Connect's public list. A type that is not here becomes <see cref="ActivityCategory.Other"/>,
    /// and the source's type is stored too, so it can be corrected later.
    /// </summary>
    private static ActivityCategory CategoryOf(string type) => type switch
    {
        "running" or "street_running" or "track_running" or "trail_running" or "indoor_running" or "virtual_run"
            or "ultra_run" or "obstacle_run" => ActivityCategory.Running,
        "treadmill_running" => ActivityCategory.Treadmill,
        "tennis" or "tennis_v2" or "table_tennis" or "platform_tennis" or "paddelball" or "pickleball" or "squash"
            or "racquetball" or "badminton" or "racket_sports" or "racquet_sports" => ActivityCategory.Racket,
        "strength_training" => ActivityCategory.Strength,
        "stair_climbing" or "elliptical" or "indoor_cardio" or "indoor_cycling" or "indoor_rowing"
            or "fitness_equipment" => ActivityCategory.CardioMachine,
        _ => ActivityCategory.Other,
    };

    private static int? HeartRate(double? value) => value is > 0 ? (int)Math.Round(value.Value) : null;

    private static HeartRateZones? ZonesOf(JsonElement summary)
    {
        var seconds = Enumerable.Range(1, 5).Select(zone => summary.Number($"hrTimeInZone_{zone}")).ToList();
        if (seconds.All(value => value is null))
        {
            return null;
        }

        var zones = seconds.ConvertAll(value => TimeSpan.FromSeconds(value ?? 0));
        return new HeartRateZones(zones[0], zones[1], zones[2], zones[3], zones[4]);
    }

    /// <summary>From Garmin's 0 to 100. A zero is no answer: no workout takes no effort.</summary>
    private static int? EffortOf(double? value) => value is > 0 and <= 100 ? (int)Math.Ceiling(value.Value / 10) : null;

    /// <summary>From Garmin's 0 to 100 in steps of 25 to 1 to 5.</summary>
    private static int? FeelOf(double? value) => value is >= 0 and <= 100 ? (int)Math.Round(value.Value / 25) + 1 : null;

    private static List<StrengthSet> SetsOf(IReadOnlyList<FitSet> sets, JsonElement? plan)
    {
        var steps = plan?.List("steps")
            .Where(step => step.Number("stepIndex") is not null)
            .ToLookup(step => (int)step.Number("stepIndex")!.Value);
        var done = new List<StrengthSet>();

        foreach (var set in sets)
        {
            if (set.IsActive)
            {
                var step = set.PlannedStep is { } index ? steps?[index].Cast<JsonElement?>().FirstOrDefault() : null;
                done.Add(new StrengthSet(
                    ExerciseOf(set, step),
                    set.Repetitions ?? 0,
                    set.WeightKg,
                    set.Duration,
                    RestAfter: null,
                    set.PlannedStep));
            }
            else if (done.Count > 0)
            {
                done[^1] = done[^1] with { RestAfter = (done[^1].RestAfter ?? TimeSpan.Zero) + set.Duration };
            }
        }

        return done;
    }

    /// <summary>
    /// The set has only the family of the exercise, such as BENCH_PRESS. The plan has the exact one, such as
    /// BARBELL_BENCH_PRESS, and it is used only when the user did not swap the exercise for one of another family.
    /// </summary>
    private static string ExerciseOf(FitSet set, JsonElement? step)
    {
        var family = FitExercises.NameOf(set.ExerciseCategory);
        var planned = step?.Text("exerciseName");

        return planned is { Length: > 0 } && step?.Text("exerciseCategory") == family ? planned : family;
    }
}
