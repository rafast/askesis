using Askesis.HealthData.Ingestion;
using Askesis.HealthData.Persistence;
using Askesis.HealthData.Sources;
using Askesis.HealthData.Sources.Garmin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Askesis.HealthData;

public static class HealthDataModuleExtensions
{
    /// <param name="services">The services of the host.</param>
    /// <param name="connectionString">The PostgreSQL connection string.</param>
    /// <param name="garminApiKey">The key of the Garmin Personal API. Without it, nothing is read.</param>
    public static IServiceCollection AddHealthDataModule(
        this IServiceCollection services, string connectionString, string? garminApiKey)
    {
        services
            .AddHttpClient(GarminClient.HttpClientName, http =>
            {
                http.BaseAddress = new Uri("https://personal.connectapi.garmin.com");
                http.Timeout = TimeSpan.FromSeconds(30);
            })
            // A redirect could take the key to another address.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
            // An import sends about a thousand requests, which would hide the rest of the log.
            .RemoveAllLoggers();

        return services
            .AddDbContext<HealthDataDbContext>(options => options
                .UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", HealthDataDbContext.Schema))
                .UseSnakeCaseNamingConvention())
            .AddSingleton(new GarminSettings(garminApiKey))
            .AddSingleton<GarminClient>()
            .AddSingleton<IHealthDataSource, GarminSource>()
            .AddSingleton<IngestionSchedule>()
            .AddScoped<HealthDataIngestion>()
            .AddScoped<HealthDataSync>()
            .AddHostedService<IngestionWorker>()
            .AddScoped<IHealthDataModule, HealthDataModule>();
    }
}
