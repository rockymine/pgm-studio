using PgmStudio.Build.Reading;
using PgmStudio.Build.Dressing;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>Credits the builder of each stated recipe in the world as a contributor, once a person.</summary>
public static class BuilderCredits
{
    /// <summary>What the builder of a copied tree is credited with.</summary>
    public const string TreeContribution = "Original builder of the copied trees";

    /// <summary>What the builder of any other stated recipe is credited with.</summary>
    public const string ObjectContribution = "Original builder of the objects";

    /// <summary>The most builders one export resolves to accounts. A map's recipes can name anyone and its
    /// export is open to anyone, so the lookups one request can set off are bounded; a builder past the bound
    /// is credited by name.</summary>
    public const int MaxResolved = 4;

    /// <summary>The builders to resolve to accounts, placed or not, at most <see cref="MaxResolved"/>.</summary>
    public static IReadOnlyList<string> Named(string layoutJson) =>
    [
        .. DressingScope.DocOf(layoutJson).Styles.Values
            .OfType<RecipeStyle>()
            .Select(recipe => recipe.Builder?.Trim() ?? "")
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxResolved),
    ];

    /// <summary>Adds each builder to the document's contributors, one of both kinds for the trees.</summary>
    /// <param name="doc">The map document.</param>
    /// <param name="treeBuilders">Who built the copied trees that stand.</param>
    /// <param name="objectBuilders">Who built every other stated recipe that stands.</param>
    /// <param name="accounts">The accounts by the name stated.</param>
    public static void Apply(
        Dict doc, IReadOnlyList<string> treeBuilders, IReadOnlyList<string> objectBuilders,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null)
    {
        var people = doc.GetValueOrDefault("authors") is IEnumerable<object?> stated ? stated.ToList() : [];
        var credited = people.OfType<Dict>().ToList();

        void Credit(string name, string contribution)
        {
            var (uuid, shown) = accounts is not null && Account(accounts, name) is { } account ? account : ("", name);
            if (credited.Any(person => Same(person, "uuid", uuid) || Same(person, "name", shown) || Same(person, "name", name)))
                return;
            var entry = new Dict { ["uuid"] = uuid, ["name"] = shown, ["role"] = "contributor", ["contribution"] = contribution };
            people.Add(entry);
            credited.Add(entry);
        }

        foreach (var builder in treeBuilders) Credit(builder, TreeContribution);
        foreach (var builder in objectBuilders) Credit(builder, ObjectContribution);
        doc["authors"] = people;
    }

    private static (string Uuid, string Name)? Account(IReadOnlyDictionary<string, (string Uuid, string Name)> accounts, string name)
        => accounts.FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)) is
           { Key: not null, Value: var account } ? account : null;

    private static bool Same(Dict person, string field, string value)
        => value.Length > 0 && person.GetValueOrDefault(field) is string held
           && string.Equals(held.Trim(), value, StringComparison.OrdinalIgnoreCase);
}
