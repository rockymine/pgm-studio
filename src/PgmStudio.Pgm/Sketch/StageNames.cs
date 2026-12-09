namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// How a stage of the ground's history is named: the word for what laid it and the id of the thing, and where one
/// id lays more than one stage the second and later take their count after it (<c>shape wall #2</c>,
/// <c>fix corners #2</c>), so every stage has a name of its own and a cut can name any of them.
/// </summary>
public static class StageNames
{
    /// <summary>What comes between an id and its count.</summary>
    private const string Count = " #";

    /// <summary><paramref name="names"/> in order, each repeated one taking its count after it.</summary>
    public static List<string> Counted(IEnumerable<string> names)
    {
        var counted = new List<string>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var count = seen[name] = seen.GetValueOrDefault(name) + 1;
            counted.Add(count == 1 ? name : $"{name}{Count}{count}");
        }
        return counted;
    }

    /// <summary>A stage's id: its name after the word for what laid it, without the count a repeat takes.</summary>
    public static string IdOf(string stage)
    {
        var id = stage[(stage.IndexOf(' ') + 1)..];
        var counted = id.LastIndexOf(Count, StringComparison.Ordinal);
        return counted > 0 ? id[..counted] : id;
    }
}
