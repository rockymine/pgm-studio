using PgmStudio.Build.Place;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>Lays the paint rules that lay into the air, and leaves out what Minecraft drops.</summary>
public static class Growing
{
    private const double MostDropped = 0.1;

    /// <summary>Lays the rules one after the other, each seeing what the ones before it laid.</summary>
    /// <param name="site">The site, everything else standing.</param>
    /// <param name="pieces">What each rule lays on each image.</param>
    public static void Rules(BuildSite site, IReadOnlyList<Piece> pieces)
    {
        var ground = RuledGround.Of(site, 1);
        foreach (var rule in ((PaintRules)pieces[0].Settings!).Rules)
            foreach (var column in Lay(site, rule, ground.Laid(rule), pieces)) ground.Changed(column);
    }

    private static HashSet<Column> Lay(BuildSite site, PaintRule rule, ILookup<int, LaidBlock> wanted, IReadOnlyList<Piece> pieces)
    {
        Func<Column, int?, string?> none = (_, _) => null;
        var lines = site.Terrain.SurfaceTop.Count == 0 ? (Bars: none, Warns: none) : site.Barred(PieceKinds.Flora, rule.Id, site.Terrain.SurfaceTop);
        wanted = wanted.SelectMany(image => image.Where(block => !site.Log.HeldInside(rule.PieceOn(image.Key), null, block.X, block.Y, block.Z)).Select(block => (image.Key, block)))
            .ToLookup(entry => entry.Key, entry => entry.block);
        var all = wanted.SelectMany(image => image).ToDictionary(block => new BlockPlace(block.X, block.Y, block.Z));
        var barred = new List<(string Line, BlockPlace At)>();
        var warned = new List<(string Line, BlockPlace At)>();
        var dropped = new List<BlockPlace>();
        var changed = new HashSet<Column>();
        var laying = new Laying(site.World);
        foreach (var image in wanted)
        {
            var covered = new HashSet<Column>();
            var piece = rule.PieceOn(image.Key);
            foreach (var block in image.Where(block => block.Id != Blocks.Air))
            {
                var (cell, at) = (new Column(block.X, block.Z), new BlockPlace(block.X, block.Y, block.Z));
                if (lines.Bars(cell, block.Y) is { } line) { barred.Add((line, at)); continue; }
                if (!Stands(site.World, block, all, site.Around.SampleOf)) { dropped.Add(at); continue; }
                if (lines.Warns(cell, block.Y) is { } said) warned.Add((said, at));
                laying.Set(piece, block.X, block.Y, block.Z, block.Id, block.Data);
                if (block.Id == Blocks.DoublePlant) laying.Set(piece, block.X, block.Y + 1, block.Z, block.Id, PlantPalette.DoublePlantUpper);
                covered.Add(cell);
            }
            if (covered.Count > 0) site.Placed.Cover(pieces.First(stated => stated.Id == piece), [.. covered]);
            changed.UnionWith(covered);
        }
        laying.Lay(site.Log, BuildOperations.Overlay);
        if (all.Count == 0)
            site.Placed.Answers.Add(new Finding(SketchRules.DrawsNothing, $"paint rule '{rule.Id}' lays nothing: its masks hold at no block of air beside another block and outside a house", Severity: null, Subjects: [rule.Id]));
        if (changed.Count == 0 && barred.Count > 0) site.Placed.Answers.Add(Kept(rule.Id, barred));
        if (dropped.Count > 0) site.Placed.Answers.Add(Dropped(rule.Id, dropped, all.Count - barred.Count));
        site.Placed.Answers.AddRange(warned.GroupBy(place => place.Line).Select(places => Warned(rule.Id, places.Key, [.. places.Select(place => place.At)])));
        return changed;
    }

    private static Finding Kept(string rule, IReadOnlyList<(string Line, BlockPlace At)> barred)
    {
        var most = barred.GroupBy(place => place.Line).MaxBy(places => places.Count())!;
        return new Finding(DressingRules.PlacementLine,
            $"paint rule '{rule}' lays nothing: '{most.Key}' keeps {Wording.Count(most.Count(), "block")} away, first at {most.First().At}",
            Severity.Complaint, Subjects: [rule]) { Name = most.Key };
    }

