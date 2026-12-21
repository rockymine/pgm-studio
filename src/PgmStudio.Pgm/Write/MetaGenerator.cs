using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Authoring;

using Dict = Dictionary<string, object?>;
using PgmStudio.Intent;

/// <summary>
/// Map-identity slice of the declarative generator (new-map-authoring.md): sets the map name and the
/// auto-derived fields — version, phase, gamemode, and the objective text. Version and phase are fixed;
/// gamemode and the objective both follow which objective modules the intent actually carries (wools,
/// destroyables, cores, capture points), the same rule <see cref="Gamemodes"/> applies to a parsed map
/// (destroyables-and-cores.md OB7), so a destroy or core board is labelled by what it carries rather than by
/// whatever the boilerplate names first.
/// <para>The creation date is the one identity field the studio cannot derive: it is whatever the intent
/// states and nothing when the intent states nothing.</para>
/// <para>Authors/contributors are <b>not</b> set here — they're Minecraft usernames that need async
/// resolution to uuids (<c>MojangClient</c>), which the intent endpoint does before saving. Proto
/// (1.5.1) is an XML-export concern, not a persisted column.</para>
/// </summary>
public static class MetaGenerator
{
    public const string Version = "1.0";
    public const string Proto = "1.5.1";   // emitted at XML export, not stored on the map

    /// <summary>What a map the studio authors is: a map under development. Every board here is one, so the
    /// word is fixed rather than authored — a map is promoted by the server that serves it, not by the tool
    /// that drew it.</summary>
    public const string Phase = "development";

    public static void Apply(Dict doc, MapIntent intent)
    {
        if (intent.Meta is not { } m) return;
        if (!string.IsNullOrWhiteSpace(m.Name)) doc["name"] = m.Name.Trim();
        doc["version"] = Version;
        doc["phase"] = Phase;
        if (!string.IsNullOrWhiteSpace(m.Created)) doc["created"] = m.Created.Trim();
        doc["gamemode"] = DeclaredGamemode(intent).ToList<object?>();
        doc["objective"] = Objective(intent);
    }

    // <gamemode> does not decide which objective modules run (OB7) — but "not authoritative" is not "free
    // text": PGM still parses it as one repeated element, each resolved against its own closed enum, and
    // refuses the whole map when one does not match. One element per module the intent actually carries,
    // never several ids joined into one element PGM cannot parse; a map with none of the three (no meta-only
    // board should reach export, but nothing here assumes it can't) gets no elements at all — matching the
    // 68 of 150 corpus maps that declare no <gamemode> rather than a wrong one.
    private static List<string> DeclaredGamemode(MapIntent intent) => [.. intent.Gamemodes];

    // Corpus objectives are short imperative lines, one clause per objective kind the board actually
    // carries, joined rather than assumed — "Capture the wool!" and "Destroy the enemy's monument!" are
    // both real corpus phrasings, and so is naming both on a mixed board ("Capture the enemy team's wool
    // and destroy their monument!"). A board with none of the three (no meta-only board should reach
    // export) gets the empty string rather than a claim about an objective it does not have.
    private static string Objective(MapIntent intent)
    {
        // The sentence is read by one player about the goals *they* attack, so each kind is counted per
        // team rather than over the fanned list — one monument per team is "the enemy's monument", not
        // "monuments". A count that does not divide evenly still reads as at least one.
        var teams = Math.Max(1, intent.Teams?.Count ?? 0);
        int PerTeam(int total) => total == 0 ? 0 : Math.Max(1, total / teams);

        var wools = PerTeam(intent.Wools?.Count ?? 0);
        var destroyables = PerTeam(intent.Destroyables?.Count ?? 0);
        var cores = PerTeam(intent.Cores?.Count ?? 0);
        // Not per team: a capture point belongs to nobody, so every player on the board attacks all of them
        // and the count is the count.
        var points = intent.ControlPoints?.Count ?? 0;

        var clauses = new List<string>();
        if (wools == 1) clauses.Add("capture the wool");
        else if (wools > 1) clauses.Add("capture the enemies' wools");

        if (destroyables == 1) clauses.Add("destroy the enemy's monument");
        else if (destroyables > 1) clauses.Add("destroy the enemy's monuments");

        if (cores == 1) clauses.Add("leak the enemy's core");
        else if (cores > 1) clauses.Add("leak the enemy's cores");

        if (points == 1) clauses.Add("hold the hill");
        else if (points > 1) clauses.Add("hold the hills");

        var flags = intent.Flags?.Count(flag => !flag.Owned) ?? 0;
        if (flags == 1) clauses.Add("hold the flag");
        else if (flags > 1) clauses.Add("hold the flags");

        var teamFlags = PerTeam(intent.Flags?.Count(flag => flag.Owned) ?? 0);
        if (teamFlags == 1) clauses.Add("capture the enemy's flag");
        else if (teamFlags > 1) clauses.Add("capture the enemy's flags");

        var boxes = PerTeam(intent.ScoreBoxes?.Count ?? 0);
        if (boxes == 1) clauses.Add("reach your score box");
        else if (boxes > 1) clauses.Add("reach your score boxes");

        if (intent.KillPoints > 0) clauses.Add("get the most kills");

        if (clauses.Count == 0) return "";

        var joined = clauses.Count == 1
            ? clauses[0]
            : string.Join(", ", clauses.Take(clauses.Count - 1)) + " and " + clauses[^1];
        return char.ToUpperInvariant(joined[0]) + joined[1..] + "!";
    }
}
