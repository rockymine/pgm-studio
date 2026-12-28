using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Vocabulary;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;

using PgmStudio.Client.Features.Library;

namespace PgmStudio.Client.Features.Sketch;

/// <summary>The settings of the picked piece, or of the next one the tool in hand places.</summary>
public partial class SketchDressingInspector
{
    [Parameter] public IJSObjectReference? Handle { get; set; }
    /// <summary>The tool the toolbar has armed (<c>dress:tree</c>, …), which is whose starting knobs are shown
    /// when nothing is selected.</summary>
    [Parameter] public string? ActiveTool { get; set; }
    /// <summary>The dressing state pushed by the bridge (<c>OnDressing</c>) — pieces, the selection, and the
    /// selected piece itself.</summary>
    [Parameter] public string? StateJson { get; set; }
    /// <summary>The board's layers, as the sidebar's layer list lists them — the storeys a selected piece may be
    /// moved to.</summary>
    [Parameter] public IReadOnlyList<SketchLayerRow> Layers { get; set; } = [];

    [Inject] public TerrainLibraryClient Library { get; set; } = default!;
    [Inject] public IJSRuntime JS { get; set; } = default!;
    [Inject] public NavigationManager Nav { get; set; } = default!;

    private JsonObject? piece;                 // what is being edited: the selection, else the tool's settings
    private bool editingSelection;
    private int pieceCount;
    private int pickedWing;                   // which wing of a picked building the wing settings are for
    private string kind = "";

    private RefusalDto? refusal;              // why the gate would not take this piece, in its own findings
    private List<Problem> refused = [];       // those findings as the list shows them
    private string? note;                     // what the last canvas operation did, or would not do
    /// <summary>The document's recipe registry, so a preview of one placement can resolve the key it names —
    /// a piece on its own has no document behind it.</summary>
    private JsonObject? recipeRegistry;
    private JsonObject? paintRegistry;
    private string previewedFor = "";
    private bool previewing;
    /// <summary>The fields a slider has moved and not yet pushed; its release pushes them as one patch.</summary>
    private readonly HashSet<string> drafted = [];
    private IReadOnlyList<PieceOptionDto> boulderForms = [];
    private IReadOnlyList<PieceOptionDto> species = [];
    private IReadOnlyList<PaintBlockDto> blocks = [];
    // The library's styles, so a piece's paving, bank or rock can be filled from one the same way a theme's
    // can. Loaded beside the blocks, since the surfaces that offer one offer the other.
    private IReadOnlyList<StyleDto> styles = [];
    protected override async Task OnAfterRenderAsync(bool firstRender) => await JS.InvokeVoidAsync("studio.icons");

    protected override async Task OnParametersSetAsync()
    {
        var draft = drafted.Count > 0 ? piece : null;
        ReadState();
        await LoadOptions();
        if (draft is not null) KeepDraft(draft);
        await RefreshPreview();
    }

    /// <summary>Carry a slider's unreleased value over a state push, so the thumb and the readout do not jump
    /// back mid-drag. A push for another piece drops it.</summary>
    private void KeepDraft(JsonObject draft)
    {
        if (piece is null || piece["id"]?.ToString() != draft["id"]?.ToString()) { drafted.Clear(); return; }
        foreach (var field in drafted) piece[field] = draft[field]?.DeepClone();
    }

    // The bridge pushes one document; which half of it is being edited depends on whether anything is selected.
    private void ReadState()
    {
        piece = null;
        editingSelection = false;
        kind = DressingTools.KindOf(ActiveTool) ?? "";
        pieceCount = 0;
        pickedWing = 0;
        note = null;
        (recipeRegistry, paintRegistry) = (null, null);

        if (string.IsNullOrWhiteSpace(StateJson)) return;
        JsonNode? root;
        try { root = JsonNode.Parse(StateJson); } catch (JsonException) { return; }
        if (root is not JsonObject state) return;

        pieceCount = (state["pieces"] as JsonArray)?.Count ?? 0;
        (recipeRegistry, paintRegistry) = (state["recipes"] as JsonObject, state["paints"] as JsonObject);
        pickedWing = state["wing"]?.GetValue<int>() ?? 0;
        note = state["note"]?.GetValue<string>();
        if (state["selected"] is JsonObject selected)
        {
            piece = (JsonObject)selected.DeepClone();
            kind = PieceKindNames.PieceOf(piece["kind"]?.GetValue<string>() ?? "");
            editingSelection = true;
        }
    }

