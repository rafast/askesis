using Askesis.Prosoche.Persistence;
using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Askesis.Prosoche;

internal enum SubmitOutcome
{
    Created,
    Edited,
    NotToday,
}

internal sealed class ProsocheModule(ProsocheDbContext database, TimeProvider timeProvider, TimeZoneInfo userTimeZone)
    : IProsocheModule
{
    public async Task<CheckIn?> GetCheckInAsync(LocalDay day, CancellationToken cancellationToken)
    {
        var row = await database.CheckIns.AsNoTracking()
            .SingleOrDefaultAsync(row => row.LocalDay == day, cancellationToken);

        return row?.ToCheckIn();
    }

    /// <summary>Creates or edits the check-in of the current local day. Other days cannot change.</summary>
    public async Task<(SubmitOutcome Outcome, CheckIn? CheckIn)> SubmitCheckInAsync(
        LocalDay day, CheckInAnswers answers, CancellationToken cancellationToken)
    {
        if (day != LocalDay.Today(timeProvider, userTimeZone))
        {
            return (SubmitOutcome.NotToday, null);
        }

        try
        {
            return await SaveAsync(day, answers, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another request, such as a double tap, created the day's check-in first. Edit that one.
            database.ChangeTracker.Clear();
            return await SaveAsync(day, answers, cancellationToken);
        }
    }

    private async Task<(SubmitOutcome Outcome, CheckIn? CheckIn)> SaveAsync(
        LocalDay day, CheckInAnswers answers, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var row = await database.CheckIns.SingleOrDefaultAsync(row => row.LocalDay == day, cancellationToken);
        var outcome = row is null ? SubmitOutcome.Created : SubmitOutcome.Edited;

        if (row is null)
        {
            row = new CheckInRow { Id = Guid.CreateVersion7(now), LocalDay = day };
            database.CheckIns.Add(row);
        }

        row.Update(answers, now);
        await database.SaveChangesAsync(cancellationToken);

        return (outcome, row.ToCheckIn());
    }
}
