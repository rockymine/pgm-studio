using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>Placement lines that keep plants and water out of the columns a test picks.</summary>
internal static class Barring
{
    public static Func<string, string, IReadOnlyDictionary<Column, int>, Func<Column, string?>> Columns(Func<Column, bool> barred) => (_, _, ground) =>
    {
        var lines = new AskedMasks([.. PlacementRules.Cover.Where(line => line.Id == "prop off kept clear")], ground,
            new MaskSurroundings(new VoxelWorld(), (x, z) => new Column(x, z), Stands: (_, _, _, _) => column => (barred(column), null)));
        return column => lines.Bars(column)?.Id;
    };
}