    /// <summary>The tool's starting values, fetched when nothing is selected. Kept out of
    /// <see cref="ReadState"/> because it is a round trip and the state push is not.</summary>
    private async Task LoadToolSettings()
    {
        if (Handle is null || string.IsNullOrEmpty(kind)) return;
        var json = await Handle.InvokeAsync<string>("getPieceSettings", kind);
        try { piece = JsonNode.Parse(json) as JsonObject; } catch (JsonException) { piece = null; }
    }

    private async Task LoadOptions()
    {
        // The block picker's offered list is the export's own palette, so a path and a rock cannot be paved
        // with something the painter has no colour for.
        if (blocks.Count == 0 && kind is PieceKinds.Boulder) blocks = await Library.BlocksAsync();
        if (styles.Count == 0 && kind is PieceKinds.Boulder) styles = await Library.ListAsync<StyleDto>(LibraryKinds.Styles);
        if (!editingSelection && piece is null) await LoadToolSettings();
        if (kind == PieceKinds.Boulder && boulderForms.Count == 0) boulderForms = await Library.BoulderFormsAsync(RockSpec);
        if (kind == PieceKinds.House && shells.Count == 0) shells = await Library.ListAsync<HouseStyleSummary>(LibraryKinds.Houses);
        if (kind == PieceKinds.House && housePaints.Count == 0) housePaints = await Library.ListAsync<PaintSummary>(LibraryKinds.HousePaints);
        if (kind == PieceKinds.Tree && trees.Count == 0) trees = await Library.ListAsync<TreeStyleSummary>(LibraryKinds.Trees);
    }

    private async Task PickShell(HouseStyleSummary shell)
    {
        if (Handle is null) return;
        var recipe = new JsonObject { ["kind"] = PieceKinds.House, ["shell"] = JsonNode.Parse(shell.Style) };
        if (await Handle.InvokeAsync<string?>("pullRecipe", shell.Name, recipe.ToJsonString()) is not { } key) return;
        if (housePaints.FirstOrDefault(paint => paint.Name == shell.Name) is { } own) await PickPaint(own);
        await Set(PieceFields.Recipe, JsonValue.Create(key));
    }

    private async Task PickPaint(PaintSummary? paint)
    {
        if (Handle is null) return;
        var key = paint is null ? null : await Handle.InvokeAsync<string?>("pullPaint", paint.Name, paint.Paint);
        if (paint is null || key is not null) await Set(PieceFields.Paint, key is null ? null : JsonValue.Create(key));
    }

    private string? paintName => Text(PieceFields.Paint, string.Empty) is { Length: > 0 } key ? key : null;

    /// <summary>Which shell the building names. Read off the piece, so a reopened map shows the card in use.</summary>
    private string? shellName => Text(PieceFields.Recipe, string.Empty) is { Length: > 0 } key ? key : null;

    /// <summary>Whether the placement's registry key came from the card carrying this name. A key is the row's
    /// name or that name numbered, so both readings are matched; two rows sharing a name both answer yes,
    /// which is the one case a name cannot tell apart and the reason the key no longer is one.</summary>
    private static bool Wears(string? key, string name)
        => key is not null && (key == name
            || (key.Length > name.Length + 1 && key.StartsWith(name, StringComparison.Ordinal)
                && key[name.Length] == '-' && key[(name.Length + 1)..].All(char.IsAsciiDigit)));
    private IReadOnlyList<HouseStyleSummary> shells = [];
    private IReadOnlyList<PaintSummary> housePaints = [];

