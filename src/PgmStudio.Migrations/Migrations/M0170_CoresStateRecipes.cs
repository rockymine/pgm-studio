using System.Text.Json;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Turns each stored core's <c>lava</c>, <c>lavaHeight</c> and <c>openTop</c> into a <c>recipe</c> that is
/// written into the layout.</summary>
[Migration(170, "A core states the recipe of blocks it is built of")]
public sealed class M0170_CoresStateRecipes : Migration
{
    private static readonly GoalRecipeWrites Writes = new("cores", ["lava", "lavaHeight", "openTop"], Read);

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection(Writes.Apply);

    /// <inheritdoc/>
    public override void Down() { }

    private static GoalRecipeWrites.Carried? Read(JsonSpan goal, Fold fold)
    {
        if (goal.Member("box")?.Value is { IsObject: true }) return new(null, null);

        var lava = (int)(goal.Member("lava")?.Value.Integer ?? 3);
        var recipe = LegacyGoals.Core(lava, (int)(goal.Member("lavaHeight")?.Value.Integer ?? 3),
            goal.Member("openTop")?.Value.Type == JsonTokenType.True);
        return recipe is null ? new(null, null) : new(recipe, GoalRecipeWrites.Moved(goal, fold, (lava + 2, lava + 2)));
    }
}
