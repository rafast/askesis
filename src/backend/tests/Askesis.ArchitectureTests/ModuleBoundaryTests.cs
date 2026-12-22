using System.Reflection;
using NetArchTest.Rules;

namespace Askesis.ArchitectureTests;

/// <summary>The module boundaries of ADR-0013. Each failure message says how to fix the code.</summary>
public class ModuleBoundaryTests
{
    public static TheoryData<string> ModuleNames => Solution.ModuleNames;

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_uses_only_the_modules_it_may(string moduleName)
    {
        var module = Solution.Module(moduleName);
        var forbidden = Solution.Modules
            .Where(other => other != module && !module.MayUse.Contains(other.Name))
            .Select(other => other.Namespace)
            .Append(Solution.HostNamespace)
            .ToArray();

        var offenders = TypesUsing(module.Assembly, forbidden);

        Assert.True(offenders.Length == 0, $"""
            {module.Name} may use {Describe(module.MayUse)}, but these types use another module or the host:
              {string.Join("\n  ", offenders)}
            Dependencies flow HealthData and Prosoche -> Readiness -> Daimon. To fix it:
              - to react to something that happens in {module.Name}, let the other module handle a domain event {module.Name} publishes;
              - to use its data, move the code to a module allowed to depend on both.
            Then remove the project reference. The rule itself changes only through a new ADR (ADR-0013).
            """);
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_exposes_only_its_public_interface(string moduleName)
    {
        var module = Solution.Module(moduleName);

        var offenders = module.Assembly.GetExportedTypes()
            .Where(type => !IsPublicSurface(type, module))
            .Select(type => type.FullName)
            .ToArray();

        Assert.True(offenders.Length == 0, $"""
            {module.Name} exposes types that are not part of its public interface:
              {string.Join("\n  ", offenders)}
            To fix it, make each type internal. If another module needs the data, return it from
            I{module.Name}Module as a DTO: a sealed record, a readonly record struct or an enum,
            in the {module.Namespace} namespace.
            Only I{module.Name}Module, {module.Name}ModuleExtensions, DTOs and domain events are public (ADR-0013).
            """);
    }

    [Fact]
    public void Every_module_is_covered_by_these_rules()
    {
        var known = Solution.Modules.Select(module => module.Namespace)
            .Append(Solution.SharedKernel.GetName().Name)
            .Append(Solution.HostNamespace)
            .Append(typeof(ModuleBoundaryTests).Assembly.GetName().Name);

        var unknown = Directory.GetFiles(AppContext.BaseDirectory, "Askesis.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .Except(known)
            .ToArray();

        Assert.True(unknown.Length == 0, $"""
            These projects have no boundary rules: {string.Join(", ", unknown)}.
            To fix it, move the code into an existing module. A new module needs an ADR first;
            then add it to Solution.Modules with the modules it may use.
            """);
    }

    internal static string[] TypesUsing(Assembly assembly, string[] namespaces) =>
        [.. (Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(namespaces)
            .GetResult()
            .FailingTypes ?? [])
            .Select(type => type.FullName ?? type.Name)];

    private static bool IsPublicSurface(Type type, Module module) =>
        type.Namespace == module.Namespace
        && (type.Name == $"I{module.Name}Module"
            || type.Name == $"{module.Name}ModuleExtensions"
            || type.IsEnum
            || IsDto(type));

    /// <summary>A sealed record or a record struct. The compiler gives both a PrintMembers method.</summary>
    private static bool IsDto(Type type) =>
        type.IsSealed
        && type.GetMethod("PrintMembers", BindingFlags.Instance | BindingFlags.NonPublic) is not null;

    private static string Describe(string[] moduleNames) =>
        moduleNames.Length == 0 ? "no other module" : $"only {string.Join(", ", moduleNames)}";
}
