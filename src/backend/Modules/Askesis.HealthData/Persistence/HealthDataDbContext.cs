using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Askesis.HealthData.Persistence;

internal sealed class HealthDataDbContext(DbContextOptions<HealthDataDbContext> options) : DbContext(options)
{
    public const string Schema = "health_data";

    public DbSet<DailyMetricRow> DailyMetrics => Set<DailyMetricRow>();

    public DbSet<ActivityRow> Activities => Set<ActivityRow>();

    public DbSet<RawPayloadRow> RawPayloads => Set<RawPayloadRow>();

    public DbSet<HistoryImportRow> HistoryImports => Set<HistoryImportRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<LocalDay>().HaveConversion<LocalDayConverter>();
        configurationBuilder.Properties<Metric>().HaveConversion<string>();
        configurationBuilder.Properties<ActivityCategory>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<DailyMetricRow>(metric =>
        {
            metric.Property(row => row.Id).ValueGeneratedNever();
            metric.HasIndex(row => new { row.LocalDay, row.Metric, row.Source }).IsUnique();
        });

        modelBuilder.Entity<ActivityRow>(activity =>
        {
            activity.Property(row => row.Id).ValueGeneratedNever();
            activity.ComplexProperty(row => row.TimeInZones);
            activity.HasIndex(row => new { row.Source, row.ExternalId }).IsUnique();
            activity.HasIndex(row => row.LocalDay);
            activity.HasMany(row => row.Sets).WithOne().HasForeignKey(set => set.ActivityId);

            // An adapter that forgets to convert the source's scale fails here, before the rules read a wrong value.
            activity.ToTable(table =>
            {
                table.HasCheckConstraint("ck_activities_reported_effort", "reported_effort BETWEEN 0 AND 10");
                table.HasCheckConstraint("ck_activities_feel", "feel BETWEEN 1 AND 5");
            });
        });

        modelBuilder.Entity<StrengthSetRow>(set =>
        {
            set.ToTable("strength_sets");
            set.Property(row => row.Id).ValueGeneratedNever();
            set.HasIndex(row => new { row.ActivityId, row.Position }).IsUnique();
        });

        modelBuilder.Entity<RawPayloadRow>(payload =>
        {
            payload.Property(row => row.Id).ValueGeneratedNever();
            payload.HasIndex(row => new { row.Source, row.Endpoint, row.FirstDay, row.LastDay }).IsUnique();
            payload.ToTable(table =>
                table.HasCheckConstraint("ck_raw_payloads_one_body", "num_nonnulls(json, file) = 1"));
        });

        modelBuilder.Entity<HistoryImportRow>(import =>
        {
            import.Property(row => row.Id).ValueGeneratedNever();
            import.HasIndex(row => row.Source).IsUnique();
        });
    }
}
