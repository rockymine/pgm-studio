using System.Text.RegularExpressions;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Houses;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>
/// What a storey adds to its walls beyond their courses (docs/world-export/structures.md §7.6): timber bays
/// standing between the corners. Asserted on the stamped blocks, against synthetic styles.
/// </summary>
public sealed class HouseFinishTests
{
    private const int FloorY = 64;
    private static readonly TerrainMaterial Plank = new SolidMaterial(Blocks.Planks, 1);
    private static readonly TerrainMaterial Oak = new SolidMaterial(Blocks.Log, 0);

    private static VoxelWorld House(int width, int depth, HouseStyle style)
    {
        var world = new VoxelWorld();
        HouseStamper.Stamp(world, 0, 0, width, depth, FloorY, style,
            doors: [new RoomDoor(RoomEdge.NegZ, width / 2, 1)]);
        return world;
    }

    // ── the bays ───────────────────────────────────────────────────────────────────────────────────
    /// <summary>A run cut into the whole number of bays nearest the period, the corners not listed: a run
    /// the period divides is posted at every period, one it does not is cut into bays within a block of each
    /// other, and a run too short for two bays takes none.</summary>
    [Test]
    [Arguments(0, 8, 4, new[] { 4 })]
    [Arguments(0, 12, 4, new[] { 4, 8 })]
    [Arguments(3, 15, 4, new[] { 7, 11 })]
    [Arguments(0, 10, 4, new[] { 3, 7 })]
    [Arguments(0, 4, 4, new int[0])]
    [Arguments(0, 5, 4, new int[0])]
    [Arguments(0, 10, 5, new[] { 5 })]
    public async Task A_run_is_cut_into_the_nearest_whole_number_of_bays(int lo, int hi, int period, int[] posts)
        => await Assert.That(new BayStyle { Period = period }.Along(lo, hi).ToArray()).IsEquivalentTo(posts);

    /// <summary>Every run's bays differ in length by at most a block, and mirror about its middle wherever the
    /// middle is a block a post can stand on.</summary>
    [Test]
    public async Task Every_run_is_cut_into_even_mirrored_bays()
    {
        var wrong = new List<string>();
        foreach (var period in new[] { 2, 3, 4, 5, 6 })
            for (var hi = 1; hi <= 30; hi++)
            {
                var stops = new[] { 0 }.Concat(new BayStyle { Period = period }.Along(0, hi)).Append(hi).ToArray();
                var bays = stops.Zip(stops.Skip(1), (from, to) => to - from).ToArray();
                if (bays.Max() - bays.Min() > 1) wrong.Add($"period {period} run {hi}: bays {string.Join(",", bays)}");
                if ((bays.Length % 2 == 1 || hi % 2 == 0) && !bays.SequenceEqual(bays.Reverse())) wrong.Add($"period {period} run {hi}: not mirrored");
            }
        await Assert.That(wrong).IsEmpty();
    }

    private static HouseStyle Timbered(BayStyle? bays, WindowStyle? windows = null) => new()
    {
        Wall = RoomPart.Of(Plank, 3),
        Post = Oak,
        Roof = new RoofStyle { Form = RoofForm.Flat, Hole = false },
        Storeys = [new Storey { Clear = 3 }, new Storey { Clear = 3, Bays = bays, Windows = windows }],
    };

    /// <summary>A bay post stands through every course of its storey's clear, at both corners and every period
    /// along a run the period divides, and nowhere on the storey that states none.</summary>
    [Test]
    public async Task A_post_stands_at_both_corners_and_every_period()
    {
        var world = House(13, 9, Timbered(new BayStyle { Period = 4 }));
        var upper = FloorY + 4;
        for (var course = 1; course <= 3; course++)
        {
            foreach (var x in new[] { 0, 4, 8, 12 })
                foreach (var z in new[] { 0, 8 })
                    await Assert.That(world.GetBlock(x, upper + course, z).Id).IsEqualTo(Blocks.Log);
            foreach (var z in new[] { 0, 4, 8 })
                await Assert.That(world.GetBlock(0, upper + course, z).Id).IsEqualTo(Blocks.Log);
            foreach (var x in new[] { 1, 2, 3, 5, 6, 7 })
                await Assert.That(world.GetBlock(x, upper + course, 8).Id).IsEqualTo(Blocks.Planks);
            await Assert.That(world.GetBlock(4, FloorY + course, 8).Id).IsEqualTo(Blocks.Planks);
        }
    }

    /// <summary>A bay names its own post or stands in the storey's.</summary>
    [Test]
    public async Task A_bay_names_its_own_post_or_takes_the_storeys()
    {
        var stone = new SolidMaterial(Blocks.Cobblestone);
        var world = House(13, 9, Timbered(new BayStyle { Period = 4, Post = stone }));
        await Assert.That(world.GetBlock(4, FloorY + 6, 8).Id).IsEqualTo(Blocks.Cobblestone);
        await Assert.That(world.GetBlock(0, FloorY + 6, 8).Id).IsEqualTo(Blocks.Log);
    }

    /// <summary>A window keeps a block of wall either side of a bay post, as it keeps one off a corner.</summary>
    [Test]
    public async Task A_window_keeps_off_a_bay()
    {
        var windows = new WindowStyle { Form = WindowForm.Pane, Width = 1, Height = 1, Sill = 2, Spacing = 1 };
        var world = House(17, 9, Timbered(new BayStyle { Period = 4 }, windows));
        var sill = FloorY + 4 + 2;
        var panes = Enumerable.Range(0, 17).Where(x => world.GetBlock(x, sill, 8).Id == Blocks.GlassPane).ToList();

        await Assert.That(panes).IsNotEmpty();
        foreach (var post in new[] { 0, 4, 8, 12, 16 })
            await Assert.That(panes.Any(x => Math.Abs(x - post) <= 1)).IsFalse();
    }

    // ── the worked example ─────────────────────────────────────────────────────────────────────────
    /// <summary>The style written out in structures.md §7.9, read off the document itself.</summary>
    private static HouseStyle Documented()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "docs", "world-export", "structures.md")))
            directory = directory.Parent;
        var markdown = File.ReadAllText(Path.Combine(directory!.FullName, "docs", "world-export", "structures.md"));
        var section = markdown[markdown.IndexOf("### 7.9", StringComparison.Ordinal)..];
        var block = Regex.Match(section, "```json\\n(.*?)```", RegexOptions.Singleline).Groups[1].Value;
        return HouseStyleJson.Deserialize(block);
    }

    [Test]
    public async Task The_documented_style_reads_and_stamps_what_it_states()
    {
        var style = Documented();
        await Assert.That(style.Storeys[1].Bays).IsNotNull();

        var world = House(13, 9, style);
        await Assert.That(world.GetBlock(4, FloorY + 6, 8).Id).IsEqualTo(Blocks.Log);
    }
}
