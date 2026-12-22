using Microsoft.Extensions.DependencyInjection;

namespace Askesis.HealthData;

public static class HealthDataModuleExtensions
{
    public static IServiceCollection AddHealthDataModule(this IServiceCollection services) =>
        services.AddScoped<IHealthDataModule, HealthDataModule>();
}
