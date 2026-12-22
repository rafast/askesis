using Askesis.HealthData.Ingestion;
using Askesis.HealthData.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Askesis.HealthData;

public static class HealthDataModuleExtensions
{
    public static IServiceCollection AddHealthDataModule(this IServiceCollection services, string connectionString) =>
        services
            .AddDbContext<HealthDataDbContext>(options => options
                .UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", HealthDataDbContext.Schema))
                .UseSnakeCaseNamingConvention())
            .AddScoped<HealthDataIngestion>()
            .AddScoped<IHealthDataModule, HealthDataModule>();
}
