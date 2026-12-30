using System.Net.Http.Json;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Configure;

using D = DestroyableAuthoring;

// Destroyables · objectives. The ingest scan proposed this map's goals from what surrounds them rather than
// from what they are (destroyable_candidate, docs/world-scan/objective-suggestion.md §4), so the step's job
// is confirmation: the author accepts a proposal, names the team defending it, and the mass the detector
// measured becomes the goal's own <region> (OB8).
//
// It is a confirm list and not an auto-fill, and the difference is the precision. A core's signature is
// unambiguous, so its proposals are nearly all real; a destroyable's is a judgement about its neighbourhood,
// and about one proposal in three is decoration that happens to look like a goal — the observer platform
// built to the same symmetry as the map, the bell hung in a church. So the row carries the two readings in
// the words a person can check against the world rather than a score they cannot.
public partial class DestroyableObjectivesStep
{
    private D.Defaults defaults = D.Defaults.Empty;

    protected override string Word => "destroyable";
    protected override string Suggestions => $"api/map/{Slug}/destroyable-suggestions";
    protected override string Label => "Monument";

    protected override List<D.Destroyable> Stated() => D.Parse(Wizard.Intent);
    protected override void State() => D.Write(Wizard.Intent, goals);

    protected override async Task<List<D.Destroyable>> AskAsync(string route)
    {
        var suggestions = await Http.GetFromJsonAsync<DestroyableSuggestionsDto>(route);
        if (suggestions?.Defaults is { } d) defaults = new D.Defaults(d.Recipe, d.Materials, d.Height.Over ?? 0, d.Recipes, d.MaterialOptions);
        return [.. (suggestions?.Destroyables ?? []).Select(proposal => new D.Destroyable
        {
            Volume = new BlockCuboid(proposal.Box.MinX, proposal.Box.MinY, proposal.Box.MinZ,
                                     proposal.Box.MaxX, proposal.Box.MaxY, proposal.Box.MaxZ),
            Materials = proposal.Materials,
            Recipe = defaults.Recipe,
            Over = defaults.Over,
            Blocks = proposal.Blocks,
            SameNearby = proposal.SameNearby,
            Elevation = proposal.Elevation,
        })];
    }

    protected override D.Destroyable Placed(ColumnRect drawn) =>
        new() { Recipe = defaults.Recipe, Over = defaults.Over };

    protected override int CoursesOf(D.Destroyable goal) => 1;

    // PGM rejects a monument without a name, so one is named on the way in.
    protected override void Add(D.Destroyable goal)
    {
        if (goal.Name.Length == 0)
            goal.Name = PieceDefaults.MonumentName(TeamName(goal.Owner), goals.Count(other => other.Owner == goal.Owner));
        base.Add(goal);
    }

    private IReadOnlyList<SelectOption> RecipeOptions(D.Destroyable goal)
        => [.. defaults.Recipes.Append(goal.Recipe).Distinct().Select(name => new SelectOption(name, FormName(name)))];

    private static string FormName(string recipe) => recipe switch
    {
        "pillar-1" => "Single block",
        "pillar-2" => "Pillar of 2",
        "pillar-3" => "Pillar of 3",
        "cube-3" => "Cube of 3",
        "cube-4" => "Cube of 4",
        _ => recipe,
    };

    private IReadOnlyList<SelectOption> MaterialOptions
        => [new SelectOption("", "The recipe's own"),
            .. defaults.MaterialOptions.Select(materials => new SelectOption(materials, Wording.Capitalised(materials)))];

    private void SetRecipe(D.Destroyable goal, string recipe) { goal.Recipe = recipe; goal.Materials = null; Write(); }

    private void SetMaterials(D.Destroyable goal, string materials) { goal.Materials = materials.Length > 0 ? materials : null; Write(); }

    private void SetHeight(D.Destroyable goal, double stated)
    {
        if (goal.At is null) goal.Over = (int)stated;
        else goal.At = (int)stated;
        goal.Unstated = false;
        Write();
    }
}
