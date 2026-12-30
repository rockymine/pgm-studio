using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>A map's own recipe in the place of a standard piece.</summary>
/// <param name="Recipe">Its blocks, the piece's own point at 0, 0, 0.</param>
/// <param name="Paint">The paint laid on it, its team tint in <paramref name="Colour"/>.</param>
/// <param name="Colour">The wool colour the standard form takes, as a block's data.</param>
public sealed record StatedForm(BlocksRecipe Recipe, IReadOnlyList<PaintRuleJson> Paint, int Colour)
{
    /// <summary>The stamp: the courses up to <paramref name="top"/> as the part <paramref name="name"/>, the rest as its body.</summary>
    public Stamp Build(string name, int top = int.MaxValue)
    {
        var laid = StatedRecipe.Laid(Recipe.Blocks).ToList();
        var over = laid.Where(block => block.Y > top).ToList();
        return new([StatedRecipe.Part(name, laid.Where(block => block.Y <= top)), .. over.Count > 0 ? [StatedRecipe.Part(StampParts.Body, over)] : Array.Empty<StampPart>()]);
    }
}
