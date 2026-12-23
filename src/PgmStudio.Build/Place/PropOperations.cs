using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.PropAnswers;

namespace PgmStudio.Build;

/// <summary>Places the props that stand at one point: chests, boulders, schematics and clouds.</summary>
public static class PropOperations
{
    // Minecraft 1.8: the data of white and of light grey stained glass.
    private const int WhiteGlass = 0, LightGreyGlass = 8;

    /// <summary>Places a boulder and its copies whole, on the bed of any water it stands in.</summary>
    public static void Boulder(DressingSite site, PropCopies<BoulderProp> copies)
    {
        var boulder = copies.Prop;
        if (!Lies(site, boulder)) return;
        var ground = site.Context.GroundFor(boulder);
        var body = BoulderShapes.Body(boulder.Style, boulder.Seed, SurfaceGradient.Rise(ground, boulder.X, boulder.Z));
        var blocks = Settled(new Laying(site.World), ground, copies.Pieces[0].Placement.Frame, BoulderBlocks(body, boulder));
        var placed = PropSeating.Seat(site, copies, blocks, wades: true, whole: true);
        site.Place(copies, placed);
        site.Stamps.AddRange((placed.Stamps ?? []).Select((stamp, copy) => new PropStamp(copies.Id.At(copy), stamp)));
    }

    /// <summary>Places a schematic and its copies.</summary>
    public static void Schematic(DressingSite site, PropCopies<SchematicProp> copies)
    {
        var placed = PropSeating.Seat(site, copies, TreeBodies.Copied(copies.Prop.Style.BodyCells));
        site.Place(copies, placed);
        if (placed.Count > 0) Credit(site.SchematicBuilders, copies.Prop.Style.Builder);
    }

    /// <summary>Adds the name of a builder once.</summary>
    public static void Credit(List<string> builders, string? builder)
    {
        if (builder?.Trim() is { Length: > 0 } named && !builders.Contains(named, StringComparer.OrdinalIgnoreCase)) builders.Add(named);
    }

    /// <summary>Places a chest and its copies with their items, on the ground or at the course it states.</summary>
    public static void Chest(DressingSite site, PropCopies<ChestProp> copies)
    {
        var chest = copies.Prop;
        List<PropBlock> block = [new(0, 0, 0, Blocks.Chest, BlockGeometry.Fronting(Side.North), Buried: false)];
        if (chest.Course is { } stated)
        {
            site.Place(copies, ChestAt(site, copies, block, stated));
            return;
        }

        var ground = site.Context.GroundFor(chest);
        var placed = PropSeating.Seat(site, copies, block);
        foreach (var (piece, cells) in copies.Pieces.Zip(placed.Cells))
            foreach (var (x, z) in cells)
                if (ground.TryGetValue((x, z), out var top) && site.World.GetBlock(x, top, z).Id == Blocks.Chest)
                    Placer.Lay(site.World, site.Log, ChestRecipes.Chest(chest.Items),
                        new Placement(new Frame((x, z), (BlockGeometry.Front(site.World.GetBlock(x, top, z).Data) ?? Side.North).NorthOnto()), new Height.Absolute(top)), piece.Id);
        site.Place(copies, placed);
    }

    /// <summary>Places a cloud and its copies in the air.</summary>
    public static void Cloud(DressingSite site, PropCopies<CloudProp> copies)
    {
        var (world, cloud) = (site.World, copies.Prop);
        var floor = cloud.Course ?? 0;
        var clouds = PropSeating.Turned(copies, CloudBlocks(CloudShapes.Of(cloud.Form, cloud.Reach, cloud.Seed), cloud.Seed))
            .Select(copy => new SeatedCopy(copy.Anchor, copy.Body, floor)).ToList();
        var own = clouds.SelectMany(copy => copy.Body.Select(copy.At)).Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        if (own.Where(at => at.Y < VoxelWorld.MaxHeight && world.GetBlock(at.X, at.Y, at.Z).Id != Blocks.Air)
                .OrderBy(at => at.Y).ThenBy(at => at.X).ThenBy(at => at.Z).Select(at => ((int X, int Y, int Z)?)at).FirstOrDefault() is { } taken
            && TurnsAway(Declined(DressingRules.PropCut, cloud.Id, PieceKinds.Cloud,
                $"has a block at ({taken.X}, {taken.Y}, {taken.Z}), inside {world.GetBlock(taken.X, taken.Y, taken.Z).Id} already standing") with { Blocks = FoundBlocks.Of([taken]) },
                site.Answers, out var decline))
        {
            site.Answers.Add(decline!);
            return;
        }

        var covered = new List<List<(int X, int Z)>>(clouds.Count);
        var written = new HashSet<(int X, int Y, int Z)>();
        var laying = new Laying(world);
        foreach (var (piece, copy) in copies.Pieces.Zip(clouds))
        {
            var cells = new HashSet<(int X, int Z)>();
            foreach (var (part, block) in copy.Body.Select(block => (block.Part, copy.At(block))).Where(set => set.Item2.Y < VoxelWorld.MaxHeight))
            {
                var at = (block.X, block.Y, block.Z);
                if (laying.GetBlock(block.X, block.Y, block.Z).Id != Blocks.Air && !written.Contains(at)) continue;
                laying.Set(piece.Id, block.X, block.Y, block.Z, block.Id, block.Data, part);
                written.Add(at);
                cells.Add((block.X, block.Z));
            }
            covered.Add([.. cells]);
        }
        laying.Lay(site.Log, BuildOperations.Place);
        site.Place(copies, new PlacedCopies(clouds.Count, covered));
    }

