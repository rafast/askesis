using Askesis.HealthData.Sources.Garmin;

namespace Askesis.HealthData.Tests.Garmin;

public class FitFileTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sets_are_read_in_order(bool isBigEndian)
    {
        var file = new FitWriter(isBigEndian)
            .Record()
            .Set(40.5, repetitions: 10, weightKg: 42.5, category: 0, step: 3)
            .Rest(90)
            .Record()
            .Set(30, repetitions: 8, weightKg: null, category: 21, step: null)
            .Zip();

        Assert.Equal(
            [
                new FitSet(true, TimeSpan.FromSeconds(40.5), 10, 42.5, 0, 3),
                new FitSet(false, TimeSpan.FromSeconds(90), null, null, null, null),
                new FitSet(true, TimeSpan.FromSeconds(30), 8, null, 21, null),
            ],
            FitFile.ReadSets(file));
    }

    [Fact]
    public void A_file_without_sets_has_none()
    {
        Assert.Equal([], FitFile.ReadSets(new FitWriter().Record().File()));
    }

    [Fact]
    public void A_broken_file_is_not_read_in_part()
    {
        var file = new FitWriter().Set(40, 10, 60, 0, 0).Set(40, 10, 60, 0, 0).File();
        var zip = new FitWriter().Set(40, 10, 60, 0, 0).Zip();

        Assert.Null(FitFile.ReadSets(file[..^10]));
        Assert.Null(FitFile.ReadSets(zip[..^30]));
        Assert.Null(FitFile.ReadSets([1, 2, 3]));
        Assert.Null(FitFile.ReadSets([]));
    }
}
