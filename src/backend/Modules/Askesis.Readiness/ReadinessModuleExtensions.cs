using Microsoft.Extensions.DependencyInjection;

namespace Askesis.Readiness;

public static class ReadinessModuleExtensions
{
    public static IServiceCollection AddReadinessModule(this IServiceCollection services) =>
        services.AddScoped<IReadinessModule, ReadinessModule>();
}
