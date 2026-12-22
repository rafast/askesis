using Microsoft.Extensions.DependencyInjection;

namespace Askesis.Prosoche;

public static class ProsocheModuleExtensions
{
    public static IServiceCollection AddProsocheModule(this IServiceCollection services) =>
        services.AddScoped<IProsocheModule, ProsocheModule>();
}
