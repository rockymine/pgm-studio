using System.Reflection;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Intent;
using PgmStudio.Pgm;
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
        typeof(Finding).Assembly, typeof(ObjectiveRules).Assembly, typeof(MapIntent).Assembly, typeof(MapParser).Assembly,
        typeof(VoxelWorld).Assembly, typeof(Checks).Assembly,
    ];

    private static readonly Lazy<IReadOnlyList<(CheckStation Station, string Gate, MethodInfo Method, Type Reads)>> Registered = new(() =>
        [.. Holders.Distinct()
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Select(method => (Method: method, Check: method.GetCustomAttribute<CheckAttribute>()))
            .Where(entry => entry.Check is not null)
            .OrderBy(entry => entry.Check!.Order)
            .ThenBy(entry => $"{entry.Method.DeclaringType!.Name}.{entry.Method.Name}", StringComparer.Ordinal)
            .Select(entry => (entry.Check!.Station, entry.Check.Gate ?? entry.Method.Name, entry.Method, Valid(entry.Method)))]);

    /// <summary>Every check registered at <paramref name="station"/>, by its declaring type and name — what a
    /// test or a read lists to say which checks a station asks.</summary>
    public static IReadOnlyList<string> At(CheckStation station) =>
        [.. Registered.Value.Where(entry => entry.Station == station)
                            .Select(entry => $"{entry.Method.DeclaringType!.Name}.{entry.Method.Name}")];

    /// <summary>Ask every check of <paramref name="station"/> that reads <paramref name="input"/>, and answer
    /// every finding they raise, in the checks' order.</summary>
    public static Findings Run(CheckStation station, object input) =>
        new([.. Each(station, input).SelectMany(asked => asked.Findings)]);

    /// <summary>Ask every check of <paramref name="station"/> that reads <paramref name="input"/>, in order, and
    /// answer each one's gate with what it raised: what a caller reads to name the first gate that refuses.</summary>
    public static IReadOnlyList<(string Gate, Findings Findings)> Each(CheckStation station, object input) =>
        [.. Registered.Value
            .Where(entry => entry.Station == station && entry.Reads.IsInstanceOfType(input))
            .Select(entry => (entry.Gate, new Findings((IEnumerable<Finding>)entry.Method.Invoke(null, [input])!)))];

    /// <summary>The first gate among <paramref name="asked"/> that refuses, with what it refused, or null where
    /// none does: the gate a refusal is named by.</summary>
    public static (string Gate, IReadOnlyList<Finding> Refusals)? FirstRefusing(IReadOnlyList<(string Gate, Findings Findings)> asked) =>
        asked.FirstOrDefault(entry => entry.Findings.Refuses) is { Gate: { } gate } refusing
            ? (gate, [.. refusing.Findings.Refusals])
            : null;

    /// <summary>Every station a check is registered at, and the gates each names, in the checks' order.</summary>
    public static IReadOnlyList<(CheckStation Station, IReadOnlyList<string> Gates)> Gates() =>
        [.. Registered.Value.GroupBy(entry => entry.Station)
            .OrderBy(group => group.Key)
            .Select(group => (group.Key, (IReadOnlyList<string>)[.. group.Select(entry => entry.Gate).Distinct()]))];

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