    // ── trees ──────────────────────────────────────────────────────────────────
    /// <summary>A placement names a recipe in the document's registry. A generated tree's recipe is its species
    /// and height, so tuning the height pulls the tuned recipe and names that; a hand-built tree's is its
    /// blocks, picked whole from the library.</summary>
    private IReadOnlyList<TreeStyleSummary> trees = [];
    private bool showAllHandBuilt;
    private double? heightDraft;

    /// <summary>How many hand-built trees show before the rest fold under one button.</summary>
    private const int HandBuiltShown = 9;

    private IReadOnlyList<TreeStyleSummary> GeneratedTrees => [.. trees.Where(tree => tree.Form == TreeForms.Template)];
    private IReadOnlyList<TreeStyleSummary> HandBuiltTrees => [.. trees.Where(tree => tree.Form == TreeForms.Copied)];

    /// <summary>The hand-built cards on show: the first few, or all of them when unfolded or when the tree in
    /// use is one of the folded ones.</summary>
    private IEnumerable<TreeStyleSummary> ShownHandBuilt =>
        showAllHandBuilt || HandBuiltTrees.Skip(HandBuiltShown).Contains(WornTree)
            ? HandBuiltTrees : HandBuiltTrees.Take(HandBuiltShown);

    /// <summary>The registry key the placement names, or empty for the built-in recipe.</summary>
    private string RecipeKey => piece?[PieceFields.Recipe] is JsonValue key && key.TryGetValue<string>(out var text) ? text : "";

    /// <summary>The recipe the placement names, read out of the document's registry.</summary>
    private JsonObject? WornRecipe => RecipeKey.Length > 0 ? recipeRegistry?[RecipeKey] as JsonObject : null;

    private bool IsGeneratedTree => WornRecipe?["kind"]?.GetValue<string>() is not StatedRecipes.Kind;

    private string TreeSpecies => WornRecipe?[TreeFields.Species]?.GetValue<string>() ?? DefaultSpecies;

    private double TreeHeight => WornRecipe?[TreeFields.Height] is { } height && double.TryParse(height.ToString(), out var value)
        ? value : DefaultTreeHeight;

    /// <summary>The library card the placement wears: the species' card for a generated tree, the tree itself
    /// for a hand-built one.</summary>
    private TreeStyleSummary? WornTree => IsGeneratedTree
        ? GeneratedTrees.FirstOrDefault(tree => tree.Species == TreeSpecies)
        : HandBuiltTrees.FirstOrDefault(tree => tree.Name == RecipeKey)
          ?? HandBuiltTrees.Where(tree => Wears(RecipeKey, tree.Name)).MaxBy(tree => tree.Name.Length);

    private async Task PickTree(TreeStyleSummary tree)
    {
        if (Handle is null) return;
        heightDraft = null;
        if (await Library.DocumentAsync(LibraryKinds.Trees, tree.Id) is not { } json) return;
        if (await Handle.InvokeAsync<string?>("pullRecipe", tree.Name, json) is not { } key) return;
        await Set(PieceFields.Recipe, JsonValue.Create(key));
    }

    private async Task SetTreeHeight(double height)
    {
        heightDraft = null;
        if (Handle is null) return;
        var recipe = new JsonObject
        {
            ["kind"] = PieceKinds.Tree, [TreeFields.Species] = TreeSpecies, [TreeFields.Height] = height,
        };
        if (await Handle.InvokeAsync<string?>("pullRecipe", TreeSpecies, recipe.ToJsonString()) is not { } key) return;
        await Set(PieceFields.Recipe, JsonValue.Create(key));
    }

    // ── boulders ───────────────────────────────────────────────────────────────
    private double? sizeDraft, widthDraft, heightShareDraft, roughShareDraft;

    private JsonObject BoulderRecipe => WornRecipe is { } held && held["kind"]?.GetValue<string>() == PieceKinds.Boulder
        ? (JsonObject)held.DeepClone()
        : new JsonObject { ["kind"] = PieceKinds.Boulder, [BoulderFields.Form] = "round", [BoulderFields.Size] = 4 };

