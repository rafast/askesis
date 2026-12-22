namespace Askesis.HealthData;

/// <summary>A canonical metric of a local day (ADR-0012). Stored by name: renaming a value needs a data migration.</summary>
public enum Metric
{
    /// <summary>Time asleep last night, in minutes.</summary>
    SleepDuration,

    /// <summary>The source's own sleep score, from 0 to 100. Optional metric.</summary>
    SleepScore,

    /// <summary>Average heart rate variability overnight, in milliseconds.</summary>
    OvernightHrv,

    /// <summary>Resting heart rate, in beats per minute.</summary>
    RestingHeartRate,

    /// <summary>Average stress of the day, from 0 to 100. Lower is calmer.</summary>
    Stress,

    /// <summary>The highest energy of the day, from 0 to 100, such as Garmin's Body Battery. Optional metric.</summary>
    Energy,
}
