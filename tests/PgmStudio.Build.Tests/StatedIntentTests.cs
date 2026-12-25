using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>What the reader refuses of an intent as it is posted.</summary>
public sealed class StatedIntentTests
{
    [Test]
    [Arguments("""{"spawns":3}""", "intent.spawns")]
    [Arguments("""{"spawns":[{"footprint":[0,0,4,4]}]}""", "intent.spawns[0].footprint")]
    public async Task A_body_that_is_no_intent_is_refused_at_its_field(string body, string field)
    {
        var refused = StatedIntent.Unreadable(body, "intent");
        await Assert.That(refused?.Field).IsEqualTo(field);
        await Assert.That(refused!.Refuses).IsTrue();
    }

    [Test]
    [Arguments("""{"meta":{"authors":[{"name":"<b>"}]}}""", 400, "intent.meta.authors[0].name")]
    [Arguments("""{"spawns":[{"house":{"wings":[]}}]}""", 400, "intent.spawns[0].house.wings")]
    [Arguments("""{"structures":{"walls":[{"points":[[1,2]]}]}}""", 400, "intent.structures.walls[0].points")]
    [Arguments("""{"observer":{"point":{"x":0,"y":30,"z":0},"signHolders":[{"point":{"x":0,"y":31,"z":-2},"facing":"up"}]}}""", 400, "intent.observer.signHolders[0].facing")]
    [Arguments("""{"build":{"areas":[{"points":[[1,2]]}]}}""", 400, "intent.build.areas[0].points")]
    [Arguments("""{"spawns":[{"id":"a"},{"id":"a"}]}""", 409, "intent.spawns[1].id")]
    public async Task An_intent_that_cannot_be_stored_is_refused_at_its_field(string body, int status, string field)
    {
        await Assert.That(StatedIntent.Unreadable(body)).IsNull();
        var refused = StatedIntent.Refused(StatedIntent.Read(body)!, "intent");
        await Assert.That(refused?.Status).IsEqualTo(status);
        await Assert.That(refused!.Findings.Single().Field).IsEqualTo(field);
    }

    [Test]
    public async Task An_intent_with_no_fault_is_read()
    {
        const string body = """{"spawns":[{"id":"a","team":"red"}]}""";
        await Assert.That(StatedIntent.Unreadable(body)).IsNull();
        await Assert.That(StatedIntent.Refused(StatedIntent.Read(body)!)).IsNull();
        await Assert.That(StatedIntent.Read(body)!.Spawns.Single().Id).IsEqualTo("a");
    }
}
