using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Askesis.ArchitectureTests;

/// <summary>The schema ownership of ADR-0014. Each failure message says how to fix the code.</summary>
public class PersistenceTests
{
    public static TheoryData<string> ModuleNames => Solution.ModuleNames;

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_maps_only_its_own_schema(string moduleName)
    {
        var module = Solution.Module(moduleName);

        var offenders = Inspect(module, context => context.GetService<IDesignTimeModel>().Model.GetEntityTypes()
            .Select(entity => (Entity: entity.DisplayName(), Schema: entity.GetSchema() ?? entity.GetViewSchema()))
            .Where(mapping => mapping.Schema != module.Schema)
            .Select(mapping => $"{mapping.Entity} -> {mapping.Schema ?? "public"}"));

        Assert.True(offenders.Length == 0, $"""
            {module.Name} owns the schema {module.Schema}, but maps these entities to another one:
              {string.Join("\n  ", offenders)}
            To fix it, call modelBuilder.HasDefaultSchema("{module.Schema}") and remove other schemas from the mapping.
            To use another module's data, keep its ID and read it through that module's public interface (ADR-0014).
            """);
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_keeps_its_migration_history_in_its_schema(string moduleName)
    {
        var module = Solution.Module(moduleName);

        var offenders = Inspect(module, context =>
            RelationalOptionsExtension.Extract(context.GetService<IDbContextOptions>())
                .MigrationsHistoryTableSchema == module.Schema ? [] : [context.GetType().Name]);

        Assert.True(offenders.Length == 0, $"""
            {string.Join(", ", offenders)} keeps its migration history outside the schema {module.Schema}.
            To fix it, call npgsql.MigrationsHistoryTable("__ef_migrations_history", "{module.Schema}")
            in {module.Name}ModuleExtensions (ADR-0014).
            """);
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_has_a_migration_for_every_model_change(string moduleName)
    {
        var module = Solution.Module(moduleName);

        var offenders = Inspect(module, context =>
            context.Database.HasPendingModelChanges() ? [context.GetType().Name] : []);

        Assert.True(offenders.Length == 0, $"""
            {string.Join(", ", offenders)} changed without a migration.
            To fix it, run this from src/backend, then make the generated migration class internal:
              dotnet ef migrations add <Name> --project Modules/Askesis.{module.Name} --startup-project Askesis.Host --context <DbContext> --output-dir Persistence/Migrations
            """);
    }

    [Fact]
    public void Every_DbContext_is_registered_by_its_module()
    {
        var offenders = Solution.Modules
            .SelectMany(module => module.Assembly.GetTypes()
                .Where(type => type.IsSubclassOf(typeof(DbContext)) && !ContextTypes(module).Contains(type)))
            .Select(type => type.FullName)
            .ToArray();

        Assert.True(offenders.Length == 0, $"""
            These DbContexts are not registered, so no rule checks them and no migration runs:
              {string.Join("\n  ", offenders)}
            To fix it, register each one with AddDbContext in its module's Add method.
            """);
    }

    private static string[] Inspect(Module module, Func<DbContext, IEnumerable<string>> findOffenders)
    {
        var services = new ServiceCollection();
        module.Register(services);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        return [.. ContextTypes(module)
            .SelectMany(type => findOffenders((DbContext)scope.ServiceProvider.GetRequiredService(type)))];
    }

    private static Type[] ContextTypes(Module module)
    {
        var services = new ServiceCollection();
        module.Register(services);

        return [.. services.Select(service => service.ServiceType).Where(type => type.IsSubclassOf(typeof(DbContext)))];
    }
}
