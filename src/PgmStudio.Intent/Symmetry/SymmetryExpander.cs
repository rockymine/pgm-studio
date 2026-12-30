namespace PgmStudio.Intent;

using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

/// <summary>Lays every piece an author stated on the sides they left out.</summary>
public static class SymmetryExpander
{
    /// <summary>The intent as it is played: every piece of every side, each with an id and a stamp.</summary>
    public static MapIntent Played(this MapIntent intent) => PlayIds.Assign(MarkersSettled(PieceNames.Assign(Expand(intent))));

    /// <summary>The intent with the images of a whole kind of piece for each team that states none of it.</summary>
    public static MapIntent Expand(MapIntent intent)
    {
        if (intent.Symmetry is not { Order: > 1 } fold) return intent;

        // Teams the author listed win; otherwise derive count from the symmetry and synthesize them (§4),
        // so "symmetry + one spawn" is a complete map. Orbit positions map onto this team list in order.
        var teams = TeamsOf(intent, fold.Order);
        if (teams.Count <= 1 && !intent.IsFreeForAll)
            return intent with
            {
                ControlPoints = FillControlPoints(intent.ControlPoints, teams, fold),
                Flags = FillFlags(intent.Flags, teams, fold),
                Spawners = FillSpawners(intent.Spawners, fold),
            };
        var authored = intent;
        intent = PieceNames.Assign(intent);

        // `with`, never a fresh MapIntent: a rebuild that names its fields drops every slice added after it
        // was written, which is exactly what happened — destroyables, cores, island teams and the plan's
        // stamped structures were all deleted here, silently, on any intent carrying a symmetry.
        return intent with
        {
            Teams = teams,
            Spawns = FillSpawns(intent.Spawns, teams, fold),
            Starts = FillStarts(intent.Starts, fold),
            Build = OrbitBuild(intent.Build, fold),
            WaterLanes = OrbitWaterLanes(intent.WaterLanes, fold),
            Wools = FillWools(intent.Wools, teams, fold),
            Destroyables = FillDestroyables(intent.Destroyables, teams, fold),
            Cores = FillCores(intent.Cores, teams, fold),
            ControlPoints = FillControlPoints(intent.ControlPoints, teams, fold),
            Flags = FillFlags(intent.Flags, teams, fold),
            RedstoneLines = Laid(authored.RedstoneLines, intent.RedstoneLines, line => line.Stamp, (line, k) => line.Image(fold, k),
                line => [new(line.X1, line.Z1), new(line.X2, line.Z2)], fold),
            IronCubes = Laid(authored.IronCubes, intent.IronCubes, cube => cube.Stamp, (cube, k) => cube.Image(fold, k) with { Id = "" },
                cube => [new(cube.MinX, cube.MinZ)], fold),
            Walls = Laid(authored.Walls, intent.Walls, wall => wall.Stamp, (wall, k) => wall.Image(fold, k) with { Id = "" },
                wall => [.. wall.Corners().Select(corner => (Column)corner)], fold),
            Chests = Laid(authored.Chests, intent.Chests, chest => chest.Stamp, (chest, k) => chest.Image(fold, k) with { Id = "" },
                chest => [new(chest.X, chest.Z)], fold),
            ScoreBoxes = FillScoreBoxes(intent.ScoreBoxes, teams, fold),
            Zones = FillZones(intent.Zones, teams, fold),
            Spawners = FillSpawners(intent.Spawners, fold),
        };
    }

    private static MapIntent MarkersSettled(MapIntent intent)
    {
        var fold = intent.Symmetry ?? Fold.None;
        return intent with
        {
            Spawns = [.. intent.Spawns.Select(spawn =>
            {
                var marker = spawn.Point.PadMarker(fold, spawn.Stamp.Image);
                return spawn with { X = marker.X, Z = marker.Z };
            })],
            Wools = intent.Wools is { } wools
                ? [.. wools.Select(wool => wool with { Spawn = wool.Spawn.Moved(wool.Spawn.Point.PadMarker(fold, wool.Stamp.Image)) })] : null,
        };
    }

