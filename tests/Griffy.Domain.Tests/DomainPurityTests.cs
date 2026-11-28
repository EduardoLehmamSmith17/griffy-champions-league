using Shouldly;

namespace Griffy.Domain.Tests;

public sealed class DomainPurityTests
{
    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        var references = typeof(DomainAssembly).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        references.ShouldAllBe(name => name == "System.Runtime" || name.StartsWith("System.", StringComparison.Ordinal));
    }
}
