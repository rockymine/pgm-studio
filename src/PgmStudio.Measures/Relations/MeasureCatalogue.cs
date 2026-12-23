using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>One kind of a measure: its name, its kind, the unit it answers in and the method on the build record that takes it.</summary>
/// <param name="Measure">One of the agreed measure names.</param>
/// <param name="Kind">How this kind takes the measure.</param>
/// <param name="Unit">What the answer counts.</param>
/// <param name="Kernel">The type holding the method.</param>
/// <param name="Method">The method that takes it.</param>
/// <param name="Read">Takes it for a criterion, or null where none asks.</param>
/// <param name="EveryPiece">Whether it needs every piece of the map laid.</param>
public sealed record MeasureKind(string Measure, string Kind, string Unit, Type Kernel, string Method, TakesReading? Read = null, bool EveryPiece = false);

/// <summary>A relation named once over a measure kind, which a criterion names with no value to set.</summary>
/// <param name="Name">The relation's name.</param>
/// <param name="Measure">The measure it reads.</param>
/// <param name="Kind">The kind of that measure it reads.</param>
/// <param name="Of">The method answering it of one subject, or null.</param>
/// <param name="Between">The method answering it between two subjects, or null.</param>
public sealed record NamedRelation(
    string Name, string Measure, string Kind,
    Func<Space, Subject, Reading?>? Of = null, Func<Space, Subject, Subject, Reading?>? Between = null);

/// <summary>Every measure the studio takes over the build record, each kind once, with the one method that takes it.</summary>
public static class MeasureCatalogue
{
    /// <summary>The five agreed measures; a kind joins the catalogue once a method takes it over the record.</summary>
    public static readonly IReadOnlyList<string> Agreed = ["distance", "extent", "heightDifference", "cover", "sight"];

