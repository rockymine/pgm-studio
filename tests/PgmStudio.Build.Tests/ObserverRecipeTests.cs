using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Geom;
using fNbt;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>
/// Observer stand: a 2×2 bedrock pad on the anchor's corner (world x/z ∈ [-1, 0] for anchor (0,0)), and on each
/// side asked for a 1×2 bedrock holder two rows out with its map-name and authors signs in the row between,
/// facing the pad. Floor y=90.
/// </summary>
public sealed class ObserverRecipeTests
{
    private static readonly Placement AtNinety = new(new Frame((0, 0)), new Height.Absolute(90));

    private static readonly Side[] FourSides = [Side.North, Side.South, Side.West, Side.East];

    [Test]
    public async Task A_pad_and_four_holders_with_eight_signs()
    {
        var w = new VoxelWorld();
        Placer.Place(w, new WorldProvenance(), ObserverRecipe.Build(ObserverRecipe.Default(FourSides, "Outback", ["alice", "bob"], ["ctw"])), AtNinety, RecordFixtures.Built);

        // The pad: the four cells round the anchor's corner.
        foreach (var (x, z) in new[] { (-1, -1), (0, -1), (-1, 0), (0, 0) })
            await Assert.That(w.GetBlock(x, 90, z)).IsEqualTo((Blocks.Bedrock, 0));
        await Assert.That(w.GetBlock(-3, 90, -3)).IsEqualTo((Blocks.Stone, 0));
        await Assert.That(w.GetBlock(3, 90, 3)).IsEqualTo((Blocks.Stone, 0));
        await Assert.That(w.GetBlock(4, 90, 4)).IsEqualTo((Blocks.Air, 0));

        // North holder: the wall two rows out from the pad, the sign in the row between.
        await Assert.That(w.GetBlock(-1, 91, -3)).IsEqualTo((Blocks.Bedrock, 0));
        await Assert.That(w.GetBlock(-1, 91, -2).Id).IsEqualTo(Blocks.WallSign);
        await Assert.That(w.GetBlock(-1, 90, -2)).IsEqualTo((Blocks.Stone, 0));

        var dir = Path.Combine(Path.GetTempPath(), "obs_" + Guid.NewGuid().ToString("N"));
        try
        {
            AnvilRegionWriter.Write(w, dir);
            var signs = new List<NbtCompound>();
            foreach (var mca in Directory.GetFiles(dir, "*.mca"))
                foreach (var chunk in AnvilRegion.ReadChunks(mca))
                    if (chunk.Level.Get<NbtList>("TileEntities") is { } te)
                        signs.AddRange(te.OfType<NbtCompound>().Where(t => t.Get<NbtString>("id")?.Value == "Sign"));

            await Assert.That(signs.Count).IsEqualTo(8);

            static string[] Lines(NbtCompound s) => Enumerable.Range(1, 4).Select(i => s.Get<NbtString>($"Text{i}")!.Value).ToArray();
            var mapSigns = signs.Where(s => Lines(s)[1].Contains("[CTW]")).ToList();
            var authorSigns = signs.Where(s => Lines(s)[0].Contains("made by")).ToList();

            await Assert.That(mapSigns.Count).IsEqualTo(4);
            await Assert.That(authorSigns.Count).IsEqualTo(4);
            await Assert.That(Lines(mapSigns[0])[2]).Contains("Outback");
            await Assert.That(Lines(mapSigns[0])[2]).Contains("\"bold\":true");
            await Assert.That(Lines(authorSigns[0])[0]).Contains("\"italic\":true");
            await Assert.That(Lines(authorSigns[0])[1]).Contains("alice");
            await Assert.That(Lines(authorSigns[0])[2]).Contains("bob");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>Seen from the pad, the map name is on the left of every holder and the authors on the right.
    /// </summary>
    [Test]
    [Arguments(Side.North, -1, -2, 0, -2)]
    [Arguments(Side.South, 0, 1, -1, 1)]
    [Arguments(Side.West, -2, 0, -2, -1)]
    [Arguments(Side.East, 1, -1, 1, 0)]
    public async Task The_name_is_on_the_left_of_every_holder(Side side, int nameX, int nameZ, int authorsX,
                                                              int authorsZ)
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), ObserverRecipe.Build(ObserverRecipe.Default([side], "Outback", ["alice"], ["ctw"])), AtNinety, RecordFixtures.Built);