    // ── team synthesis ──────────────────────────────────────────────────────────────────
    // No teams listed → derive count from the symmetry order and assign palette colours. Team 0's id is
    // anchored to whatever the author authored against (their one spawn/wool) so the orbit attaches to it.
    /// <summary>The teams a map with <paramref name="order"/> symmetry images plays, in orbit order: the ones the
    /// intent lists, or one per image named from the team palette.</summary>
    public static List<TeamDef> TeamsOf(MapIntent intent, int order) =>
        intent.Teams is { Count: > 0 } provided ? provided : intent.IsFreeForAll ? [] : SynthesizeTeams(intent, order);

    private static List<TeamDef> SynthesizeTeams(MapIntent intent, int order)
    {
        var colors = TeamPalette.Take(order);
        var anchorId = intent.Spawns.FirstOrDefault()?.Team
                       ?? intent.Wools?.FirstOrDefault()?.Owner;
        var teams = new List<TeamDef>();
        for (var i = 0; i < colors.Count; i++)
        {
            var color = colors[i];
            // Non-anchor palette teams take the corpus/template `<colour>-team` id (the anchor keeps the
            // intent's id, which the UI already suffixes); IntentNaming.Slug strips `-team` for derived ids.
            var id = i == 0 && !string.IsNullOrWhiteSpace(anchorId) ? anchorId! : color.Replace(' ', '-') + "-team";
            teams.Add(new TeamDef { Id = id, Name = TeamPalette.Label(color), Color = color });
        }
        return teams;
    }

    // ── build areas + holes ─────────────────────────────────────────────────────────────────
    // Orbit every authored build rect (and every no-build hole) onto the other sides, dedup by (rounded)
    // bounds — a centre/axis piece maps onto itself and collapses, an off-axis footprint/bridge/hole fills
    // its partner(s). Overlaps between distinct rects are left to the union (PGM tolerates them); build
    // areas carry no team. Holes orbit so a symmetric map keeps symmetric cutouts.
    private static BuildIntent? OrbitBuild(BuildIntent? build, Fold fold)
    {
        if (build is not { } b) return build;
        if (b.Areas.Count == 0 && b.Holes.Count == 0) return build;
        // `with`, not a named rebuild — see the MapIntent-level comment above: a field this method does not
        // name keeps its value instead of being dropped on every symmetric map.
        return b with { Areas = OrbitAreas(b.Areas, fold), Holes = OrbitRings(b.Holes, fold) };
    }

    // Lanes orbit exactly as build areas do — same rects, same dedup — so a lane drawn on one side opens on
    // every side at once. A lane straddling the axis maps onto itself and collapses to one.
    private static WaterLaneIntent? OrbitWaterLanes(WaterLaneIntent? lanes, Fold fold)
    {
        if (lanes is not { Rects.Count: > 0 } l) return lanes;
        return new WaterLaneIntent { Rects = OrbitAreas(l.Rects, fold) };
    }

    /// <summary>The areas that are no image of an earlier one under <paramref name="symmetry"/>, in their order.</summary>
    public static List<PieceArea> Authored(this IEnumerable<PieceArea> areas, Fold? symmetry)
    {
        var authored = new List<PieceArea>();
        foreach (var area in areas)
            if (symmetry is null || !Enumerable.Range(1, symmetry.Order - 1).Any(step => authored.Any(earlier => earlier.Image(symmetry, step).SameGround(area))))
                authored.Add(area);
        return authored;
    }

    private static List<PieceArea> OrbitAreas(List<PieceArea> areas, Fold fold) =>
        OrbitRings(areas, fold, image => image with { Id = "", StampsOff = null });

    private static List<T> OrbitRings<T>(List<T> rings, Fold fold, Func<T, T>? unnamed = null) where T : RegionRing
    {
        var held = new List<T>();
        foreach (var ring in rings)
            for (var k = 0; k < fold.Order; k++)
            {
                var image = ring.Image(fold, k);
                if (!held.Any(kept => kept.SameGround(image))) held.Add(k == 0 || unnamed is null ? image : unnamed(image));
            }
        return held;
    }

    private static List<T> Carried<T>(List<T> stated, Func<T, string> ownerOf, List<TeamDef> teams, Fold fold, Func<T, TeamDef, int, T> image)
    {
        var result = new List<T>(stated);
        var have = new HashSet<string>(stated.Select(piece => IntentNaming.TeamId(ownerOf(piece))));
        foreach (var unit in stated.GroupBy(ownerOf))
        {
            var index = IndexOfTeam(teams, unit.Key);
            if (index < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var team = teams[(index + k) % teams.Count];
                if (have.Add(IntentNaming.TeamId(team.Id))) result.AddRange(unit.Select(piece => image(piece, team, k)));
            }
        }
        return result;
    }