    private string BoulderForm => BoulderRecipe[BoulderFields.Form]?.GetValue<string>() ?? "round";
    private double BoulderSize => BoulderRecipe[BoulderFields.Size] is { } size && double.TryParse(size.ToString(), out var value) ? value : 4;
    private double BoulderWidth => Share(BoulderFields.Width);
    private double BoulderHeight => Share(BoulderFields.Height);
    private double BoulderRough => BoulderRecipe[BoulderFields.Rough]?.Deserialize<StatedRough>()?.Share ?? BoulderForms.Share(BoulderForm);
    private double Share(string field) => BoulderRecipe[field] is { } share && double.TryParse(share.ToString(), out var value) ? value : 1;
    private JsonObject? Rock => BoulderRecipe[BoulderFields.Rock] as JsonObject;
    private string? RockSpec => Rock?.ToJsonString();
    private SlotFill RockSlot => SlotOfMaterial(Rock);
    private bool RockIsCustom => Rock is not null && !RockSlot.Bound;

    /// <summary>The registry key a tuned boulder is filed under: the name its shape's card carries.</summary>
    private string BoulderName => boulderForms.FirstOrDefault(option => option.Key == BoulderForm)?.Label.ToLowerInvariant() ?? BoulderForm;

    private async Task SetBoulder(Action<JsonObject> tune)
    {
        if (Handle is null) return;
        (sizeDraft, widthDraft, heightShareDraft, roughShareDraft) = (null, null, null, null);
        var recipe = BoulderRecipe;
        tune(recipe);
        var name = boulderForms.FirstOrDefault(option => option.Key == recipe[BoulderFields.Form]?.GetValue<string>())?.Label.ToLowerInvariant()
                   ?? BoulderName;
        if (await Handle.InvokeAsync<string?>("pullRecipe", name, recipe.ToJsonString()) is not { } key) return;
        await Set(PieceFields.Recipe, JsonValue.Create(key));
    }

    private Task SetBoulderSize(double size) => SetBoulder(recipe => recipe[BoulderFields.Size] = size);
    private Task SetBoulderWidth(double width) => SetBoulder(recipe => recipe[BoulderFields.Width] = width);
    private Task SetBoulderHeight(double height) => SetBoulder(recipe => recipe[BoulderFields.Height] = height);
    private Task SetBoulderRough(double share) => SetBoulder(recipe => recipe[BoulderFields.Rough] = new JsonObject { ["share"] = share });

    private async Task FillRock(SlotFill fill)
    {
        var material = MaterialOf(fill);
        await SetBoulder(recipe =>
        {
            if (material is null) recipe.Remove(BoulderFields.Rock);
            else recipe[BoulderFields.Rock] = material;
        });
        boulderForms = await Library.BoulderFormsAsync(RockSpec);
    }

    private SlotFill SlotOfMaterial(JsonObject? material) => SlotFill.Of(material, styles);

    private JsonObject? MaterialOf(SlotFill fill) => fill.ToMaterial(styles);

    private bool SeedMatters => kind is PieceKinds.Boulder
        || (kind == PieceKinds.Tree && IsGeneratedTree);

    /// <summary>The four sides a building's door or a chest's front may face, in the wire words <c>Side</c>
    /// serializes as. Named here rather than in the markup because a Razor markup lambda cannot hold a string
    /// literal.</summary>
    private static readonly (string Key, string Label)[] Sides =
    [
        ("north", "North"), ("south", "South"), ("west", "West"), ("east", "East"),
    ];

    private static readonly int[] Turns = [0, 90, 180, 270];

    private bool Turnable => kind is PieceKinds.Tree or PieceKinds.Object or PieceKinds.Boulder or PieceKinds.Chest or PieceKinds.Cloud;

    // ── wings ──────────────────────────────────────────────────────────────────
    private async Task PickWing(int wing)
    {
        if (Handle is not null) await Handle.InvokeVoidAsync("selectWing", wing);
    }

    private async Task DeleteWing(int wing)
    {
        if (Handle is not null) await Handle.InvokeVoidAsync("deleteWing", wing);
    }

