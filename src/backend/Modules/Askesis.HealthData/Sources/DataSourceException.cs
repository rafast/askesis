namespace Askesis.HealthData.Sources;

/// <summary>The source answered, but refused to give the data. The message must not have secrets or health data.</summary>
/// <param name="message">What happened and what to do about it.</param>
/// <param name="retryAfter">How long the source asks to wait, when it says so.</param>
internal sealed class DataSourceException(string message, TimeSpan? retryAfter = null) : Exception(message)
{
    public TimeSpan? RetryAfter => retryAfter;
}
