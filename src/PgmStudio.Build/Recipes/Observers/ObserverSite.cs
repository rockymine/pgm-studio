using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Observers;

/// <summary>Where the observer stand stands.</summary>
public static class ObserverSite
{
    /// <summary>The stated sign holders round the pad at its course, or the default stand at the first clear one.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var intent = site.Map.Intent;
        var (name, authors) = (intent.Meta?.Name ?? "", (intent.Meta?.Authors ?? []).Select(author => author.Name).Where(name => !string.IsNullOrWhiteSpace(name)).ToList());
        var (frame, course) = (piece.Placement.Frame, ((Height.Absolute)piece.Placement.Height).Y);
        if (((ObserverIntent)piece.Settings!).SignHolders is { } stated)
            return At(piece, course, new ObserverSettings([.. stated.Select(holder => new HolderPlace(
                ObserverRecipe.Facing(SideWords.OfWord(holder.Facing) ?? Side.South, frame.ToLocal(ObjectiveFootprint.AnchorCell(holder.Point))),
                Column.AxisHolding(holder.Point.Y) - course))], null, name, authors, intent.Gamemodes));
        var sides = site.Standing.ObserverFacing().Sides;
        return At(piece, RoomFraming.SafeFloor(ClearFloorAt(site.World, frame.ToMap(ObserverRecipe.Footprint(sides)), course)), ObserverRecipe.Default(sides, name, authors, intent.Gamemodes));
    }

    /// <summary>The lowest course from <paramref name="wanted"/> up with nothing standing in it or over it within <paramref name="footprint"/>.</summary>
    public static int ClearFloorAt(VoxelWorld world, ColumnRect footprint, int wanted) =>
        Columns.Of(footprint).Select(cell => BlockRead.Top(world, cell.X, cell.Z)?.At.Y + 1 ?? wanted).Append(wanted).Max();
}