    private async Task SetWingSpec((int Wing, JsonObject Spec) change)
    {
        if (Handle is not null) await Handle.InvokeVoidAsync("updateWing", change.Wing, change.Spec.ToJsonString());
    }

    private bool Undrawn => !editingSelection
        && (kind == PieceKinds.House && piece?["wings"] is not JsonArray { Count: > 0 } || kind is PieceKinds.Fluid && piece?["outline"] is null);

    private async Task RefreshPreview()
    {
        if (piece is null || kind is PieceKinds.Paint or PieceKinds.Flora || Undrawn) { refusal = null; refused = []; previewedFor = ""; return; }
        var dressing = new JsonObject { ["pieces"] = new JsonArray(piece.DeepClone()) };
        if (recipeRegistry is not null) dressing["recipes"] = recipeRegistry.DeepClone();
        if (paintRegistry is not null) dressing["paints"] = paintRegistry.DeepClone();
        var json = new JsonObject { ["dressing"] = dressing }.ToJsonString();
        if (json == previewedFor) return;
        previewedFor = json;
        if (previewing) return;
        previewing = true;
        try
        {
            string drawn;
            do
            {
                drawn = previewedFor;
                var answered = await Library.PreviewRefusalAsync(drawn);
                if (previewedFor.Length == 0) return;
                var findings = answered?.Findings.Where(found => found.Rule != RequestRules.NothingToRead).ToList();
                refusal = findings is { Count: 0 } ? null : answered;
                refused = Problem.Of(findings ?? []);
                StateHasChanged();
            }
            while (drawn != previewedFor);
        }
        finally { previewing = false; }
    }

    // ── editing ────────────────────────────────────────────────────────────────
    /// <summary>Write one field and push it. A selected piece is patched in place; with nothing selected the
    /// same edit lands on the tool's starting values, so the next piece placed already carries it.</summary>
    private async Task Set(string field, JsonNode? value)
    {
        if (Handle is null) return;
        if (piece is not null) piece[field] = value;
        else if (editingSelection || kind.Length == 0) return;
        await Push(new JsonObject { [field] = value?.DeepClone() });
    }

    private JsonObject? RoughHolder => piece?[PieceFields.Outline] as JsonObject ?? piece;

    private StatedRough? Rough => RoughHolder?[PieceFields.Rough]?.Deserialize<StatedRough>();

    private Task SetRough(StatedRough? rough)
    {
        var stated = rough is null ? null : JsonSerializer.SerializeToNode(rough);
        if (RoughHolder is not { } holder || holder == piece) return Set(PieceFields.Rough, stated);
        var outline = (JsonObject)holder.DeepClone();
        outline.SetOrRemove(PieceFields.Rough, stated);
        return Set(PieceFields.Outline, outline);
    }

    /// <summary>Hand a patch to the canvas — the selection's, or the tool's starting values — and redraw.</summary>
    private async Task Push(JsonObject patch)
    {
        if (Handle is null) return;
        if (editingSelection) await Handle.InvokeVoidAsync("updatePiece", patch.ToJsonString());
        else await Handle.InvokeVoidAsync("setPieceSettings", kind, patch.ToJsonString());
        await RefreshPreview();
    }

    /// <summary>Follow a dragged slider: the readout and the picture move and the canvas waits for
    /// <see cref="Commit"/>, since every push re-renders the whole tool.</summary>
    private Task Draft(string field, JsonNode? value)
    {
        if (piece is null) return Task.CompletedTask;
        piece[field] = value;
        drafted.Add(field);
        return RefreshPreview();
    }

    private double LineRadius => (piece?[PieceFields.Outline]?[PieceFields.Radius] ?? piece?[PieceFields.Radius])?.GetValue<double>() ?? 3;

    private Task DraftLineRadius(double radius)
    {
        if (piece?[PieceFields.Outline] is not JsonObject line) return Draft(PieceFields.Radius, JsonValue.Create(radius));
        line[PieceFields.Radius] = radius;
        drafted.Add(PieceFields.Outline);
        return RefreshPreview();
    }

