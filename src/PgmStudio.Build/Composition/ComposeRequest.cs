using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>
/// The composer's input: how many players, how many teams, which symmetry, and the seed driving every random
/// choice downstream. Validated at construction — bad combinations (an unsupported team count, a symmetry
/// mode that team count can't fan) throw immediately rather than surfacing as a confusing failure deep inside
/// generation.
/// </summary>
public sealed class ComposeRequest
{
    public int PlayersPerTeam { get; }
    public int Teams { get; }
    public FoldMode Symmetry { get; }
    public ulong Seed { get; }
    public int Cell { get; }

    /// <summary>Blocks per proxy cell when a request does not name one — the scale the composer draws on.
    /// Four because every width the structure rules state is in blocks
    /// (<see cref="UnitTuning.CorridorBlocks"/> runs 12·14·16·16·22 up the bands), and a four-block cell
    /// lands three of those five on a whole cell where a five-block cell lands none. Every caller that has
    /// to supply a cell reads it here rather than restating the number.</summary>
    public const int DefaultCell = 4;

    /// <param name="playersPerTeam">The wanted players of a team, brought into 6 to 47.</param>
    /// <param name="teams">2 or 4.</param>
    /// <param name="symmetry">Null is rot_180 for 2 teams and rot_90 for 4.</param>
    /// <param name="seed">Drives every random draw; the same seed gives the same plan.</param>
    /// <param name="cell">Blocks per proxy cell of the plan grid.</param>
    public ComposeRequest(int playersPerTeam, int teams = 2, FoldMode? symmetry = null, ulong seed = 0,
                          int cell = DefaultCell)
    {
        PlayersPerTeam = Math.Clamp(playersPerTeam, 6, SizeBands.Players(SizeBands.Centi).High);

        if (teams != 2 && teams != 4)
            throw new ArgumentException($"`teams` {teams} is not 2 or 4");
        Teams = teams;

        Symmetry = symmetry ?? (teams == 4 ? FoldMode.Rot90 : FoldMode.Rot180);
        if (teams == 4 && Symmetry != FoldMode.Rot90)
            throw new ArgumentException($"`symmetry` '{Symmetry.Word()}' with 4 teams is not rot_90");
        if (teams == 2 && Symmetry is not (FoldMode.Rot180 or FoldMode.MirrorX or FoldMode.MirrorZ))
            throw new ArgumentException($"`symmetry` '{Symmetry.Word()}' with 2 teams is not one of rot_180, mirror_x, mirror_z");

        Seed = seed;

        if (cell <= 0) throw new ArgumentException($"`cell` {cell} is less than 1");
        Cell = cell;
    }
}
