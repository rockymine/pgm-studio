using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>Writes a wing's words the way every document spells them, camel-cased (<c>alongX</c>, <c>gable</c>),
/// whichever serializer options the document is written with.</summary>
public sealed class WingWordConverter<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.CamelCase) where T : struct, Enum;

/// <summary>
/// Which roof a house wears. They are the same building underneath — every one of them is a height field over
/// the same plan (<c>RoofField</c>) — which is why one stamper builds all six.
/// </summary>
[JsonConverter(typeof(WingWordConverter<RoofForm>))]
public enum RoofForm
{
    /// <summary>Two slopes meeting at a ridge that runs the length of the building.</summary>
    Gable,

    /// <summary>A lid over the walls: the shell a wool structure and a spawn have always had, and the only form
    /// that can carry a hole.</summary>
    Flat,

    /// <summary>Four slopes, one off every wall, meeting at a ridge along the building's length — a pyramid
    /// where the footprint is square, because the ridge has no length left to run along.</summary>
    Hip,

    /// <summary>A barn roof: each slope steep for its first courses in from the eave, then shallow to the
    /// ridge, so the building carries a usable volume under a roof that still sheds.</summary>
    Gambrel,

    /// <summary>One plane, low at the front wall and climbing to the back — a lean-to. Read and built, and
    /// complained of wherever a style states it (<c>HS14</c>).</summary>
    Shed,

    /// <summary>A gable whose two slopes climb at different rates, so they meet off centre: short and steep
    /// over the front, long and shallow over the back.</summary>
    Saltbox,
}

/// <summary>Which way a wing's ridge runs, where its own proportions are not what should decide.</summary>
[JsonConverter(typeof(WingWordConverter<RidgeAxis>))]
public enum RidgeAxis
{
    /// <summary>Along x, so the slopes are taken across z.</summary>
    AlongX,

    /// <summary>Along z, so the slopes are taken across x.</summary>
    AlongZ,
}

/// <summary>What a <see cref="Turn"/> does to a <see cref="RidgeAxis"/>.</summary>
public static class RidgeAxes
{
    /// <summary>The axis a ridge runs along once <paramref name="turn"/> is made.</summary>
    public static RidgeAxis Turned(this RidgeAxis ridge, Turn turn) => !turn.Transposes() ? ridge
        : ridge == RidgeAxis.AlongX ? RidgeAxis.AlongZ : RidgeAxis.AlongX;
}

/// <summary>What a wing states about itself apart from where it stands.</summary>
/// <param name="StoreysHigh">How many of the house's storeys stand on it, 0 for all.</param>
/// <param name="Form">The roof it wears, or absent for the building's.</param>
/// <param name="Pitch">How steeply its roof climbs, or 0 for the building's.</param>
/// <param name="RoofSlab">The slab its roof climbs in halves with, or absent for none.</param>
/// <param name="Ridge">Which way its ridge runs, or absent to follow its proportions.</param>
/// <param name="Projects">Whether its roof and upper storeys run on across the hall.</param>
public readonly record struct WingSpec(
    int StoreysHigh = 0, RoofForm? Form = null, int Pitch = 0, int? RoofSlab = null,
    RidgeAxis? Ridge = null, bool Projects = false);

/// <summary>
/// One wing as an author drew it: the two opposite corners of its rectangle, and everything it states about
/// itself.
///
/// <para>The corners are <b>doubles in any order</b>, because that is what a drag produces — an author pulling
/// up-left and one pulling down-right placed the same building — and they are floored and normalized on the
/// way to a <c>Wing</c>. What the wing states is the very same <see cref="WingSpec"/> the model
/// carries, rather than a second copy of its fields under the same names, so a wing cannot mean one thing in
/// a document and another in the building raised from it.</para>
/// </summary>
/// <param name="Corners">Exactly two opposite <c>[x, z]</c> corners.</param>
/// <param name="Spec">How tall, what roof, which way the ridge runs, and whether it projects. Every field
/// optional: a wing that states nothing is a rectangle wearing the building's own everything, which is what
/// every wing meant before there was anything else to say.</param>
public sealed record AuthoredWing(IReadOnlyList<double[]> Corners, WingSpec Spec = default);
