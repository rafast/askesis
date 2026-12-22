using Microsoft.EntityFrameworkCore;

namespace Askesis.Host;

internal static partial class DatabaseMigrations
{
    /// <summary>Applies the pending migrations of every module, without knowing their DbContexts.</summary>
    public static async Task MigrateDatabasesAsync(this IServiceProvider provider, IServiceCollection services)
    {
        await using var scope = provider.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseMigrations));

        foreach (var contextType in services.Select(service => service.ServiceType)
            .Where(type => type.IsSubclassOf(typeof(DbContext))))
        {
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);
            await context.Database.MigrateAsync();
            LogMigrated(logger, contextType.Name, (await context.Database.GetAppliedMigrationsAsync()).Last());
        }
    }

    [LoggerMessage(LogLevel.Information, "{Context} is up to date, at {Migration}.")]
    private static partial void LogMigrated(ILogger logger, string context, string migration);
}
