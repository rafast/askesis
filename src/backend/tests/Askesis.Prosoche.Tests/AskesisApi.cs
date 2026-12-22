using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Askesis.Prosoche.Tests;

/// <summary>The real host on a real PostgreSQL, with a clock the test controls.</summary>
public sealed class AskesisApi : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Keep the major version in step with compose.yml.
    private const string PostgresImage = "postgres:18-alpine";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();

    public TestClock Clock { get; } = new();

    public string ConnectionString => _postgres.GetConnectionString();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync(TestContext.Current.CancellationToken);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseSetting("ConnectionStrings:Askesis", ConnectionString)
        .UseSetting("Database:MigrateOnStartup", "true")
        .UseSetting("User:TimeZone", "America/Sao_Paulo")
        // A key in the developer's environment must not bring real data to a test.
        .UseSetting("Garmin:ApiKey", "")
        .ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
}

public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; }

    public override DateTimeOffset GetUtcNow() => Now;
}
