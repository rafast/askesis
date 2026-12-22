using System.Globalization;

namespace Askesis.SharedKernel;

/// <summary>
/// The calendar date on which the user woke up, in the user's time zone (ADR-0014).
/// A separate type, so a UTC date is never used as a local day by mistake.
/// </summary>
public readonly record struct LocalDay(DateOnly Date) : IComparable<LocalDay>
{
    /// <summary>The local day an instant, such as a wake time, falls on.</summary>
    public static LocalDay FromInstant(DateTimeOffset instant, TimeZoneInfo userTimeZone) =>
        new(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, userTimeZone).DateTime));

    public static LocalDay Today(TimeProvider timeProvider, TimeZoneInfo userTimeZone)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return FromInstant(timeProvider.GetUtcNow(), userTimeZone);
    }

    public LocalDay AddDays(int days) => new(Date.AddDays(days));

    public int CompareTo(LocalDay other) => Date.CompareTo(other.Date);

    public static bool operator <(LocalDay left, LocalDay right) => left.CompareTo(right) < 0;

    public static bool operator <=(LocalDay left, LocalDay right) => left.CompareTo(right) <= 0;

    public static bool operator >(LocalDay left, LocalDay right) => left.CompareTo(right) > 0;

    public static bool operator >=(LocalDay left, LocalDay right) => left.CompareTo(right) >= 0;

    /// <summary>The ISO 8601 date, such as 2026-12-22.</summary>
    public override string ToString() => Date.ToString("O", CultureInfo.InvariantCulture);
}
