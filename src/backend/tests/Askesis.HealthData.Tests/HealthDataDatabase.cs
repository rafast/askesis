using Askesis.HealthData.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Askesis.HealthData.Tests;

/// <summary>The module on a real PostgreSQL, with a clock the test controls.</summary>
public sealed class HealthDataDatabase : IAsyncLifetime
{
    // Keep the major version in step with compose.yml.
    private const string PostgresImage = "postgres:18-alpine";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();
    private ServiceProvider? _services;

    internal static TimeZoneInfo SaoPaulo { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    internal TestClock Clock { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync(TestContext.Current.CancellationToken);
        _services = new ServiceCollection()
            .AddSingleton<TimeProvider>(Clock)
            .AddSingleton(SaoPaulo)
            .AddHealthDataModule(_postgres.GetConnectionString())
            .BuildServiceProvider(validateScopes: true);
        await UseAsync<HealthDataDbContext>(context =>
            context.Database.MigrateAsync(TestContext.Current.CancellationToken));
    }

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }

    /// <summary>Runs in a new scope, as each request and each run of the worker does.</summary>
    internal async Task<TResult> UseAsync<TService, TResult>(Func<TService, Task<TResult>> action)
        where TService : notnull
    {
        await using var scope = _services!.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    internal Task UseAsync<TService>(Func<TService, Task> action)
        where TService : notnull =>
        UseAsync<TService, bool>(async service =>
        {
            await action(service);
            return true;
        });
}

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

    public override DateTimeOffset GetUtcNow() => Now;
}
