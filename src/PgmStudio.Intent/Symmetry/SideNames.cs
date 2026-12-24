using System.Text.RegularExpressions;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>Names the images of the goals and posts of one list for the side each stands on, no name given twice.</summary>
/// <param name="stated">The names the list states.</param>
/// <param name="teams">The teams of the map, in orbit order.</param>
/// <param name="fold">The symmetry the images are made by.</param>
internal sealed class SideNames(IEnumerable<string> stated, List<TeamDef> teams, Fold fold)
{
    private readonly HashSet<string> _taken = new(stated, StringComparer.OrdinalIgnoreCase);

    /// <summary>The name of an image nobody owns, or an empty one for an unnamed piece.</summary>
    public string Neutral(string name, int k)
    {
        if (name.Length == 0) return "";
        var turned = Turned(name, k);
        return _taken.Add(turned) ? turned : Numbered(name, k + 1);
    }

    /// <summary>The name of an image <paramref name="owner"/> has, or an empty one for an unnamed piece.</summary>
    public string Owned(string name, TeamDef owner, int k)
    {
        if (name.Length == 0) return "";
        var turned = Turned(name, k);
        if (_taken.Add(turned)) return turned;
        var fronted = $"{owner.Name} {name}";
        return _taken.Add(fronted) ? fronted : Numbered(fronted, 2);
    }

    /// <summary>The name of a monument's image, which is never empty. The names held are those of its own team.</summary>
    public string Monument(string name, TeamDef owner, int k)
    {
        if (name.Length > 0) return Kept(name, k);
        for (var index = 0; ; index++)
            if (PieceDefaults.MonumentName(owner.Name, index) is var own && _taken.Add(own)) return own;
    }

    /// <summary>The name of an image among its own team's names: turned, and numbered only where the team has it, or an empty one for an unnamed piece.</summary>
    public string Kept(string name, int k)
    {
        if (name.Length == 0) return "";
        var turned = Turned(name, k);
        return _taken.Add(turned) ? turned : Numbered(turned, 2);
    }

    private string Numbered(string name, int number)
    {
        while (!_taken.Add($"{name} {number}")) number++;
        return $"{name} {number}";
    }

    private string Turned(string name, int k)
    {
        var words = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var at = 0; at < teams.Count; at++)
            if (teams[at].Name.Length > 0) words.TryAdd(teams[at].Name, teams[(at + k) % teams.Count].Name);
        foreach (var side in Sides.All) words.TryAdd(side.ToString(), side.Turned(fold.ImageTurn(k)).ToString());
        var pattern = string.Join('|', words.Keys.OrderByDescending(word => word.Length).Select(Regex.Escape));
        return Regex.Replace(name, $@"(?<!\w)({pattern})(?!\w)",
            match => char.IsLower(match.Value[0]) ? words[match.Value].ToLowerInvariant() : words[match.Value], RegexOptions.IgnoreCase);
    }
}