    /// <summary>Push what a slider moved, once, when it is let go.</summary>
    private async Task Commit(double released)
    {
        if (piece is null || drafted.Count == 0) return;
        var patch = new JsonObject();
        foreach (var field in drafted) patch[field] = piece[field]?.DeepClone();
        drafted.Clear();
        await Push(patch);
    }

    private Task Delete() => Handle is null ? Task.CompletedTask : Handle.InvokeVoidAsync("deletePiece").AsTask();

    // ── a chest's stacks ─────────────────────────────────────────────────────────
    private JsonArray ChestItems() => piece?[PieceFields.Items] as JsonArray ?? [];

    private int? Course() => piece?[PieceFields.Height]?["at"]?.GetValue<int>();

    private Task SetCourse(int course) => Set(PieceFields.Height, new JsonObject { ["at"] = course });

    /// <summary>Write the stacks back whole: the list is small, and one patch of it is the edit the canvas takes.</summary>
    private Task WriteChestItems(JsonArray items) => Set(PieceFields.Items, items);

    private Task AddChestItem()
    {
        var items = (JsonArray)ChestItems().DeepClone();
        items.Add(new JsonObject { [ChestItemFields.Item] = "minecraft:arrow", [ChestItemFields.Count] = 16 });
        return WriteChestItems(items);
    }

    private Task RemoveChestItem(int index)
    {
        var items = (JsonArray)ChestItems().DeepClone();
        if (index < items.Count) items.RemoveAt(index);
        return WriteChestItems(items);
    }

    private Task SetChestItem(int index, string field, JsonNode? value)
    {
        var items = (JsonArray)ChestItems().DeepClone();
        if (index < items.Count && items[index] is JsonObject item) item[field] = value;
        return WriteChestItems(items);
    }

    private JsonObject? Stack(int index) => index < ChestItems().Count ? ChestItems()[index] as JsonObject : null;

    private string StackItem(int index) => Stack(index)?[ChestItemFields.Item]?.GetValue<string>() ?? "";

    private double StackCount(int index) =>
        Stack(index)?[ChestItemFields.Count] is { } node && double.TryParse(node.ToString(), out var count) ? count : 1;

    /// <summary>A stack's enchantments as the one line the inspector edits them in: <c>power:1, infinity:1</c>.</summary>
    private string EnchantmentText(int index) =>
        Stack(index)?[ChestItemFields.Enchantments] is JsonArray list
            ? string.Join(", ", list.OfType<JsonObject>().Select(enchantment =>
                $"{enchantment["name"]?.GetValue<string>()}:{enchantment["level"]?.GetValue<int>() ?? 1}"))
            : "";

