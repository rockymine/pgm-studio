using PgmStudio.Build.Place;
using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The dressing pass's rule ids as the catalogue serves them. The standoff's numbers live once, on the piece
/// kinds (<see cref="PlacedCriteria.RoadLeast"/>) — so the sentence <c>GET /api/rules</c> answers for
/// DR-ROAD, which is this assembly's docstring, must carry those values and not a stale transcription.
/// </summary>
public sealed class DressingRulesTests
{
    [Test]
    public async Task DR_ROADs_catalogue_sentence_states_the_standoffs_the_pieces_actually_keep()
    {
        var road = RuleCatalog.Read([typeof(DressingRules).Assembly])
            .Single(rule => rule.Rule == DressingRules.RoadStandoff);

        await Assert.That(road.Means).Contains($"A tree or an object stands less than {PlacedCriteria.RoadLeast} blocks from a road");
        await Assert.That(road.Fix).IsNotNull();
    }

    [Test]
    public async Task DR_PASSs_catalogue_sentence_states_the_width_the_check_keeps()
    {
        var passAround = RuleCatalog.Read([typeof(DressingRules).Assembly])
            .Single(rule => rule.Rule == DressingRules.PassAround);

        await Assert.That(passAround.Means).Contains($"less than {PastCriteria.WideLeast} blocks wide");
        await Assert.That(passAround.Fix).IsNotNull();
    }

    [Test]
    public async Task A_standoff_drop_carries_the_rule_id_the_catalogue_answers()
    {
        // A decline is a finding, so the rule id is a field rather than a phrase inside a sentence — which is
        // what connects a drop to GET /api/rules. The same geometry as the decorator standoff test: a trunk
        // two blocks off a z=20, radius-2 road.
        var world = new Minecraft.Anvil.VoxelWorld();
        var top = new Dictionary<Column, int>();
        for (var z = 0; z < 40; z++)
        for (var x = 0; x < 40; x++)
        {
            for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Minecraft.Palette.Blocks.Stone);
            world.SetBlock(x, 7, z, Minecraft.Palette.Blocks.Grass);
            top[(x, z)] = 8;
        }

        var tally = PaintedRoads.Decorate(world, new PieceGround(top,
        [
            new TreePiece { Id = "t", X = 20, Z = 23, Seed = 5, Style = new TreeStyle { Species = "oak", Height = 14 } },
        ], Fold.None), [PaintedRoads.Road("p", [[4, 20], [35, 20]])]);

        var decline = tally.Declines.Single();
        await Assert.That(decline.Rule).IsEqualTo(DressingRules.RoadStandoff);
        await Assert.That(decline.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(decline.SubjectIds).IsEquivalentTo(new[] { "t" });
    }
}
