using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Red spawns at one end of a strip and a wool of blue stands at the other, with a step up between them.</summary>
public sealed class WalkCriteriaTests
{
    private static List<Judgement> Judge(int step, int? gap = null, BuildIntent? build = null, Columns? uneditable = null)
    {
        var places = new HashSet<WalkPlace>();
        for (var x = 0; x <= 40; x++)
            for (var z = 0; z <= 4; z++)
                if (x != gap)
                    places.Add(new WalkPlace(x, z, x < 20 ? 10 : 10 + step));
        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red", Stamp = new PieceId(PieceKinds.Spawn, "0", 0), X = 0.5, Z = 2.5, Height = new Height.Absolute(10) }],
            Wools = [new WoolIntent { Owner = "blue", Color = "blue", Stamp = new PieceId(PieceKinds.WoolRoom, "0", 0), Spawn = WoolSpawnIntent.At(new Pt(40.5, 10 + step, 2.5)) }],
            Build = build,
        };
        return Failing.Of(new Space(new WorldProvenance(), Ground: new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 41, 5)),
            Standing: Standing.Stated(intent), Uneditable: uneditable), WalkCriteria.All).ToList();
    }

    [Test]
    public async Task A_wool_on_open_ground_meets_every_walk_criterion()
    {
        await Assert.That(Judge(step: 0)).IsEmpty();
    }

    [Test]
    public async Task A_wool_past_a_gap_refuses_the_map_and_names_the_team_and_the_cause()
    {
        var fault = Judge(step: 0, gap: 20).Single();

        await Assert.That(fault.Criterion).IsEqualTo(WalkCriteria.EverythingReached);
        await Assert.That(fault.Raised().Severity).IsEqualTo(Severity.Refusal);
        await Assert.That(fault.Raised().Rule).IsEqualTo(ExportRules.NotTraversable);
        await Assert.That(fault.Subject.ToString()).IsEqualTo("house:woolRoom:0#0");
        await Assert.That(fault.Says).IsEqualTo($"red: {WalkCauses.NoGround}");
    }

    [Test]
    public async Task A_climb_past_the_kit_is_a_complaint_and_a_refusal_where_nobody_builds()
    {
        await Assert.That(Judge(step: 120).Select(fault => fault.Criterion)).IsEquivalentTo([WalkCriteria.KitPays]);
        await Assert.That(Judge(step: 4, build: new BuildIntent { Mode = BuildModes.Never }).Select(fault => fault.Criterion))
            .IsEquivalentTo([WalkCriteria.EverythingReached]);
    }

    [Test]
    public async Task Ground_nobody_may_edit_is_a_complaint_for_each_patch()
    {
        var faults = Judge(step: 0, uneditable: Columns.Of([new ColumnRect(5, 0, 8, 5), new ColumnRect(12, 0, 14, 5)]));

        await Assert.That(faults.Select(fault => fault.Criterion).Distinct()).IsEquivalentTo([WalkCriteria.GroundEditable]);
        await Assert.That(faults.Select(fault => fault.Where.Count)).IsEquivalentTo([15, 10]);
    }
}
