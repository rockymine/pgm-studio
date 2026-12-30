using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests;

/// <summary>Which columns each kind of region covers, over the columns from -8 to 11 on both axes.</summary>
public sealed class RegionFootprintTests
{
    private static readonly ColumnRect Over = new(-8, -8, 12, 12);

    private static Columns? Of(string region, string id = "asked")
    {
        var doc = Serializer.ToDict(MapParser.ParseXmlString($"""
            <?xml version="1.0"?>
            <map proto="1.4.0">
              <name>b</name><version>1</version><objective>o</objective>
              <regions>{region}</regions>
            </map>
            """));
        return RegionFootprint.Of(id, (Dictionary<string, object?>)doc["regions"]!, Over);
    }

    private static Columns Rect(int minX, int minZ, int maxX, int maxZ) => Columns.Of(new ColumnRect(minX, minZ, maxX, maxZ));

    [Test]
    public async Task A_rectangle_ends_at_the_block_before_its_max() =>
        await Assert.That(Of("""<rectangle id="asked" min="0,1" max="4,3"/>""")).IsEqualTo(Rect(0, 1, 4, 3));

    [Test]
    public async Task An_edge_through_a_block_centre_holds_the_block() =>
        await Assert.That(Of("""<cuboid id="asked" min="0.5,0,0.5" max="3.5,9,3.5"/>""")).IsEqualTo(Rect(0, 0, 4, 4));

    [Test]
    public async Task An_unbounded_side_runs_on() =>
        await Assert.That(Of("""<rectangle id="asked" min="-oo,0" max="4,2"/>""")).IsEqualTo(Rect(-8, 0, 4, 2));

    [Test]
    public async Task A_circle_holds_a_centre_on_its_rim_and_a_cylinder_does_not()
    {
        // The centre of column 3, 0 lies three blocks from the middle.
        var circle = Of("""<circle id="asked" center="0.5,0.5" radius="3"/>""");
        var cylinder = Of("""<cylinder id="asked" base="0.5,0,0.5" radius="3" height="4"/>""");
        await Assert.That(circle!.Contains(3, 0)).IsTrue();
        await Assert.That(cylinder!.Contains(3, 0)).IsFalse();
        await Assert.That(cylinder.Contains(2, 0)).IsTrue();
    }

    [Test]
    public async Task A_block_is_the_column_its_position_stands_in() =>
        await Assert.That(Of("""<block id="asked">2.5,0,-1</block>""")).IsEqualTo(Rect(2, -1, 3, 0));

    [Test]
    public async Task A_complement_is_its_first_region_without_the_rest() =>
        await Assert.That(Of("""
            <complement id="asked"><rectangle min="0,0" max="4,4"/><rectangle min="0,0" max="4,2"/></complement>
            """)).IsEqualTo(Rect(0, 2, 4, 4));

    [Test]
    public async Task An_intersection_is_what_every_region_holds_and_a_height_limits_no_column()
    {
        const string both = """<rectangle min="0,0" max="4,4"/><rectangle min="2,2" max="8,8"/>""";
        await Assert.That(Of($"""<intersect id="asked">{both}</intersect>""")).IsEqualTo(Rect(2, 2, 4, 4));
        await Assert.That(Of($"""<intersect id="asked"><below y="7"/>{both}</intersect>""")).IsEqualTo(Rect(2, 2, 4, 4));
    }

    [Test]
    public async Task A_negative_is_every_column_its_regions_leave_out() =>
        await Assert.That(Of("""<negative id="asked"><rectangle min="0,0" max="4,4"/></negative>"""))
            .IsEqualTo(Columns.Of(Over).Except(Rect(0, 0, 4, 4)));

    [Test]
    public async Task A_mirrored_and_a_moved_region_lie_where_the_transform_puts_them()
    {
        const string source = """<rectangle id="source" min="1,1" max="4,3"/>""";
        await Assert.That(Of(source + """<mirror id="asked" region="source" origin="0,0,0" normal="1,0,0"/>""")).IsEqualTo(Rect(-4, 1, -1, 3));
        await Assert.That(Of(source + """<translate id="asked" region="source" offset="5,0,-2"/>""")).IsEqualTo(Rect(6, -1, 9, 1));
    }

