using Askesis.SharedKernel;

namespace Askesis.Prosoche;

/// <summary>The user's check-in for a local day.</summary>
public sealed record CheckIn(LocalDay Day, CheckInAnswers Answers, DateTimeOffset UpdatedAt);
