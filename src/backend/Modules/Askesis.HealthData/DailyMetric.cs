using Askesis.SharedKernel;

namespace Askesis.HealthData;

/// <summary>The value of a metric on a local day. A metric that did not arrive has no value at all.</summary>
public sealed record DailyMetric(LocalDay Day, Metric Metric, double Value, string Unit, string Source);