    private static List<StartIntent>? FillStarts(List<StartIntent>? authored, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var result = new List<StartIntent>(authored);
        foreach (var start in authored)
            for (var k = 1; k < fold.Order; k++)
            {
                var at = start.Point.Image(fold, k);
                if (result.Any(seen => ((Vec3)seen.Point).Beside(at, 1))) continue;
                var marker = at.PadMarker(fold, k);
                result.Add(start with { X = marker.X, Z = marker.Z, Turn = fold.YawImage(start.Turn, k) });
            }
        return result;
    }

    private static List<SpawnIntent> FillSpawns(List<SpawnIntent> authored, List<TeamDef> teams, Fold fold) =>
        Carried(authored, spawn => spawn.Team, teams, fold, (src, team, k) => src with
        {
            X = src.Point.Image(fold, k).X, Z = src.Point.Image(fold, k).Z,
            Team = team.Id,
            Id = "", Stamp = src.Stamp.At(k),
            Reflected = src.Reflected != fold.Reflects(k),
            Protection = [.. src.Protection.Select(ring => ring.Image(fold, k))],
            Turn = fold.YawImage(src.Turn, k),
            House = src.House?.Image(fold, k),
            Iron = [.. src.Iron.Select(iron => iron.Image(fold, k))],
            Doors = [.. src.Doors.Select(door => door.Image(fold, k))],
        });

    private static MonumentIntent MonumentImage(MonumentIntent monument, List<TeamDef> teams, Fold fold, int k)
    {
        var turned = monument with { Team = RemapTeam(teams, monument.Team, k) };
        if (!monument.Placed) return turned;
        var at = monument.Location.BlockImage(fold, k);
        return turned with { X = at.X, Z = at.Z };
    }

    private static List<WoolIntent>? FillWools(List<WoolIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var carried = Carried(authored, wool => wool.Owner, teams, fold, (src, owner, k) => src with
        {
            Owner = owner.Id,
            Id = "", Stamp = src.Stamp.At(k),
            Reflected = src.Reflected != fold.Reflects(k),
            Protection = [.. src.Protection.Select(ring => ring.Image(fold, k))],
            House = src.House?.Image(fold, k),
            Doors = [.. src.Doors.Select(door => door.Image(fold, k))],
            Spawn = src.Spawn.Moved(src.Spawn.Point.Image(fold, k)),
            Monuments = [.. src.Monuments.Select(m => MonumentImage(m, teams, fold, k))],
        });
        return [.. authored, .. Coloured(authored, [.. carried.Skip(authored.Count)], teams)];
    }

    /// <summary>The wools <paramref name="added"/> to <paramref name="standing"/>, each in a colour no other wool has.</summary>
    public static IEnumerable<WoolIntent> Coloured(List<WoolIntent> standing, List<WoolIntent> added, List<TeamDef> teams)
    {
        string TeamColor(string owner) => WoolColors.Nearest(teams.FirstOrDefault(team => team.Id == owner)?.Color ?? "");
        var taken = new HashSet<string>(standing.Select(wool => wool.Color.Length > 0 ? WoolColors.Nearest(wool.Color) : TeamColor(wool.Owner)));
        var owners = new HashSet<string>(standing.Select(wool => wool.Owner));
        foreach (var wool in added)
        {
            var own = TeamColor(wool.Owner);
            if (owners.Add(wool.Owner) && (own.Length == 0 || taken.Add(own))) { yield return wool with { Color = "" }; continue; }
            var dye = PieceDefaults.Dyes.FirstOrDefault(candidate => !taken.Contains(candidate)) ?? PieceDefaults.Dyes[0];
            taken.Add(dye);
            yield return wool with { Color = dye };
        }
    }

    private static List<DestroyableIntent>? FillDestroyables(
        List<DestroyableIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var names = TeamNames(teams, fold);
        var stated = authored.Select(goal => NamedMonument(goal, teams, names)).ToList();
        return Carried(stated, goal => goal.Owner, teams, fold, (src, owner, k) => src with
        {
            Owner = owner.Id,
            Id = "", Stamp = src.Stamp.At(k),
            Name = names(owner).Monument(src.Name, owner, k),
            Anchor = src.Anchor.AnchorImage((src.Extent.Width, src.Extent.Depth), fold, k),
            Size = src.Size?.Image(fold, k),
            Core = src.Core?.Image(fold, k),
            Box = src.Box?.Image(fold, k),
        });
    }

