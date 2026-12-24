using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom.Tests;

/// <summary>The front between two coasts, read off a grid.</summary>
public sealed class ZoneFrontTests
{
    private static ZoneFront.Reading Front((double X, double Z) towards, Func<Column, bool> strait)
    {
        var frame = ColumnRect.FromLast(-30, -30, 30, 30);
        var isVoid = frame.Cells().Select(strait).ToArray();
        return ZoneFront.Read(new ZoneFront.Grid(frame.MinX, frame.MinZ, frame.Width, frame.Depth, isVoid, isVoid), [(-towards.X, -towards.Z)], [towards])!;
    }

    [Test]
    public async Task A_side_faces_the_front_when_it_looks_from_team_to_team()
    {
        var eastToWest = Front((20, 0), column => Math.Abs(column.X) <= 8);
        var northToSouth = Front((0, 20), column => Math.Abs(column.Z) <= 8);
        var slanted = Front((20, 20), column => Math.Abs(column.X + column.Z) <= 10);

        await Assert.That((eastToWest.Axis, northToSouth.Axis, slanted.Axis)).IsEqualTo(("z", "x", "slant"));
        await Assert.That(Sides.All.Where(eastToWest.Faces)).IsEquivalentTo([Side.West, Side.East]);
        await Assert.That(Sides.All.Where(northToSouth.Faces)).IsEquivalentTo([Side.North, Side.South]);
        await Assert.That(Sides.All.Where(slanted.Faces)).IsEquivalentTo(Sides.All);
    }
}
