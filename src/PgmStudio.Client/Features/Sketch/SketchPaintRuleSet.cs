using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Client.Components;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Sketch;

/// <summary>What a list of paint rules is stated for.</summary>
public enum PaintSubject { Map, House, Theme }

/// <summary>A list of paint rules, of a map, a theme or a house, and every edit to it; an edit sends the whole list.</summary>
public static class SketchPaintRuleSet
{
    public const string Id = "id", Name = "name", Off = "off", Material = "material", Outline = "outline", Masks = "masks",
        PatchFloor = "patchFloor", Biome = "biome", Label = "label", Radius = "radius", Ends = "ends", Rough = "rough", Type = "type", Kind = "kind", From = "from", To = "to", Blocks = "blocks", Groups = "groups", Parts = "parts", Of = "of",
        Side = "side", Within = "within", Not = "not", Seed = "seed", Angle = "angle", CellSize = "cellSize", Jitter = "jitter", Warp = "warp",
        Scale = "scale", Octaves = "octaves", Rise = "rise",
        Counts = "countsFrom";

    /// <summary>The masks of a rule, in order.</summary>
    public static IReadOnlyList<JsonObject> MasksOf(JsonObject rule) => rule[Masks] is JsonArray masks ? [.. masks.OfType<JsonObject>()] : [];

    /// <summary>What a kind of mask is called.</summary>
    public static string MaskLabel(string kind) => kind.Length == 0 ? "Mask" : char.ToUpperInvariant(kind[0]) + kind[1..];

    /// <summary>What a kind of mask asks of a block.</summary>
    public static string MaskNote(string kind) => kind switch
    {
        MaskKinds.Depth => "How far down it lies, the top one being 1.",
        MaskKinds.Height => "The height it lies at.",
        MaskKinds.Slope => "How steep the top of the ground is.",
        MaskKinds.Blocks => "Which block stands there or near it.",
        MaskKinds.Cell => "A number from 0 to 1, one for each cell.",
        MaskKinds.Voronoi => "Blocks from the seam between two cells.",
        MaskKinds.Checker => "0 on one square of a checkerboard and 1 on the other.",
        MaskKinds.Stripes => "Where it lies across a stripe and its gap, from 0 to 1.",
        _ => "The noise there, from 0 to 1.",
    };

    /// <summary>What the numbers of a kind of mask count, or null.</summary>
    public static string? MaskUnit(string kind) => kind switch
    {
        MaskKinds.Slope => "°",
        MaskKinds.Height => "world y",
        MaskKinds.Depth or MaskKinds.Voronoi => "blocks",
        _ => null,
    };

    /// <summary>How far one step of a number field moves for a kind of mask.</summary>
    public static string MaskStep(string kind) => kind == MaskKinds.Cell || kind == MaskKinds.Stripes || MaskKinds.Noises.Contains(kind) ? "0.05" : "1";

    /// <summary>The settings of a mask's field, each with its label and its value unset, null where that depends.</summary>
    public static IReadOnlyList<(string Field, string Label, double? Unset)> FieldsOf(string kind) =>
        MaskKinds.Noises.Contains(kind) ? [(Scale, "Patch size", 8), (Octaves, "Octaves", 2), (Seed, "Seed", null), (Rise, "Rise", 0)]
        : kind == MaskKinds.Cell ? [(CellSize, "Cell size", 1), (Jitter, "Jitter", null), (Warp, "Edge wander", 0), (Seed, "Seed", null), (Rise, "Rise", 0)]
        : kind == MaskKinds.Voronoi ? [(CellSize, "Cell size", 4), (Seed, "Seed", null), (Rise, "Rise", 0)]
        : kind == MaskKinds.Checker ? [(CellSize, "Square side", 4)]
        : kind == MaskKinds.Stripes ? [(CellSize, "Stripe and gap", 8), (Angle, "Angle", 0)]
        : [];

    /// <summary>A mask of a kind with the fields it cannot be read without.</summary>
    public static JsonObject NewMask(string kind)
    {
        var mask = new JsonObject { [Kind] = kind };
        if (kind == MaskKinds.Blocks) (mask[Blocks], mask[Side]) = (new JsonArray("water"), MaskSides.Above);
        if (kind == MaskKinds.Depth) mask[To] = 1;
        if (MaskKinds.Cells.Contains(kind)) mask[CellSize] = 4;
        if (kind == MaskKinds.Checker) (mask[CellSize], mask[To]) = (4, 0);
        if (kind == MaskKinds.Stripes) (mask[CellSize], mask[To]) = (8, 0.45);
        if (MaskKinds.Noises.Contains(kind)) (mask[Scale], mask[From]) = (8, 0.5);
        return mask;
    }

    /// <summary>The mask a rule on a house starts with.</summary>
    public static JsonObject HouseMask() => new() { [Kind] = MaskKinds.Blocks, [Parts] = new JsonArray(StampParts.Wall) };

    /// <summary>The mask that holds along the edge of the ground.</summary>
    public static JsonObject EdgeMask() => new() { [Kind] = MaskKinds.Blocks, [Blocks] = new JsonArray("air"), [Side] = MaskSides.Beside, [Within] = 1.5 };

    /// <summary>The mask a kind adds to a rule.</summary>
    public static JsonObject MaskFor(PaintSubject subject, string kind) => (subject, kind) switch
    {
        (PaintSubject.House, MaskKinds.Blocks) => HouseMask(),
        (PaintSubject.Theme, MaskKinds.Blocks) => EdgeMask(),
        _ => NewMask(kind),
    };

    /// <summary>The rules, a later one over an earlier one; none where the text does not read.</summary>
    public static List<JsonObject> Parse(string? paintJson)
    {
        try { return JsonNode.Parse(paintJson ?? "[]") is JsonArray rules ? [.. rules.OfType<JsonObject>()] : []; }
        catch (JsonException) { return []; }
    }

