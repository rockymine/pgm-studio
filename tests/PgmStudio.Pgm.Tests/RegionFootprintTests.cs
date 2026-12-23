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

    [Test]
    public async Task A_height_alone_and_an_unknown_id_cover_no_stated_columns()
    {
        await Assert.That(Of("""<below id="asked" y="7"/>""")).IsNull();
        await Assert.That(Of("", "missing")).IsNull();
    }
}
