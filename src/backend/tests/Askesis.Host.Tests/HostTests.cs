using System.Text.Json;
using Askesis.Daimon;
using Askesis.HealthData;
using Askesis.Prosoche;
using Askesis.Readiness;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Askesis.Host.Tests;

public sealed class HostTests : IDisposable
{
    // Development, where Access is turned off. No test queries the database, so the host starts without one.
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder
            .UseEnvironment("Development")
            .UseSetting("ConnectionStrings:Askesis", "Host=unused")
            .UseSetting("Database:MigrateOnStartup", "false")
            // A key in the developer's environment must not bring real data to a test.
            .UseSetting("Garmin:ApiKey", ""));

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        using var client = _factory.CreateClient();

        var body = await client.GetStringAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task OpenApi_document_is_served_in_development()
    {
        using var client = _factory.CreateClient();

        var body = await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(body);
        Assert.True(document.RootElement.TryGetProperty("openapi", out _));
    }

    [Theory]
    [InlineData(typeof(IHealthDataModule))]
    [InlineData(typeof(IProsocheModule))]
    [InlineData(typeof(IReadinessModule))]
    [InlineData(typeof(IDaimonModule))]
    public void Every_module_is_registered(Type publicInterface)
    {
        using var scope = _factory.Services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetService(publicInterface));
    }

    public void Dispose() => _factory.Dispose();
}
