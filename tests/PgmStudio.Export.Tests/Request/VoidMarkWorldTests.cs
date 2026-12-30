using PgmStudio.Criteria;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Export.Tests;

/// <summary>Ground that floats is marked at the bottom of the world, so PGM does not count its columns as void.</summary>
public sealed class VoidMarkWorldTests
{
    private const string Floating = """
        {"layers":[{"id":"ground","base_y":40,"layout":{"shapes":[
          {"id":"plate","type":"rectangle","operation":"add","min_x":-10,"min_z":-10,"max_x":10,"max_z":10,"height":4}],"groups":[]}}]}
        """;

    [Test]
    public async Task Every_column_of_floating_ground_is_marked_and_a_walk_does_not_land_on_a_mark()
    {
        var built = BuiltWorlds.Of(Floating, new MapIntent(), pastRefusals: true);
        var space = MapWalk.Built(built, []).Space!;

        var unmarked = built.Surface.Keys.Where(cell => built.World.GetBlock(cell.X, 0, cell.Z).Id != Blocks.PistonMoving).ToList();
        var faults = CriteriaCatalogue.Judge(space, GroundCriteria.GroundMarkedOverVoid).Where(judgement => !judgement.Met).ToList();

        await Assert.That(unmarked).IsEmpty();
        await Assert.That(faults).IsEmpty();
        await Assert.That(BuiltWalk.Ground(built, null).Stacks[(0, 0)].Select(place => place.Y).Min()).IsGreaterThan(30);
    }
}
