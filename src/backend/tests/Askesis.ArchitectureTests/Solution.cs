using System.Reflection;
using Askesis.Daimon;
using Askesis.HealthData;
using Askesis.Prosoche;
using Askesis.Readiness;
using Askesis.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Askesis.ArchitectureTests;

/// <summary>A module, the modules it may use (ADR-0013) and the database schema it owns (ADR-0014).</summary>
internal sealed record Module(
    string Name, Assembly Assembly, string[] MayUse, string Schema, Action<IServiceCollection> Register)
{
    public string Namespace => $"Askesis.{Name}";
}

internal static class Solution
{
    public const string HostNamespace = "Askesis.Host";

    public static readonly Assembly SharedKernel = typeof(LocalDay).Assembly;

    /// <summary>The tests read the EF Core models and never connect.</summary>
    private const string UnusedDatabase = "Host=unused";

    public static readonly Module[] Modules =
    [
        new("HealthData", typeof(IHealthDataModule).Assembly, [], "health_data",
            services => services.AddHealthDataModule(UnusedDatabase, garminApiKey: null)),
        new("Prosoche", typeof(IProsocheModule).Assembly, [], "prosoche",
            services => services.AddProsocheModule(UnusedDatabase)),
        new("Readiness", typeof(IReadinessModule).Assembly, ["HealthData", "Prosoche"], "readiness",
            services => services.AddReadinessModule()),
        new("Daimon", typeof(IDaimonModule).Assembly, ["HealthData", "Prosoche", "Readiness"], "daimon",
            services => services.AddDaimonModule()),
    ];

    public static TheoryData<string> ModuleNames => [.. Modules.Select(module => module.Name)];

    public static Module Module(string name) => Modules.Single(module => module.Name == name);
}
