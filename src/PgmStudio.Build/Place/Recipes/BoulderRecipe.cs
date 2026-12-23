using PgmStudio.Build.Dressing;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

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
        IReadOnlyList<LaidBlock> Of(bool bedded) => [.. body.Where(block => block.Buried == bedded).Select(block => Cut((block.X, block.Y, block.Z)))];
        return new Stamp([new StampPart(StampParts.Bed, Of(bedded: true)) { Masks = [new UnheldMask()] }, new StampPart(StampParts.Rock, Of(bedded: false))]);
    }
}
