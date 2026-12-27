using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Boulders;

/// <summary>Builds boulders.</summary>
public static class BoulderRecipe
{
    /// <summary>The rock round its anchor on ground of the stated rise, with the bed that takes the ground's place.</summary>
    public static Stamp Build(BoulderSettings boulder)
    {
        var body = BoulderShapes.Body(boulder.Style, boulder.Seed, boulder.Rise);
        var solid = body.Select(block => new BlockPlace(block.X, block.Y, block.Z)).ToHashSet();
        LaidBlock Cut(BlockPlace at)
        {
            var depth = 0;
            while (solid.Contains(at with { Y = at.Y + depth + 1 })) depth++;
            var (id, data) = boulder.Style.Rock.Resolve(new BucketContext(at.X, at.Y, at.Z, TerrainBucket.Surface, depth));
            return new LaidBlock(at.X, at.Y, at.Z, id, data);
        }
        var lowest = body.Select(block => block.Y).DefaultIfEmpty().Min();
        StampPart Part(string name, bool bedded, bool foot) =>
            new(name, [.. body.Where(block => block.Buried == bedded && block.Y == lowest == foot).Select(block => Cut((block.X, block.Y, block.Z)))]) { Masks = bedded ? [new UnheldMask()] : [] };
        StampPart[] parts = [Part(StampParts.Foot, lowest < 0, foot: true), Part(StampParts.Bed, bedded: true, foot: false), Part(StampParts.Rock, bedded: false, foot: false)];
        return new Stamp([.. parts.Where(part => part.Blocks.Count > 0)]);
    }
}
