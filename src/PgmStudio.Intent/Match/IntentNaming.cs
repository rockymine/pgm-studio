using System.Text.RegularExpressions;

namespace PgmStudio.Intent;

/// <summary>Shared naming for the ids a map document carries: the stable id slug derived from a team id
/// (e.g. <c>red-team</c> → <c>red</c>), used for region/filter ids (<c>only-red</c>, <c>red-spawn</c>,
/// <c>red-wool</c>), and the <c>&lt;team&gt;</c> id the document itself carries. Slug comes from the id,
/// never the raw colour (which may be multi-word). Public because a reader outside the generators has to match
/// what they emit — an intent's own team name against the id the document ends up carrying — and re-deriving
/// the rule beside them is two rules.</summary>
public static class IntentNaming
{
    public static string Slug(string teamId)
    {
        var s = teamId.Trim().ToLowerInvariant();
        if (s.EndsWith("-team")) s = s[..^5];
        s = Regex.Replace(s, "[^a-z0-9]+", "-").Trim('-');
        return s.Length > 0 ? s : teamId;
    }

    /// <summary>The id a team carries in the document — the slug with a <c>-team</c> suffix, so
    /// <c>&lt;team id="red-team"&gt;</c> rather than <c>&lt;team id="red"&gt;</c>. A bare colour reads as the
    /// colour itself everywhere it is referenced (<c>team="red"</c>, <c>&lt;team&gt;red&lt;/team&gt;</c> inside a
    /// filter), which is exactly what a colour attribute already says; the suffix makes an id name a team.
    /// Every reference the generators emit goes through here, and <see cref="Slug"/> strips the suffix again,
    /// so region and filter ids stay <c>red-spawn</c> / <c>only-red</c> whichever form the intent uses.</summary>
    public static string TeamId(string teamId) => $"{Slug(teamId)}-team";

    /// <summary>Every flag with a post, under its id in the map.xml: its name's slug, numbered where two are alike.</summary>
    public static IReadOnlyList<(FlagIntent Flag, string Id)> Flags(MapIntent intent)
    {
        var named = new List<(FlagIntent, string)>();
        var used = new HashSet<string>();
        foreach (var flag in (intent.Flags ?? []).Where(flag => flag.Posts.Count > 0))
        {
            var called = flag.Called(intent.Teams);
            var baseId = called.Length > 0 ? Slug(called) : "flag";
            var id = baseId;
            for (var number = 2; !used.Add(id); number++) id = $"{baseId}-{number}";
            named.Add((flag, id));
        }
        return named;
    }
}
