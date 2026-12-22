namespace Askesis.HealthData;

/// <summary>The canonical kind of activity (ADR-0014). Stored by name: renaming a value needs a data migration.</summary>
public enum ActivityCategory
{
    Running,
    Treadmill,
    Racket,
    Strength,
    CardioMachine,
    Other,
}
