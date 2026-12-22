namespace Askesis.HealthData;

/// <summary>The time an activity spent in each heart rate zone, from the lightest to the hardest.</summary>
public sealed record HeartRateZones(TimeSpan Zone1, TimeSpan Zone2, TimeSpan Zone3, TimeSpan Zone4, TimeSpan Zone5);
