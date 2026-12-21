using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Compose;

/// <summary>
/// What a composed board is handed over as: a sketch layout and the intent it is played by, compiled from the
/// composer's pieces with every box of the team unit drawn as a shape of its own — the hub one, the front line
/// another, each wool approach and the spawn their own — named for the box and its surface (<c>hub-9</c>,
/// <c>wool-a-9</c>). Abutting shapes stay in the one mirrored group, so the unit moves as a whole and a box is
/// edited alone.
/// </summary>
public sealed record ComposedSketch(SketchLayout Layout, MapIntent Intent)
{
    public static ComposedSketch Of(ComposedStages stages) => Of(stages.Plan, stages.Unit);

    /// <summary>The sketch a composed board compiles to, with no team unit to name its shapes by box.</summary>
    public static ComposedSketch Of(ComposedBoard plan)
    {
        var (layout, intent) = BoardCompiler.Compile(plan);
        return new ComposedSketch(layout, intent);
    }

    /// <summary>The sketch a composed board compiles to, each piece of <paramref name="unit"/> drawn as its box.</summary>
    public static ComposedSketch Of(ComposedBoard plan, TeamUnit unit)
    {
        var boxOf = unit.Pieces.ToDictionary(piece => piece.Id, piece => BoxLayout.KeyOf(piece).Id);
        var (layout, intent) = BoardCompiler.Compile(plan, id => boxOf.GetValueOrDefault(id));
        return new ComposedSketch(layout, intent);
    }
}
