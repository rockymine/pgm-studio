using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Tests;

/// <summary>The project of fields stands on no other project of the studio.</summary>
public sealed class ReferencesTests
{
    [Test]
    public async Task Fields_references_no_project_of_the_studio()
    {
        var references = typeof(ValueNoise).Assembly.GetReferencedAssemblies().Select(assembly => assembly.Name);
        await Assert.That(references.Where(name => name!.StartsWith("PgmStudio", StringComparison.Ordinal))).IsEmpty();
    }
}
