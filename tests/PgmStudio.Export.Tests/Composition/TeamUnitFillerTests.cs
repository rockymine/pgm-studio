using PgmStudio.Export.Authors.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>A form laid in each box of a team, read off where the boxes abut.</summary>
public class TeamUnitFillerTests
{
    private static readonly Box Hub = new("hub", TeamRoles.Hub, ColumnRect.FromSize(0, 10, 6, 6), 2);
    private static readonly Box Spawn = new("spawn", TeamRoles.Spawn, ColumnRect.FromSize(0, 16, 4, 10), 4);

    private static TeamUnit? Fill(params Box[] boxes) => TeamUnitFiller.Fill(boxes, cell: 4, new ComposeRng(3));

    [Test]
    public async Task Each_box_against_the_hub_is_laid_at_its_own_lane_width()
    {
        var unit = Fill(Hub, Spawn, new Box("wool-a", TeamRoles.Wool, ColumnRect.FromSize(6, 11, 12, 2), 2))!;

        await Assert.That(unit.SpawnFacing).IsEqualTo(SpawnFacings.Front);
        await Assert.That(unit.Wools.Count).IsEqualTo(1);
        await Assert.That(unit.Rects.Where(piece => piece.Box.Role == TeamRoles.Spawn).All(piece => piece.Rect.Width == 4)).IsTrue();
        await Assert.That(unit.Rects.Where(piece => piece.Box.Role == TeamRoles.Wool).All(piece => piece.Rect.Depth == 2)).IsTrue();
        await Assert.That(unit.Rects.Select(piece => piece.Id)).Contains(unit.Spawn.RectId);
        await Assert.That(unit.Rects.Select(piece => piece.Id)).Contains(unit.Wools[0].RectId);
    }

    [Test]
    public async Task A_team_without_a_hub_or_a_spawn_is_not_laid()
    {
        await Assert.That(Fill(Hub)).IsNull();
        await Assert.That(Fill(Spawn)).IsNull();
        await Assert.That(Fill(Hub, Spawn with { Rect = ColumnRect.FromSize(0, 20, 4, 10) })).IsNull().Because("the spawn does not touch the hub");
    }

    [Test]
    public async Task A_front_line_has_its_spine_at_the_hub_and_reaches_away_from_it()
    {
        var unit = Fill(Hub, Spawn, new Box("frontline", TeamRoles.FrontLine, ColumnRect.FromSize(0, 0, 12, 10), 4))!;
        var front = unit.Rects.Where(piece => piece.Box.Role == TeamRoles.FrontLine).ToList();
        await Assert.That(front.Any(piece => piece.Rect.MaxZ == 10 && piece.Rect.Width == 12)).IsTrue();
        await Assert.That(front.Any(piece => piece.Rect.MinZ == 0)).IsTrue();
        await Assert.That(unit.Wools).IsEmpty();
    }
}
