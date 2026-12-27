using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Settles a style on a plan and has the builder of each part lay its blocks, a later part over an earlier.</summary>
public static class HouseStamper
{
    /// <summary>The rectangle every block of a house over these walls lies in, its roof, beam ends and footing included.</summary>
    public static ColumnRect StampedExtent(ColumnRect walls, HouseStyle style) =>
        walls.Grown(Math.Max(Eaves(style), style.Beams.Any ? style.Beams.Reach : 0));

    /// <summary>The columns a house over these walls claims: the walls and the roof's overhang, its beam ends left out.</summary>
    public static ColumnRect StampedCells(ColumnRect walls, HouseStyle style) => walls.Grown(Eaves(style));

    /// <summary>Stamps a house, and nothing where the walls leave no room inside.</summary>
    public static Stamp Stamp(StatedHouse stated)
    {
        if (stated.Plan.Walls.Count == stated.Plan.Cells.Count) return PgmStudio.Build.Place.Stamp.Of([]);
        var house = new HouseDesign(stated);
        var blocks = new HouseBlocks(house);

        FoundationBuilder.Lay(house, blocks);
        FloorBuilder.Lay(house, blocks);
        RoofBuilder.Lay(house, blocks);
        WallBuilder.Lay(house, blocks);
        PostAndBeamBuilder.Lay(house, blocks);
        WindowBuilder.Lay(house, blocks);
        WayUpBuilder.Lay(house, blocks);
        GableBuilder.Lay(house, blocks);
        DoorBuilder.Lay(house, blocks);
        PorchBuilder.Lay(house, blocks);
        InsideBuilder.Lay(house, blocks);
        return blocks.Stamp;
    }

    private static int Eaves(HouseStyle style) => Math.Max(1, style.Roof.Overhang);
}
