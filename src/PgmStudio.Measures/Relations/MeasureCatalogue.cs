using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>One row of the measures: what is asked, the unit it answers in and the method on the build record that takes it.</summary>
/// <param name="Asked">The measure, its way and its value.</param>
/// <param name="Unit">What the answer counts.</param>
/// <param name="Cause">What the build log is asked where it breaks a limit.</param>
/// <param name="Kernel">The type holding the method.</param>
/// <param name="Method">The method that takes it.</param>
/// <param name="Read">Takes it for a criterion, or null where none asks.</param>
/// <param name="EveryPiece">Whether it needs every piece of the map laid.</param>
/// <param name="Counts">The noun of a count, or null.</param>
public sealed record MeasureRow(
    MeasureAsked Asked, MeasureUnit Unit, LogQuestion Cause, Type Kernel, string Method, TakesReading? Read = null, bool EveryPiece = false, string? Counts = null);

/// <summary>A relation named once over a row of the measures, which a criterion names with no value to set.</summary>
/// <param name="Name">The relation's name.</param>
/// <param name="Reads">The measure, way and value it reads.</param>
/// <param name="Cause">What the build log is asked where it does not hold.</param>
/// <param name="Of">The method answering it of one subject, or null.</param>
/// <param name="Between">The method answering it between two subjects, or null.</param>
/// <param name="Among">The method answering it against the pieces named, or null.</param>
public sealed record NamedRelation(
    string Name, MeasureAsked Reads, LogQuestion Cause, Func<Space, Subject, Reading?>? Of = null, Func<Space, Subject, Subject, Reading?>? Between = null,
    Func<Space, Subject, Other, Reading?>? Among = null);

