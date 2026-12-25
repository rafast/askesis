using Askesis.HealthData.Persistence;
using Askesis.HealthData.Sources.Garmin;
using Askesis.HealthData.Tests.Garmin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Askesis.HealthData.Tests;

/// <summary>A real PostgreSQL, with one module on it for the tests that can share their data.</summary>
public sealed class HealthDataDatabase : IAsyncLifetime
{
    // Keep the major version in step with compose.yml.
    private const string PostgresImage = "postgres:18-alpine";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();
    private TestModule? _shared;

    internal static TimeZoneInfo SaoPaulo { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    internal TestModule Shared => _shared!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);
        _shared = await CreateModuleAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_shared is not null)
        {
            await _shared.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }

    /// <summary>A module with an empty database of its own.</summary>
    internal async Task<TestModule> CreateModuleAsync()
    {
        var connection = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Database = $"test_{Guid.CreateVersion7():N}",
        };
        var module = new TestModule(connection.ConnectionString);
        await module.UseAsync<HealthDataDbContext>(context =>
            context.Database.MigrateAsync(TestContext.Current.CancellationToken));

        return module;
    }
}

/// <summary>The module as the host has it, with a fake Garmin and a clock the test controls.</summary>
internal sealed class TestModule : IAsyncDisposable
{
    public const string ApiKey = "the-secret-key";

    private readonly ServiceProvider _services;

    public TestModule(string connectionString)
    {
        var services = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Log))
            .AddSingleton<TimeProvider>(Clock)
            .AddSingleton(HealthDataDatabase.SaoPaulo)
            .AddHealthDataModule(connectionString, ApiKey);
        services.AddHttpClient(GarminClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Garmin);
        _services = services.BuildServiceProvider(validateScopes: true);
    }

    public TestClock Clock { get; } = new();

    public FakeGarmin Garmin { get; } = new();

    public TestLog Log { get; } = new();

    public IServiceProvider Services => _services;

    /// <summary>Runs in a new scope, as each request and each run of the worker does.</summary>
    public async Task<TResult> UseAsync<TService, TResult>(Func<TService, Task<TResult>> action)
        where TService : notnull
    {
        await using var scope = _services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public Task UseAsync<TService>(Func<TService, Task> action)
        where TService : notnull =>
        UseAsync<TService, bool>(async service =>
        {
            await action(service);
            return true;
        });

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        Garmin.Dispose();
        Log.Dispose();
    }
}