    [Test]
    public async Task A_turned_mirror_rounds_a_centre_on_its_sources_edge_as_PGM_does()
    {
        var turned = Of("""<rectangle id="source" min="1,4.5" max="5,9"/><mirror id="asked" region="source" origin="0.5,0,0.5" normal="1,0,1"/>""")!;
        await Assert.That(turned.Contains(-5, -2)).IsTrue();
        await Assert.That(turned.Contains(-4, -2)).IsFalse();
        await Assert.That(turned.Contains(-4, -1)).IsFalse();
        await Assert.That(Of("""<point id="source">2.5,1,4.5</point><mirror id="asked" region="source" origin="0.5,0,0.5" normal="1,0,1"/>"""))
            .IsEqualTo(Rect(-4, -2, -3, -1));
    }

    [Test]
    public async Task A_half_holds_the_side_its_normal_points_to_and_its_plane()
    {
        await Assert.That(Of("""<half id="asked" origin="2.5,0,0" normal="1,0,0"/>""")).IsEqualTo(Rect(2, -8, 12, 12));
        await Assert.That(Of("""<above id="asked" x="2" z="3"/>""")).IsEqualTo(Rect(2, 3, 12, 12));
        await Assert.That(Of("""<below id="asked" z="3"/>""")).IsEqualTo(Rect(-8, -8, 12, 3));
    }

    [Test]
    public async Task The_built_in_regions_need_no_definition()
    {
        await Assert.That(Of("", "everywhere")).IsEqualTo(Columns.Of(Over));
        await Assert.That(Of("", "nowhere")).IsEqualTo(Columns.Empty);
    }

    private static IRegionReader Reader(string region) => RegionFootprint.ReaderOf(Serializer.ToDict(MapParser.ParseXmlString($"""
        <?xml version="1.0"?>
        <map proto="1.4.0">
          <name>b</name><version>1</version><objective>o</objective>
          <regions>{region}</regions>
        </map>
        """)));

    [Test]
    [Arguments("""<rectangle id="asked" min="-7,-3" max="-4,2"/>""", -6, -1)]
    [Arguments("""<cylinder id="asked" base="-4.5,8,0.5" radius="2" height="3"/>""", -5, 0)]
    [Arguments("""<point id="asked">-5.5,9,2.5</point>""", -6, 2)]
    [Arguments("""<block id="asked">-6,9,2</block>""", -6, 2)]
    public async Task The_middle_of_a_region_is_the_block_that_holds_it(string region, int x, int z) =>
        await Assert.That(Reader(region).Middle("asked", Over)).IsEqualTo(new Column(x, z));

    [Test]
    public async Task The_middle_of_a_horseshoe_lies_on_the_horseshoe()
    {
        var reader = Reader("""
            <complement id="asked"><rectangle min="0,0" max="9,9"/><rectangle min="3,0" max="6,7"/></complement>
            """);
        var middle = reader.Middle("asked", Over)!.Value;
        await Assert.That(reader.Covered("asked", Over)!.Contains(middle)).IsTrue();
    }

    [Test]
    public async Task A_region_without_an_end_has_its_middle_in_the_columns_asked()
    {
        var reader = Reader("""<negative id="asked"><rectangle min="0,0" max="1,1"/></negative>""");
        await Assert.That(reader.Middle("asked", new ColumnRect(4, 4, 7, 7))).IsEqualTo(new Column(5, 5));
        await Assert.That(reader.Middle("missing", Over)).IsNull();
    }

    [Test]
    public async Task Heights_and_the_lowest_course_follow_a_region_through_its_transforms()
    {
        var reader = Reader("""
            <cuboid id="low" min="0,4,0" max="3,8,3"/>
            <cuboid id="high" min="0,10,0" max="3,12,3"/>
            <union id="both"><region id="low"/><region id="high"/></union>
            <translate id="moved" region="low" offset="0,-6,0"/>
            <mirror id="turned" region="high" origin="0,0,0" normal="1,0,0"/>
            <rectangle id="flat" min="0,0" max="3,3"/>
            """);
        await Assert.That(reader.Heights("both")).IsEqualTo((4d, 12d));
        await Assert.That(reader.Heights("moved")).IsEqualTo((-2d, 2d));
        await Assert.That(reader.Heights("flat")).IsEqualTo((double.NegativeInfinity, double.PositiveInfinity));
        await Assert.That(reader.LowestCourse("moved")).IsEqualTo(-2);
        await Assert.That(reader.LowestCourse("turned")).IsEqualTo(10);
        await Assert.That(reader.LowestCourse("flat")).IsNull();
    }

    [Test]
    public async Task A_height_alone_and_an_unknown_id_cover_no_stated_columns()
    {
        await Assert.That(Of("""<below id="asked" y="7"/>""")).IsNull();
        await Assert.That(Of("", "missing")).IsNull();
    }
}
