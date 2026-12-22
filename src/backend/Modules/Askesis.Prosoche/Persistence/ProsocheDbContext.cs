using Askesis.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Askesis.Prosoche.Persistence;

internal sealed class ProsocheDbContext(DbContextOptions<ProsocheDbContext> options) : DbContext(options)
{
    public const string Schema = "prosoche";

    public DbSet<CheckInRow> CheckIns => Set<CheckInRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<CheckInRow>(checkIn =>
        {
            checkIn.Property(row => row.Id).ValueGeneratedNever();
            checkIn.Property(row => row.LocalDay).HasConversion(day => day.Date, date => new LocalDay(date));
            checkIn.HasIndex(row => row.LocalDay).IsUnique();

            checkIn.Property(row => row.Soreness).HasConversion<string>();
            checkIn.Property(row => row.Pain).HasConversion<string>();
            checkIn.PrimitiveCollection(row => row.SorenessAreas).ElementType().HasConversion<string>();
            checkIn.PrimitiveCollection(row => row.PainAreas).ElementType().HasConversion<string>();
            checkIn.PrimitiveCollection(row => row.Symptoms).ElementType().HasConversion<string>();
        });
    }
}
