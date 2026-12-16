using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Build.Stamping;

/// <summary>
/// Stamps the build region's outline into the world as an unpowered redstone line at y=1 (docs/generator/
/// rules-history.md ST5) — a marker read from below or in an editor, telling where players may build without putting
/// a block anywhere near the play surface.
/// <para>The line keeps one air block clear of the build region, so it sits two blocks out from its edge, and
/// it holds that same clearance from terrain — which is what pulls a line back where terrain overhangs the
/// region. Only the edges that face the void carry a line: an edge docked against terrain is already marked
/// by the terrain. Where two void-facing edges meet at a convex corner the two lines turn into each other, so
/// a region hanging free in the void is ringed rather than bracketed.</para>
/// <para>Coordinates are absolute world blocks — the caller has already fanned the areas across the symmetry
/// orbit, which is what makes the marker symmetric with them.</para>
/// </summary>
public static class BuildMarkerStamper
{
    /// <summary>Air blocks kept between the marker and both the build region and the terrain.</summary>
    public const int Clearance = 1;

    /// <summary>How far out from a build edge the marker sits — the clearance plus the marker's own block.</summary>
    public const int Offset = Clearance + 1;

    /// <summary>The marker's Y: one above the world floor, far below every play surface.</summary>
    public const int MarkerY = 1;

    /// <summary>The part name of a build outline.</summary>
    public const string OutlinePart = "outline";

    /// <summary>The thing a build outline is owned as.</summary>
    public static readonly StampId Owner = new("outline", "build", 0);

    private static readonly (int X, int Z)[] Sides = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly (int First, int Second)[] Corners = [(0, 2), (0, 3), (1, 2), (1, 3)];

    /// <summary>The outline of <paramref name="areas"/> less <paramref name="holes"/>, as unpowered wire at
    /// <see cref="MarkerY"/>; <paramref name="surfaceTop"/> keys are the terrain footprint.</summary>
    public static Stamp Outline(
        IEnumerable<ColumnRect> areas, IEnumerable<ColumnRect> holes, IReadOnlyDictionary<(int X, int Z), int> surfaceTop) =>
        new(Owner, ProvenancePass.Structure,
            [StampPart.Of(OutlinePart, MarkerCells(areas, holes, surfaceTop).Select(cell => (cell.X, MarkerY, cell.Z)), Blocks.RedstoneWire)]);

    /// <summary>The columns the outline runs through, ordered by z then x.</summary>
    public static IReadOnlyList<(int X, int Z)> MarkerCells(
        IEnumerable<ColumnRect> areas, IEnumerable<ColumnRect> holes, IReadOnlyDictionary<(int X, int Z), int> surfaceTop)
    {
        var build = Columns.Of(areas.ToList()).Except(Columns.Of(holes.ToList()));
        if (build.IsEmpty) return [];
        var taken = build.Union(Columns.Of(surfaceTop.Keys));
        var facesVoid = Sides.Select(side => build.Except(taken.Shifted(-side.X, -side.Z))).ToArray();
        var marker = Columns.Empty;
        for (var side = 0; side < Sides.Length; side++)
            marker = marker.Union(facesVoid[side].Shifted(Sides[side].X * Offset, Sides[side].Z * Offset));
        foreach (var (first, second) in Corners)
        {
            var turning = facesVoid[first].Intersect(facesVoid[second]);
            var (a, b) = (Sides[first], Sides[second]);
            for (var step = 1; step <= Offset; step++)
                marker = marker.Union(turning.Shifted(a.X * step + b.X * Offset, a.Z * step + b.Z * Offset))
                               .Union(turning.Shifted(a.X * Offset + b.X * step, a.Z * Offset + b.Z * step));
        }
        return [.. marker.Except(taken.Grown(Clearance, Neighbours.Eight))
                         .Select(cell => ((int X, int Z))cell).OrderBy(cell => cell.Z).ThenBy(cell => cell.X)];
    }
}
