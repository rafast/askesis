using System.ComponentModel.DataAnnotations;

namespace Askesis.Prosoche;

/// <summary>The answers to the six questions of the check-in (ADR-0018). On the scales, higher is better.</summary>
public sealed record CheckInAnswers(
    [property: Range(1, 5)] int SleepQuality,
    [property: Range(1, 5)] int Energy,
    [property: Range(1, 5)] int Mood,
    Intensity Soreness,
    IReadOnlyList<BodyArea> SorenessAreas,
    Intensity Pain,
    IReadOnlyList<BodyArea> PainAreas,
    IReadOnlyList<Symptom> Symptoms) : IValidatableObject
{
    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (AreasMismatch(Soreness, SorenessAreas) is { } sorenessError)
        {
            yield return new ValidationResult(sorenessError, [nameof(SorenessAreas)]);
        }

        if (AreasMismatch(Pain, PainAreas) is { } painError)
        {
            yield return new ValidationResult(painError, [nameof(PainAreas)]);
        }

        // A red flag must not hide in an ordinary answer (ADR-0018).
        if (PainAreas.Contains(BodyArea.Chest))
        {
            yield return new ValidationResult(
                "Chest pain is a symptom. Report it in the symptoms, not as a pain area.",
                [nameof(PainAreas)]);
        }
    }

    private static string? AreasMismatch(Intensity intensity, IReadOnlyList<BodyArea> areas) =>
        (intensity, areas.Count) switch
        {
            (Intensity.None, > 0) => "Leave the areas empty when the intensity is none.",
            (not Intensity.None, 0) => "Choose at least one area.",
            _ => null,
        };
}
