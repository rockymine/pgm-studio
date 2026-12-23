using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>
/// What a pad is <b>for</b>, which is the whole of what decides its size at block-centre parity.
///
/// <para>A pad marking a place covers only the blocks its marker touches — one where the marker is a block's
/// centre, four where it is the corner they share. A pad a player arrives on is grown past that, because a
/// team standing on a single block is a team standing in each other.</para>
/// </summary>
public enum PadUse
{
    /// <summary>The smallest square the parity allows. What marks a place: the block a generator's stack
    /// lands on, where the ground beside it is nobody's business.</summary>
    Marker,

    /// <summary>Grown to the square somebody arrives on, where the ground it is fitted into holds one. What a
    /// spawn room and a wool room lay.</summary>
    Standing,
}

/// <summary>
/// The marked square of floor something enters the match on: a player, a wool, a spawner's stack. A pad is
/// laid <b>into</b> the floor rather than standing on it, and its centre is the point the exported element
/// names (<c>WX5</c>) — so the pad is the ground truth and the marker only asks for one.
///
/// <para><b>The size is the marker's parity and what the pad is for</b> (<c>WX3</c>). A marker on a block
/// grid line straddles it and takes <see cref="Straddling"/> either way. A marker at a block centre takes
/// <see cref="Narrow"/> — its own block and nothing else — where the pad marks a place, and
/// <see cref="Centred"/> where somebody stands on it, narrowing back where the ground cannot hold that. The
/// pad is always square, which is why a marker whose two axes disagree has no pad at all —
/// <see cref="MixedParity"/>.</para>
///
/// <para><b>It belongs to no structure.</b> Ground that constrains a pad — a room's interior, inset by the
/// clearance it keeps to its walls — is passed to <see cref="Fit"/>; open ground passes none, and the pad then
/// lands exactly where its marker asked.</para>
/// </summary>
/// <param name="MinX">The low block coordinate of the square, inclusive.</param>
/// <param name="MinZ">The low block coordinate on the other axis, inclusive.</param>
/// <param name="Size">Its side, in blocks.</param>
/// <param name="Shifted">Whether the fit moved it off its marker to stay inside the ground it was given
/// (<c>WX4</c>). The exported point follows the pad, so a shift is author-visible.</param>
public readonly record struct SpawnPad(int MinX, int MinZ, int Size, bool Shifted)
{
    /// <summary>The columns the pad covers.</summary>
    public ColumnRect Footprint => ColumnRect.FromSize(MinX, MinZ, Size, Size);

    /// <summary>The side of a pad whose marker stands on a grid line, which it straddles.</summary>
    public const int Straddling = 2;

    /// <summary>The side a <see cref="PadUse.Standing"/> pad takes at block-centre parity: the marker's own
    /// block and the ring around it.</summary>
    public const int Centred = 3;

    /// <summary>The marker's own block and nothing around it — what a <see cref="PadUse.Marker"/> pad is at
    /// block-centre parity, and what a <see cref="PadUse.Standing"/> one narrows to where the ground cannot
    /// hold the ring.</summary>
    public const int Narrow = 1;

    /// <summary>The pad's centre — the point the export emits. A whole block coordinate for a
    /// <see cref="Straddling"/> pad, a block centre (.5) for the two odd ones.</summary>
    public double CenterX => MinX + Size / 2.0;

    /// <inheritdoc cref="CenterX"/>
    public double CenterZ => MinZ + Size / 2.0;

    /// <summary>Whether <paramref name="coordinate"/> sits on a block grid line (integer) as opposed to a
    /// block centre (.5) — the parity that picks the size.</summary>
    public static bool IsGridLine(double coordinate) => coordinate == Math.Floor(coordinate);

    /// <summary>Whether a marker's block-lattice parity differs between axes (<c>WX3</c>). A pad is square,
    /// so a grid-line x with a block-centre z has no pad and refuses at validation.</summary>
    public static bool MixedParity(double markerX, double markerZ) =>
        IsGridLine(markerX) != IsGridLine(markerZ);

    /// <summary>The nearest marker whose two axes share a parity (<c>WX3</c>). A marker centred in ground that
    /// is odd across one axis only lands mixed, so the block-centre axis moves half a block onto the grid line
    /// below it. Read in whatever frame the caller states its marker in — a piece-relative offset or a world
    /// coordinate — so it never clamps.</summary>
    public static (double X, double Z) SameParity(double markerX, double markerZ)
    {
        if (!MixedParity(markerX, markerZ)) return (markerX, markerZ);
        return IsGridLine(markerX)
            ? (markerX, markerZ - 0.5)
            : (markerX - 0.5, markerZ);
    }

    /// <summary>The pad marking <paramref name="at"/> on open ground, or null where the marker fits none.</summary>
    public static SpawnPad? Marking(Pt at)
    {
        var (markerX, markerZ) = SameParity(at.X, at.Z);
        return Fit(markerX, markerZ, allowed: null, PadUse.Marker);
    }

    /// <summary>The columns a pad of <paramref name="size"/> covers where its marker asks for it, whatever ground holds it.</summary>
    public static ColumnRect Asked(double markerX, double markerZ, int size)
    {
        return ColumnRect.FromSize(Low(markerX), Low(markerZ), size, size);

        int Low(double marker) => IsGridLine(marker) ? (int)marker - size / 2 : (int)Math.Floor(marker) - (size - 1) / 2;
    }

    /// <summary>
    /// The pad a marker asks for, inside the ground it is allowed (<c>WX3</c>/<c>WX4</c>): the parity picks
    /// the size, then the square is clamped to keep both ends inside <paramref name="allowed"/> and flags
    /// itself where the clamp moved it.
    ///
    /// <para><paramref name="allowed"/> is the ground a pad must stay within — a room's interior already
    /// inset by the clearance it keeps to its walls. <b>Null is open ground</b>: nothing to clamp to, nothing
    /// to narrow against, so the pad lands on its marker at the size the parity asks for.</para>
    ///
    /// <para>Null where the ground is too small for any pad, which is the caller's to report.</para>
    /// </summary>
    public static SpawnPad? Fit(double markerX, double markerZ, ColumnRect? allowed, PadUse use)
    {
        // Open ground holds any square, so it never narrows; ground that holds the centred one on only a
        // single axis narrows both, because the pad is square.
        var holdsCentred = allowed is not { } ground
            || (Centred <= ground.MaxX - ground.MinX && Centred <= ground.MaxZ - ground.MinZ);
        var size = IsGridLine(markerX) ? Straddling
            : use == PadUse.Standing && holdsCentred ? Centred
            : Narrow;

        var asked = Asked(markerX, markerZ, size);
        var (idealX, idealZ) = (asked.MinX, asked.MinZ);
        if (allowed is not { } within) return new SpawnPad(idealX, idealZ, size, Shifted: false);

        if (size > within.MaxX - within.MinX || size > within.MaxZ - within.MinZ) return null;
        var placedX = Math.Min(Math.Max(idealX, within.MinX), within.MaxX - size);
        var placedZ = Math.Min(Math.Max(idealZ, within.MinZ), within.MaxZ - size);
        return new SpawnPad(placedX, placedZ, size, placedX != idealX || placedZ != idealZ);
    }
}
