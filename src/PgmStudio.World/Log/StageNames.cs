using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>How a step of the build history is named: a word, an id, and a count where the id repeats (<c>shape wall #2</c>).</summary>
public static class StageNames
{
    private const string Count = " #";

    /// <summary>The word a standing shape's step is named with.</summary>
    public const string Shape = PieceKinds.Shape;
    /// <summary>The word a modifier's step is named with.</summary>
    public const string Modifier = PieceKinds.Modifier;
    /// <summary>The word a fix's step is named with.</summary>
    public const string Fix = PieceKinds.Fix;
    /// <summary>The word a carve's step is named with.</summary>
    public const string Carve = PieceKinds.Carve;
    /// <summary>The word an enclosure part's step is named with.</summary>
    public const string Enclose = "enclose";

    /// <summary>A stage's name: the word for what laid it, then the id of the thing.</summary>
    public static string Of(string word, string id) => $"{word} {id}";

    /// <summary>Whether <paramref name="stage"/> was laid by what <paramref name="word"/> names.</summary>
    public static bool Is(string stage, string word) =>
        stage.Length > word.Length && stage[word.Length] == ' ' && stage.StartsWith(word, StringComparison.Ordinal);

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

    /// <summary>What laid a ground step: the shape its enclosure is, or the shape, modifier, fix or carve its name holds.</summary>
    public static PieceId MakerOf(BuildStep step)
    {
        if (step.Thing is { } thing) return new PieceId(PieceKinds.Shape, thing, 0);
        foreach (var word in (string[])[Shape, Modifier, Fix, Carve])
            if (Is(step.Stage, word)) return new PieceId(word, IdOf(step.Stage), 0);
        return new PieceId(step.Kind, step.Stage, 0);
    }

    /// <summary>A stage's id: its name after the word for what laid it, without the count a repeat takes.</summary>
    public static string IdOf(string stage)
    {
        var id = stage[(stage.IndexOf(' ') + 1)..];
        var counted = id.LastIndexOf(Count, StringComparison.Ordinal);
        return counted > 0 ? id[..counted] : id;
    }
}
