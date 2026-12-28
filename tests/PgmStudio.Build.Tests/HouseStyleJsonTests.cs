using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The form of a house as the JSON a map holds: it reads back as it was written, whatever the order of its keys.
/// </summary>
public sealed class HouseStyleJsonTests
{
    /// <summary>The round trip is only as good as the equality it is asserted with, and
    /// <see cref="HouseStyle.Equals(HouseStyle)"/> is written out by hand — a member added to the style and
    /// not to it would drop out of every comparison in this file without failing one of them. So the members
    /// are named here too: adding one fails this test, which is the reminder to go and add it there.</summary>
    [Test]
    public async Task The_style_has_no_member_the_hand_written_equality_forgot()
    {
        var members = typeof(HouseStyle)
            .GetProperties()
            .Where(property => property.SetMethod is not null)
            .Select(property => property.Name)
            .Order()
            .ToList();

        await Assert.That(members).IsEquivalentTo(new[]
        {
            "Beams", "Doorway", "Foundation", "Front", "Porch", "Roof", "Storeys",
        }.Order().ToList());
    }

    [Test]
    public async Task A_shipped_style_round_trips_through_its_json()
    {
        foreach (var style in (HouseStyle[])[HouseStyle.Wool, HouseStyle.Spawn])
        {
            var json = HouseStyleJson.Serialize(style);
            var back = HouseStyleJson.Deserialize(json);

            await Assert.That(back).IsEqualTo(style);
            // And it is stable: a re-serialize is the same text, so a save cannot churn a map's layout.
            await Assert.That(HouseStyleJson.Serialize(back)).IsEqualTo(json);
        }
    }

    [Test]
    public async Task The_knobs_read_as_names_rather_than_numbers()
    {
        // A snapshot lives inside a map's layout, where it is read and diffed by people. An ordinal would say
        // nothing about which door a room has.
        var json = HouseStyleJson.Serialize(HouseStyle.Wool with
        {
            Doorway = HouseStyle.Wool.Doorway with { Door = DoorMaterial.Web },
            Roof = HouseStyle.Wool.Roof with { Overhang = 1, Hole = false },
        });

        await Assert.That(json).Contains("\"overhang\":1");
        await Assert.That(json).Contains("\"door\":\"web\"");
        await Assert.That(json).Contains("\"hole\":false");
        // And the derived height is not stored — it is the extents added up.
        await Assert.That(json).DoesNotContain("topLayer");
    }

    [Test]
    public async Task A_style_built_twice_is_the_same_style_collections_included()
    {
        await Assert.That(Stacked()).IsEqualTo(Stacked());
        await Assert.That(Stacked().GetHashCode()).IsEqualTo(Stacked().GetHashCode());
        await Assert.That(HouseStyleJson.Deserialize(HouseStyleJson.Serialize(Stacked()))).IsEqualTo(Stacked());
        await Assert.That(Stacked() with { Storeys = [new Storey { Clear = 3 }] }).IsNotEqualTo(Stacked());

        static HouseStyle Stacked() => new() { Storeys = [new Storey { Clear = 3, Bays = 4 }, new Storey { Clear = 4, Open = new OpenCourses(1, 2) }] };
    }

    [Test]
    [Arguments("""{"storeys":[]}""", "storeys")]
    [Arguments("""{"storeys":[null]}""", "storeys[0]")]
    public async Task A_part_the_form_cannot_hold_is_named(string stated, string field)
    {
        string? named = null;
        try { HouseStyleJson.Deserialize(stated); }
        catch (DocumentFault fault) { named = fault.Field; }

        await Assert.That(named).IsEqualTo(field);
    }

    [Test]
    public async Task A_field_the_form_does_not_have_is_named_unread()
    {
        HouseStyleJson.Deserialize("""{"storeys":[{"clear":3}],"wall":{"extent":5}}""", out var unread);

        await Assert.That(unread).IsEquivalentTo(["wall"]);
    }

    [Test]
    public async Task An_absent_or_unreadable_snapshot_falls_back_rather_than_throwing()
    {
        // The snapshot is a hand-editable leaf inside a map's layout. A malformed one should cost that map its
        // chosen shell, not its export.
        await Assert.That(HouseStyleJson.DeserializeOr(null, HouseStyle.Spawn)).IsEqualTo(HouseStyle.Spawn);
        await Assert.That(HouseStyleJson.DeserializeOr("", HouseStyle.Spawn)).IsEqualTo(HouseStyle.Spawn);
        await Assert.That(HouseStyleJson.DeserializeOr("{ not json", HouseStyle.Wool)).IsEqualTo(HouseStyle.Wool);
    }

    [Test]
    public async Task A_style_reads_the_same_however_its_keys_are_ordered()
    {
        // A style is a hand-editable document, and key order carries no meaning in JSON — so a formatter, a
        // re-serializer or anything else that reorders one must not change the building it stamps.
        var written = HouseStyleJson.Serialize(HouseStyle.Wool);
        var reordered = Sorted(System.Text.Json.Nodes.JsonNode.Parse(written)!).ToJsonString();

        await Assert.That(reordered).IsNotEqualTo(written);
        await Assert.That(HouseStyleJson.Serialize(HouseStyleJson.Deserialize(reordered))).IsEqualTo(written);
    }

    /// <summary>The same document with every object's keys in alphabetical order — what any tool that
    /// round-trips JSON through a sorted map produces.</summary>
    private static System.Text.Json.Nodes.JsonNode Sorted(System.Text.Json.Nodes.JsonNode node)
    {
        switch (node)
        {
            case System.Text.Json.Nodes.JsonObject obj:
                var sorted = new System.Text.Json.Nodes.JsonObject();
                foreach (var pair in obj.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                    sorted[pair.Key] = pair.Value is null ? null : Sorted(pair.Value.DeepClone());
                return sorted;
            case System.Text.Json.Nodes.JsonArray array:
                var items = new System.Text.Json.Nodes.JsonArray();
                foreach (var item in array)
                    items.Add(item is null ? null : Sorted(item.DeepClone()));
                return items;
            default:
                return node.DeepClone();
        }
    }
}
