using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What the observer stand is built of: a bedrock pad level in a stone platform, with a sign holder on one, two or four sides.</summary>
public static class ObserverRecipe
{
    private static readonly ColumnRect Pad = new(-1, -1, 1, 1);
    private static readonly ColumnRect Holder = new(-1, -3, 1, -2);

    /// <summary>The piece of the observer stand.</summary>
    public static readonly PieceId Piece = new(PieceKinds.Observer, PieceKinds.Observer, 0);

    /// <summary>The stand, its origin on the pad's south east block.</summary>
    public static Stamp Build(ObserverSettings stand)
    {
        var name = MapNameSign(stand.MapName, stand.Gamemodes);
        var signs = SignRecipe.OnWalls(StampParts.Signs, AuthorsSign(stand.Authors) is { } authors
            ? [(-1, 1, -2, Side.South, name), (0, 1, -2, Side.South, authors)] : [(-1, 1, -2, Side.South, name)]);
        return new Stamp([
            StampPart.Of(StampParts.Floor, Pad.Box(0, 0).Blocks(), Blocks.Bedrock),
            StampPart.Of(StampParts.Platform, Footprint(stand.Sides).Cells().Where(cell => !Pad.Contains(cell)).Select(cell => (cell.X, 0, cell.Z)), Blocks.Stone),
            .. stand.Sides.SelectMany(side => new[] { StampPart.Of(StampParts.Holders, Holder.Box(1, 1).Blocks(), Blocks.Bedrock), signs }
                .Select(part => part.At(On(side), _ => 0))),
        ]);
    }

    /// <summary>The columns of the platform: the pad and the holders, one block wider all round.</summary>
    public static ColumnRect Footprint(IReadOnlyList<Side> sides) =>
        sides.Select(side => On(side).ToMap(Holder)).Aggregate(Pad, (all, holder) => all.Around(holder)).Grown(1);

    // Turns the north holder about the pad's middle.
    private static Frame On(Side side)
    {
        var turn = side switch { Side.North => Turn.None, Side.East => Turn.Clockwise, Side.South => Turn.HalfTurn, _ => Turn.Anticlockwise };
        return new Frame(turn.CellAbout(0, 0, 0, 0), turn);
    }

    private static IReadOnlyList<SignLine> MapNameSign(string mapName, IReadOnlyList<string> gamemodes)
    {
        var lines = new List<SignLine> { new("===") };
        if (gamemodes.Count > 0)
            lines.Add(new SignLine($"[{string.Join("/", gamemodes.Select(mode => mode.ToUpperInvariant()))}]"));
        lines.Add(new SignLine(mapName, Bold: true));
        lines.Add(new SignLine("==="));
        return lines;
    }

    private static IReadOnlyList<SignLine>? AuthorsSign(IReadOnlyList<string> authors)
    {
        if (authors.All(string.IsNullOrWhiteSpace)) return null;
        var lines = new List<SignLine> { new("made by", Italic: true) };
        foreach (var a in authors.Where(name => !string.IsNullOrWhiteSpace(name)).Take(3)) lines.Add(new SignLine(a));
        return lines;
    }
}
