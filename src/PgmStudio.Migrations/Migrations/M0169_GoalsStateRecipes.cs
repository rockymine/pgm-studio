using System.Text.Json.Nodes;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Turns each stored monument's <c>style</c>, <c>size</c> and <c>core</c> into a <c>recipe</c> that is
/// written into the layout.</summary>
[Migration(169, "A monument states the recipe of blocks it is built of")]
public sealed class M0169_GoalsStateRecipes : Migration
{
    private static readonly GoalRecipeWrites Writes = new("destroyables", ["style", "size", "core"], Read);

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection(Writes.Apply);

    /// <inheritdoc/>
    public override void Down() { }

    private static GoalRecipeWrites.Carried? Read(JsonSpan goal, Fold fold)
    {
        if (goal.Member("box")?.Value is { IsObject: true }) return new(null, null);

        var back = fold.ImageTurn(StoredSymmetry.Stamp(goal)?.Image ?? 0).Inverse();
        var style = goal.Member("style")?.Value.Text;
        var size = Sized(goal.Member("size")?.Value);
        var core = Sized(goal.Member("core")?.Value);
        var recipe = LegacyGoals.Monument(style, Turned(size, back), Turned(core, back), goal.Member("materials")?.Value.Text);
        return recipe is null ? new(null, null) : new(recipe, GoalRecipeWrites.Moved(goal, fold, Sides(style, size)));
    }

    private static (int Width, int Depth) Sides(string? style, BlockSize? size) => size is { } stated
        ? (stated.Width, stated.Depth)
        : (style?.ToLowerInvariant()) switch { "cube-3" => (3, 3), "cube-4" => (4, 4), _ => (1, 1) };

    private static BlockSize? Turned(BlockSize? size, Turn turn)
    {
        if (size is not { } stated) return null;
        var (width, depth) = turn.Extent(stated.Width, stated.Depth);
        return stated with { Width = width, Depth = depth };
    }

    private static BlockSize? Sized(JsonSpan? size) => size is { IsObject: true }
        ? new BlockSize(Side(size, "width"), Side(size, "height"), Side(size, "depth"))
        : null;

    private static int Side(JsonSpan size, string name) => (int)(size.Member(name)?.Value.Integer ?? 0);
}
