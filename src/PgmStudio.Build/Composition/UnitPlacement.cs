using PgmStudio.Geom;
namespace PgmStudio.Build.Composition;

/// <summary>
/// Where a finished team unit sits <b>across</b> the symmetry axis — the placement half of "build the unit,
/// then place it".
///
/// <para>The allocator lays a unit out around a hub whose lateral span it centres on the axis, and the
/// frontline is then seated onto whatever run the hub offers. So the face — the front-most row of terrain,
/// which is the only thing the mid actually docks — ends up wherever hub seating happened to put it. Under a
/// laterally-flipping symmetry that is the wrong anchor: the opposing image reflects <c>v</c>, so an
/// off-centre face and its own image land on opposite sides of the axis and <see cref="MidCarver"/> must span
/// the hull of both, leaving band that borders neither front.</para>
///
/// <para>This re-anchors the unit on its face. The unit is translated across the axis so the face is centred
/// on the axis point, which makes the face and its image coincide and the band exactly the face. Nothing
/// inside the unit moves relative to anything else — the funnel is preserved, because a face seated
/// off-centre <em>on its hub</em> stays off-centre on its hub; what changes is that the hub, not the face,
/// is now the thing allowed to sit off the axis. The two hubs consequently do not mirror onto the same
/// lateral position, which is the point.</para>
///
/// <para>A mirror symmetry needs none of this — it preserves the cross axis, so a face already coincides with
/// its image wherever it sits, and re-anchoring would only cost lateral variety.</para>
/// </summary>
public static class UnitPlacement
{
    /// <summary>The frame a symmetry grows its unit in: local x runs across the axis, local z away from it.</summary>
    internal static Frame FrameOf(string symmetry) =>
        Frame.OfSide(default, symmetry == "mirror_x" ? Side.West : Side.South);

    /// <summary>The run across the axis of the unit's front-most row of terrain, or null where it has none.</summary>
    internal static Span? FaceExtent(TeamUnit unit, Frame frame)
    {
        if (unit.Pieces.Count == 0) return null;
        var local = unit.Pieces.Select(piece => frame.ToLocal(piece.Rect)).ToList();
        var front = local.Min(rect => rect.MinZ);
        return local.Where(rect => rect.MinZ == front).Select(rect => rect.X).Aggregate((all, run) => all.Around(run));
    }

    /// <summary>Translate <paramref name="unit"/> across the axis so its face is centred on the axis point,
    /// under a laterally-flipping <paramref name="symmetry"/>; returns it untouched otherwise, and untouched
    /// when it has no terrain to measure.
    ///
    /// <para>An odd face hull cannot centre on whole cells — its midpoint falls between two of them — so the
    /// shift is rounded and the residual half cell is left for the composer's own front-slack gate to judge.
    /// The face-parity law keeps the common case exact.</para></summary>
    public static TeamUnit CentreFaceOnAxis(TeamUnit unit, string symmetry)
    {
        if (!MidCarver.LateralFlip(symmetry)) return unit;
        var frame = FrameOf(symmetry);
        if (FaceExtent(unit, frame) is not { } face) return unit;

        var shift = -(int)Math.Round((face.Min + face.Max) / 2.0, MidpointRounding.AwayFromZero);
        if (shift == 0) return unit;

        var (dx, dz) = frame.Turn.Direction(shift, 0);
        return unit with { Pieces = [.. unit.Pieces.Select(piece => piece with { Rect = piece.Rect.Shifted(dx, dz) })] };
    }
}
