using System.Reflection;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>The one runner every check is asked through: <see cref="Run"/> finds every static method marked
/// <see cref="CheckAttribute"/> for a station, in the assemblies a check can live in, and asks each one whose
/// parameter the input is. A check is written once, beside the rule it raises, and runs wherever its station is
/// run — the export, the findings read, a board script — with nothing to wire at the caller.</summary>
public static class Checks
{
    /// <summary>The assemblies a check may be written in: the vocabulary, the domain, the codec and generator,
    /// the world, and the export.</summary>
    private static readonly Assembly[] Holders =
    [
        typeof(Finding).Assembly, typeof(ObjectiveRules).Assembly, typeof(MapIntent).Assembly,
        typeof(VoxelWorld).Assembly, typeof(Checks).Assembly,
    ];

    private static readonly Lazy<IReadOnlyList<(CheckStation Station, MethodInfo Method, Type Reads)>> Registered = new(() =>
        [.. Holders.Distinct()
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Select(method => (Method: method, Check: method.GetCustomAttribute<CheckAttribute>()))
            .Where(entry => entry.Check is not null)
            .Select(entry => (entry.Check!.Station, entry.Method, Valid(entry.Method)))]);

    /// <summary>Every check registered at <paramref name="station"/>, by its declaring type and name — what a
    /// test or a read lists to say which checks a station asks.</summary>
    public static IReadOnlyList<string> At(CheckStation station) =>
        [.. Registered.Value.Where(entry => entry.Station == station)
                            .Select(entry => $"{entry.Method.DeclaringType!.Name}.{entry.Method.Name}")];

    /// <summary>Ask every check of <paramref name="station"/> that reads <paramref name="input"/>, and answer
    /// every finding they raise, in the order the checks are found.</summary>
    public static Findings Run(CheckStation station, object input)
    {
        var raised = new List<Finding>();
        foreach (var (at, method, reads) in Registered.Value)
            if (at == station && reads.IsInstanceOfType(input))
                raised.AddRange((IEnumerable<Finding>)method.Invoke(null, [input])!);
        return raised.Count == 0 ? Findings.None : new Findings(raised);
    }

    /// <summary>The type a check reads, refusing a method that is not one: a check takes exactly one parameter
    /// and answers findings.</summary>
    private static Type Valid(MethodInfo method)
    {
        var parameters = method.GetParameters();
        if (parameters.Length != 1 || !typeof(IEnumerable<Finding>).IsAssignableFrom(method.ReturnType))
            throw new InvalidOperationException(
                $"{method.DeclaringType!.Name}.{method.Name} is marked a check but does not take one input and answer findings");
        return parameters[0].ParameterType;
    }
}
