using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>What the reader refuses of an intent as it is posted.</summary>
public sealed class StatedIntentTests
{
    [Test]
    [Arguments("""{"spawns":3}""", "intent.spawns")]
    public async Task A_body_that_is_no_intent_is_refused_at_its_field(string body, string field)
    {
        var refused = StatedIntent.Unreadable(body, "intent");
        await Assert.That(refused?.Field).IsEqualTo(field);
        await Assert.That(refused!.Refuses).IsTrue();
    }

    [Test]
    [Arguments("""{"meta":{"authors":[{"name":"<b>"}]}}""", 400, "intent.meta.authors[0].name")]
    [Arguments("""{"wools":[{"spawn":{"x":0,"z":0},"monuments":[{"team":"b","x":3}]}]}""", 400, "intent.wools[0].monuments[0]")]
    [Arguments("""{"spawns":[{"x":0,"z":0,"house":{"wings":[]}}]}""", 400, "intent.spawns[0].house.wings")]
    [Arguments("""{"walls":[{"points":[[1,2]]}]}""", 400, "intent.walls[0].points")]
    [Arguments("""{"build":{"areas":[{"points":[[1,2]]}]}}""", 400, "intent.build.areas[0].points")]
    [Arguments("""{"chests":[{"x":1,"z":2,"turn":45}]}""", 400, "intent.chests[0].turn")]
    [Arguments("""{"shops":[{"keeper":{"x":1}}]}""", 400, "intent.shops[0].keeper")]
    [Arguments("""{"spawns":[{"id":"a","x":0,"z":0},{"id":"a","x":0,"z":0}]}""", 409, "intent.spawns[1].id")]
    public async Task An_intent_that_cannot_be_stored_is_refused_at_its_field(string body, int status, string field)
    {
        await Assert.That(StatedIntent.Unreadable(body)).IsNull();
        var refused = StatedIntent.Refused(StatedIntent.Read(body)!, "intent");
        await Assert.That(refused?.Status).IsEqualTo(status);
        await Assert.That(refused!.Findings.Single().Field).IsEqualTo(field);
    }

    [Test]
    [Arguments("""{"spawns":[{"id":"a","z":0}]}""", "'x'")]
    [Arguments("""{"starts":[{"x":0}]}""", "'z'")]
    [Arguments("""{"observer":{"yaw":0}}""", "'x'")]
    [Arguments("""{"destroyables":[{"z":0}]}""", "'x'")]
    [Arguments("""{"controlPoints":[{"x":0}]}""", "'z'")]
    [Arguments("""{"wools":[{"owner":"a"}]}""", "'spawn'")]
    [Arguments("""{"spawns":[{"x":0,"z":0,"iron":[{"minX":1,"minZ":1}]}]}""", "'renew'")]
    public async Task A_piece_without_its_place_cannot_be_read(string body, string axis)
    {
        await Assert.That(StatedIntent.Unreadable(body)!.Message).Contains(axis);
    }

    [Test]
    public async Task An_intent_with_no_fault_is_read()
    {
        const string body = """{"spawns":[{"id":"a","team":"red","x":0,"z":0}]}""";
        await Assert.That(StatedIntent.Unreadable(body)).IsNull();
        await Assert.That(StatedIntent.Refused(StatedIntent.Read(body)!)).IsNull();
        await Assert.That(StatedIntent.Read(body)!.Spawns.Single().Id).IsEqualTo("a");
    }
}
