using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

/// <summary>What PGM refuses in a finished <c>map.xml</c>: one map it loads, and that map with one part of it changed.</summary>
public sealed class LoadCheckTests
{
    private const string Loads = """
        <map proto="1.5.1">
            <name>m</name><version>1.0.0</version><objective>o</objective><phase>staging</phase>
            <authors><author uuid="0d05f1a5-0005-4005-8005-000000000001"/></authors>
            <teams><team id="red" color="dark red" max="8">Red</team><team id="blue" color="blue" max="8">Blue</team></teams>
            <kits><kit id="tools"><item slot="0" material="stone sword"/><item material="wood"/><item material="glass"/></kit></kits>
            <spawns><default region="stand"/><spawn team="red" kit="tools" region="stand"/></spawns>
            <wools><wool team="red" color="light blue" location="1,2,3" monument="stand"/></wools>
            <modes><mode id="gold" after="5m" material="gold block"/></modes>
            <destroyables><destroyable id="obelisk" name="Obelisk" owner="blue" materials="obsidian" modes="gold" region="wool-box"/></destroyables>
            <cores><core id="heart" team="blue" region="wool-box"/></cores>
            <king><hills><hill id="top" capture-region="field" capture-time="10s" capture-rule="lead" owner-display-region="wool-box"/></hills></king>
            <flags>
                <post id="home" respawn-time="5s">1,2,3</post>
                <flag id="banner" color="red" owner="blue" post="home"><net region="field"/></flag>
            </flags>
            <score><limit>5</limit><box region="field" filter="only-red"/></score>
            <time>15m</time>
            <filters>
                <team id="red">red</team>
                <not id="only-red"><team>blue</team></not>
                <pulse id="blink" duration="1s" period="2s"><always/></pulse>
                <blocks id="clear" region="wool-box"><material>air</material></blocks>
            </filters>
            <regions>
                <point id="stand">0,10,0</point>
                <cuboid id="wool-box" min="0,0,0" max="4,4,4"/>
                <rectangle id="field" min="-oo,-9" max="9,9"/>
                <complement id="rest"><region id="wool-box"/><region id="stand"/></complement>
                <mirror id="far" region="wool-box" origin="0,0,0" normal="1,0,0"/>
                <apply enter="only-red" block="deny(red)" region="field" kit="tools"/>
            </regions>
        </map>
        """;

    private static Findings Of(string xml) => LoadCheck.Of(new FinishedMap(xml));

    [Test]
    public async Task A_map_PGM_loads_raises_nothing() =>
        await Assert.That(Of(Loads).Select(finding => finding.Message)).IsEmpty();

