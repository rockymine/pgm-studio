using System.Net.Http.Json;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

using C = CoreAuthoring;

// Cores · objectives. The ingest scan already found this map's cores — a lava volume sealed in obsidian is a
// signature nothing but a core produces — and stored them in core_candidate, so the step's real job is
// confirmation rather than detection: the author accepts a proposal, fixes the team defending it, and the
// casing the detector measured becomes the core's own <region> (OB8).
//
// A proposal is not always there (the detector finds about three in four), so a core can also be placed by
// drawing its casing footprint over the obsidian the author can see. That is still description rather than
// construction — the blocks are already in the imported world — and the volume is derived the way the
// world-export stamper derives one, float blocks of air above the ground under the footprint, so a core
// described here and one built from a plan sit at the same height over the same terrain.
public partial class CoreObjectivesStep
{
    private C.Defaults defaults = C.Defaults.Empty;

    protected override string Word => "core";
    protected override string Suggestions => $"api/map/{Slug}/core-suggestions";
    protected override string Label => "Core";

    protected override List<C.Core> Stated() => C.ParseCores(Wizard.Intent);
    protected override void State() => C.WriteCores(Wizard.Intent, goals);

    protected override async Task<List<C.Core>> AskAsync(string route)
    {
        var suggestions = await Http.GetFromJsonAsync<CoreSuggestionsDto>(route);
        if (suggestions?.Defaults is { } d) defaults = new C.Defaults(d.Recipe, d.Height.Over ?? 0, d.Leak, d.Recipes);
        return [.. (suggestions?.Cores ?? []).Select(core => new C.Core
        {
            Volume = new BlockCuboid(core.Box.MinX, core.Box.MinY, core.Box.MinZ, core.Box.MaxX, core.Box.MaxY, core.Box.MaxZ),
            Recipe = defaults.Recipe,
            Courses = core.CasingHeight,
            Over = core.Height.Over ?? 0,
            Leak = defaults.Leak,
            LavaBlocks = core.Lava,
        })];
    }

    protected override C.Core Placed(ColumnRect drawn) => new()
    {
        Recipe = defaults.Recipe, Courses = drawn.LongSide, Over = defaults.Over, Leak = defaults.Leak,
    };

    private IReadOnlyList<SelectOption> RecipeOptions(C.Core core)
        => [.. defaults.Recipes.Append(core.Recipe).Where(name => name.Length > 0).Distinct().Select(name => new SelectOption(name, name))];

    private void SetRecipe(C.Core core, string recipe) { core.Recipe = recipe; Write(); }

    protected override int CoursesOf(C.Core core) => core.Courses;
}