/// <summary>Every measure the studio takes over the build record, each way and value once, with the one method that takes it.</summary>
public static class MeasureCatalogue
{
    /// <summary>Every row taken over the record.</summary>
    public static readonly IReadOnlyList<MeasureRow> All =
    [
        new(new(MeasureName.Distance, MeasureWay.StraightLine, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(Distance), nameof(Distance.Between)),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(Distance), nameof(Distance.Across), Readings.Across),
        new(new(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(Distance), nameof(Distance.ToEdge), StatedReadings.ToEdge),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Count), MeasureUnit.Columns, LogQuestion.Position, typeof(Distance), nameof(Distance.Beside)),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.Line), MeasureUnit.Blocks, LogQuestion.Position, typeof(Ways), nameof(Ways.ToLine), PlacedReadings.ToLine),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Greatest, MeasuredPlaces.Door), MeasureUnit.Blocks, LogQuestion.Position, typeof(RoomFloor), nameof(RoomFloor.Doors), PlacedReadings.FromDoors),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Greatest, MeasuredPlaces.Line), MeasureUnit.Blocks, LogQuestion.Position, typeof(EndsOfLine), nameof(EndsOfLine.Of), PlacedReadings.FromLineEnds),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.Copy), MeasureUnit.Blocks, LogQuestion.Position, typeof(Copies), nameof(Copies.Closest), EveryPiece: true),
        new(new(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.Room), MeasureUnit.Blocks, LogQuestion.Position, typeof(BuildZones), nameof(BuildZones.Rooms), ZoneReadings.ToRooms),
        new(new(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.TeamGap), MeasureUnit.Blocks, LogQuestion.Position, typeof(IslandGaps), nameof(IslandGaps.Of), RegionReadings.TeamGap),
        new(new(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.LandBeside), MeasureUnit.Blocks, LogQuestion.Position, typeof(VoidGoals), nameof(VoidGoals.Of), VoidGoalReadings.ToLand),
        new(new(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.SecondLand), MeasureUnit.Blocks, LogQuestion.Position, typeof(VoidGoals), nameof(VoidGoals.Of), VoidGoalReadings.ToSecondLand),
        new(new(MeasureName.Distance, MeasureWay.StraightLine, MeasureValue.Least, MeasuredPlaces.OtherStart), MeasureUnit.Blocks, LogQuestion.Position, typeof(Distance), nameof(Distance.ToNearestStart), PlacedReadings.ToOtherStart),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Way), MeasureUnit.Blocks, LogQuestion.Position, typeof(Ways), nameof(Ways.Widths), Ways.Widths, EveryPiece: true),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Greatest, MeasuredPlaces.OnePlaceOnAWay), MeasureUnit.Count, LogQuestion.Position, typeof(Ways), nameof(Ways.Climbs), Ways.Climbs, EveryPiece: true, Counts: "blocks"),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.AheadOfDoor), MeasureUnit.Blocks, LogQuestion.Position, typeof(RoomFloor), nameof(RoomFloor.Fronts), PlacedReadings.DoorToEdge),
        new(new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.VoidAhead), MeasureUnit.Blocks, LogQuestion.Position, typeof(RoomFloor), nameof(RoomFloor.Doors), PlacedReadings.DoorToVoid),
        new(new(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.VoidHop), MeasureUnit.Blocks, LogQuestion.Position, typeof(IslandGaps), nameof(IslandGaps.Of), RegionReadings.Hop),
        new(new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(Distance), nameof(Distance.ToNearest)),
        new(new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count), MeasureUnit.Count, LogQuestion.Digger, typeof(Distance), nameof(Distance.Touching), Counts: "pieces"),
        new(new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.LooseBlocks), MeasureUnit.Count, LogQuestion.Digger, typeof(Distance), nameof(Distance.Unheld), Readings.Unheld, Counts: "blocks"),
        new(new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.HeldAtCorner), MeasureUnit.Count, LogQuestion.Digger, typeof(Distance), nameof(Distance.Unheld), Readings.HeldAtCorner, Counts: "blocks"),
        new(new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.Corner), MeasureUnit.Count, LogQuestion.Position, typeof(BuildZones), nameof(BuildZones.Corners), RegionReadings.Corners, Counts: "pieces"),
        new(new(MeasureName.Distance, MeasureWay.ShortestWalk, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(BoardWays), nameof(BoardWays.To), RegionReadings.Closest),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(Ways), nameof(Ways.Shortest), PlacedReadings.Walked),
        new(new(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(Ways), nameof(Ways.Out)),
        new(new(MeasureName.Distance, MeasureWay.ShortestWalk, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Position, typeof(BoardWays), nameof(BoardWays.To), RegionReadings.Farthest),
        new(new(MeasureName.Distance, MeasureWay.ShortestWalk, MeasureValue.Spread), MeasureUnit.Blocks, LogQuestion.Position, typeof(BoardWays), nameof(BoardWays.To), RegionReadings.Apart),
        new(new(MeasureName.Distance, MeasureWay.ShortestWalk, MeasureValue.Spread, MeasuredPlaces.PastTheCrossing), MeasureUnit.Blocks, LogQuestion.Position, typeof(BoardWays), nameof(BoardWays.To), RegionReadings.PastTheCrossing),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Least, MeasuredPlaces.OpenSky), MeasureUnit.Blocks, LogQuestion.Position, typeof(Lookout), nameof(Lookout.Of), SightReadings.ToOpenSky),
        new(new(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Least, MeasuredPlaces.ZoneEdge), MeasureUnit.Blocks, LogQuestion.Position, typeof(BuildZones), nameof(BuildZones.Reached), ZoneReadings.Reached),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Greatest, MeasuredPlaces.WayRound), MeasureUnit.Blocks, LogQuestion.Position, typeof(WaysPast), nameof(WaysPast.Of), PastReadings.Longer(MeasureWay.FewestBlocksWalk)),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.WayRound), MeasureUnit.Count, LogQuestion.Position, typeof(WaysPast), nameof(WaysPast.Of), PastReadings.Placed(MeasureWay.FewestBlocksWalk), Counts: "blocks"),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.PlacedBlocks), MeasureUnit.Count, LogQuestion.Position, typeof(Walks), nameof(Walks.Segments), TeamReadings.PlacedOnTheWay(MeasureWay.FewestBlocksWalk), Counts: "blocks"),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.Unreached), MeasureUnit.Count, LogQuestion.Position, typeof(TeamWays), nameof(TeamWays.All), TeamReadings.Unreached(MeasureWay.FewestBlocksWalk), Counts: "places"),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.SpareUnreached), MeasureUnit.Count, LogQuestion.Position, typeof(TeamWays), nameof(TeamWays.All), TeamReadings.SpareUnreached(MeasureWay.FewestBlocksWalk), Counts: "places"),
        new(new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.BeyondTheKit), MeasureUnit.Count, LogQuestion.Position, typeof(TeamWays), nameof(TeamWays.All), TeamReadings.BeyondTheKit(MeasureWay.FewestBlocksWalk), Counts: "places"),
        new(new(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Count, MeasuredPlaces.StandingPlaces), MeasureUnit.Count, LogQuestion.Position, typeof(Distance), nameof(Distance.Standing), Readings.Unwalked, Counts: "places"),
        new(new(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Greatest, MeasuredPlaces.StepUp), MeasureUnit.Blocks, LogQuestion.Position, typeof(Steps), nameof(Steps.OnFoot), StepReadings.AheadToAStepUp),
        new(new(MeasureName.Distance, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.Floor), MeasureUnit.Blocks, LogQuestion.Position, typeof(Distance), nameof(Distance.OffMiddle)),
        new(new(MeasureName.Distance, MeasureWay.Along, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Position, typeof(Distance), nameof(Distance.Behind), StatedReadings.Behind),
        new(new(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Owner, typeof(HeightDifference), nameof(HeightDifference.OverGround), StatedReadings.OverGround),
        new(new(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Owner, typeof(HeightDifference), nameof(HeightDifference.OverCourse), BuiltReadings.LowestOver),
        new(new(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Owner, typeof(HeightDifference), nameof(HeightDifference.OverCourse), BuiltReadings.HighestOver),
        new(new(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Digger, typeof(HeightDifference), nameof(HeightDifference.CutAway), BuiltReadings.CutAway),
        new(new(MeasureName.HeightDifference, MeasureWay.Underneath, MeasureValue.Greatest), MeasureUnit.Degrees, LogQuestion.Owner, typeof(HeightDifference), nameof(HeightDifference.Slope), BuiltReadings.Slope),
        new(new(MeasureName.HeightDifference, MeasureWay.Underneath, MeasureValue.Spread), MeasureUnit.Blocks, LogQuestion.Owner, typeof(HeightDifference), nameof(HeightDifference.Rise), BuiltReadings.Rise),
        new(new(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Count), MeasureUnit.Columns, LogQuestion.Owner, typeof(Lookout), nameof(Lookout.Rise), SightReadings.Platform),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Owner, typeof(HeightDifference), nameof(HeightDifference.Beside), BuiltReadings.OverTheGroundBeside),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Least, MeasuredPlaces.LandBeside), MeasureUnit.Blocks, LogQuestion.Owner, typeof(VoidGoals), nameof(VoidGoals.Of), VoidGoalReadings.OverLand),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Least, MeasuredPlaces.ShapeEnd), MeasureUnit.Blocks, LogQuestion.Digger, typeof(Steps), nameof(Steps.Off), StepReadings.OffItsEnd),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Greatest, MeasuredPlaces.Edge), MeasureUnit.Blocks, LogQuestion.Owner, typeof(Steps), nameof(Steps.Off), StepReadings.OffTheRegion),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Ratio, MeasuredPlaces.Edge), MeasureUnit.Share, LogQuestion.Owner, typeof(Steps), nameof(Steps.Off), StepReadings.SunkFloors),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Ratio, MeasuredPlaces.LandBothSides), MeasureUnit.Share, LogQuestion.Digger, typeof(LandBothSides), nameof(LandBothSides.All), StepReadings.Walled),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.Lip), MeasureUnit.Columns, LogQuestion.Owner, typeof(GroundJoins), nameof(GroundJoins.Lips), Readings.Lips),
        new(new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.FlatJoin), MeasureUnit.Columns, LogQuestion.Owner, typeof(GroundJoins), nameof(GroundJoins.FlatJoins), Readings.FlatJoins),
        new(new(MeasureName.HeightDifference, MeasureWay.Across, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Digger, typeof(HeightDifference), nameof(HeightDifference.Across), Readings.Tilt),
        new(new(MeasureName.HeightDifference, MeasureWay.Along, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Digger, typeof(HeightDifference), nameof(HeightDifference.Along), Readings.Climb),
        new(new(MeasureName.HeightDifference, MeasureWay.CarefulWalk, MeasureValue.Greatest), MeasureUnit.Degrees, LogQuestion.Owner, typeof(Ways), nameof(Ways.Steepest), PlacedReadings.Steepness),
        new(new(MeasureName.HeightDifference, MeasureWay.CarefulWalk, MeasureValue.Greatest, MeasuredPlaces.Step), MeasureUnit.Blocks, LogQuestion.Owner, typeof(Steps), nameof(Steps.Along), StepReadings.Stepped(MeasureWay.CarefulWalk)),
        new(new(MeasureName.HeightDifference, MeasureWay.WalkOnFoot, MeasureValue.Least, MeasuredPlaces.Step), MeasureUnit.Blocks, LogQuestion.Owner, typeof(Steps), nameof(Steps.LeastOut), StepReadings.OutOfTheRoom),
        new(new(MeasureName.HeightDifference, MeasureWay.WalkOnFoot, MeasureValue.Least, MeasuredPlaces.StepUp), MeasureUnit.Blocks, LogQuestion.Owner, typeof(Steps), nameof(Steps.LeastOut), StepReadings.UpOffTheDoors),
        new(new(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Size, typeof(Extent), nameof(Extent.Box), StatedReadings.Longest),
        new(new(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Owner, typeof(Extent), nameof(Extent.Height), BlockReadings.Height),
        new(new(MeasureName.Extent, MeasureWay.Column, MeasureValue.Count), MeasureUnit.Count, LogQuestion.Position, typeof(Extent), nameof(Extent.Outside), BuiltReadings.OutsideTheWorld, Counts: "pieces"),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest), MeasureUnit.Blocks, LogQuestion.Size, typeof(Extent), nameof(Extent.Length), StatedReadings.Length),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Ratio, MeasuredPlaces.CrossedFront), MeasureUnit.Share, LogQuestion.Size, typeof(BuildZones), nameof(BuildZones.Front), ZoneReadings.Crossed),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.PastTheLand), MeasureUnit.Blocks, LogQuestion.Size, typeof(ZoneOverhang), nameof(ZoneOverhang.Of), RegionReadings.PastTheLand),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.OpenFront), MeasureUnit.Blocks, LogQuestion.Size, typeof(StraightFronts), nameof(StraightFronts.Of), ZoneReadings.OpenFront),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Ratio, MeasuredPlaces.TeamLand), MeasureUnit.Share, LogQuestion.Position, typeof(TeamLands), nameof(TeamLands.Of), PlacedReadings.Behind),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.FrontLine), MeasureUnit.Blocks, LogQuestion.Size, typeof(RegionWidth), nameof(RegionWidth.Widest), RegionReadings.WidestFrontLine),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Least, MeasuredPlaces.FrontLine), MeasureUnit.Blocks, LogQuestion.Size, typeof(FrontLines), nameof(FrontLines.Of), RegionReadings.FrontLineWidth),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Ratio, MeasuredPlaces.FrontLine), MeasureUnit.Share, LogQuestion.Size, typeof(FrontLines), nameof(FrontLines.Of), RegionReadings.FrontLineShare),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.Lane), MeasureUnit.Blocks, LogQuestion.Size, typeof(LaneSizes), nameof(LaneSizes.Of), RegionReadings.LongestLane),
        new(new(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.MiddleZone), MeasureUnit.Blocks, LogQuestion.Size, typeof(RegionWidth), nameof(RegionWidth.MiddleZone), RegionReadings.MiddleAlong),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Size, typeof(Extent), nameof(Extent.Breadth), StatedReadings.Breadth),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Ratio, MeasuredPlaces.Neck), MeasureUnit.Times, LogQuestion.Size, typeof(Necks), nameof(Necks.Find), PlacedReadings.Narrowing),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Ratio, MeasuredPlaces.RoadLeft), MeasureUnit.Share, LogQuestion.Position, typeof(RoadWidths), nameof(RoadWidths.Of), Readings.RoadLeft, EveryPiece: true),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.WayRound), MeasureUnit.Blocks, LogQuestion.Position, typeof(WaysPast), nameof(WaysPast.Width), PastReadings.Width(MeasureWay.FewestBlocksWalk)),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Slits), MeasureUnit.Blocks, LogQuestion.Size, typeof(BuildZones), nameof(BuildZones.Slits), ZoneReadings.Slits),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Hole), MeasureUnit.Blocks, LogQuestion.Size, typeof(HoleWidths), nameof(HoleWidths.Narrowest), RegionReadings.HoleWidth),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.GapTowardFront), MeasureUnit.Blocks, LogQuestion.Position, typeof(RoomGaps), nameof(RoomGaps.Of), RegionReadings.GapTowardFront),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.GapTowardHome), MeasureUnit.Blocks, LogQuestion.Position, typeof(RoomGaps), nameof(RoomGaps.Of), RegionReadings.GapTowardHome),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.StatedZone), MeasureUnit.Blocks, LogQuestion.Size, typeof(StatedZones), nameof(StatedZones.Across), RegionReadings.ZoneWidth),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.WallMouth), MeasureUnit.Blocks, LogQuestion.Position, typeof(WallMouths), nameof(WallMouths.Of), RegionReadings.WallMouth),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.Lane), MeasureUnit.Blocks, LogQuestion.Size, typeof(LaneSizes), nameof(LaneSizes.Of), RegionReadings.NarrowestLane),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.MiddleZone), MeasureUnit.Blocks, LogQuestion.Size, typeof(RegionWidth), nameof(RegionWidth.MiddleZone), RegionReadings.MiddleAcross),
        new(new(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least, MeasuredPlaces.NeededWidth), MeasureUnit.Blocks, LogQuestion.Size, typeof(RegionWidth), nameof(RegionWidth.Needed), RegionReadings.MiddleNeeded),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count), MeasureUnit.Columns, LogQuestion.Owner, typeof(Extent), nameof(Extent.Within), Readings.Within),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.InsideWalls), MeasureUnit.Columns, LogQuestion.Owner, typeof(Extent), nameof(Extent.Inside), Readings.Inside),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Pits), MeasureUnit.Columns, LogQuestion.None, typeof(Extent), nameof(Extent.Pits), ZoneReadings.Pits),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Void), MeasureUnit.Columns, LogQuestion.Owner, typeof(Extent), nameof(Extent.Void), Readings.OverVoid),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.ZoneOverVoid), MeasureUnit.Columns, LogQuestion.Owner, typeof(BuildZones), nameof(BuildZones.OverVoid), ZoneReadings.OverVoid),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.ClosedVoid), MeasureUnit.Columns, LogQuestion.Owner, typeof(EnclosureVoids), nameof(EnclosureVoids.Of), Readings.VoidClosed),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.UnlikeItsImage), MeasureUnit.Columns, LogQuestion.Owner, typeof(Images), nameof(Images.Unlike), Readings.UnlikeItsImage),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Copy), MeasureUnit.Columns, LogQuestion.Owner, typeof(Images), nameof(Images.Unmet), Readings.WithoutACopy),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.UnlikeItsImage), MeasureUnit.Share, LogQuestion.Owner, typeof(Images), nameof(Images.Alone), BuiltReadings.Alone),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Uneditable), MeasureUnit.Columns, LogQuestion.None, typeof(Uneditable), nameof(Uneditable.Patches), TeamReadings.Uneditable),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.FacesOnVoid), MeasureUnit.Count, LogQuestion.Owner, typeof(Extent), nameof(Extent.Faces), PlacedReadings.FacesOnVoid, Counts: "faces"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Lost), MeasureUnit.Count, LogQuestion.Owner, typeof(Losses), nameof(Losses.Of), Readings.Lost, EveryPiece: true, Counts: "blocks"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.Lost), MeasureUnit.Share, LogQuestion.Owner, typeof(Losses), nameof(Losses.Share), Readings.ShareLost, EveryPiece: true),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.LostByAPiece), MeasureUnit.Share, LogQuestion.Owner, typeof(Losses), nameof(Losses.Share), Readings.PiecesShareLost, EveryPiece: true),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Foreign), MeasureUnit.Count, LogQuestion.Owner, typeof(Contents), nameof(Contents.Foreign), Readings.Foreign, Counts: "blocks"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Missing), MeasureUnit.Count, LogQuestion.Owner, typeof(Contents), nameof(Contents.Missing), Readings.Missing, EveryPiece: true, Counts: "blocks"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.OwnMaterial), MeasureUnit.Count, LogQuestion.Owner, typeof(Extent), nameof(Extent.Selected), GoalReadings.OwnMaterial, Counts: "blocks"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.LostToAGoal), MeasureUnit.Count, LogQuestion.Owner, typeof(Losses), nameof(Losses.Of), GoalReadings.LostToGoal, EveryPiece: true, Counts: "blocks"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.LostByAGoal), MeasureUnit.Count, LogQuestion.Owner, typeof(Losses), nameof(Losses.Of), GoalReadings.LostToOther, EveryPiece: true, Counts: "blocks"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.OffEveryWay), MeasureUnit.Share, LogQuestion.None, typeof(WayGround), nameof(WayGround.Off), RegionReadings.OffEveryWay),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.EnemyWay), MeasureUnit.Share, LogQuestion.Position, typeof(WayGround), nameof(WayGround.Shared), RegionReadings.EnemyWay),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Regions), MeasureUnit.Count, LogQuestion.None, typeof(RegionCount), nameof(RegionCount.Of), RegionReadings.Count, Counts: "regions"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Teams), MeasureUnit.Count, LogQuestion.None, typeof(RegionCount), nameof(RegionCount.ByTeam), RegionReadings.Teams, Counts: "teams"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Chest), MeasureUnit.Count, LogQuestion.Owner, typeof(Contents), nameof(Contents.Chests), Readings.Stacks, Counts: "stacks"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Parts), MeasureUnit.Count, LogQuestion.Owner, typeof(Contents), nameof(Contents.Parts), Readings.Parts, Counts: "parts"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.UnusedTurns), MeasureUnit.Count, LogQuestion.None, typeof(Copies), nameof(Copies.Unused), Readings.TurnsUnused, EveryPiece: true, Counts: "turns"),
        new(new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio), MeasureUnit.Share, LogQuestion.Painter, typeof(GroupShare), nameof(GroupShare.Laid), BlockReadings.Laid),
        new(new(MeasureName.Extent, MeasureWay.Overlap, MeasureValue.Count), MeasureUnit.Columns, LogQuestion.Position, typeof(Joints), nameof(Joints.Overlap), JointReadings.Overlap),
        new(new(MeasureName.Extent, MeasureWay.Contact, MeasureValue.Ratio), MeasureUnit.Share, LogQuestion.Position, typeof(Joints), nameof(Joints.Shared), JointReadings.Shared),
        new(new(MeasureName.Extent, MeasureWay.Contact, MeasureValue.Count), MeasureUnit.Count, LogQuestion.Position, typeof(Joints), nameof(Joints.RidgesAlong), JointReadings.Ridges, Counts: "ridges"),
        new(new(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Owner, typeof(Cover), nameof(Cover.Over), BuiltReadings.AirOver),
        new(new(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Least), MeasureUnit.Blocks, LogQuestion.Owner, typeof(Cover), nameof(Cover.Below), BuiltReadings.FreeUnder),
        new(new(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.Floor), MeasureUnit.Columns, LogQuestion.Digger, typeof(Cover), nameof(Cover.Unfounded), BuiltReadings.Unfounded),
        new(new(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Count, MeasuredPlaces.Void), MeasureUnit.Columns, LogQuestion.Digger, typeof(VoidCover), nameof(VoidCover.BareBedrock), UndergroundReadings.BareBedrock),
        new(new(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.Void), MeasureUnit.Columns, LogQuestion.Digger, typeof(VoidCover), nameof(VoidCover.Unmarked), UndergroundReadings.Unmarked),
        new(new(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.MonumentPlate), MeasureUnit.Count, LogQuestion.Position, typeof(Platforms), nameof(Platforms.Of), UndergroundReadings.BarePlate, Counts: "blocks"),
        new(new(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Count, MeasuredPlaces.OverThePlate), MeasureUnit.Count, LogQuestion.Position, typeof(Platforms), nameof(Platforms.Of), UndergroundReadings.HollowPlatform, Counts: "blocks"),
        new(new(MeasureName.Cover, MeasureWay.Neighbours, MeasureValue.Count, MeasuredPlaces.EnclosureRim), MeasureUnit.Count, LogQuestion.Owner, typeof(EnclosureRims), nameof(EnclosureRims.Missing), UndergroundReadings.Rim, Counts: "blocks"),
        new(new(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Ratio), MeasureUnit.Share, LogQuestion.Painter, typeof(GroupShare), nameof(GroupShare.Under), BlockReadings.Under),
        new(new(MeasureName.Cover, MeasureWay.Neighbours, MeasureValue.Ratio), MeasureUnit.Share, LogQuestion.Painter, typeof(GroupShare), nameof(GroupShare.Beside), BlockReadings.Beside),
        new(new(MeasureName.Cover, MeasureWay.Overlap, MeasureValue.Ratio), MeasureUnit.Share, LogQuestion.Painter, typeof(GroupShare), nameof(GroupShare.ToneShare), BlockReadings.ToneShare, EveryPiece: true),
        new(new(MeasureName.Cover, MeasureWay.Inside, MeasureValue.Count), MeasureUnit.Count, LogQuestion.Owner, typeof(Cover), nameof(Cover.Inside), Counts: "places"),
        new(new(MeasureName.Cover, MeasureWay.Faces, MeasureValue.Count), MeasureUnit.Count, LogQuestion.Digger, typeof(Cover), nameof(Cover.Faces), Counts: "faces"),
        new(new(MeasureName.Sight, MeasureWay.Ahead, MeasureValue.Least, MeasuredPlaces.WayOut), MeasureUnit.Degrees, LogQuestion.Owner, typeof(Ways), nameof(Ways.Out), PlacedReadings.Turned),
        new(new(MeasureName.Sight, MeasureWay.Ahead, MeasureValue.Ratio), MeasureUnit.Share, LogQuestion.Owner, typeof(Lookout), nameof(Lookout.Approaches), SightReadings.Ahead),
        new(new(MeasureName.Sight, MeasureWay.Around, MeasureValue.Ratio), MeasureUnit.Share, LogQuestion.Owner, typeof(Lookout), nameof(Lookout.Of), SightReadings.Around),
        new(new(MeasureName.Sight, MeasureWay.Faces, MeasureValue.Count), MeasureUnit.Count, LogQuestion.Owner, typeof(Cover), nameof(Cover.Seen), Counts: "faces"),
        new(new(MeasureName.Sight, MeasureWay.Line, MeasureValue.Count), MeasureUnit.Count, LogQuestion.Owner, typeof(Sightline), nameof(Sightline.Sees), Counts: "places"),
    ];

    /// <summary>Every named relation, each read off one row above.</summary>
    public static readonly IReadOnlyList<NamedRelation> Named =
    [
        new("floats", new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Least), LogQuestion.Position, Of: Relations.Floats),
        new("restsOnBlocks", new(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least), LogQuestion.Owner, Of: Relations.RestsOnBlocks),
        new("meetsNothingAtCornersAlone", new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.Corner), LogQuestion.Position, Of: Relations.MeetsNothingAtCornersAlone),
        new("liesLevel", new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Greatest), LogQuestion.Owner, Of: Relations.LiesLevel),
        new("floatsWithWhatItTouches", new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Least), LogQuestion.Position, Of: Relations.FloatsWithWhatItTouches),
        new("absent", new(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest), LogQuestion.Owner, Of: Relations.Absent),
        new("reachableOnFoot", new(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Least), LogQuestion.Position, Of: Relations.ReachableOnFoot),
        new("openToTheSky", new(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Least), LogQuestion.Owner, Of: Relations.OpenToTheSky),
        new("underNoRoof", new(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Least), LogQuestion.Owner, Among: Relations.UnderNoRoof),
        new("sharesNoFace", new(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count), LogQuestion.Position, Between: Relations.SharesNoFace),
        new("standsApartFrom", new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Count), LogQuestion.Position, Between: Relations.StandsApartFrom),
        new("keepsItsFloat", new(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Least), LogQuestion.Owner, Of: Relations.KeepsItsFloat),
        new("offTheBareFloor", new(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least), LogQuestion.Owner, Of: Relations.OffTheBareFloor),
        new("enteredFromASpawn", new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Least), LogQuestion.Position, Of: Relations.EnteredFromASpawn),
        new("floorHidden", new(MeasureName.Cover, MeasureWay.Faces, MeasureValue.Count), LogQuestion.Digger, Of: Relations.FloorHidden),
        new("bedrockHidden", new(MeasureName.Cover, MeasureWay.Faces, MeasureValue.Count), LogQuestion.Digger, Among: Relations.BedrockHidden),
        new("groundPainted", new(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Least), LogQuestion.Painter, Among: Relations.GroundPainted),
        new("bedrockWhereAllowed", new(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest), LogQuestion.Owner, Among: Relations.BedrockWhereAllowed),
        new("surfaceOneCourse", new(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Least), LogQuestion.Painter, Of: Relations.SurfaceOneCourse),
        new("iceOffSnow", new(MeasureName.Sight, MeasureWay.Faces, MeasureValue.Count), LogQuestion.Owner, Of: Relations.IceOffSnow),
        new("iceTogether", new(MeasureName.Cover, MeasureWay.Neighbours, MeasureValue.Ratio), LogQuestion.Painter, Of: Relations.IceTogether),
        new("holdsAnObjective", new(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest), LogQuestion.Owner, Among: Relations.HoldsAnObjective),
        new("notRounded", new(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest), LogQuestion.Owner, Of: Relations.NotRounded),
        new("nearestCopyTurned", new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.Copy), LogQuestion.Position, Of: Relations.NearestCopyTurned),
        new("fluidHeld", new(MeasureName.Cover, MeasureWay.Faces, MeasureValue.Count), LogQuestion.Digger, Of: Relations.FluidHeld),
        new("fluidJoined", new(MeasureName.Cover, MeasureWay.Faces, MeasureValue.Count), LogQuestion.Digger, Of: Relations.FluidJoined),
        new("torchHeld", new(MeasureName.Cover, MeasureWay.Faces, MeasureValue.Count), LogQuestion.Digger, Of: Relations.TorchHeld),
        new("voidAtWalls", new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.FacesOnVoid), LogQuestion.Owner, Of: Relations.VoidAtWalls),
        new("doorsMeetGround", new(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Greatest, MeasuredPlaces.Door), LogQuestion.Position, Of: Relations.DoorsMeetGround),
        new("doorFloorLevel", new(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least), LogQuestion.Owner, Of: Relations.DoorFloorLevel),
        new("zoneBehindDoor", new(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest), LogQuestion.Owner, Of: Relations.ZoneBehindDoor),
        new("walksOut", new(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Least), LogQuestion.Position, Of: Relations.WalksOut),
        new("stoodAt", new(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least), LogQuestion.Owner, Of: Relations.StoodAt),
        new("leadsToOthers", new(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Least), LogQuestion.Position, Of: Relations.LeadsToOthers),
        new("pointClear", new(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest), LogQuestion.Owner, Of: Relations.PointClear),
        new("sharesFloorWidth", new(MeasureName.Distance, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.Floor), LogQuestion.Position, Of: Relations.SharesFloorWidth),
        new("centredOnFloor", new(MeasureName.Distance, MeasureWay.Along, MeasureValue.Greatest, MeasuredPlaces.Floor), LogQuestion.Position, Of: Relations.CentredOnFloor),
        new("joinedByAWalk", new(MeasureName.Distance, MeasureWay.ShortestWalk, MeasureValue.Least), LogQuestion.Position, Between: Relations.JoinedByAWalk),
        new("inSightOf", new(MeasureName.Sight, MeasureWay.Line, MeasureValue.Count), LogQuestion.Owner, Between: Relations.InSightOf),
    ];

    /// <summary>The row answering <paramref name="asked"/>, or null.</summary>
    public static MeasureRow? Row(MeasureAsked? asked) => All.FirstOrDefault(row => row.Asked == asked);

    /// <summary>What the build log is asked for a failed <paramref name="relation"/>, else for <paramref name="asked"/>; a statement asks the owner.</summary>
    public static LogQuestion Cause(string? relation, MeasureAsked? asked) =>
        relation is null ? Row(asked)?.Cause ?? LogQuestion.Owner : Named.FirstOrDefault(named => named.Name == relation)?.Cause ?? LogQuestion.Owner;

    /// <summary>Takes the relation or statement called <paramref name="name"/>, or null where there is none.</summary>
    public static TakesReading? Taking(string name) =>
        Statements.All.TryGetValue(name, out var stated) ? stated
        : Named.FirstOrDefault(named => named.Name == name) is not { } relation ? null
        : (space, subject, against, _) =>
            (relation.Of is { } of ? of(space, subject) : relation.Among is { } among ? among(space, subject, against!)
                : relation.Between!(space, subject, Subject.Each(against?.Word))) is { } reading ? [reading] : null;

    /// <summary>The named relation called <paramref name="name"/>.</summary>
    public static NamedRelation Relation(string name) => Named.Single(relation => relation.Name == name);
}
