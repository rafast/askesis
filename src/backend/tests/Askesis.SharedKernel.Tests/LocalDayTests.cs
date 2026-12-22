using System.Globalization;

namespace Askesis.SharedKernel.Tests;

public class LocalDayTests
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    [Theory]
    [InlineData("2026-12-22T02:59:59Z", "2026-12-21")] // 23:59:59 in São Paulo
    [InlineData("2026-12-22T03:00:00Z", "2026-12-22")] // midnight in São Paulo
    [InlineData("2026-12-22T09:30:00Z", "2026-12-22")]
    public void FromInstant_uses_the_date_in_the_user_time_zone(string instant, string expected)
    {
        var day = LocalDay.FromInstant(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture), SaoPaulo);

        Assert.Equal(expected, day.ToString());
    }

    [Fact]
    public void Today_reads_the_time_provider()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 22, 1, 0, 0, TimeSpan.Zero));

        Assert.Equal(new LocalDay(new DateOnly(2026, 12, 21)), LocalDay.Today(clock, SaoPaulo));
    }

    [Fact]
    public void Days_are_ordered_by_date()
    {
        var earlier = new LocalDay(new DateOnly(2026, 12, 31));
        var later = new LocalDay(new DateOnly(2027, 1, 1));

        Assert.True(earlier < later);
        Assert.True(later >= earlier);
        Assert.Equal([earlier, later], new[] { later, earlier }.Order());
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