    public static string? Text(JsonObject rule, string field) => rule[field]?.GetValue<string>();

    public static string IdOf(JsonObject rule) => Text(rule, Id) ?? "";

    /// <summary>What a rule is called: its name, or its id where it has none.</summary>
    public static string NameOf(JsonObject rule) => Text(rule, Name) is { Length: > 0 } name ? name : IdOf(rule);

    public static bool IsOff(JsonObject rule) => rule[Off]?.GetValue<bool>() == true;

    /// <summary>The ground one rule took in the last paint: the columns that show it, and the columns a later
    /// rule lies over it.</summary>
    public readonly record struct RuleClaim(int Columns, int Shadowed, bool Judged = true, string Paints = "");

    /// <summary>What the last paint says rule <paramref name="id"/> took, or null where it said nothing of it.</summary>
    public static RuleClaim? Claim(string? claimsJson, string id)
    {
        try
        {
            if (JsonNode.Parse(claimsJson ?? "[]") is not JsonArray claims) return null;
            foreach (var claim in claims.OfType<JsonObject>())
                if (claim["rule"]?.GetValue<string>() == id)
                    return new RuleClaim(claim["columns"]?.GetValue<int>() ?? 0, claim["shadowed"]?.GetValue<int>() ?? 0,
                        claim["judged"]?.GetValue<bool>() ?? true, claim["paints"]?.GetValue<string>() ?? "");
        }
        catch (JsonException) { }
        return null;
    }

    /// <summary>A rule's claim as its row says it.</summary>
    public static string ClaimText(RuleClaim claim) => claim.Paints switch
    {
        "" => ColumnsText(claim),
        var paints when !claim.Judged && !paints.StartsWith("ground", StringComparison.Ordinal) && paints != "biome" => paints,
        var paints => $"{paints} · {ColumnsText(claim)}",
    };

    private static string ColumnsText(RuleClaim claim) => claim switch
    {
        { Judged: false } => "looks for blocks, not previewed",
        { Columns: 1 } => "claims 1 column",
        { Columns: > 1 } => $"claims {claim.Columns:N0} columns",
        { Shadowed: > 0 } => "claims none: a later rule lies over it",
        _ => "claims none",
    };

    /// <summary>The next free <c>rule-N</c>.</summary>
    public static string NextId(IEnumerable<JsonObject> rules)
    {
        var taken = rules.Select(IdOf).ToHashSet();
        var number = 1;
        while (taken.Contains($"rule-{number}")) number++;
        return $"rule-{number}";
    }

    /// <summary>Add a rule at the end and answer its id.</summary>
    /// <param name="send">Takes the whole list as JSON text.</param>
    /// <param name="paintJson">The rules as they stand.</param>
    /// <param name="subject">What the rule is stated for.</param>
    public static async Task<(string Id, string? Error)> AddAsync(Func<string, Task<string?>>? send, string? paintJson, PaintSubject subject)
    {
        var rules = Parse(paintJson);
        var id = NextId(rules);
        rules.Add(subject switch
        {
            PaintSubject.House => new JsonObject { [Id] = id, [Masks] = new JsonArray(HouseMask()), [Material] = Block("Oak Planks") },
            PaintSubject.Theme => new JsonObject { [Id] = id, [Masks] = new JsonArray(NewMask(MaskKinds.Depth)), [Material] = Block("Grass") },
            _ => new JsonObject { [Id] = id, [Off] = true },
        });
        return (id, await SendAsync(send, rules));
    }

    /// <summary>The rules a new theme starts with: stone everywhere.</summary>
    public static string NewTheme => new JsonArray(new JsonObject { [Id] = "fill", [Material] = Block("Stone") }).ToJsonString();

    private static JsonObject Block(string name) => new() { [Kind] = "solid", ["id"] = BlockNames.IdOf(name), ["data"] = 0 };

    /// <summary>Sets a rule's material or biome, switching off a rule left with neither.</summary>
    public static void SetPaint(JsonObject rule, string field, JsonNode? value)
    {
        var empty = rule[Material] is null && rule[Biome] is null;
        rule.SetOrRemove(field, value);
        if (rule[Material] is null && rule[Biome] is null) rule[Off] = true;
        else if (empty) rule.Remove(Off);
    }

    public static Task<string?> RemoveAsync(Func<string, Task<string?>>? send, string? paintJson, string id)
    {
        var rules = Parse(paintJson);
        rules.RemoveAll(rule => IdOf(rule) == id);
        return SendAsync(send, rules);
    }

    /// <summary>Move a rule <paramref name="by"/> places in the list.</summary>
    public static Task<string?> MoveAsync(Func<string, Task<string?>>? send, string? paintJson, string id, int by)
    {
        var rules = Parse(paintJson);
        var from = rules.FindIndex(rule => IdOf(rule) == id);
        var to = from + by;
        if (from < 0 || to < 0 || to >= rules.Count) return Task.FromResult<string?>(null);
        (rules[from], rules[to]) = (rules[to], rules[from]);
        return SendAsync(send, rules);
    }

    public static Task<string?> EditAsync(Func<string, Task<string?>>? send, string? paintJson, string id, Action<JsonObject> edit)
    {
        var rules = Parse(paintJson);
        var rule = rules.FirstOrDefault(each => IdOf(each) == id);
        if (rule is null) return Task.FromResult<string?>(null);
        edit(rule);
        return SendAsync(send, rules);
    }

    private static async Task<string?> SendAsync(Func<string, Task<string?>>? send, List<JsonObject> rules) =>
        send is null ? null : await send(new JsonArray([.. rules.Select(rule => (JsonNode)rule.DeepClone())]).ToJsonString());
}
