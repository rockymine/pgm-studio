using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>One rectangle of a building's plan, touching the others along a whole edge as <see cref="WingJoints"/> judges.</summary>
/// <param name="Rect">The columns the wing stands on, its walls included.</param>
/// <param name="Spec">Its height, its roof and how it meets its neighbour.</param>
public readonly record struct Wing(ColumnRect Rect, WingSpec Spec = default)
{
    /// <inheritdoc cref="WingSpec.StoreysHigh"/>
    public int StoreysHigh => Spec.StoreysHigh;

    /// <inheritdoc cref="WingSpec.Ridge"/>
    public RidgeAxis? Ridge => Spec.Ridge;

    /// <inheritdoc cref="WingSpec.Projects"/>
    public bool Projects => Spec.Projects;

    /// <summary>The roof this wing wears: the building's, with the form, pitch and slab it states itself.</summary>
    public RoofStyle RoofOver(RoofStyle roof) => roof with
    {
        Form = Spec.Form ?? roof.Form, Pitch = Math.Max(1, Spec.Pitch > 0 ? Spec.Pitch : roof.Pitch), Slab = Spec.RoofSlab ?? roof.Slab,
    };

    /// <summary>Whether this wing still stands at a storey, counted from 0 at the ground.</summary>
    public bool Reaches(int level) => StoreysHigh <= 0 || level < StoreysHigh;

    /// <summary>Whether the ridge runs along x: as <see cref="Ridge"/> states, else along the longer side, and x on a square.</summary>
    public bool RidgeAlongX => Ridge is { } stated ? stated == RidgeAxis.AlongX : Rect.Depth <= Rect.Width;

    /// <summary>The two sides the ridge runs out to, low end first.</summary>
    public IReadOnlyList<Side> GableEnds => RidgeAlongX ? [Side.West, Side.East] : [Side.North, Side.South];

    /// <summary>The wing on an image turned by <paramref name="turn"/>, where a square one states its ridge.</summary>
    public Wing Settled(Turn turn) => Ridge is null && Rect.Width == Rect.Depth
        ? this with { Spec = Spec with { Ridge = RidgeAxis.AlongX.Turned(turn) } } : this;
}
