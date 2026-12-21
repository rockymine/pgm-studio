using System.Reflection;
using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Build.Tests;

/// <summary>A line becomes columns in one place, <see cref="Shape.Line(IReadOnlyList{double[]}, double, StrokeEdge, uint)"/>;
/// a new method turning points into columns fails here until it is named.</summary>
public class LineRasterTests
{
    private static readonly string[] Named =
    [
        "PgmStudio.Build.Composition.Derive.CellFlow.Ribbon",
        "PgmStudio.Build.Composition.Derive.CellRoutes.Without",
        "PgmStudio.Build.Dressing.Decorator.Columns",
        "PgmStudio.Build.Dressing.Decorator.Written",
        "PgmStudio.Build.Dressing.FluidBed.BasinCells",
        "PgmStudio.Build.Dressing.FluidBed.Cells",
        "PgmStudio.Build.Dressing.FluidBed.PoolCells",
        "PgmStudio.Build.Dressing.FluidBed.PoolShoreCells",
        "PgmStudio.Build.Dressing.FluidBed.RingCells",
        "PgmStudio.Build.Dressing.FluidBed.ShoreCells",
        "PgmStudio.Build.Render.StructureFinder.Ring",
        "PgmStudio.Build.Render.Transect.Beside",
        "PgmStudio.Build.Render.Transect.Sampled",
        "PgmStudio.Build.Scan.LaidColumns.Attributed",
        "PgmStudio.Domain.RoomFrames.Absolute",
        "PgmStudio.Geom.Algorithms.StrokeFill.Cells",
        "PgmStudio.Geom.Shape.Inside",
    ];

    [Test]
    public async Task Only_the_named_methods_turn_points_into_columns()
    {
        var assemblies = new[] { typeof(Shape), typeof(FluidBed), typeof(PgmStudio.Domain.RoomFrames), typeof(PgmStudio.World.WorldProvenance) }
            .Select(type => type.Assembly);
        var found = assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
                                                | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName && TakesPoints(method) && YieldsColumns(method.ReturnType))
                .Select(method => $"{type.FullName}.{method.Name}"))
            .Distinct().Order(StringComparer.Ordinal).ToList();
        await Assert.That(found).IsEquivalentTo(Named.Order(StringComparer.Ordinal).ToList());
    }

    [Test]
    public async Task Polyline_measures_and_draws_nothing()
    {
        var members = typeof(Polyline).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(method => method.Name).Distinct().Order(StringComparer.Ordinal).ToList();
        await Assert.That(members).IsEquivalentTo(new[] { "IsClosed", "Length", "Nearest" });
        await Assert.That(typeof(Shape).Assembly.GetType("PgmStudio.Geom.WallLine")).IsNull();
        await Assert.That(typeof(Shape).Assembly.GetType("PgmStudio.Geom.Relief.LineFix")).IsNull();
    }

    private static bool TakesPoints(MethodInfo method)
    {
        var parameters = method.GetParameters().Select(parameter => parameter.ParameterType).ToList();
        return parameters.Any(IsPoints) || parameters.Count(IsCell) >= 2;
    }

    private static bool IsPoints(Type type) =>
        type == typeof(double[][]) || (type.IsGenericType && type.GenericTypeArguments.Length == 1
                                       && type.GetGenericTypeDefinition() is var shape
                                       && shape == typeof(IReadOnlyList<>)
                                       && (type.GenericTypeArguments[0] == typeof(double[]) || IsCell(type.GenericTypeArguments[0])));

    private static bool YieldsColumns(Type type) =>
        type.GetInterfaces().Append(type)
            .Any(face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(IEnumerable<>) && IsCell(face.GenericTypeArguments[0]));

    private static bool IsCell(Type type) =>
        type == typeof(Column)
        || (type.GetProperty("X")?.PropertyType == typeof(int) && type.GetProperty("Z")?.PropertyType == typeof(int))
        || (type.IsGenericType && type.FullName?.StartsWith("System.ValueTuple", StringComparison.Ordinal) == true
            && type.GenericTypeArguments.Length >= 2
            && type.GenericTypeArguments[0] == typeof(int) && type.GenericTypeArguments[1] == typeof(int)
            && (type.GenericTypeArguments.Length == 2 || type.GenericTypeArguments[2] != typeof(int)));
}
