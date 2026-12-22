namespace Askesis.HealthData;

/// <summary>One set of an exercise.</summary>
/// <param name="Exercise">The exercise in the source's own words.</param>
/// <param name="Repetitions">How many were done.</param>
/// <param name="WeightKg">Null when no weight was recorded, such as in a bodyweight exercise.</param>
/// <param name="Duration">How long the set took.</param>
/// <param name="RestAfter">The rest before the next set.</param>
/// <param name="PlannedStep">The step of the planned workout it belongs to.</param>
public sealed record StrengthSet(
    string Exercise, int Repetitions, double? WeightKg, TimeSpan Duration, TimeSpan? RestAfter, int? PlannedStep);
