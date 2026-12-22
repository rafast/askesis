using System.Text.Json;

namespace Askesis.HealthData.Sources.Garmin;

/// <summary>
/// Translates Garmin's daily answers to canonical metrics. A value that did not arrive is left out, and so is one without
/// its day: Garmin has sent sleep like that.
/// </summary>
internal static class GarminMetrics
{
    public static IEnumerable<MetricValue> OfSleep(JsonElement answer)
    {
        foreach (var night in answer.List())
        {
            if (night.CalendarDate() is not { } day)
            {
                continue;
            }

            if (night.Number("sleepTimeSeconds") is > 0 and var seconds)
            {
                yield return new MetricValue(day, Metric.SleepDuration, seconds / 60);
            }

            if (night.Number("sleepScores", "overall", "value") is > 0 and var score)
            {
                yield return new MetricValue(day, Metric.SleepScore, score);
            }
        }
    }

    public static IEnumerable<MetricValue> OfHrv(JsonElement answer)
    {
        foreach (var night in answer.List("hrvSummaries"))
        {
            if (night.CalendarDate() is { } day && night.Number("lastNightAvg") is > 0 and var average)
            {
                yield return new MetricValue(day, Metric.OvernightHrv, average);
            }
        }
    }

    public static IEnumerable<MetricValue> OfDailySummaries(JsonElement answer)
    {
        foreach (var summary in answer.List("data"))
        {
            if (summary.CalendarDate() is not { } day)
            {
                continue;
            }

            // Without a resting value Garmin sends the day's lowest heart rate and does not say so (ADR-0019).
            if (summary.Number("heartRate", "restingValue") is > 0 and var resting
                && summary.Number("heartRate", "minValue") is { } lowest
                && resting > lowest)
            {
                yield return new MetricValue(day, Metric.RestingHeartRate, resting);
            }

            // A negative level means that there was too little data.
            if (summary.Number("stress", "avgLevel") is >= 0 and var stress)
            {
                yield return new MetricValue(day, Metric.Stress, stress);
            }

            if (summary.Number("bodyBattery", "maxValue") is > 0 and var energy)
            {
                yield return new MetricValue(day, Metric.Energy, energy);
            }
        }
    }
}
