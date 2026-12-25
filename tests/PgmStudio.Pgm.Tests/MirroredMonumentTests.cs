using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests;

/// <summary>Which block a mirrored monument names: the one holding the mirror image of its centre, as PGM tests it.</summary>
public sealed class MirroredMonumentTests
{
    private static Vec3 Monument(string source, string normal) => MapParser.ParseXmlString($"""
        <?xml version="1.0"?><map proto="1.5.0"><name>m</name><version>1</version><objective>o</objective>
        <regions>{source}<mirror id="far" region="near" origin="0,0,0" normal="{normal}"/></regions>
        <wools><wool team="red" color="light blue" location="1,2,3" monument="far"/></wools></map>
        """).Wools.Single().Monument;

    [Test]
    [Arguments("1,0,0", -6, 3)]
    [Arguments("0,0,1", 5, -4)]
    [Arguments("1,0,1", -4, -6)]
    public async Task A_mirrored_block_is_the_block_holding_the_image_of_its_centre(string normal, int x, int z) =>
        await Assert.That(Monument("""<block id="near">5,10,3</block>""", normal)).IsEqualTo(new Vec3(x, 10, z));

    [Test]
    public async Task A_mirrored_point_is_the_image_of_the_point() =>
        await Assert.That(Monument("""<point id="near">5,10,3</point>""", "1,0,0")).IsEqualTo(new Vec3(-5, 10, 3));
}
