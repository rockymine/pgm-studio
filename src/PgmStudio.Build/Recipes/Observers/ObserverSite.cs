using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Recipes.Stated;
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
        var footprint = frame.ToMap(ObserverRecipe.Footprint(sides));
        var form = site.Map.Options.Pieces.OfType<ObjectPiece>().FirstOrDefault(own => own.For == StandardPieces.Observer) is { } own
            ? new StatedForm(own.Blocks!, own.Paint, -1)
            : null;
        if (form is not null)
            footprint = footprint.Around(frame.ToMap(ColumnRect.Around(form.Recipe.Parts.SelectMany(part => part.Cells).Select(row => new Column(row.At.X, row.At.Z)))));
        var course = observer.Height switch
        {
            Height.Absolute stated => stated.Y,
            Height.Area over => Columns.Of(footprint).Max(cell => SiteReadings.StandingOn(site.LaidGround, cell.X, cell.Z, int.MaxValue) ?? Placer.NoGround) + over.Difference,
            _ => RoomFraming.SafeFloor(ClearFloorAt(site.World, footprint, 1)),
        };
        if (observer.SignHolders is { } holders)
            return Seated(new ObserverSettings([.. holders.Select(holder => new HolderPlace(
                ObserverRecipe.Facing(Side.North.Turned(Turns.Quarters(holder.Turn / 90)), frame.ToLocal(ObjectiveFootprint.AnchorCell(holder.Point))),
                holder.Height switch
                {
                    Height.Absolute held => held.Y - course,
                    Height.Area above => 1 + above.Difference,
                    _ => 1,
                }))], null, name, authors, intent.Gamemodes, form, observer.Head));
        return Seated(ObserverRecipe.Default(sides, name, authors, intent.Gamemodes) with { Form = form, Head = observer.Head });

        SiteReading Seated(ObserverSettings settings) => observer.Height is Height.Area or Height.Local ? new(settings) : At(piece, course, settings);
    }

    /// <summary>The lowest course from <paramref name="wanted"/> up with nothing standing in it or over it within <paramref name="footprint"/>.</summary>
    public static int ClearFloorAt(VoxelWorld world, ColumnRect footprint, int wanted) =>
        Columns.Of(footprint).Select(cell => BlockRead.Top(world, cell.X, cell.Z)?.At.Y + 1 ?? wanted).Append(wanted).Max();
}
