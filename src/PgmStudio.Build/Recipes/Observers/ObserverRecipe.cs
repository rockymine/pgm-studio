using PgmStudio.Intent;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Signs;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Observers;

/// <summary>What the observer stand is built of: a bedrock pad, its sign holders, and a stone platform where the map builds none itself.</summary>
public static class ObserverRecipe
{
    private static readonly ColumnRect Pad = new(-1, -1, 1, 1);
    private static readonly ColumnRect Holder = new(-1, -1, 1, 0);
    private static readonly Frame BesidePad = new((0, -2));

    /// <summary>The piece of the observer stand.</summary>
    public static readonly PieceId Piece = new(PieceKinds.Observer, PieceKinds.Observer, 0);

    /// <summary>The stand, its origin on the pad's south east block.</summary>
    public static Stamp Build(ObserverSettings stand)
    {
        var holder = SideBySide(stand);
        if (stand.Head is { } head) holder = [.. holder, Head(head)];
        IReadOnlyList<StampPiece> floor = stand.Form is { } form
            ? form.Build(StampParts.Floor, top: 0).Parts
            : StandardForms.Laid(StandardPieces.Observer).Parts;
        var taken = floor.OfType<StampPart>().SelectMany(part => part.Blocks).Where(block => block.Y == 0).Select(block => new Column(block.X, block.Z)).ToHashSet();
        List<StampPart> holders = [.. stand.Holders.SelectMany(place => holder.Select(part => part.At(place.At, _ => place.Course)))];
        return new Stamp([
            .. floor,
            .. stand.Platform is { } platform
                ? [StampPart.Of(StampParts.Platform, Stone(platform, stand.Form is null ? null : holders)
                    .Where(cell => !taken.Contains(cell)).Select(cell => new BlockPlace(cell.X, 0, cell.Z)), Blocks.Stone)]
                : Array.Empty<StampPart>(),
            .. holders,
        ]);
    }

    private static IEnumerable<Column> Stone(ColumnRect platform, IReadOnlyList<StampPart>? holders) =>
        holders is null ? platform.Cells()
            : platform.Cells().Intersect(holders.SelectMany(part => part.Blocks).Select(block => new Column(block.X, block.Z)));

    /// <summary>The stand of a map that states no sign holder, with one on each of <paramref name="sides"/>.</summary>
    public static ObserverSettings Default(IReadOnlyList<Side> sides, string mapName, IReadOnlyList<string> authors, IReadOnlyList<string> gamemodes) =>
        new([.. sides.Select(side => new HolderPlace(BesidePad.Then(Facing(side.Opposite())), 1))], Footprint(sides), mapName, authors, gamemodes);

    /// <summary>The columns of the default platform: the pad and the holders, one block wider all round.</summary>
    public static ColumnRect Footprint(IReadOnlyList<Side> sides) =>
        sides.Select(side => BesidePad.Then(Facing(side.Opposite())).ToMap(Holder)).Aggregate(Pad, (all, holder) => all.Around(holder)).Grown(1);

    /// <summary>The frame of a sign holder whose signs face <paramref name="side"/>, its origin on the corner between their blocks.</summary>
    /// <param name="side">The side the signs face.</param>
    /// <param name="corner">The column south east of that corner.</param>
    public static Frame Facing(Side side, Column corner = default)
    {
        var turn = side switch { Side.South => Turn.None, Side.West => Turn.Clockwise, Side.North => Turn.HalfTurn, _ => Turn.Anticlockwise };
        var origin = turn.CellAbout(0, 0, 0, 0);
        return new Frame(corner.Shifted(origin.X, origin.Z), turn);
    }

    private static IReadOnlyList<StampPart> SideBySide(ObserverSettings stand) =>
    [
        .. new[] { MapNameSign(stand.MapName, stand.Gamemodes), AuthorsSign(stand.Authors) }.SelectMany((lines, at) =>
            SignRecipe.Holder(StampParts.Holders, StampParts.Signs, lines).Select(part => part.At(new Frame(new Column(Holder.MinX, Holder.MinZ).Shifted(at, 0)), _ => 0))),
    ];

    private static StampPart Head(string picture)
    {
        var at = new Column(Holder.MinX, Holder.MinZ).Shifted(1, 0);
        return new StampPart(StampParts.Skull, [new LaidBlock(at.X, 1, at.Z, Blocks.MobHead, 1)],
            [BlockTiles.Skull(at.X, 1, at.Z, picture, turn: 180)]);
    }

    private static IReadOnlyList<SignLine> MapNameSign(string mapName, IReadOnlyList<string> gamemodes)
    {
        const string rule = "===";
        SignLine? modes = gamemodes.Count > 0 ? new SignLine($"[{string.Join("/", gamemodes.Select(mode => mode.ToUpperInvariant()))}]") : null;
        var name = Wrapped(mapName, modes is null ? 4 : 3);
        List<SignLine> lines = [new(rule), .. modes is null ? Array.Empty<SignLine>() : new[] { modes.Value }, .. name.Select(line => new SignLine(line, Bold: true)), new(rule)];
        if (lines.Count > 4) lines.RemoveAt(lines.Count - 1);
        if (lines.Count > 4) lines.RemoveAt(0);
        return lines;
    }

    private static List<string> Wrapped(string text, int most)
    {
        var lines = new List<string>();
        foreach (var word in text.Split(' '))
            if (lines.Count > 0 && (lines.Count == most || SignFont.Width($"{lines[^1]} {word}", bold: true) <= SignFont.LineWidth))
                lines[^1] = $"{lines[^1]} {word}";
            else
                lines.Add(word);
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
