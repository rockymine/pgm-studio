using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>The checked fields of a tree a library saves.</summary>
public static class TreeFields
{
    /// <summary>Where a copied tree was cut.</summary>
    public static FieldRow<TreeStyleSaveRequest> Cut { get; } =
        new FieldRow<TreeStyleSaveRequest, string?>("tree style", "cut", "cut record", DressingRules.UncutCopy, Severity.Refusal,
            new TextThat("a world the tree was cut from", world => world.Length > 0),
            tree => TreeForms.Canonical(tree.Form) == TreeForms.Copied ? [new("cut", tree.Cut?.World, $"copied tree '{tree.Name}'")] : [],
            MustState: true);
}
