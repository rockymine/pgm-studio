using PgmStudio.Build.Place;
using PgmStudio.Build.Solve;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Clouds;

/// <summary>Builds clouds of glass.</summary>
public static class CloudRecipe
{
    // Minecraft 1.8: the data of white and of light grey stained glass.
    private const int WhiteGlass = 0, LightGreyGlass = 8;

    /// <summary>The <see cref="Ellipsoid.Quadric"/> past which a block belongs to the outer layer.</summary>
    public const double OuterLayer = 0.72;

    /// <summary>The cloud over its flat base, single blocks of its top evened, each block under the lobe nearest to it.</summary>
    public static Stamp Build(CloudSettings cloud)
    {
        var body = Ellipsoid.Blocks(CloudShapes.Of(cloud.Form, cloud.Span, cloud.Seed)).ToLookup(block => new Column(block.X, block.Z));
        var courses = body.ToDictionary(column => column.Key, column => column.Aggregate(new CourseSet(), (set, block) => set.With(block.Y)));
        var evened = Levelling.OfSingleBlocks(courses.ToDictionary(column => column.Key, column => column.Value.Highest + 1), column => courses[column].IsRun);
        return Stamp.Of(courses.SelectMany(column =>
        {
            var highest = body[column.Key].MaxBy(block => block.Y);
            var filled = evened.TryGetValue(column.Key, out var top) ? CourseSet.Span(column.Value.Lowest, top - 1) : column.Value;
            return body[column.Key].Where(block => filled.Contains(block.Y))
                .Concat(filled.Except(column.Value).Courses().Select(y => highest with { Y = y }))
                .Select(block => Glass(block.Body, (block.X, block.Y, block.Z), under: filled.Contains(block.Y - 1), outer: block.Quadric > OuterLayer));
        }));
    }

    private static PartBlock Glass(int lobe, BlockPlace at, bool under, bool outer)
    {
        var (id, data) = !under ? (Blocks.StainedGlass, LightGreyGlass) : outer ? (Blocks.Glass, 0) : (Blocks.StainedGlass, WhiteGlass);
        return new PartBlock($"{StampParts.Lobe}/{lobe + 1}", new LaidBlock(at.X, at.Y, at.Z, id, data));
    }
}