    private static DestroyableIntent NamedMonument(DestroyableIntent goal, List<TeamDef> teams, Func<TeamDef, SideNames> names)
    {
        if (goal.Name.Length > 0) return goal;
        var index = IndexOfTeam(teams, goal.Owner);
        return index < 0 ? goal : goal with { Name = names(teams[index]).Monument("", teams[index], 0) };
    }

    // PGM names an unnamed core for its team.
    private static List<CoreIntent>? FillCores(List<CoreIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var names = TeamNames(teams, fold);
        return Carried(authored, core => core.Owner, teams, fold, (src, owner, k) => src with
        {
            Owner = owner.Id,
            Id = "", Stamp = src.Stamp.At(k),
            Name = names(owner).Kept(src.Name, k),
            Anchor = src.Anchor.AnchorImage(ObjectiveFootprint.Core(src.Size), fold, k),
            Box = src.Box?.Image(fold, k),
        });
    }

    private static Func<TeamDef, SideNames> TeamNames(List<TeamDef> teams, Fold fold)
    {
        var held = new Dictionary<string, SideNames>();
        return team => held.TryGetValue(team.Id, out var names) ? names : held[team.Id] = new SideNames([], teams, fold);
    }

    private static List<ScoreBoxIntent>? FillScoreBoxes(List<ScoreBoxIntent>? authored, List<TeamDef> teams, Fold fold) =>
        authored is null ? null : Carried(authored, box => box.Team, teams, fold, (src, team, k) => src with
        {
            Stamp = src.Stamp.At(k), Team = team.Id, Box = src.Box.Image(fold, k),
            Door = src.Door is { } edge ? new StatedDoor(edge).Image(fold, k).Edge : null,
        });

    private static List<T> Laid<T>(
        List<T> written, List<T> pieces, Func<T, PieceId> stampOf, Func<T, int, T> image, Func<T, Column[]> corners, Fold fold)
    {
        var result = new List<T>(pieces);
        for (var at = 0; at < pieces.Count; at++)
        {
            var placedWithItsImages = !string.IsNullOrEmpty(stampOf(written[at]).Kind);
            if (placedWithItsImages) continue;
            var standing = pieces.Select(corners).ToList();
            for (var k = 1; k < fold.Order; k++)
            {
                var laid = image(pieces[at], k);
                var ends = corners(laid);
                if (standing.Any(other => Beside(other, ends) || Beside(other, [.. ends.Reverse()]))) continue;
                standing.Add(ends);
                result.Add(laid);
            }
        }
        return result;

        static bool Beside(Column[] first, Column[] second) =>
            first.Length == second.Length && first.Zip(second).All(pair => pair.First.StepsTo(pair.Second) <= 1);
    }

    private static List<ZoneIntent>? FillZones(List<ZoneIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var result = new List<ZoneIntent>();
        var owned = authored.Where(zone => zone.Team.Length > 0).ToList();
        var have = new HashSet<(string Id, string Team)>(owned.Select(zone => (zone.Id, zone.Team)));
        foreach (var zone in authored)
        {
            if (zone.Team.Length == 0) { result.Add(zone with { Area = OrbitRings(zone.Area, fold) }); continue; }
            result.Add(zone);
            var index = IndexOfTeam(teams, zone.Team);
            if (index < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var team = teams[(index + k) % teams.Count];
                if (!have.Add((zone.Id, team.Id))) continue;
                List<RegionRing> area = [.. zone.Area.Select(ring => ring.Image(fold, k))];
                if (!owned.Any(kept => kept.Team == team.Id && kept.Area.SequenceEqual(area)))
                    result.Add(zone with { Team = team.Id, Area = area });
            }
        }
        return result;
    }