    /// <summary>Every kind taken over the record.</summary>
    public static readonly IReadOnlyList<MeasureKind> All =
    [
        new("distance", "straight", "blocks", typeof(Distance), nameof(Distance.Between)),
        new("distance", "steps", "steps", typeof(Distance), nameof(Distance.ToNearest)),
        new("heightDifference", "local", "blocks", typeof(HeightDifference), nameof(HeightDifference.Local)),
        new("heightDifference", "area", "blocks", typeof(HeightDifference), nameof(HeightDifference.OfThings)),
        new("heightDifference", "beside", "blocks", typeof(HeightDifference), nameof(HeightDifference.Beside)),
        new("heightDifference", "across", "blocks", typeof(HeightDifference), nameof(HeightDifference.Across), Readings.Tilt),
        new("heightDifference", "along", "blocks", typeof(HeightDifference), nameof(HeightDifference.Along), Readings.Climb),
        new("heightDifference", "walked", "degrees", typeof(Ways), nameof(Ways.Steepest), PlacedReadings.Steepness),
        new("heightDifference", "stepped", "blocks", typeof(Steps), nameof(Steps.Along), StepReadings.Stepped(WalkAim.Careful)),
        new("heightDifference", "stepped off its end", "blocks", typeof(Steps), nameof(Steps.Off), StepReadings.OffItsEnd),
        new("heightDifference", "stepped off", "blocks", typeof(Steps), nameof(Steps.Off), StepReadings.OffTheRegion),
        new("heightDifference", "stepped on the way out", "blocks", typeof(Steps), nameof(Steps.LeastOut), StepReadings.OutOfTheRoom),
        new("heightDifference", "level round it", "columns", typeof(Lookout), nameof(Lookout.Rise), SightReadings.Platform),
        new("heightDifference", "lip", "blocks", typeof(GroundJoins), nameof(GroundJoins.Lips), Readings.Lips),
        new("heightDifference", "flat face", "blocks", typeof(GroundJoins), nameof(GroundJoins.FlatFaces), Readings.FlatFaces),
        new("distance", "walked", "blocks", typeof(Distance), nameof(Distance.Walked)),
        new("distance", "walked to own", "blocks", typeof(Ways), nameof(Ways.Shortest), PlacedReadings.ToOwn),
        new("distance", "walked to enemy", "blocks", typeof(Ways), nameof(Ways.Shortest), PlacedReadings.ToEnemy),
        new("distance", "placed by own team", "blocks", typeof(TeamWays), nameof(TeamWays.All), TeamReadings.PlacedByOwn(WalkAim.Reach)),
        new("distance", "unreached", "things", typeof(TeamWays), nameof(TeamWays.All), TeamReadings.Unreached(WalkAim.Reach)),
        new("distance", "unreached spare", "things", typeof(TeamWays), nameof(TeamWays.All), TeamReadings.SpareUnreached(WalkAim.Reach)),
        new("distance", "beyond the kit", "things", typeof(TeamWays), nameof(TeamWays.All), TeamReadings.BeyondTheKit(WalkAim.Reach)),
        new("distance", "longer past", "blocks", typeof(WaysPast), nameof(WaysPast.Of), PastReadings.Longer(WalkAim.Reach)),
        new("distance", "placed past", "blocks", typeof(WaysPast), nameof(WaysPast.Of), PastReadings.Placed(WalkAim.Reach)),
        new("extent", "past", "blocks", typeof(WaysPast), nameof(WaysPast.Width), PastReadings.Width(WalkAim.Reach)),
        new("extent", "past to a wool", "blocks", typeof(WaysPast), nameof(WaysPast.Width), PastReadings.WidthToWools(WalkAim.Reach)),
        new("distance", "walked to crossing", "blocks", typeof(CrossingWays), nameof(CrossingWays.From), RegionReadings.ToCrossing),
        new("distance", "to line", "blocks", typeof(Ways), nameof(Ways.ToLine), PlacedReadings.ToLine),
        new("distance", "from doors", "columns", typeof(RoomFloor), nameof(RoomFloor.Doors), PlacedReadings.FromDoors),
        new("distance", "to open sky", "blocks", typeof(Lookout), nameof(Lookout.Of), SightReadings.ToOpenSky),
        new("distance", "to nearest copy", "blocks", typeof(Copies), nameof(Copies.Closest), EveryPiece: true),
        new("distance", "held", "blocks", typeof(Distance), nameof(Distance.Unheld), Readings.Unheld),
        new("distance", "held at corner", "blocks", typeof(Distance), nameof(Distance.Unheld), Readings.HeldAtCorner),
        new("distance", "unwalked", "places", typeof(Distance), nameof(Distance.Standing), Readings.Unwalked),
        new("distance", "across", "columns", typeof(Distance), nameof(Distance.Across), Readings.Across),
        new("distance", "touching", "blocks", typeof(Distance), nameof(Distance.Touching)),
        new("distance", "at corners", "pieces", typeof(BuildZones), nameof(BuildZones.Corners), ZoneReadings.Corners),
        new("distance", "zone walked to", "columns", typeof(BuildZones), nameof(BuildZones.Reached), ZoneReadings.Reached),
        new("distance", "zone to rooms", "blocks", typeof(BuildZones), nameof(BuildZones.Rooms), ZoneReadings.ToRooms),
        new("distance", "beside", "columns", typeof(Distance), nameof(Distance.Beside)),
        new("extent", "box", "blocks", typeof(Extent), nameof(Extent.Box)),
        new("extent", "front", "blocks", typeof(Extent), nameof(Extent.Front)),
        new("extent", "breadth", "blocks", typeof(Extent), nameof(Extent.Breadth)),
        new("extent", "neck", "times", typeof(Necks), nameof(Necks.Find), PlacedReadings.Narrowing),
        new("extent", "team land", "share", typeof(TeamLands), nameof(TeamLands.Of), PlacedReadings.Behind),
        new("extent", "floor", "blocks", typeof(RoomFloor), nameof(RoomFloor.Under)),
        new("extent", "pits", "columns", typeof(Extent), nameof(Extent.Pits), ZoneReadings.Pits),
        new("extent", "void", "columns", typeof(Extent), nameof(Extent.Void)),
        new("extent", "zone over void", "columns", typeof(BuildZones), nameof(BuildZones.OverVoid), ZoneReadings.OverVoid),
        new("extent", "slits", "blocks", typeof(BuildZones), nameof(BuildZones.Slits), ZoneReadings.Slits),
        new("extent", "zone ends", "blocks", typeof(BuildZones), nameof(BuildZones.Front), ZoneReadings.Ends),
        new("extent", "crossings", "rows", typeof(BuildZones), nameof(BuildZones.Front), ZoneReadings.Crossings),
        new("extent", "faces", "faces", typeof(Extent), nameof(Extent.Faces), PlacedReadings.FacesOnVoid),
        new("extent", "laid over", "blocks", typeof(Losses), nameof(Losses.Of), Readings.LaidOver),
        new("extent", "lost", "blocks", typeof(Losses), nameof(Losses.Of), Readings.Lost, EveryPiece: true),
        new("extent", "share lost", "percent", typeof(Losses), nameof(Losses.Share), Readings.ShareLost, EveryPiece: true),
        new("extent", "share lost by a prop", "percent", typeof(Losses), nameof(Losses.Share), Readings.PropsShareLost, EveryPiece: true),
        new("extent", "within", "columns", typeof(Extent), nameof(Extent.Within), Readings.Within),
        new("extent", "inside", "columns", typeof(Extent), nameof(Extent.Inside), Readings.Inside),
        new("extent", "goal's own material", "blocks", typeof(Extent), nameof(Extent.Selected), GoalReadings.OwnMaterial),
        new("extent", "lost to a goal", "blocks", typeof(Losses), nameof(Losses.Of), GoalReadings.LostToGoal, EveryPiece: true),
        new("extent", "lost by a goal", "blocks", typeof(Losses), nameof(Losses.Of), GoalReadings.LostToOther, EveryPiece: true),
        new("extent", "unlike its image", "columns", typeof(Images), nameof(Images.Unlike), Readings.UnlikeItsImage),
        new("extent", "count", "regions", typeof(RegionCount), nameof(RegionCount.Of), RegionReadings.Count),
        new("extent", "count shared", "regions", typeof(RegionCount), nameof(RegionCount.Of), RegionReadings.Shared),
        new("extent", "count of each team", "regions", typeof(RegionCount), nameof(RegionCount.ByTeam), RegionReadings.OfEachTeam),
        new("extent", "teams", "teams", typeof(RegionCount), nameof(RegionCount.ByTeam), RegionReadings.Teams),
        new("extent", "widest front line", "blocks", typeof(RegionWidth), nameof(RegionWidth.Widest), RegionReadings.WidestFrontLine),
        new("extent", "front line width", "blocks", typeof(FrontLines), nameof(FrontLines.Of), RegionReadings.FrontLineWidth),
        new("extent", "front line share", "share", typeof(FrontLines), nameof(FrontLines.Of), RegionReadings.FrontLineShare),
        new("extent", "hole width", "blocks", typeof(HoleWidths), nameof(HoleWidths.Narrowest), RegionReadings.HoleWidth),
        new("extent", "zone width", "blocks", typeof(StatedZones), nameof(StatedZones.Across), RegionReadings.ZoneWidth),
        new("extent", "wall mouth", "blocks", typeof(WallMouths), nameof(WallMouths.Of), RegionReadings.WallMouth),
        new("extent", "void closed", "columns", typeof(EnclosureVoids), nameof(EnclosureVoids.Of), Readings.VoidClosed),
        new("distance", "between teams", "blocks", typeof(IslandGaps), nameof(IslandGaps.Of), RegionReadings.TeamGap),
        new("distance", "between islands", "blocks", typeof(IslandGaps), nameof(IslandGaps.Of), RegionReadings.Hop),
        new("extent", "narrowest lane", "blocks", typeof(LaneSizes), nameof(LaneSizes.Of), RegionReadings.NarrowestLane),
        new("extent", "longest lane", "blocks", typeof(LaneSizes), nameof(LaneSizes.Of), RegionReadings.LongestLane),
        new("extent", "middle zone across", "blocks", typeof(RegionWidth), nameof(RegionWidth.MiddleZone), RegionReadings.MiddleAcross),
        new("extent", "middle zone along", "blocks", typeof(RegionWidth), nameof(RegionWidth.MiddleZone), RegionReadings.MiddleAlong),
        new("extent", "middle zone needed", "blocks", typeof(RegionWidth), nameof(RegionWidth.Needed), RegionReadings.MiddleNeeded),
        new("extent", "stacks", "stacks", typeof(Contents), nameof(Contents.Chests), Readings.Stacks),
        new("extent", "parts over the ground", "parts", typeof(Contents), nameof(Contents.Parts), Readings.Parts),
        new("extent", "turns unused", "turns", typeof(Copies), nameof(Copies.Unused), Readings.TurnsUnused, EveryPiece: true),
        new("extent", "uneditable", "columns", typeof(Uneditable), nameof(Uneditable.Patches), TeamReadings.Uneditable),
        new("cover", "up", "blocks", typeof(Cover), nameof(Cover.Over)),
        new("cover", "under", "blocks", typeof(Cover), nameof(Cover.Under)),
        new("cover", "inside", "places", typeof(Cover), nameof(Cover.Inside)),
        new("cover", "faces", "faces", typeof(Cover), nameof(Cover.Faces)),
        new("sight", "turned", "degrees", typeof(Ways), nameof(Ways.Out), PlacedReadings.Turned),
        new("sight", "around", "share", typeof(Lookout), nameof(Lookout.Of), SightReadings.Around),
        new("sight", "ahead", "share", typeof(Lookout), nameof(Lookout.Approaches), SightReadings.Ahead),
        new("sight", "line", "seen", typeof(Sightline), nameof(Sightline.Sees)),
    ];

