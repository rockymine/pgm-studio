using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>What a composed board is handed over as: the sketch layout this writes and the intent it is played by.</summary>
/// <param name="Layout">The board's ground, each box a shape, in one mirrored group.</param>
/// <param name="Intent">The game played on it.</param>
public sealed record ComposedSketch(SketchLayout Layout, MapIntent Intent)
{
    /// <summary>The sketch of a composed board, each box of its team unit a shape.</summary>
    public static ComposedSketch Of(ComposedStages stages) => Of(stages.Plan, stages.Unit);

    /// <summary>The sketch of a board with no team unit, each island a shape.</summary>
    public static ComposedSketch Of(ComposedBoard plan) => Of(plan, _ => null);

    /// <summary>The sketch of a board, each box of <paramref name="unit"/> a shape.</summary>
    public static ComposedSketch Of(ComposedBoard plan, TeamUnit unit)
    {
        var boxOf = unit.Rects.ToDictionary(rect => rect.Id, rect => rect.Box.Id);
        return Of(plan, id => boxOf.GetValueOrDefault(id));
    }

    /// <summary>A composed board read back from its stored documents, of which the intent alone states the symmetry.</summary>
    public static ComposedSketch Stored(string layoutJson, string intentJson)
    {
        var layout = SketchLayout.Parse(layoutJson) ?? throw new ArgumentException("the stored layout is empty", nameof(layoutJson));
        var intent = JsonSerializer.Deserialize<MapIntent>(intentJson, SketchLayout.Json) ?? throw new ArgumentException("the stored intent is empty", nameof(intentJson));
        layout.Symmetry = intent.Symmetry;
        return new ComposedSketch(layout, intent);
    }

    /// <summary>The layout then the intent as JSON, the text the composer's fingerprint reads.</summary>
    public string Text() => JsonSerializer.Serialize(Layout, SketchLayout.Json) + "\n" + JsonSerializer.Serialize(Intent, SketchLayout.Json);

    private static ComposedSketch Of(ComposedBoard plan, Func<string, string?> boxOf)
    {
        var declared = BoardVoids.Declare(plan);
        var board = new ContactGraph(declared);
        var (intent, roomDoors) = BoardCompiler.Compile(declared, board);
        return new ComposedSketch(Drawn(declared, board, boxOf, roomDoors), intent);
    }

    private static SketchLayout Drawn(
        ComposedBoard plan, ContactGraph board, Func<string, string?> boxOf, IReadOnlyDictionary<string, IReadOnlyList<Side>> roomDoors)
    {
        var land = Land(plan, board, boxOf).ToList();
        List<SketchShape> shapes = [.. land, .. Holes(plan, board)];
        return new SketchLayout
        {
            Setup = new SketchSetup { Bbox = Framed(board, plan.Cell) },
            Symmetry = board.Fold,
            Layers = [SketchLayer.Ground(shapes, [new SketchGroup { Id = "team", Name = "Team island", Mirrors = true, ShapeIds = [.. shapes.Select(shape => shape.Id)] }])],
            Rooms = roomDoors.Count == 0 ? null : roomDoors.ToDictionary(room => room.Key, room => new RoomGround
            {
                Height = plan.Surface,
                Doors = [.. room.Value.Distinct().Select(SideWords.Word)],
            }),
        };
    }

    private static IEnumerable<SketchShape> Land(ComposedBoard plan, ContactGraph board, Func<string, string?> boxOf)
    {
        foreach (var island in board.Islands())
        {
            var first = island.Select(rect => rect.Id).Order(StringComparer.Ordinal).First();
            foreach (var box in island.GroupBy(rect => boxOf(rect.Id) ?? first).OrderBy(box => box.Key, StringComparer.Ordinal))
                yield return Shape($"{box.Key}-{plan.Surface}", ShapeOperations.Add, plan.Surface, RectilinearUnion.Outlines([.. box.Select(rect => rect.Rect)]).Single());
        }
    }

    private static IEnumerable<SketchShape> Holes(ComposedBoard plan, ContactGraph board) =>
        plan.Rects.Where(rect => rect.Role == PieceRoles.Buffer)
            .SelectMany(buffer => RectilinearUnion.Difference([buffer.Rect.Scaled(plan.Cell)], [.. board.Rects.Select(rect => rect.Rect)])
                .Select((ring, at) => Shape(at == 0 ? $"{buffer.Id}-cut" : $"{buffer.Id}-cut-{at + 1}", ShapeOperations.Subtract, null, ring)));

    private static SketchShape Shape(string id, string operation, double? height, List<double[]> ring) => new()
    {
        Id = id,
        Type = "polygon",
        Operation = operation,
        Height = height,
        Vertices = [.. ring],
    };

    private static SketchBbox Framed(ContactGraph board, int cell)
    {
        var frame = board.Rects.SelectMany(rect => board.Fold.Frames.Select(image => image.ToMap(rect.Rect))).Aggregate((all, rect) => all.Around(rect)).Grown(cell);
        return new SketchBbox { MinX = frame.MinX, MinZ = frame.MinZ, MaxX = frame.MaxX, MaxZ = frame.MaxZ };
    }
}
