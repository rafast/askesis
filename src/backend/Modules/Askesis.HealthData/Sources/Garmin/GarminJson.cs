using System.Globalization;
using System.Text.Json;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Sources.Garmin;

/// <summary>Reads Garmin's answers, which leave out most of the fields that have no value.</summary>
internal static class GarminJson
{
    /// <summary>The number at a path of fields, or null when any of them is missing.</summary>
    public static double? Number(this JsonElement element, params ReadOnlySpan<string> path) =>
        Find(element, path) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : null;

    /// <summary>The text at a path of fields, or null when any of them is missing.</summary>
    public static string? Text(this JsonElement element, params ReadOnlySpan<string> path) =>
        Find(element, path) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    /// <summary>The items of the list at a path of fields, or none when any of them is missing.</summary>
    public static IEnumerable<JsonElement> List(this JsonElement element, params ReadOnlySpan<string> path) =>
        Find(element, path) is { ValueKind: JsonValueKind.Array } value ? value.EnumerateArray() : [];

    /// <summary>
    /// The day the values belong to, or null when Garmin does not say. It is also the date on which the user woke up.
    /// </summary>
    public static LocalDay? CalendarDate(this JsonElement element) => element.Text("calendarDate") is { } date
        ? new LocalDay(DateOnly.ParseExact(date, "O", CultureInfo.InvariantCulture))
        : null;

    private static JsonElement? Find(JsonElement element, ReadOnlySpan<string> path)
    {
        foreach (var name in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
            {
                return null;
            }
        }

        return element;
    }
}
