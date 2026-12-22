namespace Askesis.HealthData.Sources.Garmin;

/// <summary>The exercise families of the FIT profile (<c>exercise_category</c>), named as in Garmin Connect.</summary>
internal static class FitExercises
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [0] = "BENCH_PRESS",
        [1] = "CALF_RAISE",
        [2] = "CARDIO",
        [3] = "CARRY",
        [4] = "CHOP",
        [5] = "CORE",
        [6] = "CRUNCH",
        [7] = "CURL",
        [8] = "DEADLIFT",
        [9] = "FLYE",
        [10] = "HIP_RAISE",
        [11] = "HIP_STABILITY",
        [12] = "HIP_SWING",
        [13] = "HYPEREXTENSION",
        [14] = "LATERAL_RAISE",
        [15] = "LEG_CURL",
        [16] = "LEG_RAISE",
        [17] = "LUNGE",
        [18] = "OLYMPIC_LIFT",
        [19] = "PLANK",
        [20] = "PLYO",
        [21] = "PULL_UP",
        [22] = "PUSH_UP",
        [23] = "ROW",
        [24] = "SHOULDER_PRESS",
        [25] = "SHOULDER_STABILITY",
        [26] = "SHRUG",
        [27] = "SIT_UP",
        [28] = "SQUAT",
        [29] = "TOTAL_BODY",
        [30] = "TRICEPS_EXTENSION",
        [31] = "WARM_UP",
        [32] = "RUN",
        [33] = "BIKE",
        [34] = "CARDIO_SENSORS",
        [35] = "MOVE",
        [36] = "POSE",
        [37] = "BANDED_EXERCISES",
        [38] = "BATTLE_ROPE",
        [39] = "ELLIPTICAL",
        [40] = "FLOOR_CLIMB",
        [41] = "INDOOR_BIKE",
        [42] = "INDOOR_ROW",
        [43] = "LADDER",
        [44] = "SANDBAG",
        [45] = "SLED",
        [46] = "SLEDGE_HAMMER",
        [47] = "STAIR_STEPPER",
        [49] = "SUSPENSION",
        [50] = "TIRE",
        [52] = "RUN_INDOOR",
        [53] = "BIKE_OUTDOOR",
    };

    public static string NameOf(int? category) =>
        category is { } number && Names.TryGetValue(number, out var name) ? name : "UNKNOWN";
}
