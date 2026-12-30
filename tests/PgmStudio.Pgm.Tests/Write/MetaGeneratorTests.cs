using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Map-identity slice. Asserts name + the auto-derived version/gamemode/objective — both of the latter
/// following which objective modules the intent actually carries, not a fixed CTW label (a destroy or
/// core board does not ship "Capture the wool(s)!" regardless of what it defends). (Author
/// username→uuid resolution is async via MojangClient and lives in the intent endpoint, not here.)
/// </summary>
public sealed class MetaGeneratorTests
{
    private static DestroyableIntent Destroyable(string owner = "red", string name = "") =>
        new() { Owner = owner, Name = name, Materials = "obsidian", Anchor = new Pt(0, 8, 0), Height = new Height.Area(4) };

    private static CoreIntent Core(string owner = "red", string name = "") =>
        new() { Owner = owner, Name = name, Anchor = new Pt(0, 8, 0), Lava = 3, LavaHeight = 3, Height = new Height.Area(6), Leak = 5 };

    // doc["gamemode"] is a list, one id per element — never a single joined string (PGM parses
    // <gamemode> as a repeated element and cannot resolve several ids written into one).
    private static List<string> Gamemode(Dict doc) => ((List<object?>)doc["gamemode"]!).Select(g => (string)g!).ToList();

    [Test]
    public async Task Sets_name_and_fixed_version()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent { Meta = new MetaIntent { Name = "Thunder Blank" } });

        await Assert.That(doc["name"]).IsEqualTo("Thunder Blank");
        await Assert.That(doc["version"]).IsEqualTo("1.0");
    }

    /// <summary>A map the studio authors is a map under development, whatever the intent says — the word is
    /// the studio's, like the version, and not one of the author's fields.</summary>
    [Test]
    public async Task Every_authored_map_is_in_development()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent { Meta = new MetaIntent { Name = "M" } });
        await Assert.That(doc["phase"]).IsEqualTo("development");
    }

    /// <summary>The creation date is the author's, and the only identity field the studio cannot derive: what
    /// the intent states is what the document carries, and an intent stating none leaves the key absent
    /// rather than inventing today.</summary>
    [Test]
    public async Task The_creation_date_is_carried_and_never_invented()
    {
        var stated = new Dict();
        MetaGenerator.Apply(stated, new MapIntent { Meta = new MetaIntent { Name = "M", Created = "2026-08-25" } });
        await Assert.That(stated["created"]).IsEqualTo("2026-08-25");

        var silent = new Dict();
        MetaGenerator.Apply(silent, new MapIntent { Meta = new MetaIntent { Name = "M" } });
        await Assert.That(silent.ContainsKey("created")).IsFalse();
    }

    [Test]
    public async Task A_single_wool_declares_ctw_and_the_singular_capture_line()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Wools = [new WoolIntent { Owner = "red-team" }],
        });
        await Assert.That(Gamemode(doc)).IsEquivalentTo(new[] { "ctw" });
        await Assert.That(doc["objective"]).IsEqualTo("Capture the wool!");
    }

    [Test]
    public async Task Several_wools_declare_the_plural_capture_line()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Wools = [new WoolIntent { Owner = "red-team" }, new WoolIntent { Owner = "blue-team" }],
        });
        await Assert.That(Gamemode(doc)).IsEquivalentTo(new[] { "ctw" });
        await Assert.That(doc["objective"]).IsEqualTo("Capture the enemies' wools!");
    }

    // A destroy board with no wool at all must not ship "Capture the enemies'
    // wools!": Objective(intent) has to branch on the objective modules, not only on the wool count.
    [Test]
    public async Task A_destroy_board_with_no_wool_declares_dtm_and_the_destroy_line_not_capture()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Destroyables = [Destroyable(name: "Red Monument")],
        });
        await Assert.That(Gamemode(doc)).IsEquivalentTo(new[] { "dtm" });
        await Assert.That(doc["objective"]).IsEqualTo("Destroy the enemy's monument!");
        await Assert.That((string)doc["objective"]!).DoesNotContain("wool");
    }

    [Test]
    public async Task Several_destroyables_declare_the_plural_destroy_line()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Destroyables = [Destroyable(name: "one"), Destroyable(name: "two")],
        });
        await Assert.That(doc["objective"]).IsEqualTo("Destroy the enemy's monuments!");
    }

    // The sentence is read by one player about the goals they attack: a monument per team fans to two
    // entries, and counting the fanned list said "monuments" on every symmetric one-goal board.
    [Test]
    public async Task One_destroyable_per_team_reads_singular_across_the_fanned_list()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Teams =
            [
                new TeamDef { Id = "red-team", Name = "Red", Color = "dark red" },
                new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" },
            ],
            Destroyables = [Destroyable(name: "Red Cairn"), Destroyable(name: "Blue Cairn")],
        });
        await Assert.That(doc["objective"]).IsEqualTo("Destroy the enemy's monument!");
    }

    [Test]
    public async Task A_core_board_declares_dtc_and_the_leak_line()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Cores = [Core(name: "Red Core")],
        });
        await Assert.That(Gamemode(doc)).IsEquivalentTo(new[] { "dtc" });
        await Assert.That(doc["objective"]).IsEqualTo("Leak the enemy's core!");
    }

    [Test]
    public async Task Several_cores_declare_the_plural_leak_line()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Cores = [Core(name: "one"), Core(name: "two")],
        });
        await Assert.That(doc["objective"]).IsEqualTo("Leak the enemy's cores!");
    }

    // One element per mode, never several ids joined into one: a joined "ctw dtm" would be written as one
    // <gamemode>ctw dtm</gamemode> element — a value PGM's closed enum cannot resolve (Gamemode.byId matches
    // one id verbatim, never a space-separated pair), so MapInfoImpl.parseGamemodes would throw.
    [Test]
    public async Task A_mixed_wool_and_destroy_board_declares_both_gamemodes_as_separate_entries()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "M" },
            Wools = [new WoolIntent { Owner = "red-team" }],
            Destroyables = [Destroyable(name: "Red Monument")],
        });
        await Assert.That(Gamemode(doc)).IsEquivalentTo(new[] { "ctw", "dtm" });
        await Assert.That(doc["objective"]).IsEqualTo("Capture the wool and destroy the enemy's monument!");
    }

    [Test]
    public async Task A_board_with_no_objective_module_declares_neither_gamemode_nor_objective()
    {
        var doc = new Dict();
        MetaGenerator.Apply(doc, new MapIntent { Meta = new MetaIntent { Name = "M" } });
        await Assert.That(Gamemode(doc)).IsEmpty();
        await Assert.That(doc["objective"]).IsEqualTo("");
    }

    [Test]
    public async Task No_meta_leaves_doc_untouched()
    {
        var doc = new Dict { ["name"] = "existing" };
        MetaGenerator.Apply(doc, new MapIntent());
        await Assert.That(doc["name"]).IsEqualTo("existing");
        await Assert.That(doc.ContainsKey("version")).IsFalse();
    }
}
