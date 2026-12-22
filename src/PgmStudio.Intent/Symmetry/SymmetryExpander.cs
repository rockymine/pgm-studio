namespace PgmStudio.Intent;

using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

/// <summary>Fills the teams an author left out with images of the unit they authored.</summary>
public static class SymmetryExpander
{
    /// <summary>The intent with a unit for every team, and its areas laid on every side.</summary>
    public static MapIntent Expand(MapIntent intent)
    {
        if (intent.Symmetry is not { Order: > 1 } fold) return intent;

        // Teams the author listed win; otherwise derive count from the symmetry and synthesize them (§4),
        // so "symmetry + one spawn" is a complete map. Orbit positions map onto this team list in order.
        var teams = TeamsOf(intent, fold.Order);
        if (teams.Count <= 1) return intent;

        // `with`, never a fresh MapIntent: a rebuild that names its fields drops every slice added after it
        // was written, which is exactly what happened — destroyables, cores, island teams and the plan's
        // stamped structures were all deleted here, silently, on any intent carrying a symmetry.
        return intent with
        {
            Teams = teams,
            Spawns = FillSpawns(intent.Spawns, teams, fold),
            Build = OrbitBuild(intent.Build, fold),
            WaterLanes = OrbitWaterLanes(intent.WaterLanes, fold),
            Wools = FillWools(intent.Wools, teams, fold),
            Destroyables = FillDestroyables(intent.Destroyables, teams, fold),
            Cores = FillCores(intent.Cores, teams, fold),
            ControlPoints = FillControlPoints(intent.ControlPoints, fold),
            Flags = FillFlags(intent.Flags, teams, fold),
            ScoreBoxes = FillScoreBoxes(intent.ScoreBoxes, teams, fold),
            Zones = FillZones(intent.Zones, teams, fold),
        };
    }