    /// <summary>Every named relation, each read off one kind above.</summary>
    public static readonly IReadOnlyList<NamedRelation> Named =
    [
        new("floats", "distance", "steps", Of: Relations.Floats),
        new("standsOnGround", "heightDifference", "local", Of: Relations.StandsOnGround),
        new("meetsNothingAtCornersAlone", "distance", "steps", Of: Relations.MeetsNothingAtCornersAlone),
        new("liesLevel", "heightDifference", "beside", Of: Relations.LiesLevel),
        new("floatsWithWhatItTouches", "distance", "steps", Of: Relations.FloatsWithWhatItTouches),
        new("absent", "extent", "box", Of: Relations.Absent),
        new("reachableOnFoot", "distance", "walked", Of: Relations.ReachableOnFoot),
        new("openToTheSky", "cover", "up", Of: Relations.OpenToTheSky),
        new("underNoThing", "cover", "up", Of: Relations.UnderNoThing),
        new("rootsInSoil", "cover", "under", Of: Relations.RootsInSoil),
        new("sharesNoFace", "distance", "touching", Between: Relations.SharesNoFace),
        new("standsApartFrom", "distance", "beside", Between: Relations.StandsApartFrom),
        new("enteredOnFoot", "distance", "walked", Of: Relations.EnteredOnFoot),
        new("floorHidden", "cover", "faces", Of: Relations.FloorHidden),
        new("bedrockHidden", "cover", "faces", Of: Relations.BedrockHidden),
        new("groundPainted", "cover", "up", Of: Relations.GroundPainted),
        new("bedrockWhereAllowed", "extent", "box", Of: Relations.BedrockWhereAllowed),
        new("surfaceOneCourse", "cover", "under", Of: Relations.SurfaceOneCourse),
        new("holdsAnObjective", "extent", "box", Of: Relations.HoldsAnObjective),
        new("notRounded", "extent", "box", Of: Relations.NotRounded),
        new("nearestCopyTurned", "distance", "to nearest copy", Of: Relations.NearestCopyTurned),
        new("fluidHeld", "cover", "faces", Of: Relations.FluidHeld),
        new("fluidJoined", "cover", "faces", Of: Relations.FluidJoined),
        new("voidAtWalls", "extent", "faces", Of: Relations.VoidAtWalls),
        new("doorsMeetGround", "distance", "from doors", Of: Relations.DoorsMeetGround),
        new("doorFloorLevel", "heightDifference", "local", Of: Relations.DoorFloorLevel),
        new("zoneBehindDoor", "extent", "box", Of: Relations.ZoneBehindDoor),
        new("walksOut", "distance", "walked", Of: Relations.WalksOut),
        new("pointClear", "extent", "box", Of: Relations.PointClear),
        new("sharesFloorWidth", "extent", "floor", Of: Relations.SharesFloorWidth),
        new("centredOnFloor", "extent", "floor", Of: Relations.CentredOnFloor),
        new("walkableBetween", "distance", "walked", Between: Relations.WalkableBetween),
        new("inSightOf", "sight", "line", Between: Relations.InSightOf),
    ];

    /// <summary>Takes the relation or measure kind called <paramref name="reads"/>, or null where no criterion is judged by it.</summary>
    public static TakesReading? Taking(string? reads)
    {
        if (reads is not null && Statements.All.TryGetValue(reads, out var stated)) return stated;
        if (Named.FirstOrDefault(relation => relation.Name == reads) is not { } relation)
            return All.FirstOrDefault(kind => $"{kind.Measure} {kind.Kind}" == reads)?.Read;
        return (space, subject, against, _) =>
            (relation.Of is { } of ? of(space, subject) : relation.Between!(space, subject, Subject.Each(against))) is { } reading ? [reading] : null;
    }

    /// <summary>Whether what <paramref name="reads"/> names can be read only once every piece is laid.</summary>
    public static bool OverEveryPiece(string? reads)
    {
        var relation = Named.FirstOrDefault(named => named.Name == reads);
        return All.Any(kind => kind.EveryPiece && (relation is null ? $"{kind.Measure} {kind.Kind}" == reads : (kind.Measure, kind.Kind) == (relation.Measure, relation.Kind)));
    }

    /// <summary>The named relation called <paramref name="name"/>.</summary>
    public static NamedRelation Relation(string name) => Named.Single(relation => relation.Name == name);
}
