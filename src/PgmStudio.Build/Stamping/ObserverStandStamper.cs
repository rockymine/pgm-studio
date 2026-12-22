using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
namespace PgmStudio.Build.Stamping;

/// <summary>The observer stand: a 2×2 bedrock pad level in a default stone platform, with one, two or four sign holders.</summary>
public static class ObserverStandStamper
{
    /// <summary>A holder's two wall cells, its map-name and authors sign cells and the way the signs face, on the
    /// side of the pad <c>Side</c> names, all relative to the anchor.</summary>
    private readonly record struct Holder(
        (int Dx, int Dz) WallA, (int Dx, int Dz) WallB,
        (int Dx, int Dz) MapName, (int Dx, int Dz) Authors, Facing Facing);

    private static readonly Dictionary<Facing, Holder> Holders = new()
    {
        [Facing.North] = new((-1, -3), (0, -3), MapName: (-1, -2), Authors: (0, -2), Facing.South),
        [Facing.South] = new((-1, 2), (0, 2), MapName: (0, 1), Authors: (-1, 1), Facing.North),
        [Facing.West] = new((-3, -1), (-3, 0), MapName: (-2, 0), Authors: (-2, -1), Facing.East),
        [Facing.East] = new((2, -1), (2, 0), MapName: (1, -1), Authors: (1, 0), Facing.West),
    };

    /// <summary>Every column the stand covers: its platform, one block wider than the pad and the holders.</summary>
    public static IEnumerable<(int X, int Z)> Footprint(int anchorX, int anchorZ, IReadOnlyList<Facing> sides)
    {
        var cells = Pad(0, 0).Concat(sides.SelectMany(side =>
        {
            var holder = Holders[side];
            return new[] { holder.WallA, holder.WallB, holder.MapName, holder.Authors }.Select(cell => (cell.Dx, cell.Dz));
        })).ToList();
        for (var x = cells.Min(cell => cell.Item1) - 1; x <= cells.Max(cell => cell.Item1) + 1; x++)
            for (var z = cells.Min(cell => cell.Item2) - 1; z <= cells.Max(cell => cell.Item2) + 1; z++)
                yield return (anchorX + x, anchorZ + z);
    }

    private static IEnumerable<(int X, int Z)> Pad(int anchorX, int anchorZ)
    {
        for (var dx = -1; dx <= 0; dx++)
            for (var dz = -1; dz <= 0; dz++)
                yield return (anchorX + dx, anchorZ + dz);
    }

    /// <summary>The lowest floor at or above <paramref name="wantedY"/> that leaves the stand's own footprint
    /// clear of everything the board already builds there.
    ///
    /// <para>The stand is <b>stamped, not fitted</b>: its floor course is bedrock written over whatever occupies
    /// those cells. A height derived from a nominal ground level knows nothing about a bridge, a keep or a made
    /// thing standing at the board's centre, so the floor is seated above the highest block in its own footprint
    /// rather than taken on trust. A footprint with nothing over it keeps <paramref name="wantedY"/> exactly.
    /// </para></summary>
    public static int ClearFloorAt(VoxelWorld world, IEnumerable<(int X, int Z)> footprint, int wantedY)
    {
        var highest = int.MinValue;
        foreach (var (x, z) in footprint)
            for (var y = VoxelWorld.MaxHeight - 1; y >= wantedY; y--)
                if (world.GetBlock(x, y, z).Id != Blocks.Air)
                {
                    highest = Math.Max(highest, y);
                    break;
                }

        return highest == int.MinValue ? wantedY : highest + 1;
    }


    /// <summary>The thing the observer stand is claimed for.</summary>
    public static readonly PieceId Owner = new(PieceKinds.Observer, PieceKinds.Observer, 0);

    /// <summary>The stand, its origin on the pad's anchor corner, floor at y 0, a holder on each of <paramref name="sides"/>.</summary>
    /// <param name="sides">The sides of the pad that carry a holder.</param>
    /// <param name="mapName">What the signs call the map.</param>
    /// <param name="authors">Who made it; empty leaves the authors signs off.</param>
    /// <param name="gamemodes">What the map is played as; empty leaves the mode line off.</param>
    /// <param name="block">The block the pad and holders are laid in.</param>
    /// <param name="platformBlock">The block the default platform is laid in.</param>
    public static Stamp Stand(IReadOnlyList<Facing> sides, string mapName,
                              IReadOnlyList<string> authors, IReadOnlyList<string> gamemodes,
                              int block = Blocks.Bedrock, int platformBlock = Blocks.Stone)
    {
        var pad = Pad(0, 0).ToHashSet();
        var floor = StampPart.Of(StampParts.Floor, pad.Select(column => (column.X, 0, column.Z)), block);
        var platform = StampPart.Of(StampParts.Platform,
            Footprint(0, 0, sides).Where(column => !pad.Contains(column)).Select(column => (column.X, 0, column.Z)), platformBlock);
        var holders = StampPart.Of(StampParts.Holders, sides.SelectMany(side => new[] { Holders[side].WallA, Holders[side].WallB })
            .Select(cell => (cell.Dx, 1, cell.Dz)), block);

        var nameLines = MapNameSign(mapName, gamemodes);
        var authorLines = AuthorsSign(authors);
        var signs = new List<(int X, int Y, int Z, Facing Facing, IReadOnlyList<SignLine> Lines)>();
        foreach (var side in sides)
        {
            var holder = Holders[side];
            signs.Add((holder.MapName.Dx, 1, holder.MapName.Dz, holder.Facing, nameLines));
            if (authorLines is not null)
                signs.Add((holder.Authors.Dx, 1, holder.Authors.Dz, holder.Facing, authorLines));
        }
        return new Stamp([floor, platform, holders, SignBuilder.WallSigns(StampParts.Signs, signs)]);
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

    /// <summary>The authors sign, or null where the map names nobody: a heading over three blank lines is
    /// worse than no sign, and the studio has no name of its own to write there.</summary>
    private static IReadOnlyList<SignLine>? AuthorsSign(IReadOnlyList<string> authors)
    {
        if (authors.All(string.IsNullOrWhiteSpace)) return null;
        var lines = new List<SignLine> { new("made by", Italic: true) };
        foreach (var a in authors.Where(name => !string.IsNullOrWhiteSpace(name)).Take(3)) lines.Add(new SignLine(a));
        return lines;
    }
}
