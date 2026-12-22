using System.Reflection;
using Askesis.Daimon;
using Askesis.HealthData;
using Askesis.Prosoche;
using Askesis.Readiness;
using Askesis.SharedKernel;

namespace Askesis.ArchitectureTests;

/// <summary>A module and the modules it may use (ADR-0013).</summary>
internal sealed record Module(string Name, Assembly Assembly, string[] MayUse)
{
    public string Namespace => $"Askesis.{Name}";
}

internal static class Solution
{
    public const string HostNamespace = "Askesis.Host";

    public static readonly Assembly SharedKernel = typeof(LocalDay).Assembly;

    public static readonly Module[] Modules =
    [
        new("HealthData", typeof(IHealthDataModule).Assembly, []),
        new("Prosoche", typeof(IProsocheModule).Assembly, []),
        new("Readiness", typeof(IReadinessModule).Assembly, ["HealthData", "Prosoche"]),
        new("Daimon", typeof(IDaimonModule).Assembly, ["HealthData", "Prosoche", "Readiness"]),
    ];

    public static TheoryData<string> ModuleNames => [.. Modules.Select(module => module.Name)];

    public static Module Module(string name) => Modules.Single(module => module.Name == name);
}
