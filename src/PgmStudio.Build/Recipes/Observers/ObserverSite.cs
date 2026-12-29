using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Observers;

/// <summary>Where the observer stand stands.</summary>
public static class ObserverSite
{
    /// <summary>The stated sign holders round the pad, or the default stand, never lifted from a stated height.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var intent = site.Map.Intent;
        var (name, authors) = (intent.Meta?.Name ?? "", (intent.Meta?.Authors ?? []).Select(author => author.Name).Where(name => !string.IsNullOrWhiteSpace(name)).ToList());
        var (frame, observer) = (piece.Placement.Frame, (ObserverIntent)piece.Settings!);
        var sides = observer.SignHolders is null ? site.Standing.ObserverFacing().Sides : [];
        var course = observer.Height is Height.Absolute stated ? stated.Y
            : RoomFraming.SafeFloor(ClearFloorAt(site.World, frame.ToMap(ObserverRecipe.Footprint(sides)), 1));
        if (observer.SignHolders is { } holders)
            return Seated(new ObserverSettings([.. holders.Select(holder => new HolderPlace(
                ObserverRecipe.Facing(Side.North.Turned(Turns.Quarters(holder.Turn / 90)), frame.ToLocal(ObjectiveFootprint.AnchorCell(holder.Point))),
                holder.Height is Height.Absolute held ? held.Y - course : 1))], null, name, authors, intent.Gamemodes));
        return Seated(ObserverRecipe.Default(sides, name, authors, intent.Gamemodes));

        SiteReading Seated(ObserverSettings settings) => observer.Height is Height.Area or Height.Local ? new(settings) : At(piece, course, settings);
    }

    /// <summary>The lowest course from <paramref name="wanted"/> up with nothing standing in it or over it within <paramref name="footprint"/>.</summary>
    public static int ClearFloorAt(VoxelWorld world, ColumnRect footprint, int wanted) =>
        Columns.Of(footprint).Select(cell => BlockRead.Top(world, cell.X, cell.Z)?.At.Y + 1 ?? wanted).Append(wanted).Max();
}
