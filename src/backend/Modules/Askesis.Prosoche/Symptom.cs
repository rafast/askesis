namespace Askesis.Prosoche;

/// <summary>
/// A sign of illness. Which symptoms are red flags is decided by the Readiness module (ADR-0018).
/// Stored by name: renaming a value needs a data migration.
/// </summary>
public enum Symptom
{
    Fever,
    Chills,
    BodyAches,
    SoreThroat,
    Congestion,
    Cough,
    Headache,
    StomachUpset,
    ChestPain,
    ShortnessOfBreath,
    Fainting,
    Palpitations,
}
