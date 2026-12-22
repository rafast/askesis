using Askesis.HealthData.Persistence;
using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Askesis.HealthData;

internal sealed class HealthDataModule(HealthDataDbContext database) : IHealthDataModule
{
    public async Task<IReadOnlyList<DailyMetric>> GetDailyMetricsAsync(
        LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken)
    {
        var rows = await database.DailyMetrics.AsNoTracking()
            .Where(row => row.LocalDay >= firstDay && row.LocalDay <= lastDay)
            .OrderBy(row => row.LocalDay).ThenBy(row => row.Metric)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => row.ToDailyMetric())];
    }

    public async Task<IReadOnlyList<Activity>> GetActivitiesAsync(
        LocalDay firstDay, LocalDay lastDay, CancellationToken cancellationToken)
    {
        var rows = await database.Activities.AsNoTracking()
            .Include(row => row.Sets.OrderBy(set => set.Position))
            .Where(row => row.LocalDay >= firstDay && row.LocalDay <= lastDay)
            .OrderBy(row => row.StartedAt)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => row.ToActivity())];
    }
}
