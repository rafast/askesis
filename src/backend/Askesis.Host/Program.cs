using Askesis.Daimon;
using Askesis.HealthData;
using Askesis.Prosoche;
using Askesis.Readiness;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

builder.Services
    .AddHealthDataModule()
    .AddProsocheModule()
    .AddReadinessModule()
    .AddDaimonModule();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealthChecks("/health");

await app.RunAsync();
