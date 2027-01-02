using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>A map's own recipe in the place of a standard piece.</summary>
/// <param name="Recipe">Its blocks, the piece's own point at 0, 0, 0.</param>
/// <param name="Paint">The paint laid on it, its team tint in <paramref name="Colour"/>.</param>
/// <param name="Colour">The wool colour the standard form takes, as a block's data.</param>
public sealed record StatedForm(BlocksRecipe Recipe, IReadOnlyList<PaintRuleJson> Paint, int Colour)
{
    /// <summary>The courses up to <paramref name="top"/> as <paramref name="name"/>, the rest as a body laid into air.</summary>
    /// <param name="name">The part's name.</param>
    /// <param name="top">The last course of that part.</param>
    /// <param name="fromGround">Whether the lowest block moves to course 0.</param>
    public Stamp Build(string name, int top = int.MaxValue, bool fromGround = false)
    {
        var laid = StatedRecipe.Laid(Recipe.Blocks).ToList();
        var contents = Recipe.Parts.SelectMany(part => part.Contents ?? []).ToList();
        var stands = Recipe.Parts.SelectMany(part => part.Stands ?? []).ToList();
        if (fromGround && laid.Count > 0 && laid.Min(block => block.Y) is var low)
        {
            laid = [.. laid.Select(block => block with { Y = block.Y - low })];
            contents = [.. contents.Select(held => held.Place is { } at ? held with { At = [at.X, at.Y - low, at.Z] } : held)];
            stands = [.. stands.Select(stand => stand.At is [var x, var y, var z] ? stand with { At = [x, y - low, z] } : stand)];
        }
        var over = laid.Where(block => block.Y > top).ToList();
        return new([
            StatedRecipe.Part(name, laid.Where(block => block.Y <= top), contents, stands),
            .. over.Count > 0 ? [StatedRecipe.Part(StampParts.Body, over, contents) with { Masks = Placer.Into(Writes.Yield) }] : Array.Empty<StampPart>(),
        ]);
    }
}
