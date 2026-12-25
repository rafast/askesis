using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Askesis.Host.Tests;

public sealed class ContractTests : IDisposable
{
    private const string Mismatch =
        "The API no longer matches src/openapi.json. Run scripts/update-contract.sh and commit what it changes.";

    // Development, where Access is turned off. No test queries the database, so the host starts without one.
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder
            .UseEnvironment("Development")
            .UseSetting("ConnectionStrings:Askesis", "Host=unused")
            .UseSetting("Database:MigrateOnStartup", "false")
            // A key in the developer's environment must not bring real data to a test.
            .UseSetting("Garmin:ApiKey", ""));

    [Fact]
    public async Task The_API_matches_the_committed_OpenAPI_document()
    {
        var live = await ReadLiveDocumentAsync();
        var updatePath = Environment.GetEnvironmentVariable("ASKESIS_UPDATE_CONTRACT");
        if (!string.IsNullOrEmpty(updatePath))
        {
            await File.WriteAllTextAsync(updatePath, live, TestContext.Current.CancellationToken);
            return;
        }

        var committed = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "openapi.json"), TestContext.Current.CancellationToken);
        Assert.True(committed == live, Mismatch);
    }

    [Fact]
    public async Task Every_enum_in_the_OpenAPI_document_has_the_type_string()
    {
        var live = await ReadLiveDocumentAsync();
        using var document = JsonDocument.Parse(live);
        var enumsWithoutStringType = new List<string>();
        CollectEnumsWithoutStringType(document.RootElement, "$", enumsWithoutStringType);

        Assert.True(
            enumsWithoutStringType.Count == 0,
            "Every enum in the OpenAPI document must have \"type\": \"string\": "
            + string.Join(", ", enumsWithoutStringType));
    }

    public void Dispose() => _factory.Dispose();

    private async Task<string> ReadLiveDocumentAsync()
    {
        using var client = _factory.CreateClient();
        var body = await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        return body.EndsWith('\n') ? body : body + "\n";
    }

    private static void CollectEnumsWithoutStringType(JsonElement element, string path, List<string> found)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("enum", out _))
                {
                    var hasStringType = element.TryGetProperty("type", out var type)
                        && type.ValueKind == JsonValueKind.String
                        && type.GetString() == "string";
                    if (!hasStringType)
                    {
                        found.Add(path);
                    }
                }

                foreach (var property in element.EnumerateObject())
                {
                    CollectEnumsWithoutStringType(property.Value, path + "." + property.Name, found);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    CollectEnumsWithoutStringType(item, path + "[" + index + "]", found);
                    index++;
                }

                break;
        }
    }
}
