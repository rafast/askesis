using System.Text.Json;
using System.Text.Json.Serialization;
using Askesis.Daimon;
using Askesis.HealthData;
using Askesis.Host;
using Askesis.Host.Access;
using Askesis.Prosoche;
using Askesis.Readiness;
using Microsoft.OpenApi;

// In a container the host is process 1, which Linux does not let abort: after a crash it would hang, using a
// whole core, and never be restarted. So it exits instead.
if (Environment.ProcessId == 1)
{
    AppDomain.CurrentDomain.UnhandledException += (_, crash) =>
    {
        Console.Error.WriteLine($"Unhandled exception. {crash.ExceptionObject}");
        Environment.Exit(1);
    };
}

// "migrate" applies the pending migrations and exits. In production a job runs it before each version (ADR-0021).
var onlyMigrates = args is ["migrate"];

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Askesis")
    ?? throw new InvalidOperationException("Set the connection string ConnectionStrings:Askesis.");
var userTimeZone = builder.Configuration["User:TimeZone"]
    ?? throw new InvalidOperationException("Set User:TimeZone to an IANA time zone, such as America/Sao_Paulo.");

if (!onlyMigrates)
{
    builder.AddPocketIdAccess();
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(TimeZoneInfo.FindSystemTimeZoneById(userTimeZone));
builder.Services.AddOpenApi(options =>
{
    // .NET writes enums without a type, and the Swift client then gets an untyped value.
    options.AddSchemaTransformer((schema, _, _) =>
    {
        if (schema.Enum is { Count: > 0 } && schema is OpenApiSchema concrete)
        {
            concrete.Type = JsonSchemaType.String;
        }

        return Task.CompletedTask;
    });
});
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();

// Bad requests get the same problem details in development as in production.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

// The JSON contract is strict: every field is required, and enums travel by name.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
    options.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
});

builder.Services
    .AddHealthDataModule(connectionString, builder.Configuration["Garmin:ApiKey"])
    .AddProsocheModule(connectionString)
    .AddReadinessModule()
    .AddDaimonModule();

var app = builder.Build();

if (onlyMigrates)
{
    await app.Services.MigrateDatabasesAsync(builder.Services);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// The Kubernetes probes call it from inside the cluster, without a token.
app.MapHealthChecks("/health").AllowAnonymous();
app.MapMe();
app.MapProsocheModule();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.MigrateDatabasesAsync(builder.Services);
}

await app.RunAsync();
