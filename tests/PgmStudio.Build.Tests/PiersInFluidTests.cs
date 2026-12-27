using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A stated object stands in a fluid as a boulder does: on the bed, with the fluid round it kept.</summary>
public class PiersInFluidTests
{
    private const int Side = 40, Middle = 20, GroundTop = 7, DeckCourse = 8;
    private static readonly int[] Piers = [18, 22];

    [Test]
    [Arguments(Fluid.Water, Blocks.StationaryWater)]
    [Arguments(Fluid.Lava, Blocks.StationaryLava)]
    public async Task A_bridge_stands_with_its_piers_on_the_bed_and_a_road_ends_at_each_door(Fluid fluid, int still)
    {
        var (dry, _, _) = Built(fluid);
        var (world, record, placed) = Built(fluid, [Road("south", 0, 13), Road("north", Side, 28)], Bridge());

        await Assert.That(placed.Declines).IsEmpty();
        await Assert.That(placed.Objects).IsEqualTo(1);
        foreach (var z in Piers)
        {
            var bed = Enumerable.Range(1, GroundTop).First(y => dry.GetBlock(Middle, y, z).Id == still);
            await Assert.That(bed).IsLessThan(GroundTop);
            await Assert.That(Enumerable.Range(bed, DeckCourse - bed).All(y => world.GetBlock(Middle, y, z).Id == Blocks.Cobblestone)).IsTrue();
            await Assert.That(world.GetBlock(Middle, bed - 1, z)).IsEqualTo(dry.GetBlock(Middle, bed - 1, z));
        }
        await Assert.That(Wet(dry, still).Except(Wet(world, still)).Select(at => (at.X, at.Z)).Distinct()).IsEquivalentTo(Piers.Select(z => (Middle, z)));
        await Assert.That(RoadsShort(world, record)).IsEmpty();
        var (gapped, apart, _) = Built(fluid, [Road("south", 0, 9), Road("north", Side, 28)], Bridge());
        await Assert.That(RoadsShort(gapped, apart)).IsEquivalentTo(["south"]);
    }

    [Test]
    [Arguments(PieceKinds.Tree)]
    [Arguments(PieceKinds.House)]
    public async Task Any_other_recipe_is_declined_in_a_fluid(string label)
    {
        var (_, _, placed) = Built(Fluid.Water, Bridge() with { Style = Bridge().Style with { Label = label } });

        await Assert.That(placed.Declines.Single().Message).Contains("prop off fluid");
    }

    [Test]
    [Arguments(Fluid.Water)]
    [Arguments(Fluid.Lava)]
    public async Task A_boulder_and_an_object_of_the_same_blocks_stand_on_the_same_course(Fluid fluid)
    {
        async Task<int> Lowest(string label)
        {
            var (world, _, placed) = Built(fluid, Bridge() with { Style = Bridge().Style with { Label = label } });
            await Assert.That(placed.Declines).IsEmpty();
            return Enumerable.Range(1, Side).First(y => world.GetBlock(Middle, y, Piers[0]).Id == Blocks.Cobblestone);
        }

        await Assert.That(await Lowest(PieceKinds.Object)).IsEqualTo(await Lowest(PieceKinds.Boulder));
    }

    [Test]
    [Arguments(false, 5)]
    [Arguments(true, DeckCourse)]
    public async Task A_deck_without_piers_lies_on_the_bed_and_at_its_stated_course_on_the_banks(bool stated, int course)
    {
        var deck = Bridge() with
        {
            Height = stated ? new Height.Absolute(DeckCourse) : null,
            Style = new RecipeStyle { Parts = [new StatedPart("deck", [.. Enumerable.Range(-7, 15).Select(z => new[] { 0, 0, z, Blocks.Planks, 0 })])] },
        };

        var (world, _, placed) = Built(Fluid.Water, deck);

        await Assert.That(placed.Declines.Select(finding => finding.Rule)).IsEquivalentTo(stated ? Array.Empty<string?>() : [DressingRules.PropCut]);
        await Assert.That(Enumerable.Range(1, Side).Where(y => world.GetBlock(Middle, y, Middle).Id == Blocks.Planks)).IsEquivalentTo([course]);
    }

    private static RecipeProp Bridge() => new()
    {
        Id = "bridge", X = Middle, Z = Middle,
        Style = new RecipeStyle
        {
            Parts =
            [
                new StatedPart("pier", [.. Piers.SelectMany(z => Enumerable.Range(0, 3).Select(y => new[] { 0, y, z - Middle, Blocks.Cobblestone, 0 }))]),
                new StatedPart("deck", Planks(Enumerable.Range(-6, 13))),
                new StatedPart(StampParts.Door, Planks([-7, 7])),
            ],
        },
    };

    private static int[][] Planks(IEnumerable<int> rows) => [.. rows.SelectMany(z => Enumerable.Range(-1, 3).Select(x => new[] { x, 3, z, Blocks.Planks, 0 }))];

    private static PaintRule Road(string id, int from, int to) => PaintedRoads.Road(id, [[Middle, from], [Middle, to]], radius: 1);

    private static (VoxelWorld World, WorldProvenance Record, DressingPlacement Placed) Built(Fluid fluid, params PlacedProp[] props) => Built(fluid, [], props);

    private static (VoxelWorld World, WorldProvenance Record, DressingPlacement Placed) Built(Fluid fluid, IReadOnlyList<PaintRule> roads, params PlacedProp[] props)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        foreach (var at in ColumnRect.FromSize(0, 0, Side, Side).Box(0, GroundTop).Blocks()) world.SetBlock(at.X, at.Y, at.Z, Blocks.Stone);
        record.LayRect(0, 0, Side - 1, Side - 1, 0, GroundTop, new PieceId(PieceKinds.Shape, "ground", 0));
        var channel = new FluidProp
        {
            Id = "channel", Outline = new() { Type = OutlineKinds.Polyline, Vertices = [[4, Middle], [Side - 5, Middle]], Radius = 4 }, Depth = 3, Fluid = fluid,
        };
        var context = new DressingContext(Surface(), [channel, .. props], new Fold(FoldMode.None, 0, 0));
        return (world, record, Decorator.Decorate(world, context, record, roads));
    }

    private static List<string> RoadsShort(VoxelWorld world, WorldProvenance record) =>
        [.. Judge.Ask(new Space(record, world, Surface: Surface()), PathCriteria.RoadEndsAtPlace).Where(end => !end.Met).Select(end => end.Subject.Piece?.Unit ?? "")];

    private static Dictionary<Column, int> Surface() => ColumnRect.FromSize(0, 0, Side, Side).Cells().ToDictionary(cell => cell, _ => GroundTop + 1);

    private static IEnumerable<BlockPlace> Wet(VoxelWorld world, int still) =>
        ColumnRect.FromSize(0, 0, Side, Side).Box(0, GroundTop).Blocks().Where(at => world.GetBlock(at.X, at.Y, at.Z).Id == still);
}
