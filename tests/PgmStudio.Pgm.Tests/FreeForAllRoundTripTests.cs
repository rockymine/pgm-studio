using System.Xml.Linq;
using PgmStudio.Pgm;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// What a map without teams states survives both codecs: its player limits, the rules it shows, the damage it
/// switches off, its time lock and how a spawn picks a place.
/// </summary>
public sealed class FreeForAllRoundTripTests
{
    internal const string Xml = """
        <?xml version="1.0"?>
        <map proto="1.5.0">
          <name>Free Map</name>
          <version>1.0.0</version>
          <objective>Get the most kills</objective>
          <players min="2" max="32" max-overfill="40" colors="true" show-name-tags="false"/>
          <rules>
            <rule>Every hit kills.</rule>
            <rule>Fall damage is off.</rule>
          </rules>
          <spawns safe="true">
            <spawn spread="true">
              <regions>
                <point yaw="-50">1.5,23,1.5</point>
                <point yaw="20">9.5,22,9.5</point>
              </regions>
            </spawn>
            <spawn safe="false">
              <region><rectangle min="0,0" max="8,8"/></region>
            </spawn>
          </spawns>
          <disabledamage>
            <damage>fall</damage>
            <damage ally="true" self="false" enemy="false" other="false">projectile</damage>
          </disabledamage>
          <timelock>off</timelock>
          <itemkeep><item>bow</item></itemkeep>
          <itemremove><item>arrow</item></itemremove>
          <toolrepair><tool>bow</tool></toolrepair>
          <hunger><depletion>off</depletion></hunger>
        </map>
        """;

    private static readonly string[] Tags = ["players", "world", "rules", "spawns", "disabledamage", "timelock", "itemkeep", "itemremove", "toolrepair", "hunger"];

    private static string Stated(MapXml map)
    {
        var root = XDocument.Parse(XmlWriter.ToXml(map)).Root!;
        return string.Join("\n", Tags.SelectMany(tag => root.Elements(tag)).Select(e => e.ToString()));
    }

    [Test]
    public async Task Each_is_read_as_pgm_reads_it()
    {
        var map = MapParser.ParseXmlString(Xml);

        await Assert.That((map.Players!.Min, map.Players.Max, map.Players.MaxOverfill, map.Players.Colors))
            .IsEqualTo(((int?)2, (int?)32, (int?)40, (bool?)true));
        await Assert.That(map.Rules).IsEquivalentTo(["Every hit kills.", "Fall damage is off."]);
        await Assert.That(map.DisabledDamage.Select(damage => (damage.Cause, damage.Ally, damage.Other)))
            .IsEquivalentTo(new[] { ("fall", (bool?)null, (bool?)null), ("projectile", (bool?)true, (bool?)false) });
        await Assert.That(map.Timelock).IsEqualTo("off");
        await Assert.That((map.ItemKeep.Single(), map.ItemRemove.Single(), map.ToolRepair.Single(), map.HungerDepletion))
            .IsEqualTo(("bow", "arrow", "bow", "off"));
        await Assert.That(map.Spawns.Select(spawn => (spawn.Spread, spawn.Safe))).IsEquivalentTo(new[] { (true, true), (false, false) })
            .Because("a block's attribute reaches every spawn under it that states none");
    }

    [Test]
    public async Task A_map_writes_the_same_after_the_xml_codec()
    {
        var first = MapParser.ParseXmlString(Xml);
        var written = XmlWriter.ToXml(first);

        await Assert.That(written).Contains("spread=\"true\"");
        await Assert.That(written).Contains("<timelock>off</timelock>");
        await Assert.That(written).Contains("max-overfill=\"40\"");
        await Assert.That(written).Contains("show-name-tags=\"false\"");
        await Assert.That(written).Contains("<damage>fall</damage>");
        await Assert.That(Stated(MapParser.ParseXmlString(written))).IsEqualTo(Stated(first));
    }

    [Test]
    public async Task A_map_writes_the_same_after_the_json_codec()
    {
        var first = MapParser.ParseXmlString(Xml);

        await Assert.That(Stated(Deserializer.FromDict(Serializer.ToDict(first)))).IsEqualTo(Stated(first));
    }

    [Test]
    public async Task A_time_of_day_and_the_lock_beside_it_are_written_in_the_world()
    {
        var map = MapParser.ParseXmlString("""
            <?xml version="1.0"?>
            <map proto="1.5.0">
              <name>Night Map</name>
              <world><timelock>on</timelock><timeset>18000</timeset></world>
            </map>
            """);
        var root = XDocument.Parse(XmlWriter.ToXml(Deserializer.FromDict(Serializer.ToDict(map)))).Root!;

        await Assert.That(root.Element("world")!.Element("timeset")!.Value).IsEqualTo("18000");
        await Assert.That(root.Element("world")!.Element("timelock")!.Value).IsEqualTo("on");
        await Assert.That(root.Element("timelock")).IsNull();
    }
}
