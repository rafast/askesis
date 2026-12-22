using System.ComponentModel.DataAnnotations;

namespace Askesis.Prosoche.Tests;

public class CheckInAnswersTests
{
    internal static readonly CheckInAnswers Good = new(
        SleepQuality: 4,
        Energy: 3,
        Mood: 5,
        Intensity.None,
        SorenessAreas: [],
        Intensity.None,
        PainAreas: [],
        Symptoms: []);

    [Fact]
    public void Complete_answers_are_valid() => Assert.Empty(InvalidFields(Good));

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Scales_go_from_1_to_5(int outOfRange)
    {
        var answers = Good with { SleepQuality = outOfRange, Energy = outOfRange, Mood = outOfRange };

        Assert.Equal(["SleepQuality", "Energy", "Mood"], InvalidFields(answers));
    }

    [Fact]
    public void Soreness_and_pain_need_an_area() =>
        Assert.Equal(
            ["SorenessAreas", "PainAreas"],
            InvalidFields(Good with { Soreness = Intensity.Mild, Pain = Intensity.Severe }));

    [Fact]
    public void Areas_need_an_intensity() =>
        Assert.Equal(
            ["SorenessAreas", "PainAreas"],
            InvalidFields(Good with { SorenessAreas = [BodyArea.Calves], PainAreas = [BodyArea.Knees] }));

    [Fact]
    public void Chest_pain_is_accepted_only_as_a_symptom()
    {
        Assert.Equal(["PainAreas"], InvalidFields(Good with { Pain = Intensity.Mild, PainAreas = [BodyArea.Chest] }));
        Assert.Empty(InvalidFields(Good with { Symptoms = [Symptom.ChestPain] }));
    }

    [Fact]
    public void Chest_soreness_is_accepted() =>
        Assert.Empty(InvalidFields(Good with { Soreness = Intensity.Mild, SorenessAreas = [BodyArea.Chest] }));

    private static string[] InvalidFields(CheckInAnswers answers)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(answers, new ValidationContext(answers), results, validateAllProperties: true);
        return [.. results.SelectMany(result => result.MemberNames)];
    }
}