    /// <summary>Generators copied by <paramref name="fold"/>, each image numbered on.</summary>
    public static List<SpawnerIntent>? FillSpawners(List<SpawnerIntent>? authored, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var result = new List<SpawnerIntent>(authored);
        static Pt Flat(SpawnerIntent spawner) => new(spawner.X, 0, spawner.Z);
        var placed = authored.Select(Flat).ToList();
        var names = authored.Select(spawner => spawner.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var src in authored)
            for (var k = 1; k < fold.Order; k++)
            {
                var at = Flat(src).Image(fold, k);
                if (placed.Any(seen => ((Vec3)seen).Beside(at, 1))) continue;
                var number = k + 1;
                while (!names.Add($"{src.Id}-{number}")) number++;
                var marker = at.PadMarker(fold, k);
                result.Add(src with { Id = $"{src.Id}-{number}", X = marker.X, Z = marker.Z });
                placed.Add(Flat(result[^1]));
            }
        return result;
    }

    /// <summary>Capture points copied by <paramref name="fold"/>, each image under the name of its side.</summary>
    public static List<ControlPointIntent>? FillControlPoints(List<ControlPointIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var names = new SideNames(authored.Select(point => point.Name), teams, fold);
        var result = PieceNames.Assign(authored);
        var placed = result.Select(p => ObjectiveFootprint.Anchored(p.Anchor, ObjectiveFootprint.ControlPoint(p.PadSize))).ToList();

        foreach (var src in result.ToList())
            for (var k = 1; k < fold.Order; k++)
            {
                var anchor = src.Anchor.AnchorImage(ObjectiveFootprint.ControlPoint(src.PadSize), fold, k);
                // An image overlapping a pad already placed is that pad: its own image, which about a centre on a
                // grid line is the middle pad one block over, or a point another authored one already holds.
                var pad = ObjectiveFootprint.Anchored(anchor, ObjectiveFootprint.ControlPoint(src.PadSize));
                if (placed.Any(seen => ShapeRelation.Of(seen, pad).Overlaps)) continue;
                placed.Add(pad);
                result.Add(src with
                {
                    Id = src.Id.Length > 0 ? $"{src.Id}-{k + 1}" : "",
                    Stamp = src.Stamp.At(k),
                    Name = names.Neutral(src.Name, k),
                    Anchor = anchor,
                });
            }
        return result;
    }

    private static List<FlagIntent>? FillFlags(List<FlagIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var names = new SideNames(authored.Select(flag => flag.Name), teams, fold);
        var postNames = new SideNames(authored.SelectMany(flag => flag.Posts).Select(post => post.Name), teams, fold);
        return Carried([.. authored.Select(flag => flag.Owned ? flag : flag with { Posts = FillPosts(flag.Posts) })],
            flag => flag.Team, teams, fold, (src, team, k) => src with
            {
                Team = team.Id,
                Name = names.Owned(src.Name, team, k),
                Color = null,
                Net = src.Net?.Image(fold, k),
                Posts = [.. src.Posts.Select(post => Turned(post, k) with { Name = postNames.Neutral(post.Name, k) })],
            });

        FlagPostIntent Turned(FlagPostIntent post, int k) => post with
        {
            Stamp = post.Stamp.At(k),
            X = post.At.BlockImage(fold, k).X, Z = post.At.BlockImage(fold, k).Z,
            Turn = post.Turn is { } turn ? fold.YawImage(turn, k) : null,
        };

        // A post's image on the block beside a placed post, or on it, is that post: about a centre on a grid
        // line no block is its own image, so the middle post's image is its neighbour.
        List<FlagPostIntent> FillPosts(List<FlagPostIntent> posts)
        {
            var filled = new List<FlagPostIntent>(posts);
            var placed = filled.Select(post => Cell(post.At)).ToList();
            foreach (var src in posts)
                for (var k = 1; k < fold.Order; k++)
                {
                    var image = Turned(src, k);
                    var cell = Cell(image.At);
                    if (placed.Any(seen => seen.StepsTo(cell) <= 1)) continue;
                    placed.Add(cell);
                    filled.Add(image with { Name = postNames.Neutral(src.Name, k) });
                }
            return filled;
        }
    }

    // Half a block: a position is authored on the half-block lattice, so two nearer than that are one.
    private static Column Cell(Pt at) => Column.Holding(at.X, at.Z);

    // ── helpers ─────────────────────────────────────────────────────────────────────────
    private static int IndexOfTeam(List<TeamDef> teams, string id)
    {
        for (var i = 0; i < teams.Count; i++) if (teams[i].Id == id) return i;
        return -1;
    }

    private static string RemapTeam(List<TeamDef> teams, string id, int k)
    {
        var i = IndexOfTeam(teams, id);
        return i < 0 ? id : teams[(i + k) % teams.Count].Id;
    }
}
