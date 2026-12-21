using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Vocabulary;

namespace PgmStudio.Migrations.Migrations.M0110;

using PgmStudio.Pgm;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Build.Composition.Derive;

internal static class PieceDoors
{
    public const int SpawnMax = 2;

    public static List<Side> ForSpawn(ContactGraph d, string pieceId, string facing)
    {
        var direction = SpawnFacings.Direction(facing);
        if (d.Piece(pieceId) is not { } piece) return Fallback(direction);

        var open = OpenSides(d, piece);
        if (open.Count == 0) return Fallback(direction);

        return [.. open
            .OrderByDescending(side => side.Value)
            .ThenByDescending(side => side.Key.Lean(direction))
            .ThenBy(side => Array.IndexOf(Sides.All, side.Key))
            .Take(SpawnMax)
            .Select(side => side.Key)];

        static List<Side> Fallback((int Dx, int Dz) direction) =>
            Sides.Nearest(direction, Sides.All) is { } edge ? [edge] : [];
    }

    public static List<Side> ForWoolRoom(ContactGraph d, string pieceId, ColumnRect room)
    {
        var edges = new List<Side>();
        foreach (var seg in BoardCompiler.WoolEntrySegments(d, pieceId))
        {
            if (seg.MinX == seg.MaxX && seg.MinX == room.MinX) edges.Add(Side.West);
            else if (seg.MinX == seg.MaxX && seg.MinX == room.MaxX) edges.Add(Side.East);
            else if (seg.MinZ == seg.MaxZ && seg.MinZ == room.MinZ) edges.Add(Side.North);
            else if (seg.MinZ == seg.MaxZ && seg.MinZ == room.MaxZ) edges.Add(Side.South);
        }
        return edges;
    }

    public static Dictionary<Side, int> OpenSides(ContactGraph d, DerivedPiece piece)
    {
        var open = new Dictionary<Side, int>();
        void Mark(int x1, int z1, int x2, int z2)
        {
            Side? side =
                x1 == piece.Rect.MinX && x2 == piece.Rect.MinX ? Side.West
                : x1 == piece.Rect.MaxX && x2 == piece.Rect.MaxX ? Side.East
                : z1 == piece.Rect.MinZ && z2 == piece.Rect.MinZ ? Side.North
                : z1 == piece.Rect.MaxZ && z2 == piece.Rect.MaxZ ? Side.South
                : null;
            if (side is not { } edge) return;
            var width = Math.Max(Math.Abs(x2 - x1), Math.Abs(z2 - z1));
            if (width > open.GetValueOrDefault(edge)) open[edge] = width;
        }
        foreach (var c in d.LandInterfaces.Where(c => c.A == piece.Id || c.B == piece.Id))
        {
            var other = d.Piece(c.A == piece.Id ? c.B : c.A);
            if (other is null) continue;
            var (x1, z1, x2, z2) = ContactGraph.BorderSegment(piece.Rect, other.Value.Rect);
            Mark(x1, z1, x2, z2);
        }
        foreach (var edge in d.FrontlineEdges.Where(e => e.Piece == piece.Id))
            Mark(edge.X1, edge.Z1, edge.X2, edge.Z2);
        return open;
    }

}
