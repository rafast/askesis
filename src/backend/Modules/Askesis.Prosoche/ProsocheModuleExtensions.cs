using Askesis.Prosoche.CheckIns;
using Askesis.Prosoche.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Askesis.Prosoche;

public static class ProsocheModuleExtensions
{
    public static IServiceCollection AddProsocheModule(this IServiceCollection services, string connectionString) =>
        services
            .AddDbContext<ProsocheDbContext>(options => options
                .UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", ProsocheDbContext.Schema))
                .UseSnakeCaseNamingConvention())
            .AddScoped<ProsocheModule>()
            .AddScoped<IProsocheModule>(provider => provider.GetRequiredService<ProsocheModule>());

    public static IEndpointRouteBuilder MapProsocheModule(this IEndpointRouteBuilder routes)
    {
        routes.MapCheckIns();
        return routes;
    }
}
