namespace Askesis.HealthData.Sources.Garmin;

/// <summary>A class and not a record, because a record would print the key in its text.</summary>
internal sealed class GarminSettings(string? apiKey)
{
    /// <summary>Null when the ingestion is off.</summary>
    public string? ApiKey { get; } = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
}
