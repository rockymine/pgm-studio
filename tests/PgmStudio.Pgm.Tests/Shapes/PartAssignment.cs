using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>Reads the part each rectangle of a wool compound plays off how the rectangles lie to each other.</summary>
public static class PartAssignment
{
    /// <summary>Re-derive the part of every piece in <paramref name="pieces"/> for the classified
    /// <paramref name="family"/>, with <paramref name="roomId"/> naming the room. Returns id → part,
    /// with the room at <see cref="CompoundParts.Room"/>.</summary>
    public static IReadOnlyDictionary<string, string> AssignParts(
        CompoundForm family, IReadOnlyList<(string Id, ColumnRect Rect)> pieces, string roomId)
    {
        var parts = new Dictionary<string, string> { [roomId] = CompoundParts.Room };
        var room = pieces.First(p => p.Id == roomId);
        var terrain = pieces.Where(p => p.Id != roomId).ToList();

        switch (family)
        {
            case CompoundForm.I:                                  // entry · room — the lone terrain piece
            case CompoundForm.Clamp:                              // entry · entry · room — both legs are entries
                foreach (var t in terrain) parts[t.Id] = CompoundParts.Entry;
                break;

            case CompoundForm.L:                                  // a simple path entry → … → room
            case CompoundForm.Z:
            case CompoundForm.Scythe:
                AssignChain(family, room, terrain, parts);
                break;

            case CompoundForm.U:                                  // bar (room's neighbour) · two entry legs
            {
                var bar = terrain.First(t => EdgeAdjacent(t.Rect, room.Rect));
                parts[bar.Id] = CompoundParts.Bar;
                foreach (var t in terrain.Where(t => t.Id != bar.Id)) parts[t.Id] = CompoundParts.Entry;
                break;
            }

            case CompoundForm.H:                                  // room · room-run · bar · two entry legs
            {
                var roomRun = terrain.First(t => EdgeAdjacent(t.Rect, room.Rect));
                var bar = terrain.First(t => t.Id != roomRun.Id && EdgeAdjacent(t.Rect, roomRun.Rect));
                parts[roomRun.Id] = CompoundParts.RoomRun;
                parts[bar.Id] = CompoundParts.Bar;
                foreach (var t in terrain.Where(t => t.Id != roomRun.Id && t.Id != bar.Id))
                    parts[t.Id] = CompoundParts.Entry;
                break;
            }

            case CompoundForm.Donut:
                AssignDonut(room, terrain, parts);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(family), family, "no part template for this family");
        }
        return parts;
    }

    // I/L/Z/scythe are simple piece paths with the room at one leaf; walk from the room to the far leaf and
    // zip the visited pieces onto the family template read back-to-front (template ends at the room).
    private static void AssignChain(
        CompoundForm family, (string Id, ColumnRect Rect) room, List<(string Id, ColumnRect Rect)> terrain,
        Dictionary<string, string> parts)
    {
        var template = CompoundParts.Template(family);            // [entry, …, room]
        var order = new List<(string Id, ColumnRect Rect)>();
        var visited = new HashSet<string> { room.Id };
        var cur = room;
        while (order.Count < terrain.Count)
        {
            var next = terrain.FirstOrDefault(t => !visited.Contains(t.Id) && EdgeAdjacent(cur.Rect, t.Rect));
            if (next.Id is null) break;                          // not a clean path — the mirror will flag it
            order.Add(next);
            visited.Add(next.Id);
            cur = next;
        }
        // order[0] is the room's neighbour (template[^2]); the last is the entry (template[0])
        for (var i = 0; i < order.Count; i++)
            parts[order[i].Id] = template[template.Count - 2 - i];
    }

    // The donut ring encloses a rectangular hole. Its four bordering pieces are two bars (on opposite hole
    // edges) and two legs (the perpendicular pair). The room hangs off one bar (room-bar, reached directly or
    // through a wool-extend run); the opposite bar is the entry-bar (the one a hub attachment docks); every
    // other terrain piece is a hub attachment (an entry). All of it is read off the hole edges and adjacency,
    // so it is orientation-free and survives the attachment/room-at-end/extend/flip manipulations.
    private static void AssignDonut(
        (string Id, ColumnRect Rect) room, List<(string Id, ColumnRect Rect)> terrain, Dictionary<string, string> parts)
    {
        var ground = Columns.Of([.. terrain.Append(room).Select(piece => piece.Rect)]);
        var hole = ground.Filled().Except(ground).Bounds;

        // the hole edge a ring piece borders, a bar before a leg
        Side? Borders(ColumnRect rect) => Sides.All.Select(side => (Side?)side).FirstOrDefault(side => rect.Intersect(hole.Strip(side!.Value, 1)) is not null);
        var ring = terrain.Where(t => Borders(t.Rect) is not null).ToList();
        var ringIds = ring.Select(t => t.Id).ToHashSet();
        var sideOf = ring.ToDictionary(t => t.Id, t => Borders(t.Rect)!.Value);
        (string Id, ColumnRect Rect) Opposite((string Id, ColumnRect Rect) piece) =>
            ring.First(t => t.Id != piece.Id && sideOf[t.Id] == sideOf[piece.Id].Opposite());
        // a ring piece with an external neighbour (a hub attachment, or a wool-extend run) is a bar; the
        // entry-bar is the one an attachment docks, so it is the reliable anchor when the room is ambiguous.
        bool HasAttachment((string Id, ColumnRect Rect) rp) =>
            terrain.Any(t => t.Id != rp.Id && t.Id != room.Id && !ringIds.Contains(t.Id) && EdgeAdjacent(t.Rect, rp.Rect));

        // room-bar: the ring piece the room reaches — directly, or through a wool-extend run kept as its own
        // part. When the room caps a ring corner it touches a bar and a leg both; pick the bar, identified as
        // the one whose opposite ring piece carries the hub attachment (the entry-bar).
        var roomNbrs = terrain.Where(t => t.Id != room.Id && EdgeAdjacent(t.Rect, room.Rect)).ToList();
        (string Id, ColumnRect Rect) roomBar;
        var run = roomNbrs.FirstOrDefault(t => !ringIds.Contains(t.Id));
        if (run.Id is not null)
        {
            parts[run.Id] = CompoundParts.Run;
            roomBar = ring.First(t => EdgeAdjacent(t.Rect, run.Rect));
        }
        else
        {
            var ringNbrs = roomNbrs.Where(t => ringIds.Contains(t.Id)).ToList();
            roomBar = ringNbrs.Count == 1 ? ringNbrs[0]
                : ringNbrs.FirstOrDefault(r => HasAttachment(Opposite(r))) is { Id: not null } bar ? bar
                : ringNbrs[0];
        }

        var entryBar = Opposite(roomBar);
        parts[roomBar.Id] = CompoundParts.RoomBar;
        parts[entryBar.Id] = CompoundParts.EntryBar;
        foreach (var t in ring.Where(t => t.Id != roomBar.Id && t.Id != entryBar.Id))
            parts[t.Id] = CompoundParts.Leg;                     // the perpendicular pair
        // whatever is left — not ring, not room, not the run — is a hub attachment
        foreach (var t in terrain.Where(t => !parts.ContainsKey(t.Id)))
            parts[t.Id] = CompoundParts.Entry;
    }

    // Two cell rects abut along an edge. A bare corner does not count, so the solid corners inside a ring never
    // read as a walkable adjacency.
    private static bool EdgeAdjacent(ColumnRect a, ColumnRect b) => ShapeRelation.Of(a, b).SharesEdge;
}
