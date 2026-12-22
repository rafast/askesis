using Microsoft.EntityFrameworkCore;

namespace Askesis.Host;

internal static class DatabaseMigrations
{
    /// <summary>Applies the pending migrations of every module, without knowing their DbContexts.</summary>
    public static async Task MigrateDatabasesAsync(this IServiceProvider provider, IServiceCollection services)
    {
        await using var scope = provider.CreateAsyncScope();

        foreach (var contextType in services.Select(service => service.ServiceType)
            .Where(type => type.IsSubclassOf(typeof(DbContext))))
        {
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);
            await context.Database.MigrateAsync();
        }
    }
}
