using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Painting;

/// <summary>Blocks that are all in a group, or all outside it.</summary>
/// <param name="Group">The group as a sentence names one block of it: "a log".</param>
/// <param name="Holds">Whether a block is in the group.</param>
/// <param name="Outside">Whether the field takes the blocks outside the group.</param>
public sealed record BlockOf(string Group, Func<(int Id, int Data), bool> Holds, bool Outside = false)
    : FieldTakes<IReadOnlyList<(int Id, int Data)>?>
{
    /// <summary>The blocks whose id carries a tag, or all others.</summary>
    public static BlockOf Tagged(string group, BlockTag tag, bool outside = false) =>
        new(group, block => Blocks.Is(block.Id, tag), outside);

    public override string Fault => FieldFaults.Unknown;

    public override string Spoken(IReadOnlyCollection<string> ids) => Outside ? $"a block that is not {Group}" : Group;

    public override FieldMiss? Miss(IReadOnlyList<(int Id, int Data)>? value, FieldRow row, IReadOnlyCollection<string> ids)
    {
        foreach (var block in value!)
            if (Holds(block) == Outside)
                return new(Blocks.Name(block.Id, block.Data),
                    $"has the {row.Noun} '{Blocks.Name(block.Id, block.Data)}', which is {(Outside ? "" : "not ")}{Group}");
        return null;
    }
}
