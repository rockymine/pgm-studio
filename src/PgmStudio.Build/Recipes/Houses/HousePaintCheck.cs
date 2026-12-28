using System.Text.Json;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>What is wrong with a paint on the form it is laid over.</summary>
public static class HousePaintCheck
{
    private sealed record Coat(TerrainMaterial Material, string Field)
    {
        public (int Id, int Data)? Block => Material switch
        {
            SolidMaterial solid => (solid.Id, solid.Data),
            LaidLogMaterial laid => (laid.Id, laid.Data),
            _ => null,
        };

        public string Said => Block is { } block ? Blocks.CutFrom(block.Id, block.Data) : $"a pattern of kind {TerrainThemeParts.KindOf(Material)}";

        public bool IsPost => Material is SolidMaterial post && Blocks.Is(post.Id, BlockTag.Log);
    }

    /// <summary>Every fault of the rules by themselves, then of what they lay on this form.</summary>
    public static Findings Check(HouseStyle style, IReadOnlyList<PaintRuleJson>? paint)
    {
        var stated = HousePaintFields.Check(paint);
        if (paint is not { Count: > 0 } || stated.Refuses) return stated;
        var last = style.Storeys.Count - 1;
        var findings = new List<Finding>(stated);
        for (var level = 0; level <= last; level++)
        {
            var (storey, floor) = (style.Storeys[level], style.StoreyFloors[level]);
            var walls = Enumerable.Range(1, storey.Courses(level == last)).Select(course => On(paint, storey.IsHead(course) ? StampParts.Head : StampParts.Wall, floor + course)).ToList();
            var post = storey.Posts ? On(paint, StampParts.Post, floor + 1) : null;
            if (level == 0 && walls[0] is { Material: LaidLogMaterial } foot)
                findings.Add(Said(HouseStyleRules.LogAtTheFoot, $"the ground storey of the house has a laid log of {foot.Said} as its first course", foot));
            if (post is { IsPost: true } && walls.FirstOrDefault(wall => ChecksIn(wall.Material, post.Block!.Value)) is { } checkered)
                findings.Add(Said(HouseStyleRules.CheckerInPostWood, $"storey {level} of the house has a wall checkered in {post.Said} log, the same log as its corner posts", checkered));
            if (style.Beams > 0 && level < last) findings.AddRange(Beams(level, On(paint, StampParts.Beam, floor + walls.Count), post, walls[^1]));
            if (level > 0 && On(paint, StampParts.Floor, floor) is { Block.Id: Blocks.Air } bare)
                findings.Add(Said(HouseStyleRules.FloorlessStorey, $"storey {level} of the house has air for its floor", bare));
            findings.AddRange(new[] { StampParts.Floor, StampParts.Border, StampParts.Inlay }.Select(part => On(paint, part, floor))
                .Where(coat => Materials.Within(coat.Material).Any(IsDirtAndCobble)).DistinctBy(coat => coat.Field)
                .Select(coat => Said(HouseStyleRules.DirtAndCobbleFloor, $"the floor of storey {level} of the house is a checker of a dirt block and cobblestone", coat)));
        }
        if (style.Roof.Form is not (RoofForm.Hip or RoofForm.Flat)
            && On(paint, StampParts.Gable, style.WallCourses + 1) is { Block: { } face } gable && On(paint, StampParts.Verge, style.WallCourses + 1).Block == face)
            findings.Add(Said(HouseStyleRules.GableAsVerge, $"the gable of the house is {gable.Said}, the same block as its verge", gable));
        return findings;
    }

    private static IEnumerable<Finding> Beams(int level, Coat beam, Coat? post, Coat seam)
    {
        if (seam.Material is not LaidLogMaterial)
            yield return Said(HouseStyleRules.BeamsWithoutTimber, $"storey {level} of the house has beam ends of {beam.Said} on a top course that is {seam.Said}, not a laid log", seam);
        if (post is { IsPost: false })
            yield return Said(HouseStyleRules.BeamsWithoutPosts, $"storey {level} of the house has beam ends of {beam.Said} on corners that are {post.Said}, not log posts", post);
        foreach (var timber in new[] { post is { IsPost: true } ? post : null, seam.Material is LaidLogMaterial ? seam : null }.OfType<Coat>().Where(timber => timber.Said != beam.Said))
            yield return Said(HouseStyleRules.PartMaterial, $"the beams of the house are {beam.Said} and storey {level} has a frame of {timber.Said}, a different material", timber);
    }

    private static Finding Said(string rule, string message, Coat coat) => new(rule, message, Severity.Complaint, Field: coat.Field);

    private static Coat On(IReadOnlyList<PaintRuleJson> paint, string part, int course)
    {
        foreach (var (at, rule) in paint.Index().Reverse())
            if (!rule.Off && rule.Material is { } material && (rule.Masks ?? []).OfType<MaskJson>().All(mask => Holds(mask, part, course)))
                if (AtCourse(TerrainThemeJson.DeserializeMaterial(material.GetRawText()), course) is { } laid) return new Coat(laid, $"paint[{at}].material");
        var oak = part is StampParts.Post or StampParts.Beam ? HouseOak.Post : HouseOak.Plank;
        return new Coat(new SolidMaterial(oak.Id, oak.Data), "paint");
    }

    private static TerrainMaterial? AtCourse(TerrainMaterial? material, int course) =>
        material is BandedMaterial { Axis: BandAxis.Height, Follow: 0, Dip: null, Fold: 0, Stack: { } stack } banded
            ? AtCourse(course < banded.From && stack.Ending != BandEnding.Cycle ? banded.Beyond : stack.At(course - banded.From).Material ?? banded.Beyond, course)
            : material;

    private static bool Holds(MaskJson mask, string part, int course) => mask switch
    {
        { Kind: MaskKinds.Height } => course >= (mask.From ?? course) && course <= (mask.To ?? course),
        { Kind: MaskKinds.Blocks, Parts: { } parts, Blocks: null, Groups: null } => parts.Contains(part) != mask.Not,
        _ => false,
    };

    private static bool ChecksIn(TerrainMaterial material, (int Id, int Data) post)
    {
        bool IsPostLog(TerrainMaterial square) => square.Block() is { } block
            && block.Id == post.Id && Blocks.KindOf(block.Id, block.Data) == Blocks.KindOf(post.Id, post.Data);
        return Materials.Within(material).Any(inner => inner is LogCheckerMaterial logs ? IsPostLog(new SolidMaterial(logs.Id, logs.Data))
            : inner is CheckerMaterial checker && (IsPostLog(checker.Even) || IsPostLog(checker.Odd)));
    }

    private static bool IsDirtAndCobble(TerrainMaterial material)
    {
        static bool Dirt(TerrainMaterial square) => square.Block() is { } block && (block.Id == Blocks.Dirt || Blocks.Is(block.Id, BlockTag.Surfacing));
        static bool Cobble(TerrainMaterial square) => square.Block() is { Id: Blocks.Cobblestone or Blocks.MossyCobblestone };
        return material is CheckerMaterial checker && ((Dirt(checker.Even) && Cobble(checker.Odd)) || (Cobble(checker.Even) && Dirt(checker.Odd)));
    }
}
