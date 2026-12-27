using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.ControlPoints;

/// <summary>What a control point states.</summary>
/// <param name="Size">The edge of its pad.</param>
/// <param name="Shape">The shape of its pad, a <see cref="ControlPointShapes"/> word.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
/// <param name="Falls">How far the ground falls under each column, once read.</param>
public sealed record ControlPointSettings(int Size, string Shape, string? Layer = null, IReadOnlyList<ColumnCourse>? Falls = null) : IOnLayer;
