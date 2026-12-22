using PgmStudio.Build.Houses;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>What is said of a whole stage once its last piece is built.</summary>
public static class StageAnswers
{
    /// <summary>What is said of the game pieces: rooms in the studio's own shell, moved monuments, high goals, shared tint.</summary>
    public static IEnumerable<Finding> OfGamePieces(BuildSite site) =>
        [.. OwnShells(site), .. MovedMonuments(site), .. OverTheBuildHeight(site), .. TintOverSharedGround(site)];

    /// <summary>The capture points whose pad or sky marker holds no block that takes a team's colour.</summary>
    public static IEnumerable<Finding> CapturePointsShowColour(VoxelWorld world, Standing standing)
    {
        foreach (var point in standing.Intent.ControlPoints ?? [])
            foreach (var (region, box) in new[] { ("capture pad", standing.PadOf(point)), ("objective marker", standing.MarkerOf(point)) })
            {
                if (box is not { } display || display.Blocks().Any(at => Blocks.Is(world.GetBlock(at.X, at.Y, at.Z).Id, BlockTag.Recoloured))) continue;
                yield return new Finding(ObjectiveRules.PointNeverChangesColour,
                    $"the {region} of the capture point from ({display.MinX}, {display.MinZ}) "
                    + $"to ({display.LastX}, {display.LastZ}) has no block that takes the team colour",
                    Severity.Complaint, Field: "control_points",
                    Subjects: point.Name.Length > 0 ? [point.Name] : null);
            }
    }

    /// <summary>The things of the sketch that share courses with a piece built on their columns.</summary>
    public static IEnumerable<Finding> ThingsInStamps(BuildSite site)
    {
        var spans = TerrainBuilder.SpansOf(site.Ground.Columns, site.Ground.ThingLayers);
        var clear = HeightDifference.AtLeast(site.Log, 1);
        return from layer in site.Ground.ThingLayers
               let thing = site.Ground.Things.First(thing => thing.Layers.Contains(layer))
               where site.Terrain.SurfaceByLayer.ContainsKey(layer)
               from cell in site.Terrain.SurfaceByLayer[layer].Keys
               let stamp = StampAt(site, clear, cell)
               where stamp is not null && SharesACourse(site, cell, spans.GetValueOrDefault((layer, cell.X, cell.Z)) ?? [])
               group cell by (Thing: thing.Id, stamp.Value.Kind, stamp.Value.Unit) into shared
               orderby shared.Count() descending
               select new Finding(SketchRules.ThingInBuilt,
                   $"thing '{shared.Key.Thing}' and {shared.Key.Kind} '{shared.Key.Unit}' share the courses of {shared.Count()} "
                   + $"column{(shared.Count() == 1 ? "" : "s")}, first at ({shared.First().X}, {shared.First().Z})",
                   Severity.Complaint, Subjects: [shared.Key.Thing, shared.Key.Unit]);
    }

    private static PieceId? StampAt(BuildSite site, IReadOnlySet<PieceId> clear, (int X, int Z) cell) =>
        site.Log.StackAt(cell.X, cell.Z).Select(held => (PieceId?)held.Piece)
            .LastOrDefault(piece => piece is { Built: true, Kind: not PieceKinds.Observer } owner && !site.Ground.ThingPieces.Contains(owner) && !clear.Contains(owner));

    private static bool SharesACourse(BuildSite site, (int X, int Z) cell, IReadOnlyList<(int Floor, int Top)> spans)
    {
        if (spans.Count == 0 || !site.Terrain.Ground.TryGetValue(cell, out var ground)) return false;
        var top = ground;
        while (top < VoxelWorld.MaxHeight && site.World.GetBlock(cell.X, top, cell.Z).Id != Blocks.Air
               && site.Log.BlockAt(cell.X, top, cell.Z) is not { Piece.Kind: PieceKinds.Snow }) top++;
        return spans.Any(span => span.Floor <= top && ground < span.Top);
    }

