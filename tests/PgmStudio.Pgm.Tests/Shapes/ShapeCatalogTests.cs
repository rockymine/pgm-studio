using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>
/// The base wool-approach catalog (docs/generator/model.md §5): each fixture is the doc's t/v/w grid
/// (t = terrain, v = void, w = wool), read as a cell set and classified — the classification the contract
/// asserts, verified against the catalog family. The t/v/w notation is doc-only; it lives here as inline
/// literals that mirror the doc.
/// </summary>
public sealed class ShapeCatalogTests
{
    public static IEnumerable<Func<(string Name, CompoundForm? Family, string[] Rows)>> Catalog() =>
    [
        () => ("isolated",      null,                  ["vv", "wv", "vv"]),
        () => ("i-straight",    CompoundForm.I,        ["tttw", "vvvv"]),
        () => ("i-sidetuck",    CompoundForm.I,        ["tttt", "vvvw"]),
        () => ("l-corner-1",    CompoundForm.L,        ["vw", "vt", "tt"]),
        () => ("l-corner-2",    CompoundForm.L,        ["tttv", "vvtw"]),
        () => ("clamp",         CompoundForm.Clamp,    ["tt", "vw", "tt"]),
        () => ("clamp-corner",  CompoundForm.Clamp,    ["ttw", "vvt", "ttt"]),
        () => ("scythe-1",      CompoundForm.Scythe,   ["tttv", "tvtw"]),
        () => ("scythe-2",      CompoundForm.Scythe,   ["tttvv", "tvttw"]),
        () => ("scythe-3-wide", CompoundForm.Scythe,   ["ttttv", "ttvtw"]),
        () => ("u-flush-1",     CompoundForm.U,        ["ttv", "vtw", "ttv"]),
        () => ("u-flush-2",     CompoundForm.U,        ["ttv", "vtv", "ttw"]),
        () => ("h-stub-1",      CompoundForm.H,        ["ttvv", "vtvv", "tttw"]),
        () => ("h-stub-2",      CompoundForm.H,        ["ttvw", "vtvt", "tttt"]),
        () => ("h-stub-3",      CompoundForm.H,        ["vwv", "vtv", "ttt", "tvt"]),
        () => ("donut-1",       CompoundForm.Donut,    ["ttttv", "vtvtv", "vtttw"]),
        () => ("donut-2",       CompoundForm.Donut,    ["ttttv", "ttvtv", "vtttw"]),
        () => ("donut-3",       CompoundForm.Donut,    ["ttttvv", "ttvtvv", "vttttw"]),
    ];

    [Test]
    [MethodDataSource(nameof(Catalog))]
    public async Task Catalog_fixture_classifies_to_its_family((string Name, CompoundForm? Family, string[] Rows) fixture)
    {
        var (_, family, rows) = fixture;
        var (filled, wool) = Read(rows);
        var (derived, _) = ShapeClassifier.Classify(filled, wool);
        await Assert.That(derived).IsEqualTo(family);
    }

    // the grid's terrain and wool cells as one set, and the wool cell on its own
    private static (Columns Filled, Columns Wool) Read(string[] rows)
    {
        var cells = new List<(int X, int Z)>();
        (int X, int Z)? wool = null;
        for (var z = 0; z < rows.Length; z++)
            for (var x = 0; x < rows[z].Length; x++)
            {
                if (rows[z][x] == 'w') wool = (x, z);
                if (rows[z][x] is 't' or 'w') cells.Add((x, z));
            }
        return (Columns.Of(cells.Select(column => (Column)column)), Columns.Of((Column[])[wool!.Value]));
    }
}