    private static Finding Warned(string rule, string line, IReadOnlyList<BlockPlace> places) =>
        new(DressingRules.PlacementLine, $"paint rule '{rule}' grows {Wording.Count(places.Count, "block")} where '{line}' does not hold, first at {places[0]}",
            Severity.Complaint, Subjects: [rule]) { Name = line };

    private static Finding Dropped(string rule, IReadOnlyList<BlockPlace> dropped, int wanted) =>
        new(DressingRules.PlantStands,
            $"paint rule '{rule}' leaves out {dropped.Count} of {Wording.Count(wanted, "block")} that Minecraft would drop, first at {dropped[0]}",
            dropped.Count > MostDropped * wanted ? Severity.Complaint : null, Field: "paint", Subjects: [rule]) { Blocks = FoundBlocks.Of([.. dropped.Select(at => (at.X, at.Y, at.Z))]) };

    /// <summary>Whether a block stays where a rule wants it, by what Minecraft asks of a plant.</summary>
    /// <param name="world">The world before the rule is laid.</param>
    /// <param name="block">The block, for a double plant its lower half.</param>
    /// <param name="wanted">Every block the rule wants.</param>
    /// <param name="sampleOf">The column whose noise a column shares.</param>
    public static bool Stands(IBlockSource world, LaidBlock block, IReadOnlyDictionary<BlockPlace, LaidBlock> wanted, Func<int, int, Column> sampleOf)
    {
        var (x, y, z) = (block.X, block.Y, block.Z);
        var below = BlockRead.Of(world, x, y - 1, z);
        var soil = PlantPalette.SoilOf(below.Id);
        return block.Id switch
        {
            Blocks.DoublePlant => soil is Soil.Fertile && block.Data < PlantPalette.DoublePlantUpper && y + 1 < VoxelWorld.MaxHeight
                && BlockRead.Of(world, x, y + 1, z).IsAir,
            Blocks.TallGrass or Blocks.Flower or Blocks.Dandelion or Blocks.Sapling => soil is Soil.Fertile,
            Blocks.DeadBush => soil is Soil.Sand or Soil.Clay || below.Id == Blocks.Dirt,
            Blocks.LilyPad => soil is Soil.Water && below.Block.Data == 0,
            Blocks.Wheat or Blocks.Carrots or Blocks.Potatoes or Blocks.PumpkinStem or Blocks.MelonStem => soil is Soil.Farmland,
            Blocks.NetherWart => below.Id == Blocks.SoulSand,
            Blocks.BrownMushroom or Blocks.RedMushroom => soil is Soil.Mycelium || (below.Id == Blocks.Dirt && below.Block.Data == PlantPalette.PodzolData)
                || (below.Is(BlockTag.Full) && Cover.Above(world, x, y, z, over => !Blocks.Smothers(over.Id)).Until is not null),
            Blocks.SugarCane => below.Id == Blocks.SugarCane
                || (soil is Soil.Fertile or Soil.Sand && Beside(y - 1).Any(beside => PlantPalette.SoilOf(beside.Id) is Soil.Water)),
            Blocks.Cactus => below.Id is Blocks.Sand or Blocks.Cactus && Beside(y).All(beside => beside.IsAir || (beside.Is(BlockTag.Growing | BlockTag.Liquid) && beside.Id != Blocks.Cactus))
                && !new Column(x, z).Beside().Any(YieldsTo),
            Blocks.SnowLayer => BlockGroups.Named(BlockGroups.CarriesSnow)!.Holds(below.Id, below.Block.Data),
            Blocks.Carpet => !below.IsAir,
            _ => true,
        };

        IEnumerable<BlockRead> Beside(int course) => new Column(x, z).Beside().Select(side => BlockRead.Of(world, side.X, course, side.Z));

        bool YieldsTo(Column side) => wanted.TryGetValue(new(side.X, y, side.Z), out var other) && other.Id == Blocks.Cactus
            && Draw(sampleOf(x, z)) >= Draw(sampleOf(side.X, side.Z));

        static double Draw(Column sample) => PatternNoise.Unit(sample.X, sample.Z, 1);
    }
}
