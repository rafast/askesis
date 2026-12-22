using Askesis.SharedKernel;

namespace Askesis.Prosoche.Persistence;

internal sealed class CheckInRow
{
    public required Guid Id { get; init; }

    public required LocalDay LocalDay { get; init; }

    public int SleepQuality { get; private set; }

    public int Energy { get; private set; }

    public int Mood { get; private set; }

    public Intensity Soreness { get; private set; }

    public List<BodyArea> SorenessAreas { get; private set; } = [];

    public Intensity Pain { get; private set; }

    public List<BodyArea> PainAreas { get; private set; } = [];

    public List<Symptom> Symptoms { get; private set; } = [];

    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(CheckInAnswers answers, DateTimeOffset now)
    {
        SleepQuality = answers.SleepQuality;
        Energy = answers.Energy;
        Mood = answers.Mood;
        Soreness = answers.Soreness;
        SorenessAreas = [.. answers.SorenessAreas.Distinct().Order()];
        Pain = answers.Pain;
        PainAreas = [.. answers.PainAreas.Distinct().Order()];
        Symptoms = [.. answers.Symptoms.Distinct().Order()];
        UpdatedAt = now;
    }

    public CheckIn ToCheckIn() => new(
        LocalDay,
        new CheckInAnswers(SleepQuality, Energy, Mood, Soreness, SorenessAreas, Pain, PainAreas, Symptoms),
        UpdatedAt);
}