        await Assert.That((await SignLinesAt(world, nameX, 91, nameZ))[2]).Contains("Outback");
        await Assert.That((await SignLinesAt(world, authorsX, 91, authorsZ))[0]).Contains("made by");
    }

    /// <summary>A single holder stamps that holder alone, on a platform one block wider than the pad and holder.</summary>
    [Test]
    public async Task One_holder_stamps_the_pad_and_that_holder_alone()
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), ObserverRecipe.Build(ObserverRecipe.Default([Side.North], "Outback", ["alice"], ["ctw"])), AtNinety, RecordFixtures.Built);

        var cells = Enumerable.Range(-6, 12).SelectMany(x => Enumerable.Range(-6, 12).Select(z => (x, z))).ToList();
        await Assert.That(cells.Count(c => world.GetBlock(c.x, 90, c.z).Id == Blocks.Bedrock)).IsEqualTo(4);
        await Assert.That(cells.Count(c => world.GetBlock(c.x, 90, c.z).Id == Blocks.Stone)).IsEqualTo(20);
        await Assert.That(world.GetBlock(-1, 91, 2).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(-1, 91, 1).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>A stated sign holder stands with its signs on the side they face, the name on the left of a reader.</summary>
    [Test]
    [Arguments(Side.South, 9, 19, 9, 20, 10, 20)]
    [Arguments(Side.North, 9, 20, 10, 19, 9, 19)]
    [Arguments(Side.East, 9, 19, 10, 20, 10, 19)]
    [Arguments(Side.West, 10, 19, 9, 19, 9, 20)]
    public async Task A_stated_holder_stands_behind_its_signs(Side facing, int holderX, int holderZ, int nameX, int nameZ, int authorsX, int authorsZ)
    {
        var world = new VoxelWorld();
        var stand = new ObserverSettings([new HolderPlace(ObserverRecipe.Facing(facing, (10, 20)), 3)], null, "Outback", ["alice"], ["ctw"]);
        Placer.Place(world, new WorldProvenance(), ObserverRecipe.Build(stand), AtNinety, RecordFixtures.Built);

        await Assert.That(world.GetBlock(holderX, 93, holderZ)).IsEqualTo((Blocks.Bedrock, 0));
        await Assert.That((await SignLinesAt(world, nameX, 93, nameZ))[2]).Contains("Outback");
        await Assert.That((await SignLinesAt(world, authorsX, 93, authorsZ))[0]).Contains("made by");
    }

    /// <summary>A stand that states no holder is its pad alone, with no platform.</summary>
    [Test]
    public async Task An_empty_list_of_holders_lays_the_pad_alone()
    {
        var stamp = ObserverRecipe.Build(new ObserverSettings([], null, "Outback", ["alice"], ["ctw"]));

        await Assert.That(stamp.Walk(ObserverRecipe.Piece).Select(owned => owned.Part.Name)).IsEquivalentTo([StampParts.Floor]);
        await Assert.That(stamp.Footprint).IsEquivalentTo(new Column[] { (-1, -1), (0, -1), (-1, 0), (0, 0) });
    }

    /// <summary>On a two-team board's mirror line the holders stand toward the two teams, on the axis between
    /// their spawns: across the mirror, never along it.</summary>
    [Test]
    [Arguments(FoldMode.MirrorX, -60.0, 0.0, 60.0, 0.0, Side.West, Side.East)]
    [Arguments(FoldMode.MirrorZ, 0.0, -60.0, 0.0, 60.0, Side.North, Side.South)]
    [Arguments(FoldMode.Rot180, -50.0, 20.0, 50.0, -20.0, Side.West, Side.East)]
    public async Task On_a_two_team_middle_the_holders_face_the_teams(FoldMode mode, double ax, double az, double bx,
                                                                      double bz, Side one, Side other)
    {
        var (sides, yaw) = ObserverSides.Of(0, 0, 0, new Fold(mode), [("red", ax, az), ("blue", bx, bz)]);

        await Assert.That(sides).IsEquivalentTo(new[] { one, other });
        await Assert.That(yaw).IsNull();
    }

    /// <summary>A four-team board's centre has a holder toward every side.</summary>
    [Test]
    public async Task A_four_team_middle_has_four_holders()
    {
        var spawns = new[] { ("red", 40.0, -40.0), ("blue", 40.0, 40.0), ("green", -40.0, 40.0), ("yellow", -40.0, -40.0) };
        var (sides, yaw) = ObserverSides.Of(0, 0, 0, new Fold(FoldMode.Rot90), spawns);

        await Assert.That(sides).IsEquivalentTo(FourSides);
        await Assert.That(yaw).IsNull();
    }

    /// <summary>Off the middle the stand has one holder, on the side toward the board's centre, and the observer
    /// is turned to face it: the signs stand between it and the middle of the map.</summary>
    [Test]
    [Arguments(FoldMode.MirrorZ, 0, 70, Side.North, 180.0)]
    [Arguments(FoldMode.Rot180, 0, -50, Side.South, 0.0)]
    [Arguments(FoldMode.Rot180, 60, 10, Side.West, 90.0)]
    [Arguments(FoldMode.Rot90, -60, 0, Side.East, 270.0)]
    public async Task Off_the_middle_one_holder_faces_the_centre(FoldMode mode, int x, int z, Side side, double turned)
    {
        var spawns = new[] { ("red", -60.0, 0.0), ("blue", 60.0, 0.0) };
        var (sides, yaw) = ObserverSides.Of(x, z, 45, new Fold(mode), spawns);

        await Assert.That(sides).IsEquivalentTo(new[] { side });
        await Assert.That(yaw).IsEqualTo(turned);
    }

    /// <summary>A board with no symmetry has no middle to read: the one holder stands in front of the yaw the
    /// observer was given, and the yaw is kept.</summary>
    [Test]
    [Arguments(0.0, Side.South)]
    [Arguments(90.0, Side.West)]
    [Arguments(180.0, Side.North)]
    [Arguments(-90.0, Side.East)]
    public async Task Without_symmetry_the_holder_stands_in_front_of_the_yaw(double stated, Side side)
    {
        var (sides, yaw) = ObserverSides.Of(10, 10, stated, Fold.None, []);

        await Assert.That(sides).IsEquivalentTo(new[] { side });
        await Assert.That(yaw).IsNull();
    }

    /// <summary><b>The map sign names what the map is played as</b>, out of the same set the <c>&lt;gamemode&gt;</c>
    /// elements are written from — so a map with a monument does not greet every player with the label of a
    /// mode it does not have. Two modes are one label, because a map carrying a wool and a monument is played
    /// as both.</summary>
    [Test]
    [Arguments(new[] { "ctw" }, "[CTW]")]
    [Arguments(new[] { "dtm" }, "[DTM]")]
    [Arguments(new[] { "dtm", "dtc" }, "[DTM/DTC]")]
    [Arguments(new[] { "ctw", "dtm", "dtc" }, "[CTW/DTM/DTC]")]
    public async Task The_map_sign_names_the_modes_the_map_carries(string[] modes, string label)
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), ObserverRecipe.Build(ObserverRecipe.Default(FourSides, "Outback", ["alice"], modes)), AtNinety, RecordFixtures.Built);

        var lines = await SignLinesAt(world, -1, 91, -2);
        await Assert.That(lines[1]).Contains(label);
        await Assert.That(lines[2]).Contains("Outback");
    }

    /// <summary>A map with nothing to win names no mode rather than inventing one: the line is left out and
    /// the name moves up into it.</summary>
    [Test]
    public async Task A_map_with_no_objective_names_no_mode()
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), ObserverRecipe.Build(ObserverRecipe.Default(FourSides, "Outback", ["alice"], [])), AtNinety, RecordFixtures.Built);

        var lines = await SignLinesAt(world, -1, 91, -2);
        await Assert.That(lines[1]).Contains("Outback");
        await Assert.That(string.Join("", lines)).DoesNotContain("[");
    }

    /// <summary>And a map naming nobody gets no authors sign at all. A heading over three blank lines is
    /// what every agent-built board carried, and it reads as a map whose author is called nothing; the studio
    /// has no name of its own to write there, so it writes none and says so (<c>EX6</c>).</summary>
    [Test]
    public async Task A_map_naming_no_author_gets_no_authors_sign()
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), ObserverRecipe.Build(ObserverRecipe.Default(FourSides, "Outback", [], ["ctw"])), AtNinety, RecordFixtures.Built);

        // The map-name sign still stands on every holder; the authors cell beside it is empty.
        await Assert.That(world.GetBlock(-1, 91, -2).Id).IsEqualTo(Blocks.WallSign);
        await Assert.That(world.GetBlock(0, 91, -2).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>The lines of the sign at one cell, read back out of the written region the way a server would.
    /// </summary>
    private static async Task<string[]> SignLinesAt(VoxelWorld world, int x, int y, int z)
    {
        var dir = Path.Combine(Path.GetTempPath(), "obs_" + Guid.NewGuid().ToString("N"));
        try
        {
            AnvilRegionWriter.Write(world, dir);
            foreach (var mca in Directory.GetFiles(dir, "*.mca"))
                foreach (var chunk in AnvilRegion.ReadChunks(mca))
                    if (chunk.Level.Get<NbtList>("TileEntities") is { } te)
                        foreach (var tile in te.OfType<NbtCompound>())
                        {
                            if (tile.Get<NbtString>("id")?.Value != "Sign") continue;
                            if (tile.Get<NbtInt>("x")!.Value != x || tile.Get<NbtInt>("y")!.Value != y
                                || tile.Get<NbtInt>("z")!.Value != z) continue;
                            return [.. Enumerable.Range(1, 4).Select(i => tile.Get<NbtString>($"Text{i}")!.Value)];
                        }
            Assert.Fail($"no sign at ({x}, {y}, {z})");
            return [];
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    /// <summary>
    /// <b>The stand seats above whatever the board builds under it.</b> Its floor course is bedrock written over
    /// the cells it covers, so a height derived from a nominal ground level would put that bedrock through a
    /// bridge or a keep standing at the board's centre — and stand the observers inside it.
    /// </summary>
    [Test]
    public async Task The_floor_clears_what_is_already_built_under_it()
    {
        var world = new VoxelWorld();

        // A bridge deck across the pad, well above the height the intent asked for.
        for (var x = -3; x <= 2; x++)
            world.SetBlock(x, 30, 0, Blocks.Cobblestone);

        await Assert.That(ObserverSite.ClearFloorAt(world, ObserverRecipe.Footprint(FourSides), 24))
            .IsEqualTo(31);
    }

    /// <summary>A block outside the stand's platform leaves the stated height where it was.</summary>
    [Test]
    public async Task A_block_beside_the_footprint_does_not_lift_it()
    {
        var world = new VoxelWorld();
        world.SetBlock(-5, 60, -5, Blocks.Cobblestone);
        world.SetBlock(-1, 60, 2, Blocks.Cobblestone);       // where a south holder would stand

        await Assert.That(ObserverSite.ClearFloorAt(world, ObserverRecipe.Footprint([Side.North, Side.West]), 24))
            .IsEqualTo(24);
    }

    /// <summary>Ground below the stated height is not a reason to move: the stand floats, and only what reaches
    /// into its own courses can bury it.</summary>
    [Test]
    public async Task Ground_below_the_stated_height_does_not_lift_it()
    {
        var world = new VoxelWorld();
        for (var x = -3; x <= 2; x++)
        for (var z = -3; z <= 2; z++)
            world.SetBlock(x, 9, z, Blocks.Stone);

        await Assert.That(ObserverSite.ClearFloorAt(world, ObserverRecipe.Footprint(FourSides), 24))
            .IsEqualTo(24);
    }
}
