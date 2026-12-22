using Askesis.SharedKernel;

namespace Askesis.HealthData.Persistence;

/// <summary>How far the import of a source's history got, going from the newest day to the oldest (ADR-0019).</summary>
internal sealed class HistoryImportRow
{
    public required Guid Id { get; init; }

    public required string Source { get; init; }

    public required LocalDay OldestDay { get; init; }

    /// <summary>The newest day not imported yet. Before the oldest day when the import is complete.</summary>
    public required LocalDay NextDay { get; init; }

    public bool IsComplete => NextDay < OldestDay;
}
