using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Minecraft.Stamping;

/// <summary>
/// Stamps the observer/default-spawn stand (docs/world-export/sketch-world-export.md §2b): a 2×2 bedrock pad the
/// observer stands on the middle of, and one, two or four sign holders around it. A holder is a 1×2 bedrock wall
/// one row out from the pad, and the row between them carries its two wall signs facing the pad; viewed from the
/// pad, the left sign is the map name (<c>=== / [{gamemodes}] / {name} (bold) / ===</c>) and the right sign the
/// authors (<c>made by (italic) / {authors}</c>). Anchored on the integer corner <c>(anchorX, anchorZ)</c>, the
/// pad covering <c>anchorX-1 .. anchorX</c> by <c>anchorZ-1 .. anchorZ</c>; the floor course under the pad, the
/// sign rows and the holders sits at <c>floorY</c>, and the observer stands on top.
/// </summary>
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

    /// <summary>The sides of the pad that carry a holder, and whether the observer's yaw has to turn to face
    /// it.
    ///
    /// <para>An observer standing on the middle — every image of its corner under the board's symmetry within a
    /// block of it, which a mirror board's mirror line and a turned board's centre both are — gets a holder
    /// toward each of the two teams on a two-team board, on the cardinal axis nearest the line between their
    /// spawns, and one on every side otherwise. An observer off the middle gets a single holder on the side
    /// toward the board's centre, and is turned to face it, so it spawns looking over the signs into the
    /// middle. A board with no symmetry has no middle: the single holder stands in front of the yaw the
    /// observer was given.</para></summary>
    /// <param name="anchorX">The integer corner the pad is anchored on, X.</param>
    /// <param name="anchorZ">The same corner's Z.</param>
    /// <param name="yaw">The yaw the observer was stated with, in degrees.</param>
    /// <param name="mode">The board's symmetry mode, or null for none.</param>
    /// <param name="centerX">The symmetry's centre, X.</param>
    /// <param name="centerZ">The symmetry's centre, Z.</param>
    /// <param name="teamSpawns">Every team spawn's team and point.</param>
    public static (IReadOnlyList<Facing> Sides, double? Yaw) Sides(
        int anchorX, int anchorZ, double yaw, string? mode, double centerX, double centerZ,
        IReadOnlyList<(string Team, double X, double Z)> teamSpawns)
    {
        var order = Symmetry.Order(mode);
        if (order == 1)
            return ([Toward(-Math.Sin(yaw * Math.PI / 180), Math.Cos(yaw * Math.PI / 180))], null);

        var onTheMiddle = Enumerable.Range(1, order - 1)
            .Select(k => Symmetry.Point(anchorX, anchorZ, mode, centerX, centerZ, k))
            .All(image => Math.Abs(image.X - anchorX) <= 1 && Math.Abs(image.Z - anchorZ) <= 1);
        if (!onTheMiddle)
        {
            var side = Toward(centerX - anchorX, centerZ - anchorZ);
            return ([side], YawToward(side));
        }

        var teams = teamSpawns.GroupBy(spawn => spawn.Team).ToList();
        if (teams.Count != 2) return (PgmStudio.Geom.Sides.All, null);
        var (one, other) = (teams[0].First(), teams[1].First());
        return Math.Abs(other.X - one.X) >= Math.Abs(other.Z - one.Z)
            ? ([Facing.West, Facing.East], null)
            : ([Facing.North, Facing.South], null);
    }

    /// <summary>The cardinal side a direction leans into most, east–west on a tie.</summary>
    private static Facing Toward(double dx, double dz) =>
        Math.Abs(dx) >= Math.Abs(dz) ? dx >= 0 ? Facing.East : Facing.West : dz >= 0 ? Facing.South : Facing.North;

    /// <summary>The yaw of a player looking toward a side: Minecraft's, where 0 looks south and 90 west.</summary>
    private static double YawToward(Facing side) => side switch
    {
        Facing.South => 0,
        Facing.West => 90,
        Facing.North => 180,
        _ => 270,
    };

    /// <summary>Every column the stand's floor course covers: the pad, and each holder's sign row and wall.
    /// </summary>
    public static IEnumerable<(int X, int Z)> Footprint(int anchorX, int anchorZ, IReadOnlyList<Facing> sides)
    {
        for (var dx = -1; dx <= 0; dx++)
        for (var dz = -1; dz <= 0; dz++)
            yield return (anchorX + dx, anchorZ + dz);
        foreach (var side in sides)
        {
            var holder = Holders[side];
            foreach (var (dx, dz) in new[] { holder.WallA, holder.WallB, holder.MapName, holder.Authors })
                yield return (anchorX + dx, anchorZ + dz);
        }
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

    /// <summary>Stamps the pad and a holder on each of <paramref name="sides"/> at
    /// <paramref name="anchorX"/>/<paramref name="anchorZ"/>, floor course at <paramref name="floorY"/>, named
    /// <paramref name="mapName"/>.</summary>
    /// <param name="world">The world the stand is written into.</param>
    /// <param name="anchorX">The integer corner the pad is anchored on, X.</param>
    /// <param name="anchorZ">The same corner's Z.</param>
    /// <param name="floorY">The bedrock floor course; the observer stands one above it.</param>
    /// <param name="sides">The sides of the pad that carry a holder (<see cref="Sides"/>).</param>
    /// <param name="mapName">What the signs call the map.</param>
    /// <param name="authors">Who made it. Empty leaves every authors sign off rather than standing a heading
    /// over nothing — <c>EX6</c> is where that is said out loud.</param>
    /// <param name="gamemodes">What the map is played as, in the order the map declares them — the same set
    /// the <c>&lt;gamemode&gt;</c> element carries, since both are read off the objectives. Two or three are
    /// written as one label (<c>[CTW/DTM]</c>), because a map that carries a wool and a monument is played as
    /// both. Empty leaves the line off: a board with nothing to win has no mode to name, and a made-up one
    /// would be the first thing every player reads.</param>
    public static void Stamp(VoxelWorld world, int anchorX, int anchorZ, int floorY, IReadOnlyList<Facing> sides,
                             string mapName, IReadOnlyList<string> authors, IReadOnlyList<string> gamemodes)
    {
        foreach (var (x, z) in Footprint(anchorX, anchorZ, sides))
            world.SetBlock(x, floorY, z, Blocks.Bedrock);

        var nameLines = MapNameSign(mapName, gamemodes);
        var authorLines = AuthorsSign(authors);

        foreach (var side in sides)
        {
            var holder = Holders[side];
            world.SetBlock(anchorX + holder.WallA.Dx, floorY + 1, anchorZ + holder.WallA.Dz, Blocks.Bedrock);
            world.SetBlock(anchorX + holder.WallB.Dx, floorY + 1, anchorZ + holder.WallB.Dz, Blocks.Bedrock);
            SignBuilder.PlaceWallSign(world, anchorX + holder.MapName.Dx, floorY + 1, anchorZ + holder.MapName.Dz,
                                      holder.Facing, nameLines);
            if (authorLines is not null)
                SignBuilder.PlaceWallSign(world, anchorX + holder.Authors.Dx, floorY + 1,
                                          anchorZ + holder.Authors.Dz, holder.Facing, authorLines);
        }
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
