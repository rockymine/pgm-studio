using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Writes every stored layout and refinement in the words piece and recipe: <c>dressing.pieces</c> and
/// <c>dressing.recipes</c>, a piece's <c>recipe</c>, the kind on the piece, <c>piece</c> on a layer, and the
/// placement lines that name a studio line. There is no way back.</summary>
[Migration(161, "Pieces and recipes")]
public sealed class M0161_PiecesAndRecipes : Migration
{
    private const string OldPieceKind = "recipe";
    private const string BlocksKind = "blocks";
    private const string DefaultKind = "object";

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var labels = LabelsByMap(conn, tx);
        // Maps first, so that a refinement finds the labels of its layout; what follows finds them written.
        StoredJson.RewriteMapsWhole(conn, tx, "\"",
            slug => document => StoredJson.Carry(document, (root, edits) => Carried(root, edits, labels.GetValueOrDefault(slug))));
        StoredJson.RewriteWhole(conn, tx, "\"", document => StoredJson.Carry(document, (root, edits) => Carried(root, edits, null)));
    });

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Carries one stored document; a document that states none of the old names is left as it is.</summary>
    /// <param name="root">The document.</param>
    /// <param name="edits">What is renamed and restated.</param>
    /// <param name="mapLabels">The labels of the recipes of the map's layout, for a refinement that states none.</param>
    internal static void Carried(JsonSpan root, JsonEdits edits, IReadOnlyDictionary<string, string>? mapLabels)
    {
        if (!root.IsObject) return;
        if (root.Member("things") is { Value.IsArray: true } drawn) edits.Rename(drawn, "pieces");
        foreach (var layer in Items(root, "layers").Concat(Items(root, "addLayers")))
            if (layer.Member("thing") is { } named) edits.Rename(named, "piece");
        if (root.Member("dressing") is { Value.IsObject: true } dressing) Dressed(dressing.Value, edits, mapLabels);
    }

    private static void Dressed(JsonSpan dressing, JsonEdits edits, IReadOnlyDictionary<string, string>? mapLabels)
    {
        var stated = dressing.Member("styles");
        var labels = Labels(stated?.Value);

        if (stated is not null) edits.Rename(stated, "recipes");
        if (stated is { Value.IsObject: true })
            foreach (var recipe in stated.Value.Members.Select(member => member.Value).Where(value => value.IsObject))
            {
                if (recipe.Member("kind")?.Value is not { Text: OldPieceKind } kind) continue;
                edits.Restate(kind, BlocksKind);
                if (recipe.Member("label") is { } label) edits.Remove(recipe, label);
            }

        if (dressing.Member("props") is { } pieces)
        {
            edits.Rename(pieces, "pieces");
            foreach (var piece in pieces.Value.Items.Where(item => item.IsObject))
            {
                var key = piece.Member("style");
                if (key is not null) edits.Rename(key, "recipe");
                if (piece.Member("kind")?.Value is { Text: OldPieceKind } kind)
                {
                    var name = key?.Value.Text ?? "";
                    edits.Restate(kind, labels.GetValueOrDefault(name) ?? mapLabels?.GetValueOrDefault(name) ?? DefaultKind);
                }
            }
        }

        foreach (var line in Items(dressing, "placement"))
            if (line.Member("id")?.Value is { Text: { } id } value && Renamed(id) is var next && next != id)
                edits.Restate(value, next);
    }

    private static string Renamed(string id) => string.Join(' ', id.Split(' ').Select(word => word is "prop" or "thing" ? "piece" : word));

    private static Dictionary<string, IReadOnlyDictionary<string, string>> LabelsByMap(System.Data.IDbConnection conn, System.Data.IDbTransaction tx)
    {
        var documents = new List<(string Slug, byte[] Data)>();
        using (var sel = StoredJson.Command(conn, tx,
                   "SELECT m.slug, a.data FROM map_artifact a JOIN map m ON m.id = a.map_id WHERE a.kind = 'sketch_layout_json'", []))
        using (var reader = sel.ExecuteReader())
            while (reader.Read()) documents.Add((reader.GetString(0), (byte[])reader.GetValue(1)));

        var labels = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var (slug, data) in documents)
            StoredJson.Carry(data, (root, _) =>
            {
                if (root.IsObject && root.Member("dressing") is { Value.IsObject: true } dressing)
                    labels[slug] = Labels(dressing.Value.Member("styles")?.Value);
            });
        return labels;
    }

    private static Dictionary<string, string> Labels(JsonSpan? recipes) => recipes is { IsObject: true }
        ? recipes.Members.Where(recipe => recipe.Value.IsObject).DistinctBy(recipe => recipe.Name)
            .ToDictionary(recipe => recipe.Name, recipe => recipe.Value.Member("label")?.Value.Text ?? DefaultKind, StringComparer.Ordinal)
        : [];

    private static IEnumerable<JsonSpan> Items(JsonSpan? holder, string name) =>
        holder?.Member(name) is { Value.IsArray: true } list ? list.Value.Items.Where(item => item.IsObject) : [];
}
