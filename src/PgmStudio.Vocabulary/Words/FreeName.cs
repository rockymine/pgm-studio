namespace PgmStudio.Vocabulary;

/// <summary>A name nothing else in its list holds yet.</summary>
public static class FreeName
{
    /// <summary>The name itself where it is free, else the name with the first free count from 2 after it.</summary>
    public static string For(string name, ISet<string> taken)
    {
        if (!taken.Contains(name)) return name;
        for (var count = 2; ; count++)
            if (!taken.Contains($"{name}-{count}")) return $"{name}-{count}";
    }
}
