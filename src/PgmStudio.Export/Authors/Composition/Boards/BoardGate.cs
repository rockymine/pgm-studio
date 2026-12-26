using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>What a composed board must meet; one that fails is dropped.</summary>
public static class BoardGate
{
    /// <summary>The criteria that drop a board, a complaint on a drawn one.</summary>
    public static readonly IReadOnlyList<Criterion> Asked =
    [
        LayoutCriteria.SpawnFromCrossing, LayoutCriteria.WoolOffCrossing, SpacingCriteria.WoolFromSpawn, LayoutCriteria.VoidHop,
        LayoutCriteria.CorridorWidth, LayoutCriteria.LandMeetsByEdge, LayoutCriteria.MiddleZoneOffWoolRooms, WoolRoomCriteria.WoolRoomApartFromSpawn,
    ];

    /// <summary>The first finding that drops the board, of <see cref="Asked"/> or a room's house too small, or null.</summary>
    /// <param name="plan">The board.</param>
    /// <param name="unit">The team unit it was assembled from.</param>
    /// <param name="cell">The blocks of a cell.</param>
    public static Finding? Dropping(ComposedBoard plan, TeamUnit unit, int cell)
    {
        var (layout, intent) = ComposedSketch.Of(plan, unit);
        var layoutJson = layout.ToJson();
        var space = BoardReading.Space(layoutJson, intent, cell) ?? throw new InvalidOperationException("a composed board builds no ground");
        return Asked.SelectMany(criterion => Judge.Ask(space, criterion)).FirstOrDefault(judgement => !judgement.Met)?.Raised()
            ?? RoomCheck.Check(intent, RoomShells.BuiltIn).FirstOrDefault(finding => finding.Rule == RoomFrameRules.FootprintTooSmall)
            ?? SketchPlayCheck.Check(layoutJson, intent).Refusals.FirstOrDefault();
    }
}