    // ── team synthesis ──────────────────────────────────────────────────────────────────
    // No teams listed → derive count from the symmetry order and assign palette colours. Team 0's id is
    // anchored to whatever the author authored against (their one spawn/wool) so the orbit attaches to it.
    /// <summary>The teams a map with <paramref name="order"/> symmetry images plays, in orbit order: the ones the
    /// intent lists, or one per image named from the team palette.</summary>
    public static List<TeamDef> TeamsOf(MapIntent intent, int order) =>
        intent.Teams is { Count: > 0 } provided ? provided : SynthesizeTeams(intent, order);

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
        return b with { Areas = OrbitAreas(b.Areas, fold), Holes = OrbitRects(b.Holes, fold) };
    }

    // Lanes orbit exactly as build areas do — same rects, same dedup — so a lane drawn on one side opens on
    // every side at once. A lane straddling the axis maps onto itself and collapses to one.
    private static WaterLaneIntent? OrbitWaterLanes(WaterLaneIntent? lanes, Fold fold)
    {
        if (lanes is not { Rects.Count: > 0 } l) return lanes;
        return new WaterLaneIntent { Rects = OrbitAreas(l.Rects, fold) };
    }

    // An area keeps its id and each image it adds states none, the way a filled spawn does.
    private static List<PieceArea> OrbitAreas(List<PieceArea> areas, Fold fold)
    {
        var outp = new List<PieceArea>();
        void Add(PieceArea area) { if (!outp.Any(kept => kept.SameGround(area))) outp.Add(area); }
        foreach (var area in areas)
        {
            Add(area);
            for (var k = 1; k < fold.Order; k++)
                Add(area.Mapped((x, z) => fold.Point(x, z, k)) with { Id = "", StampsOff = null });
        }
        return outp;
    }

    private static List<Rectangle> OrbitRects(List<Rectangle> rects, Fold fold)
    {
        var seen = new HashSet<(double, double, double, double)>();
        var outp = new List<Rectangle>();
        void Add(Rectangle r) { if (seen.Add((r.MinX, r.MinZ, r.MaxX, r.MaxZ))) outp.Add(r); }
        foreach (var r in rects)
        {
            Add(r);
            for (var k = 1; k < fold.Order; k++) Add(TransformRect(r, fold, k));
        }
        return outp;
    }

    // ── spawns ──────────────────────────────────────────────────────────────────────────

    private static PieceId Seed(PieceId stamp, string kind, int index)
        => !string.IsNullOrEmpty(stamp.Kind) ? stamp
         : new PieceId(kind, index.ToString(System.Globalization.CultureInfo.InvariantCulture), 0);

    private static List<SpawnIntent> FillSpawns(List<SpawnIntent> authored, List<TeamDef> teams, Fold fold)
    {
        var seeded = authored.Select((s, index) => s with { Stamp = Seed(s.Stamp, PieceKinds.Spawn, index) }).ToList();
        var result = new List<SpawnIntent>(seeded);
        var have = new HashSet<string>(seeded.Select(s => s.Team));
        foreach (var src in seeded)
        {
            var i = IndexOfTeam(teams, src.Team);
            if (i < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var target = teams[(i + k) % teams.Count].Id;
                if (!have.Add(target)) continue;   // authored or already filled — keep the existing one
                result.Add(src with
                {
                    Team = target,
                    Id = "", Stamp = src.Stamp.At(k),
                    Reflected = src.Reflected != fold.Reflects(k),
                    Point = TransformPt(src.Point, fold, k),
                    Protection = src.Protection.Select(r => TransformRect(r, fold, k)).ToList(),
                    Yaw = TransformYaw(src.Yaw, fold, k),
                    House = src.House?.Mapped(rect => TransformRect(rect, fold, k), fold.ImageTurn(k)),
                    Iron = [.. src.Iron.Select(iron => TransformPt(iron, fold, k))],
                    Doors = TransformDoors(src.Doors, fold, k),
                });
            }
        }
        return result;
    }

    // ── wools ───────────────────────────────────────────────────────────────────────────
    private static List<WoolIntent>? FillWools(List<WoolIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var seeded = authored.Select((w, index) => w with { Stamp = Seed(w.Stamp, PieceKinds.WoolRoom, index) }).ToList();
        var result = new List<WoolIntent>(seeded);
        var have = new HashSet<string>(seeded.Select(w => w.Owner));
        foreach (var src in seeded)
        {
            var i = IndexOfTeam(teams, src.Owner);
            if (i < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var owner = teams[(i + k) % teams.Count];
                if (!have.Add(owner.Id)) continue;
                result.Add(src with
                {
                    Owner = owner.Id,
                    Id = "", Stamp = src.Stamp.At(k),
                    Reflected = src.Reflected != fold.Reflects(k),
                    Color = "",   // orbit copies default to the new owner team's colour (WoolGenerator.ColorSlug)
                    Protection = src.Protection.Select(r => TransformRect(r, fold, k)).ToList(),
                    House = src.House?.Mapped(rect => TransformRect(rect, fold, k), fold.ImageTurn(k)),
                    Doors = TransformDoors(src.Doors, fold, k),
                    Spawn = TransformPt(src.Spawn, fold, k),
                    Monuments = [.. src.Monuments.Select(m => m with
                    {
                        // shift the capturing team by the same orbit step; transform its capture block
                        Team = RemapTeam(teams, m.Team, k),
                        Location = TransformBlock(m.Location, fold, k),
                    })],
                });
            }
        }
        return result;
    }

    // ── destroyables + cores ─────────────────────────────────────────────────────────────
    // The wool fill without the parts a wool has and these do not: no colour, and no per-capturing-team
    // monuments, because every other team breaks the same structure. What does carry is the whole shape of
    // it — style, material, casing size and the float/leak pair — so a goal authored once is the same goal
    // for every team. A map whose two cores differ is not a symmetric map.
    //
    // The resolved box orbits with the anchor. It is the region the goal is scoped by (OB8), and on a
    // symmetric world the mirrored structure stands in the mirrored volume; leaving it unmapped would scope
    // one team's goal to the other team's blocks.

    private static List<DestroyableIntent>? FillDestroyables(
        List<DestroyableIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var seeded = authored.Select((d, index) => d with { Stamp = Seed(d.Stamp, PieceKinds.Destroyable, index) }).ToList();
        var result = new List<DestroyableIntent>(seeded);
        var have = new HashSet<string>(seeded.Select(d => d.Owner));
        foreach (var src in seeded)
        {
            var index = IndexOfTeam(teams, src.Owner);
            if (index < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var owner = teams[(index + k) % teams.Count];
                if (!have.Add(owner.Id)) continue;
                result.Add(src with
                {
                    Owner = owner.Id,
                    Id = "", Stamp = src.Stamp.At(k),
                    // PGM rejects a nameless destroyable, and one name for both teams reads as one goal —
                    // so the copy takes its new owner's, the same form the plan compiler mints.
                    Name = $"{owner.Name} Monument",
                    Anchor = TransformAnchor(src.Anchor, fold, k, (src.Extent.Width, src.Extent.Depth)),
                    Size = TransformSize(src.Size, fold, k),
                    Core = TransformSize(src.Core, fold, k),
                    Box = TransformBox(src.Box, fold, k),
                });
            }
        }
        return result;
    }

    private static List<CoreIntent>? FillCores(
        List<CoreIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var seeded = authored.Select((c, index) => c with { Stamp = Seed(c.Stamp, PieceKinds.Core, index) }).ToList();
        var result = new List<CoreIntent>(seeded);
        var have = new HashSet<string>(seeded.Select(core => core.Owner));
        foreach (var src in seeded)
        {
            var index = IndexOfTeam(teams, src.Owner);
            if (index < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var owner = teams[(index + k) % teams.Count];
                if (!have.Add(owner.Id)) continue;
                // The name rides through as authored: PGM names a core per team itself, so an empty one is
                // correct and a chosen one is the author's word for the pair.
                result.Add(src with
                {
                    Owner = owner.Id,
                    Id = "", Stamp = src.Stamp.At(k),
                    Anchor = TransformAnchor(src.Anchor, fold, k, ObjectiveFootprint.Core(src.Size)),
                    Box = TransformBox(src.Box, fold, k),
                });
            }
        }
        return result;
    }

    /// <summary>Score boxes fanned onto every other team's image as a core is; a team holding a box keeps it.</summary>
    public static List<ScoreBoxIntent>? FillScoreBoxes(List<ScoreBoxIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var result = new List<ScoreBoxIntent>(authored);
        var have = new HashSet<string>(authored.Select(box => box.Team));
        foreach (var src in authored)
        {
            var index = IndexOfTeam(teams, src.Team);
            if (index < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var team = teams[(index + k) % teams.Count];
                if (!have.Add(team.Id)) continue;
                result.Add(src with { Team = team.Id, Box = TransformBox(src.Box, fold, k)!.Value });
            }
        }
        return result;
    }

    private static List<ZoneIntent>? FillZones(List<ZoneIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null) return null;
        var result = new List<ZoneIntent>();
        var owned = authored.Where(zone => zone.Team.Length > 0).ToList();
        var have = new HashSet<(string Id, string Team)>(owned.Select(zone => (zone.Id, zone.Team)));
        foreach (var zone in authored)
        {
            if (zone.Team.Length == 0) { result.Add(zone with { Area = OrbitRects(zone.Area, fold) }); continue; }
            result.Add(zone);
            var index = IndexOfTeam(teams, zone.Team);
            if (index < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var team = teams[(index + k) % teams.Count];
                if (!have.Add((zone.Id, team.Id))) continue;
                result.Add(zone with { Team = team.Id, Area = [.. zone.Area.Select(rect => TransformRect(rect, fold, k))] });
            }
        }
        return result;
    }

    /// <summary>Generators fanned across <paramref name="fold"/> as capture points are, each image numbered on.</summary>
    public static List<SpawnerIntent>? FillSpawners(List<SpawnerIntent>? authored, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var result = new List<SpawnerIntent>(authored);
        var placed = authored.Select(spawner => (spawner.At.X, spawner.At.Z)).ToList();
        foreach (var src in authored)
            for (var k = 1; k < fold.Order; k++)
            {
                var at = TransformPt(src.At, fold, k);
                if (placed.Any(seen => SamePoint(seen, (at.X, at.Z)))) continue;
                placed.Add((at.X, at.Z));
                result.Add(src with { Id = $"{src.Id}-{k + 1}", At = at });
            }
        return result;
    }

    /// <summary>Capture points fanned across <paramref name="fold"/>, each image named and numbered on.</summary>
    public static List<ControlPointIntent>? FillControlPoints(List<ControlPointIntent>? authored, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var result = authored.Select((p, index) => p with { Stamp = Seed(p.Stamp, PieceKinds.ControlPoint, index) }).ToList();
        var placed = result.Select(p => Pad(p.Anchor, p.Size)).ToList();

        foreach (var src in result.ToList())
            for (var k = 1; k < fold.Order; k++)
            {
                var anchor = TransformAnchor(src.Anchor, fold, k, ObjectiveFootprint.ControlPoint(PadSize(src.Size)));
                // An image overlapping a pad already placed is that pad: its own image, which about a centre on a
                // grid line is the middle pad one block over, or a point another authored one already holds.
                var pad = Pad(anchor, src.Size);
                if (placed.Any(seen => ShapeRelation.Of(seen, pad).Overlaps)) continue;
                placed.Add(pad);
                result.Add(src with
                {
                    Id = src.Id.Length > 0 ? $"{src.Id}-{k + 1}" : "",
                    Stamp = src.Stamp.At(k),
                    Name = src.Name.Length > 0 ? $"{src.Name} {k + 1}" : "",
                    Anchor = anchor,
                    PadBox = TransformBox(src.PadBox, fold, k),
                    CaptureBox = TransformBox(src.CaptureBox, fold, k),
                });
            }
        return result;
    }

    /// <summary>Flags fanned across <paramref name="fold"/>: an unowned flag by position, a team's flag by team.</summary>
    public static List<FlagIntent>? FillFlags(List<FlagIntent>? authored, List<TeamDef> teams, Fold fold)
    {
        if (authored is null || fold.Order == 1) return authored;
        var stamped = authored.Select((flag, f) => flag with
        {
            Posts = [.. flag.Posts.Select((post, i) => post with
            {
                Stamp = !string.IsNullOrEmpty(post.Stamp.Kind) ? post.Stamp : new PieceId(PieceKinds.FlagPost, $"{f}-{i}", 0),
            })],
        }).ToList();

        var result = stamped.Select(flag => flag.Owned ? flag : flag with { Posts = FillPosts(flag.Posts) }).ToList();
        var have = new HashSet<string>(stamped.Where(flag => flag.Owned).Select(flag => IntentNaming.TeamId(flag.Team)));
        foreach (var src in stamped.Where(flag => flag.Owned))
        {
            var index = IndexOfTeam(teams, src.Team);
            if (index < 0) continue;
            for (var k = 1; k < fold.Order; k++)
            {
                var team = teams[(index + k) % teams.Count];
                if (!have.Add(IntentNaming.TeamId(team.Id))) continue;
                result.Add(src with
                {
                    Team = team.Id,
                    Name = "",
                    Color = null,
                    Net = TransformBox(src.Net, fold, k),
                    Posts = [.. src.Posts.Select(post => Turned(post, k) with { Name = post.Name })],
                });
            }
        }
        return result;

        FlagPostIntent Turned(FlagPostIntent post, int k) => post with
        {
            Stamp = post.Stamp.At(k),
            At = TransformBlock(post.At, fold, k),
            Yaw = post.Yaw is { } yaw ? TransformYaw(yaw, fold, k) : null,
            BannerBox = TransformBox(post.BannerBox, fold, k),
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
                    if (placed.Any(seen => Math.Abs(seen.X - cell.X) <= 1 && Math.Abs(seen.Z - cell.Z) <= 1)) continue;
                    placed.Add(cell);
                    filled.Add(image with { Name = src.Name.Length > 0 ? $"{src.Name} {k + 1}" : "" });
                }
            return filled;
        }
    }

    // Half a block: a position is authored on the half-block lattice, so two nearer than that are one.
    private static bool SamePoint((double X, double Z) a, (double X, double Z) b)
        => Math.Abs(a.X - b.X) < 0.5 && Math.Abs(a.Z - b.Z) < 0.5;

    private static (int X, int Z) Cell(Pt at) => Column.Holding(at.X, at.Z);

    private static int PadSize(int size)
        => Math.Clamp(size, ObjectiveDefaults.MinControlPointSize, ObjectiveDefaults.MaxControlPointSize);

    /// <summary>The cells a capture point's pad covers, as the stamper lays it.</summary>
    private static ColumnRect Pad(Pt anchor, int size)
    {
        var (x, z) = ObjectiveFootprint.AnchorCell(anchor.X, anchor.Z);
        var (width, depth) = ObjectiveFootprint.ControlPoint(PadSize(size));
        return ObjectiveFootprint.Centred(x, z, width, depth);
    }

    private static BlockCuboid? TransformBox(BlockCuboid? box, Fold fold, int k) =>
        box is { } source ? fold.Image(source, k) : null;

    private static Pt TransformAnchor(Pt anchor, Fold fold, int k, (int Width, int Depth) footprint)
    {
        var (x, z) = ObjectiveFootprint.ImageAnchor(
            anchor.X, anchor.Z, fold, k, footprint.Width, footprint.Depth);
        return new Pt(x, anchor.Y, z);
    }

    private static BlockSize? TransformSize(BlockSize? size, Fold fold, int k)
    {
        if (size is not { } stated) return null;
        return fold.ImageTurn(k).Transposes() ? stated with { Width = stated.Depth, Depth = stated.Width } : stated;
    }

    private static Pt TransformBlock(Pt p, Fold fold, int k)
    {
        bool wholeX = double.IsInteger(p.X), wholeZ = double.IsInteger(p.Z);
        var (x, z) = fold.Point(wholeX ? p.X + 0.5 : p.X, wholeZ ? p.Z + 0.5 : p.Z, k);
        var (imageWholeX, imageWholeZ) = fold.ImageTurn(k).Transposes() ? (wholeZ, wholeX) : (wholeX, wholeZ);
        return new Pt(imageWholeX ? x - 0.5 : x, p.Y, imageWholeZ ? z - 0.5 : z);
    }

    // ── geometry (exact reflect/rotate, matching PGM MirroredRegion) ──────────────────────────────────
    // The reflection itself is exact float arithmetic for every mode (n² ∈ {1,2} ⇒ the 2/n² cancels;
    // rotations are coordinate swaps). A position — where a player stands, a rectangle's edge — turns as a
    // point; what names a block turns as that block (TransformBlock, TransformBox, TransformAnchor). A
    // rectangle's bounds live on the 1×1 block grid, so TransformRect snaps corners to whole blocks — a drawn
    // 20×50 box stays exactly 20×50 through the orbit.
    private static Pt TransformPt(Pt p, Fold fold, int k)
    {
        var (x, z) = fold.Point(p.X, p.Z, k);
        return new Pt(x, p.Y, z);
    }

    private static Rectangle TransformRect(Rectangle r, Fold fold, int k) =>
        fold.Image(r, k).Rounded();

    // Transform a Minecraft yaw by running its facing vector through the linear part of the symmetry op
    // (origin 0). Yaw 0 faces +Z (south); facing = (-sin, cos), inverse yaw = atan2(-x, z). Unlike the
    // coordinate transforms this goes through atan2, so round away the float noise (90.00000001 → 90).
    private static double TransformYaw(double yaw, Fold fold, int k)
    {
        var rad = yaw * Math.PI / 180.0;
        var (tx, tz) = fold.ImageTurn(k).About(-Math.Sin(rad), Math.Cos(rad), 0, 0);
        var deg = Math.Atan2(-tx, tz) * 180.0 / Math.PI;
        return Math.Round(((deg % 360) + 360) % 360, 1);
    }

    // The walls a room opens through, as the edges their outward normals point at once turned by the linear
    // part of the symmetry op. Order is kept, because the first door is the one a room is measured from.
    private static List<StatedDoor> TransformDoors(List<StatedDoor> doors, Fold fold, int k) =>
        [.. doors.Select(door => door.Fanned(fold, k))];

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