    /// <summary>That line read back as the list the document carries; a name without a level is level 1.</summary>
    private static JsonArray Enchantments(string? line)
    {
        var list = new JsonArray();
        foreach (var part in (line ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var (name, level) = part.Split(':', 2) is [var named, var stated] && int.TryParse(stated, out var parsed)
                ? (named.Trim(), parsed) : (part, 1);
            list.Add(new JsonObject { ["name"] = name, ["level"] = level });
        }
        return list;
    }

    // ── reading ────────────────────────────────────────────────────────────────
    private double Num(string field, double fallback = 0)
        => piece?[field] is { } node && double.TryParse(node.ToString(), out var value) ? value : fallback;

    private string Text(string field, string fallback = "")
        => piece?[field]?.GetValue<string>() ?? fallback;

    private PieceKindNames.Names Info => PieceKindNames.Of(kind);

    /// <summary>What a house picked from the library becomes, said wherever one is picked.</summary>
    internal const string HouseCopyNote = "Picking one copies it here, and later edits in the library do not change it.";

    /// <summary>What a change does: to the picked piece and the next one placed, or, with one in hand, how the
    /// next is placed.</summary>
    private string HeadLine => editingSelection
        ? $"Changes apply to this {Info.One.ToLowerInvariant()} and carry to the next one placed."
        : $"{Info.Gesture} Hold Shift to place several.";

    /// <summary>The recipe an unnamed tree placement builds: <c>TreeStyle</c>'s own defaults.</summary>
    private const string DefaultSpecies = "oak";
    private const double DefaultTreeHeight = 12;
}

/// <summary>A tree recipe's fields, as the registry states them.</summary>
public static class TreeFields
{
    public const string Species = "species";
    public const string Height = "height";
}

/// <summary>A stated recipe's fields, as the registry states them.</summary>
public static class RecipeFields
{
    public const string Parts = "parts";
    public const string Blocks = "blocks";
}

/// <summary>A boulder recipe's fields, as the registry states them.</summary>
public static class BoulderFields
{
    public const string Form = "form";
    public const string Size = "size";
    public const string Width = "width";
    public const string Height = "height";
    public const string Rough = "rough";
    public const string Rock = "rock";
}

/// <summary>A piece's own fields (see <see cref="PieceKinds"/> for why these are constants).</summary>
public static class PieceFields
{
    public const string Radius = "radius";
    public const string Outline = "outline";
    /// <summary>What a fluid is: a channel, a pool or a basin.</summary>
    public const string Shape = "shape";
    public const string Channel = "channel";
    public const string Pool = "pool";
    public const string Shallows = "shallows";
    /// <summary>Which wall a building's door is cut through — <c>null</c> lets it pick a long side.</summary>
    public const string Front = "front";
    /// <summary>The recipe a placement names.</summary>
    public const string Recipe = "recipe";
    /// <summary>The house paint a house names.</summary>
    public const string Paint = "paint";
    public const string Depth = "depth";
    /// <summary>How the edge of an outline wanders.</summary>
    public const string Rough = "rough";
    /// <summary>How far a point piece is turned, in degrees clockwise.</summary>
    public const string Turn = "turn";
    /// <summary>A chest's stacks.</summary>
    public const string Items = "items";
    /// <summary>What a fluid fills its bed with, and its two words.</summary>
    public const string Fluid = "fluid";
    public const string WaterFluid = "water";
    public const string LavaFluid = "lava";
    public const string Species = "species";
    public const string Height = "height";
    /// <summary>A boulder's rock family.</summary>
    public const string Form = "form";
    public const string Size = "size";
    /// <summary>What a boulder is cut from — a full terrain material, resolved in the rock's own frame.</summary>
    public const string Rock = "rock";
    public const string Seed = "seed";
    /// <summary>The storey a piece rests on, by layer id — absent on a flat board, which resolves the top
    /// surface.</summary>
    public const string Layer = "layer";

    /// <summary>The values a fresh piece starts at, for the reads that need a fallback.</summary>
    public const string RoundForm = "round";
    public const string OakSpecies = "oak";
}

/// <summary>A chest stack's fields.</summary>
public static class ChestItemFields
{
    public const string Item = "item";
    public const string Count = "count";
    public const string Enchantments = "enchantments";
}

/// <summary>The dressing toolbar's tools, named once. The canvas routes on these strings, so the button, the
/// inspector and the controller all have to agree on them.</summary>
public static class DressingTools
{
    public const string Paint = "dress:paint";
    public const string Fluid = "dress:fluid";
    public const string Flora = "dress:flora";
    public const string House = "dress:house";
    public const string Tree = "dress:tree";
    public const string Boulder = "dress:boulder";
    public const string Chest = "dress:chest";

    /// <summary>Tool id and the piece kind it places, in dock order. Its glyph and name are the kind's own
    /// (<see cref="PieceKindNames"/>), so the dock and the Placed list cannot name one kind two ways.</summary>
    public static readonly (string Tool, string Kind)[] All =
    [
        (Paint, PieceKinds.Paint),
        (Fluid, PieceKinds.Fluid),
        (Flora, PieceKinds.Flora),
        (House, PieceKinds.House),
        (Tree, PieceKinds.Tree),
        (Boulder, PieceKinds.Boulder),
        (Chest, PieceKinds.Chest),
    ];

    /// <summary>The kind of piece a tool places, or null when the tool places none.</summary>
    public static string? KindOf(string? tool) => All.FirstOrDefault(entry => entry.Tool == tool).Kind;
}
