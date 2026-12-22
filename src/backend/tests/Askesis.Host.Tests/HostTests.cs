using System.Net;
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
    // These tests need no database: the host starts without migrating, and nothing queries it.
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Askesis", "Host=unused")
            .UseSetting("Database:MigrateOnStartup", "false"));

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
        using var factory = InEnvironment("Development");
        using var client = factory.CreateClient();

        var body = await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(body);
        Assert.True(document.RootElement.TryGetProperty("openapi", out _));
    }

    [Fact]
    public async Task OpenApi_document_is_not_served_in_production()
    {
        using var factory = InEnvironment("Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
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

    private WebApplicationFactory<Program> InEnvironment(string environment) =>
        _factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
}
