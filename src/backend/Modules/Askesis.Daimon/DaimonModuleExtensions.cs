using Microsoft.Extensions.DependencyInjection;

namespace Askesis.Daimon;

public static class DaimonModuleExtensions
{
    public static IServiceCollection AddDaimonModule(this IServiceCollection services) =>
        services.AddScoped<IDaimonModule, DaimonModule>();
}
