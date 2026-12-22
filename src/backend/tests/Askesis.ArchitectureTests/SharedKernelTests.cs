using Askesis.SharedKernel;

namespace Askesis.ArchitectureTests;

/// <summary>The SharedKernel stays minimal (ADR-0013). Each failure message says how to fix the code.</summary>
public class SharedKernelTests
{
    private static readonly Type[] Allowed =
    [
        typeof(IDomainEvent),
        typeof(IDomainEventDispatcher),
        typeof(IDomainEventHandler<>),
        typeof(LocalDay),
    ];

    [Fact]
    public void SharedKernel_uses_no_module()
    {
        string[] forbidden = [.. Solution.Modules.Select(module => module.Namespace), Solution.HostNamespace];

        var offenders = ModuleBoundaryTests.TypesUsing(Solution.SharedKernel, forbidden);

        Assert.True(offenders.Length == 0, $"""
            The SharedKernel may not use any module or the host, but these types do:
              {string.Join("\n  ", offenders)}
            To fix it, move each type into the module it uses, then remove the project reference (ADR-0013).
            """);
    }

    [Fact]
    public void SharedKernel_holds_only_the_agreed_types()
    {
        var offenders = Solution.SharedKernel.GetTypes()
            .Where(type => type.Namespace?.StartsWith("Askesis.", StringComparison.Ordinal) == true && !type.IsNested)
            .Except(Allowed)
            .Select(type => type.FullName)
            .ToArray();

        Assert.True(offenders.Length == 0, $"""
            The SharedKernel holds only the domain event interfaces and LocalDay, but it also has:
              {string.Join("\n  ", offenders)}
            To fix it, move each type into the module that owns the concept. If several modules need it,
            the owner exposes it as a DTO. A new shared type needs an ADR (ADR-0013).
            """);
    }
}