    [Test]
    // a field that is missing
    [Arguments(" max=\"8\">Red", ">Red", LoadRules.MissingPart, "the team 'red' has no `max`")]
    [Arguments(" region=\"wool-box\"/></destroyables>", "/></destroyables>", LoadRules.MissingPart, "the destroyable 'obelisk' has no `region`")]
    [Arguments(" capture-region=\"field\"", "", LoadRules.MissingPart, "the hill 'top' has no `capture-region`")]
    [Arguments("<default region=\"stand\"/>", "", LoadRules.MissingPart, "the map has no spawn for observers")]
    [Arguments("kit=\"tools\" region=\"stand\"", "kit=\"tools\"", LoadRules.MissingPart, "the spawn in the spawns has no `region`")]
    [Arguments(" material=\"gold block\"", "", LoadRules.MissingPart, "the mode 'gold' has no `material`")]
    [Arguments("<version>1.0.0</version>", "<version></version>", LoadRules.MissingPart, "the version has no text")]
    // a text PGM cannot read
    [Arguments("color=\"dark red\"", "color=\"crimson\"", LoadRules.UnreadableValue, "the team 'red' has the `color` 'crimson'")]
    [Arguments("color=\"light blue\"", "color=\"aqua\"", LoadRules.UnreadableValue, "the aqua wool of team 'red' has the `color` 'aqua'")]
    [Arguments("after=\"5m\"", "after=\"5 minutes\"", LoadRules.UnreadableValue, "the mode 'gold' has the `after` '5 minutes'")]
    [Arguments("capture-rule=\"lead\"", "capture-rule=\"most\"", LoadRules.UnreadableValue, "the hill 'top' has the `capture-rule` 'most'")]
    [Arguments("000000000001", "000000000hk4", LoadRules.UnreadableValue, "the author in the authors has the `uuid`")]
    [Arguments("period=\"2s\"", "period=\"1s\"", LoadRules.UnreadableValue, "the pulse 'blink' is on for 1s of every 1s")]
    [Arguments("normal=\"1,0,0\"", "normal=\"0,0,0\"", LoadRules.UnreadableValue, "the mirror 'far' has a `normal` of length 0")]
    // a name nothing defines
    [Arguments("<wool team=\"red\"", "<wool team=\"green\"", EditRules.UnresolvedReference, "the light blue wool of team 'green' names the team 'green'")]
    [Arguments("spawn team=\"red\" kit=\"tools\"", "spawn team=\"red\" kit=\"gear\"", EditRules.UnresolvedReference, "names the kit 'gear'")]
    [Arguments("modes=\"gold\"", "modes=\"gold iron\"", EditRules.UnresolvedReference, "the destroyable 'obelisk' names the mode 'iron'")]
    [Arguments("post=\"home\"", "post=\"away\"", EditRules.UnresolvedReference, "the flag 'banner' names the post 'away'")]
    [Arguments("enter=\"only-red\"", "enter=\"only-green\"", EditRules.UnresolvedReference, "names the filter 'only-green'")]
    [Arguments("monument=\"stand\"", "monument=\"shelf\"", EditRules.UnresolvedReference, "names the region 'shelf'")]
    // a region that does not serve its use
    [Arguments("<core id=\"heart\" team=\"blue\" region=\"wool-box\"", "<core id=\"heart\" team=\"blue\" region=\"field\"", LoadRules.UnusableRegion, "the core 'heart' has a `region` without an end on every side")]
    [Arguments("max=\"4,4,4\"", "max=\"4,oo,4\"", LoadRules.UnusableRegion, "the blocks 'clear' has a `region` without an end on every side")]
    [Arguments("kit=\"tools\" region=\"stand\"", "kit=\"tools\" region=\"field\"", LoadRules.UnusableRegion, "has a rectangle as its region, which PGM cannot pick a point in")]
    // settings and ids that exclude each other
    [Arguments("modes=\"gold\"", "modes=\"gold\" mode-changes=\"true\"", LoadRules.ExcludingParts, "the destroyable 'obelisk' has both `mode-changes` and `modes`")]
    [Arguments("respawn-time=\"5s\"", "respawn-time=\"5s\" respawn-speed=\"2\"", LoadRules.ExcludingParts, "the post 'home' has both `respawn-time` and `respawn-speed`")]
    [Arguments("<item material=\"wood\"/>", "<item slot=\"0\" material=\"wood\"/>", LoadRules.ExcludingParts, "the kit 'tools' has 2 items in slot 0")]
    [Arguments("id=\"obelisk\"", "id=\"wool-box\"", LoadRules.SharedId, "the destroyable 'wool-box' has the id of another part of the map, a cuboid")]
    [Arguments("<region id=\"stand\"/></complement>", "</complement>", EditRules.Inapplicable, "the complement 'rest' has 1 region")]
    [Arguments("<not id=\"only-red\"><team>blue</team></not>", "<not id=\"only-red\"/>", EditRules.Inapplicable, "the not 'only-red' has 0 filters in it and takes 1")]
    public async Task One_changed_part_is_refused_with_its_element(string part, string changed, string rule, string says)
    {
        await Assert.That(Loads.Split(part).Length).IsEqualTo(2);

        var found = Of(Loads.Replace(part, changed)).Where(finding => finding.Rule == rule).ToList();

        await Assert.That(found.Any(finding => finding.Refuses && finding.Message.Contains(says))).IsTrue()
            .Because(string.Join(" | ", found.Select(finding => finding.Message)));
    }

    [Test]
    public async Task Two_monuments_of_one_team_for_one_colour_are_refused_and_four_teams_are_not()
    {
        const string wool = "<wool team=\"red\" color=\"light blue\" location=\"1,2,3\" monument=\"stand\"/>";
        const string blue = "<team id=\"blue\" color=\"blue\" max=\"8\">Blue</team>";

        await Assert.That(Of(Loads.Replace(wool, wool + wool)).Select(finding => finding.Rule)).IsEquivalentTo([ObjectiveRules.OneMonumentPerTeam]);
        await Assert.That(Of(Loads.Replace(blue, blue + blue.Replace("blue", "green") + blue.Replace("blue", "yellow")))).IsEmpty();
    }

    [Test]
    public async Task A_map_with_an_include_is_not_asked_for_what_the_include_may_define()
    {
        var map = Loads.Replace("<default region=\"stand\"/>", "").Replace("kit=\"tools\"", "kit=\"gear\"");

        await Assert.That(Of(map)).IsNotEmpty();
        await Assert.That(Of(map.Replace("<kits>", "<include id=\"gear\"/><kits>"))).IsEmpty();
    }

    [Test]
    public async Task Every_row_refuses_under_a_rule_that_stops_the_load()
    {
        var stops = RuleCatalog.Read([typeof(LoadRules).Assembly, typeof(ObjectiveRules).Assembly])
            .Where(rule => rule.Stops == RuleStop.Load).Select(rule => rule.Rule).ToHashSet();

        await Assert.That(LoadTable.Rows.Where(row => row.Verdict != Severity.Refusal || !stops.Contains(row.Rule))).IsEmpty();
    }
}
