using PgmStudio.Build.Masks;
using System.Reflection;
using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// A field that takes one of a closed set of words publishes them.
///
/// <para><c>PgmStudio.Vocabulary</c> exists because three parties have to spell a <c>map.stage</c>, a
/// <c>style.kind</c>, a room part or a roof form identically, and the words are
/// <c>const string</c>s rather than a C# enum because the party writing one furthest down cannot see
/// <c>Contracts</c>. So nothing in the compiler carries the tie to the wire: a <c>[WordSet]</c> forgotten on
/// a new field leaves it a bare <c>string</c> in the document, which is what every one of them was, and no
/// build breaks. This reads the generated document and holds each marked field to the words its declaring
/// class publishes — and, from the other side, asserts the marks are there at all.</para>
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class WordSetSchemaTests
{
    /// <summary>The word sets the wire carries: <c>MapProgress</c>, the nine in <c>TerrainVocabulary</c>,
    /// <c>EditZone</c>, <c>WoolColors</c>, the world-export sets, <c>SizeBands</c>, a control point's shapes and
    /// capture modes, the kinds of ground artefact and the kinds of field fault. A set added to that project and never marked on a field
    /// is a set the document says nothing about, so it is named here rather than counted.</summary>
    private static readonly Type[] Sets =
    [
        typeof(MapProgress), typeof(MaterialKind),
        typeof(EditZone),
        typeof(WoolColors), typeof(TreeForms), typeof(TreeSpeciesNames),
        typeof(BoulderForms), typeof(BiomeKinds), typeof(PieceParts), typeof(EdgeWords),
        typeof(SizeBands), typeof(AccessModes), typeof(StudioRoles),
        typeof(NoteStatuses), typeof(NoteAnchors), typeof(DocumentNames), typeof(SymmetryModes),
        typeof(RuleLevels), typeof(RuleLevelSources), typeof(FlagCarriers), typeof(PieceKinds), typeof(PieceSettings), typeof(OutlineKinds), typeof(PlaceKinds), typeof(PlaceVerdicts),
        typeof(ControlPointShapes), typeof(CaptureModes), typeof(HouseFootprints), typeof(ArtefactKinds),
        typeof(FieldFaults), typeof(CauseDeeds), typeof(CriteriaGroups), typeof(BuildStages),
        typeof(Verdicts), typeof(LineEndWords), typeof(RuleMoments), typeof(RuleQuestions), typeof(GlossaryGroups), typeof(NameMarks),
    ];

    /// <summary>The fields marked today. Nothing in the compiler can say a field <em>ought</em> to be
    /// marked — an unmarked <c>string</c> is what every one of these was, and is indistinguishable from a
    /// field that genuinely takes free text — so the count is what holds a mark to being kept: a mark
    /// dropped fails here.
    ///
    /// <para>It is a count of <b>declarations</b>, not of published fields. A record that inherits its
    /// fields carries the mark once, on the base, and publishes it through <c>allOf</c> — so consolidating
    /// two records into one lowers this while the wire gains nothing and loses nothing. Lower it only for
    /// that reason, and never because a mark went missing.</para></summary>
    private const int Published = 43;

    [Test]
    public async Task A_placed_piece_publishes_the_turns_it_takes()
    {
        var schemas = (await DocumentAsync()).GetProperty("components").GetProperty("schemas");
        foreach (var piece in typeof(IPointPlacement).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && type.IsAssignableTo(typeof(IPointPlacement))))
        {
            if (!schemas.TryGetProperty(piece.Name, out var schema)) continue;
            var own = TurnOwner(schemas, schema) ?? throw new InvalidOperationException($"{piece.Name} publishes no turn");
            await Assert.That(own.GetProperty("turn").GetProperty("enum").EnumerateArray().Select(turn => turn.GetInt32()))
                .IsEquivalentTo(IPointPlacement.Turns).Because(piece.Name);
        }
    }

    /// <summary>The properties that hold <c>turn</c>: the schema's own, or those of a schema it is built from.</summary>
    private static JsonElement? TurnOwner(JsonElement schemas, JsonElement schema)
    {
        if (schema.TryGetProperty("properties", out var direct) && direct.TryGetProperty("turn", out _)) return direct;
        if (!schema.TryGetProperty("allOf", out var parts)) return null;
        foreach (var part in parts.EnumerateArray())
        {
            var whole = part.TryGetProperty("$ref", out var named) ? schemas.GetProperty(named.GetString()!.Split('/')[^1]) : part;
            if (TurnOwner(schemas, whole) is { } found) return found;
        }
        return null;
    }

    [Test]
    public async Task A_paint_mask_publishes_no_closed_list_of_parts()
    {
        var schemas = (await DocumentAsync()).GetProperty("components").GetProperty("schemas");
        var parts = schemas.GetProperty(nameof(MaskJson)).GetProperty("properties").GetProperty("parts");

        await Assert.That(parts.GetProperty("items").TryGetProperty("enum", out _)).IsFalse();
    }

    /// <summary>Every marked field publishes exactly the words its class declares, in that order — so a word
    /// added to a set reaches the document with no second edit, and one removed cannot linger there.</summary>
    [Test]
    public async Task A_marked_field_publishes_the_words_its_set_declares()
    {
        var schemas = (await DocumentAsync()).GetProperty("components").GetProperty("schemas");

        var checkedFields = 0;
        foreach (var record in Records())
            foreach (var property in record.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (Declared(property) is not { } declared) continue;
                if (!schemas.TryGetProperty(record.Name, out var schema)) continue;
                // A record that inherits its fields publishes only its own; the marked ones are checked on
                // the base that declares them, which is where the attribute is.
                if (!schema.TryGetProperty("properties", out var properties)) continue;
                if (!properties.TryGetProperty(Wire(property), out var field)) continue;

                // A list of words publishes them on its items, which is where each word stands.
                var holder = field.TryGetProperty("items", out var items) ? items : field;
                var published = holder.TryGetProperty("enum", out var words)
                    ? words.EnumerateArray().Select(word => word.GetString()!).ToList()
                    : [];
                await Assert.That(published).IsEquivalentTo(declared.Words)
                    .Because($"{record.Name}.{Wire(property)} takes {declared.Declaring.Name}.{declared.Set}");
                checkedFields++;
            }

        await Assert.That(checkedFields).IsGreaterThanOrEqualTo(Published)
            .Because($"{checkedFields} field(s) publish a word set, and {Published} did");
    }

    /// <summary>And every set reaches the wire. A word set nothing marks is one the document is silent about
    /// — the state all ten were in — and counting marked fields alone would never say so.</summary>
    [Test]
    public async Task Every_word_set_is_published_by_something()
    {
        var marked = Records()
            .SelectMany(record => record.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Select(Declared)
            .OfType<WordSetAttribute>()
            .Select(declared => declared.Declaring)
            .ToHashSet();

        await Assert.That(Sets.Where(set => !marked.Contains(set)).Select(set => set.Name)).IsEmpty();
        await Assert.That(marked.Where(set => !Sets.Contains(set)).Select(set => set.Name)).IsEmpty();
        await Assert.That(Sets.Where(set => Words.Of(set).Count == 0).Select(set => set.Name)).IsEmpty();
    }

    private static IEnumerable<Type> Records() =>
        typeof(PgmStudio.Contracts.MapSummary).Assembly.GetTypes()
            .Concat(typeof(PgmStudio.Vocabulary.Place).Assembly.GetTypes()).Where(type => type.IsClass);

    private static WordSetAttribute? Declared(PropertyInfo property) =>
        property.GetCustomAttribute<WordSetAttribute>()
        ?? property.DeclaringType?.GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .FirstOrDefault(parameter => parameter.Name == property.Name)
            ?.GetCustomAttribute<WordSetAttribute>();

    private static string Wire(PropertyInfo property) =>
        property.GetCustomAttribute<System.Text.Json.Serialization.JsonPropertyNameAttribute>()?.Name
        ?? char.ToLowerInvariant(property.Name[0]) + property.Name[1..];

    private static async Task<JsonElement> DocumentAsync()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        return JsonDocument.Parse(await client.GetStringAsync("/api/openapi/v1.json")).RootElement.Clone();
    }
}