    private static bool Lies(DressingSite site, BoulderProp boulder)
    {
        var named = boulder.Id.Length > 0 ? boulder.Id : $"boulder@{boulder.X},{boulder.Z}";
        var at = ColumnRect.FromSize(boulder.X, boulder.Z, 1, 1);
        if (StatedCheck.Declines(SlopeCriteria.BoulderOffTheFace, new StatedRect(LayoutRoles.BoulderSite, at, Name: named), site.Context.GroundFor(boulder)) is { } steep)
        {
            if (!TurnsAway(steep, site.Answers, out var decline)) return true;
            site.Answers.Add(decline!);
            return false;
        }
        if (site.Context.Incline(boulder, boulder.X, boulder.Z) is { } incline && incline.Degrees >= incline.Cliff)
            site.Answers.Add(new Finding(DressingRules.BoulderOnAFace,
                $"boulder '{named}' stands at ({boulder.X}, {boulder.Z}) on ground inclined "
                + $"{incline.Degrees} degrees, at least the {incline.Cliff} degrees its palette paints as a face",
                Severity.Complaint, Field: "dressing.props", Subjects: [named]));
        return true;
    }

    private static List<PropBlock> Settled(Laying world, IReadOnlyDictionary<(int X, int Z), int> ground, Frame boulder, List<PropBlock> blocks)
    {
        if (blocks.Count == 0 || !ground.TryGetValue(boulder.Origin, out var anchorTop)) return blocks;
        var restsAt = blocks.Min(block => block.Y);
        var beds = blocks.Where(block => block.Y == restsAt).Select(block => boulder.ToMap((block.X, block.Z)))
            .Where(column => ground.ContainsKey(column))
            .Select(column => StandingWater.BedUnder(world, column.X, ground[column], column.Z)).ToList();
        if (beds.Count == 0) return blocks;
        var shift = StandingWater.BedUnder(world, boulder.Origin.X, anchorTop, boulder.Origin.Z) - beds.Min();
        return shift == 0 ? blocks : [.. blocks.Select(block => block with { Y = block.Y + shift })];
    }

    private static List<PropBlock> BoulderBlocks(List<(int X, int Y, int Z, bool Buried)> body, BoulderProp boulder)
    {
        var solid = body.Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        return [.. body.Select(block =>
        {
            var (x, y, z, buried) = block;
            var depth = 0;
            while (solid.Contains((x, y + depth + 1, z))) depth++;
            var (id, data) = boulder.Style.Rock.Resolve(new BucketContext(x, y, z, TerrainBucket.Surface, depth));
            return new PropBlock(x, y, z, id, data, buried);
        })];
    }

    private static PlacedCopies ChestAt(DressingSite site, PropCopies<ChestProp> copies, List<PropBlock> block, int course)
    {
        var (world, id) = (site.World, copies.Prop.Id);
        var chests = PropSeating.Turned(copies, block).ToList();
        foreach (var ((x, z), _) in chests)
        {
            var (rule, why) = world.GetBlock(x, course, z).Id is var there and not Blocks.Air
                    ? (DressingRules.GroundTaken, $", where {there} already stands")
                : world.GetBlock(x, course - 1, z).Id == Blocks.Air ? (DressingRules.NoGround, " with nothing under it") : ("", "");
            if (rule.Length == 0) continue;
            site.Answers.Add(Declined(rule, id, PieceKinds.Chest, $"is stated at ({x}, {course}, {z}){why}") with { Blocks = FoundBlocks.Of([(x, course, z)]) });
            return PlacedCopies.None;
        }

        var claims = site.Claims(copies);
        foreach (var (piece, ((x, z), turned)) in copies.Pieces.Zip(chests))
        {
            Placer.Lay(world, site.Log, ChestRecipes.Chest(copies.Prop.Items),
                new Placement(new Frame((x, z), (BlockGeometry.Front(turned[0].Data) ?? Side.North).NorthOnto()), new Height.Absolute(course)), piece.Id);
            claims.Claim(x, z);
        }
        return new PlacedCopies(chests.Count, [.. chests.Select(chest => new List<(int X, int Z)> { chest.Anchor })]);
    }

    private static List<PropBlock> CloudBlocks(IReadOnlyList<Ellipsoid> lobes, uint seed)
    {
        var blocks = Blob.Blocks(lobes, seed);
        var filled = blocks.Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        return [.. blocks.Select(block =>
        {
            var (id, data) = !filled.Contains((block.X, block.Y - 1, block.Z)) ? (Blocks.StainedGlass, LightGreyGlass)
                : block.OnRim ? (Blocks.Glass, 0)
                : (Blocks.StainedGlass, WhiteGlass);
            return new PropBlock(block.X, block.Y, block.Z, id, data, Buried: false, $"{StampParts.Lobe}/{block.Lobe + 1}");
        })];
    }
}