    private static IEnumerable<Finding> OwnShells(BuildSite site)
    {
        var (wool, spawn) = site.Map.Options.Shells;
        var wools = (site.Map.Intent.Wools ?? []).Select(room => (room.Stamp, room.House));
        var spawns = site.Map.Intent.Spawns.Select(room => (room.Stamp, room.House));
        return [.. OwnShell("wool", wools, wool, HouseStyle.Wool), .. OwnShell("spawn", spawns, spawn, HouseStyle.Spawn)];
    }

    private static IEnumerable<Finding> OwnShell(string kind, IEnumerable<(PieceId Piece, RoomHouse? House)> rooms, HouseStyle? stated, HouseStyle shipped)
    {
        var plain = rooms.Where(room => RoomStyleScope.StyleOf(room.House, stated, shipped) is { } style
            && (ReferenceEquals(style, shipped) || HouseStyleJson.Serialize(style) == HouseStyleJson.Serialize(shipped))).ToList();
        if (plain.Count == 0) yield break;
        yield return new Finding(RoomFrameRules.BedrockBox,
            plain.Count == 1 ? $"1 {kind} room has no house of its own" : $"{plain.Count} {kind} rooms have no house of their own",
            Severity.Complaint, Field: $"roomStyles.{kind}", Subjects: [.. plain.Select(room => room.Piece.Unit).Distinct()]);
    }

    private static IEnumerable<Finding> MovedMonuments(BuildSite site)
    {
        foreach (var wool in site.Map.Intent.Wools ?? [])
            foreach (var stated in wool.Monuments)
                if (site.Standing.MonumentsOf(wool).FirstOrDefault(monument => monument.Team == stated.Team) is { Location: var carried }
                    && Cell(stated.Location) != Cell(carried))
                    yield return new Finding(ObjectiveRules.MonumentDerived,
                        $"wool monument of '{stated.Team}' on the wool of '{wool.Owner}' is authored at "
                        + $"{Cell(stated.Location)} and built at ({carried.X}, {carried.Y}, {carried.Z})",
                        Severity.Complaint, Subjects: [wool.Owner]);

        static (int X, int Y, int Z) Cell(Pt at) => (Column.AxisHolding(at.X), Column.AxisHolding(at.Y), Column.AxisHolding(at.Z));
    }

    private static IEnumerable<Finding> OverTheBuildHeight(BuildSite site)
    {
        var (standing, limit) = (site.Standing, site.Standing.BuiltHeight);
        var goals = (site.Map.Intent.Destroyables ?? []).Select(goal => ("monument", goal.GoalName, goal.Stamp, Box: standing.BoxOf(goal)))
            .Concat((site.Map.Intent.Cores ?? []).Select(core => ("core", core.GoalName, core.Stamp, Box: standing.BoxOf(core))));
        foreach (var (kind, name, piece, box) in goals)
            if (box is { } stands && stands.LastY > limit)
                yield return new Finding(ObjectiveRules.OverBuildCeiling,
                    $"{kind} '{name}' tops out at y{stands.LastY}, more than the build ceiling of y{limit}",
                    Severity.Complaint, Subjects: [piece.Unit]);
    }

    private static IEnumerable<Finding> TintOverSharedGround(BuildSite site) =>
        TeamTerritory.Shared(site.Terrain.SurfaceTop.Keys, site.Map.Intent)
            .Where(island => island.Cells.Any(cell => Materials.TintsByTeam(site.Map.Options.Paint.At(SketchLayer.GroundId, cell.X, cell.Z).Theme)))
            .Select(island => new Finding(TerrainThemeRules.TintOverSharedGround,
                $"island '{island.Island}' of {island.Cells.Count} cells has the spawns of "
                + $"{string.Join(" and ", island.Teams.Select(team => $"'{team}'"))} "
                + "and is painted with a team colour pattern",
                Severity.Complaint, Field: $"islandTeams.{island.Island}", Subjects: [.. island.Teams]));
}
