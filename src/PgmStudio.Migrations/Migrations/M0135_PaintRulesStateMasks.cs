using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>What a stored paint rule asks becomes its outline and masks; the way back drops a mask that has no old word.</summary>
[Migration(135, "Paint rules state masks")]
public sealed class M0135_PaintRulesStateMasks : Migration
{
    private const double Farthest = 8;

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] Old = ["depth", "slope", "y", "near", "noise"];

    private static readonly double[] SameShare =
        [0, 0, 0, 0.04, 0.106, 0.171, 0.236, 0.3, 0.363, 0.424, 0.485, 0.547, 0.608, 0.67, 0.733, 0.796, 0.861, 0.927, 0.993, 1, 1];

    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"paint\"", StateMasks));

    public override void Down() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"masks\"", StateConditions));

    internal static void StateMasks(JsonSpan root, JsonEdits edits)
    {
        foreach (var rule in Rules(root).Where(rule => Old.Any(name => rule.Member(name) is not null)))
        {
            var near = rule.Member("near")?.Value;
            var (modifier, place, fluid) = (Word(near, "modifier"), Word(near, "place"), Word(near, "fluid"));
            var width = near?.Member("width")?.Value.Number ?? 3;
            var wet = fluid is null && width > 0 && place is null && modifier is not null && Op(root, modifier) is "river" or "coast";
            var sought = fluid ?? (width > 0 && place is null ? modifier : null);
            var masks = new List<string>();

            if (rule.Member("depth")?.Value.Number is { } depth) masks.Add(Span("depth", null, Math.Max(1, depth)));
            else if (sought is not null && width > 0) masks.Add(Span("depth", null, 1));
            if (Pair(rule, "slope") is var (steeper, most) && (steeper ?? most) is not null) masks.Add(Span("slope", steeper + 1, most));
            if (Pair(rule, "y") is var (lowest, highest) && (lowest ?? highest) is not null) masks.Add(Span("height", lowest, highest));
            if (sought is not null)
                masks.Add(width > 0 ? $"{{\"kind\":\"blocks\",{(wet ? "\"blocks\":[\"water\"]," : "")}\"of\":{Quoted(sought)},\"side\":\"around\",\"within\":{Text(Math.Clamp(width, 1, Farthest))}}}"
                    : $"{{\"kind\":\"blocks\",\"of\":{Quoted(sought)},\"side\":\"above\"}}");
            if (rule.Member("noise")?.Value is { IsObject: true } noise)
                masks.Add($"{{\"kind\":\"noise\",\"seed\":{Text(Seed(noise.Member("seed")?.Value.Number ?? 1))},\"scale\":{Text(Math.Max(2, Math.Round(noise.Member("cell")?.Value.Number ?? 8)))},"
                    + $"\"from\":{Text(Across(noise.Member("above")?.Value.Number ?? 0.5, there: true))}}}");

            edits.Remove(rule, Old);
            if (near is not null && sought is null) edits.Insert(rule.End - 1, $",\"outline\":{{\"of\":{Quoted(modifier is null ? place ?? "" : place is null ? modifier : "")}}}");
            if (masks.Count > 0) edits.Insert(rule.End - 1, $",\"masks\":[{string.Join(",", masks)}]");
        }
    }

    internal static void StateConditions(JsonSpan root, JsonEdits edits)
    {
        var modifiers = (root.Member("modifiers")?.Value.Items ?? []).Select(modifier => Word(modifier, "id")).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var rule in Rules(root).Where(rule => rule.Member("masks") is not null || rule.Member("outline") is not null))
        {
            var stated = new List<string>();
            foreach (var mask in rule.Member("masks")?.Value.Items ?? [])
            {
                double? Number(string name) => mask.Member(name)?.Value.Number;
                switch (Word(mask, "kind"))
                {
                    case "depth" when Number("to") is > 1 and var depth: stated.Add($"\"depth\":{Text(depth)}"); break;
                    case "slope": stated.Add($"\"slope\":[{Text(Number("from") - 1)},{Text(Number("to"))}]"); break;
                    case "height": stated.Add($"\"y\":[{Text(Number("from"))},{Text(Number("to"))}]"); break;
                    case "noise": stated.Add($"\"noise\":{{\"cell\":{Text(Number("scale"))},\"above\":{Text(Across(Number("from") ?? 0, there: false))},\"seed\":{Text(unchecked((int)(uint)(Number("seed") ?? 1)))}}}"); break;
                    case "blocks" when Word(mask, "of") is { } of && Word(mask, "side") is "above" or "around":
                        var around = Word(mask, "side") == "around";
                        stated.Add($"\"near\":{{{Quoted(around && modifiers.Contains(Word(mask, "of")!) ? "modifier" : "fluid")}:{Quoted(Word(mask, "of")!)},\"width\":{(around ? Text(Number("within") ?? 1) : "0")}}}");
                        break;
                }
            }
            if (Word(rule.Member("outline")?.Value, "of") is { } id) stated.Add($"\"near\":{{{Quoted(modifiers.Contains(id) ? "modifier" : "place")}:{Quoted(id)},\"width\":0}}");
            edits.Remove(rule, ["masks", "outline"]);
            foreach (var condition in stated.DistinctBy(condition => condition[..condition.IndexOf(':')])) edits.Insert(rule.End - 1, $",{condition}");
        }
    }

    private static IEnumerable<JsonSpan> Rules(JsonSpan root) => (root.Member("paint")?.Value.Items ?? []).Where(rule => rule.IsObject);

    private static string? Op(JsonSpan root, string modifier) =>
        Word((root.Member("modifiers")?.Value.Items ?? []).FirstOrDefault(entry => Word(entry, "id") == modifier), "op");

    private static string? Word(JsonSpan? holder, string name) => holder?.Member(name)?.Value.Text is { Length: > 0 } text ? text : null;

    private static (double? First, double? Second) Pair(JsonSpan rule, string name) =>
        rule.Member(name)?.Value.Items is { Count: > 0 } items ? (items[0].Number, items.Count > 1 ? items[1].Number : null) : (null, null);

    private static double Across(double value, bool there)
    {
        const double step = 0.05;
        if (there)
        {
            var at = Math.Clamp(value / step, 0, SameShare.Length - 1);
            var below = Math.Min((int)at, SameShare.Length - 2);
            return Math.Round(SameShare[below] + (at - below) * (SameShare[below + 1] - SameShare[below]), 3);
        }
        var above = Array.FindIndex(SameShare, share => share >= value);
        return above <= 0 ? 0 : Math.Round((above - 1 + (value - SameShare[above - 1]) / (SameShare[above] - SameShare[above - 1])) * step, 2);
    }

    private static string Span(string kind, double? from, double? to) =>
        $"{{\"kind\":\"{kind}\"{(from is null ? "" : $",\"from\":{Text(from)}")}{(to is null ? "" : $",\"to\":{Text(to)}")}}}";

    private static double Seed(double stated) => unchecked((uint)(long)stated);

    private static string Text(double? number) => number?.ToString("R", CultureInfo.InvariantCulture) ?? "null";

    private static string Quoted(string text) => JsonSerializer.Serialize(text, Plain);
}
