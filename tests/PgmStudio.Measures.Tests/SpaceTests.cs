using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>A space over flat ground of 21 by 21 columns with one red spawn in its middle.</summary>
public sealed class SpaceTests
{
    private static readonly MapIntent Red = new() { Spawns = [new SpawnIntent { Team = "red", Point = new Pt(0.5, 9, 0.5) }] };

    [Test]
    public async Task A_space_given_other_ground_reads_the_places_reached_again()
    {
        var open = new Space(SpaceFixtures.Record(), Ground: SpaceFixtures.Ground(), Standing: Standing.Stated(Red));
        var whole = open.Reached.Count;
        var walled = open with { Ground = SpaceFixtures.Ground((x, _) => x != 5) };

        await Assert.That(whole).IsEqualTo(21 * 21);
        await Assert.That(walled.Walked.Any(place => place.X > 5)).IsFalse();
    }

    [Test]
    public async Task A_space_without_ground_or_intent_reaches_nothing()
    {
        await Assert.That(new Space(SpaceFixtures.Record(), Standing: Standing.Stated(Red)).Reached).IsEmpty();
        await Assert.That(new Space(SpaceFixtures.Record(), Ground: SpaceFixtures.Ground()).Reached).IsEmpty();
    }

    [Test]
    public async Task A_subject_prints_its_piece_else_its_word_else_the_map()
    {
        var oak = new PieceId(PieceKinds.Tree, "oak", 1);

        await Assert.That(new Subject(oak, StampParts.Foot).ToString()).IsEqualTo(oak.ToString());
        await Assert.That(Subject.Each(PieceKinds.Tree).ToString()).IsEqualTo(PieceKinds.Tree);
        await Assert.That(Subject.Region("north point").ToString()).IsEqualTo("north point");
        await Assert.That(Subject.Map.ToString()).IsEqualTo("map");
    }
}
