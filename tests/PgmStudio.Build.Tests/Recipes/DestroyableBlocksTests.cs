using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>Which blocks of its recipe a destroyable counts, out of the material its intent states.</summary>
public sealed class DestroyableBlocksTests
{
    private static readonly StatedPart[] Banded =
    [
        new("body", [[0, 0, 0, 159, 14], [0, 1, 0, 159, 14], [0, 2, 0, 159, 0]]),
        new("core", [[0, 3, 0, Blocks.Bedrock, 0]]),
    ];

    private static DestroyableIntent Goal(string? materials, IReadOnlyList<StatedPart>? parts = null) =>
        new() { Id = "m", Recipe = "own", Materials = materials, Shape = new GoalRecipe(parts ?? Banded) };

    [Test]
    public async Task A_goal_stating_no_material_counts_the_block_its_recipe_holds_most_of()
    {
        await Assert.That((Goal(null).Counted, Goal(null).CountedInRecipe)).IsEqualTo(("STAINED_CLAY:14", 2));
        var cube = new DestroyableIntent { Recipe = "cube-3" };
        await Assert.That((cube.Counted, cube.CountedInRecipe)).IsEqualTo(("ender stone", 26));
    }

    [Test]
    [Arguments("stained clay:0", 1)]
    [Arguments("stained clay", 3)]
    [Arguments("stained clay:14;stained clay:0", 3)]
    public async Task A_material_names_any_block_of_the_recipe_with_its_data(string materials, int counted) =>
        await Assert.That(Goal(materials).CountedInRecipe).IsEqualTo(counted);

    [Test]
    [Arguments("gold block")]
    [Arguments("not a block")]
    [Arguments("stained clay:14;not a block")]
    [Arguments("bedrock")]
    public async Task A_material_no_breakable_block_of_the_recipe_answers_is_refused(string materials)
    {
        var fault = Faults(Goal(materials)).Single();

        await Assert.That(fault.Rule).IsEqualTo(ObjectiveRules.NothingToBreak);
        await Assert.That(fault.Refuses).IsTrue();
    }

    [Test]
    public async Task The_default_material_leads_the_offered_list()
    {
        // A picker takes its order from this list, and the value a bare marker already has should be the one
        // it opens on rather than something the author has to scroll back to.
        await Assert.That(DestroyableMaterials.All[0]).IsEqualTo(ObjectiveDefaults.Materials);
        await Assert.That(DestroyableMaterials.All.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Every_offered_material_is_one_the_id_table_can_name()
    {
        // The guard on the list itself: adding a row here that the catalogue cannot resolve would offer a
        // material that silently builds obsidian, which is the failure this vocabulary exists to prevent.
        foreach (var material in DestroyableMaterials.All)
            await Assert.That(Blocks.MatchesFully(material)).IsTrue();
    }

    // ── what a recipe may be built of ──────────────────────────────────────────────────────────────
    [Test]
    public async Task A_recipe_holding_its_material_is_left_alone()
    {
        await Assert.That(Faults("pillar-3", "obsidian")).IsEmpty();
        await Assert.That(Faults("cube-3", "ender stone")).IsEmpty();
    }

    [Test]
    public async Task More_than_3_obsidian_is_a_complaint()
    {
        var parts = new[] { new StatedPart("body", [.. Enumerable.Range(0, 4).Select(y => new[] { 0, y, 0, Blocks.Obsidian, 0 })]) };

        var fault = Faults(new DestroyableIntent { Id = "m", Recipe = "tall", Shape = new GoalRecipe(parts) }).Single();

        await Assert.That(fault.Rule).IsEqualTo(ObjectiveRules.StyleMaterial);
        await Assert.That(fault.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(fault.Measured).IsEqualTo(new Measurement(4, High: DestroyableBlocks.ObsidianLimit));
    }

    [Test]
    public async Task A_recipe_nobody_holds_is_refused()
    {
        await Assert.That(Faults(new DestroyableIntent { Id = "m", Recipe = "column-plus" }).Single().Rule)
            .IsEqualTo(ObjectiveRules.UnknownStyle);
    }

    private static Findings Faults(string recipe, string materials) =>
        Faults(new DestroyableIntent { Id = "m", Recipe = recipe, Materials = materials });

    private static Findings Faults(DestroyableIntent goal) =>
        FieldCheck.Of(GoalFields.Rows, new MapIntent { Destroyables = [goal] });
}
