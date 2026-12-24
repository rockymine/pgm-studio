using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>A composed unit piece: its rect, box, role and part in the compound, and where a wool room's back row lies.</summary>
public sealed record UnitRect(string Id, ColumnRect Rect, BoxRef Box, string Role = PieceRoles.Piece, string? Part = null, Side? Back = null);

/// <summary>A place in a rectangle, by its id and the offset from its minimum corner in cells.</summary>
public sealed record Marker(string RectId, double X, double Z);

/// <summary>One team's half of a composed board, in plan cells: its pieces, its spawn and where that faces, and its wools.</summary>
public sealed record TeamUnit(
    IReadOnlyList<UnitRect> Rects, Marker Spawn, string SpawnFacing, IReadOnlyList<Marker> Wools);

/// <summary>Lays a compound filled into a box onto the board: its pieces and the marker its room holds.</summary>
public static class UnitRects
{
    /// <summary>What a piece that is <paramref name="part"/> of a box of <paramref name="role"/> is on the board.</summary>
    public static string RoleOf(string role, string? part) =>
        part != CompoundParts.Room ? PieceRoles.Piece : role == TeamRoles.Spawn ? PieceRoles.Spawn : PieceRoles.WoolRoom;

    /// <summary>The rectangles of a compound laid at a corner, its room last, and the marker inside the room.</summary>
    public static (List<UnitRect> Rects, Marker? Marker) Lay(
        Compound compound, Column corner, string idPrefix, string roomId, BoxRef box)
    {
        var board = new Frame(corner);
        var pieces = new List<UnitRect>(compound.Rects.Count);
        var number = 1;
        foreach (var (rect, part) in compound.Rects.Where(piece => piece.Part != CompoundParts.Room))
            pieces.Add(new UnitRect($"{idPrefix}-t{number++}", board.ToMap(rect), box, RoleOf(box.Role, part), part));
        if (compound.Room is not { } room) return (pieces, null);

        pieces.Add(new UnitRect(roomId, board.ToMap(room.Rect), box, RoleOf(box.Role, CompoundParts.Room), CompoundParts.Room));
        var marker = compound.Marker ?? throw new ArgumentException("a compound that ends in a room carries its marker.");
        var (x, z) = new Frame(room.Rect.At(0)).ToLocal(marker.X, marker.Z);
        return (pieces, new Marker(roomId, x, z));
    }

    /// <summary>The rectangles of a compound laid at the corner of the box it fills.</summary>
    public static (List<UnitRect> Rects, Marker? Marker) Lay(Compound compound, Box box) =>
        Lay(compound, box.Rect.At(0), box.Id, $"{box.Id}-room", box.Ref);

    /// <summary>One <paramref name="compound"/> as a standalone <c>symmetry:none</c> board, laid at the origin —
    /// the form the classifier and the shape pages read. A compound with a room carries its wool marker.</summary>
    public static ComposedBoard AsPlan(Compound compound, string name, string idPrefix = "wa")
    {
        var plan = new ComposedBoard { Cell = 5, Symmetry = FoldMode.None, MaxPlayers = 12, Surface = 9, Name = name };
        var (pieces, marker) = Lay(compound, default, idPrefix, $"{idPrefix}-room", new BoxRef(idPrefix, TeamRoles.Wool));
        foreach (var piece in pieces)
            plan.Rects.Add(new BoardRect(piece.Id, piece.Role, piece.Rect));
        if (marker is not null)
            plan.Wools.Add(new WoolMarker(marker.RectId, Composer.MarkerOffset(marker, plan.Cell)));
        return plan;
    }
}
