using System.Globalization;
using PgmStudio.Domain;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Houses;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>The synthesised world plus the world spawn and a <em>resolved</em> intent — the authored intent with
/// spawn/wool positions snapped to the structures the world actually places and each monument's location filled
/// in from its in-cube air cell, so the exported <c>map.xml</c> agrees with the world. <see cref="Provenance"/>
/// is which pass claimed each column, kept beside the voxels because a block cannot carry the answer itself — a
/// caller writing the world to disk persists it alongside (<see cref="WorldProvenanceFile"/>) so a render reading
/// the region back gets the same recorded answer a render taken right after the build already would.
/// <para><b>Declined</b> — Everything the build could not do as it was authored: what a stage of the ground was
/// complained of (<c>GS*</c>, <see cref="BuildGround.Raised"/>), a goal whose material its own
/// size is wrong for or whose structure reaches over the build ceiling (<c>DC3</c>, <c>OB23</c>), and every prop
/// the dressing pass did not place (a <c>DR-*</c> each), carrying the goal's or the prop's id as its subject.
/// None of them stops the work — the world was built — and the two kinds are told apart by the severity each
/// carries: the goals are complaints, since the goal stands and the remark is about how, and every prop is a <see
/// cref="Severity.Decline"/>, since it is not in the world at all. Either way the caller that asked for the build
/// has to be told rather than sent looking in a sidecar. <para>Null when nothing was declined, the same
/// convention the pass itself answers in — read <see cref="Declines"/>, which never is.</para></para>
/// <para><b>Columns</b> — The ground this build stood on, as the rasterizer read it — one solid span per cell.
/// Carried rather than re-derived: every gate that asks where the ground is has to ask the reading the world was
/// actually built from, and a second <c>SketchRasterizer.RasterizeColumns</c> over the same layout is a second
/// answer free to disagree with the first.</para>
/// <para><b>Dressing</b> — What the dressing pass placed and what it declined, as the pass itself reported it.
/// Carried rather than left inside the build because the claim a prop made — the cells a stroke's style, coverage
/// and seed actually decided on — is reachable no other way, and a keep-out computed against a guess at it is a
/// keep-out tuned to the wrong distances.</para>
/// <para><b>Shells</b> — What the board bound each kind of room to, resolved once here. Every gate that measures
/// from a room reads it rather than assuming a building stands: a room on open ground takes a different
/// rectangle, so a guess names a room the export did not stamp. Stated rather than defaulted, because the
/// value a struct defaults to is <b>open ground on both kinds</b> — the answer a caller least means.</para>
/// <para><b>ThingLayers</b> — Which of <see cref="Columns"/>' layers belong to a thing rather than being ground: a
/// run one of them drew is a ship, a balloon or an enclosure's floor, and every other run a layer drew is
/// terrain.</para>
/// <para><b>Enclosures</b> — The underground sections the ground holds, drawn ones and images alike
/// (<see cref="BuildGround.Enclosures"/>): what a check of a section's surround, roof and void reads.</para>
/// <para><b>WoolDoors</b> — The blocks every wool room's doorway was filled with: a pane, glass, a web or a leaf,
/// which the room's block rule lets a player break, so a walk passes them (<see cref="BuiltWalk"/>).</para>
/// <para><b>SurfaceByLayer</b> — Each layer's own tops, cell by cell, as the terrain was laid: what
/// <see cref="SurfaceFor"/> reads.</para></summary>
public sealed record BuiltWorld(
    VoxelWorld World, int SpawnX, int SpawnY, int SpawnZ, MapIntent ResolvedIntent, WorldProvenance Provenance,
    RoomShells Shells,
    IReadOnlyList<Finding>? Declined = null,
    IReadOnlyList<ColumnSegment>? Columns = null,
    DressingPlacement Dressing = default,
    IReadOnlyDictionary<(int X, int Z), int>? Ground = null,
    IReadOnlySet<string>? ThingLayers = null,
    IReadOnlyList<Enclosure>? Enclosures = null,
    IReadOnlySet<(int X, int Y, int Z)>? WoolDoors = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>>? SurfaceByLayer = null)
{
    /// <summary>The ground a thing placed on <paramref name="layer"/> stands on, as it was stamped
    /// (<see cref="BuiltTerrain.SurfaceFor"/>): that layer's own tops, or <see cref="Surface"/> for no layer and for
    /// one the board has no ground on.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> SurfaceFor(string? layer) =>
        layer is { Length: > 0 } named && SurfaceByLayer?.TryGetValue(named, out var tops) == true ? tops! : Surface;

    /// <summary>The <b>terrain's</b> surface, cell by cell — the tops of everything on the board that is not
    /// a thing. What a pass reading "where does the ground reach here" takes: deriving it from
    /// <see cref="Columns"/> answers with whatever flies over a cell, so a field a balloon stands off reads
    /// as ground thirty blocks up.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> Surface => Ground ?? Empty;

    private static readonly IReadOnlyDictionary<(int X, int Z), int> Empty =
        new Dictionary<(int X, int Z), int>();

    /// <summary>Every prop that did not land, and why. Never null — a caller spreading this into a list of
    /// warnings must not have to tell an absent list from an empty one.</summary>
    public IReadOnlyList<Finding> Declines => Declined ?? [];
}

/// <summary>
/// Assembles a playable Anvil world for a sketch-originated map from its sketch layout + authoring intent
/// (docs/world-export/sketch-world-export.md): terrain from the rasterised columns, a wool room at each wool,
/// a spawn room + auto-wired monuments at each team spawn, and the observer stand. Pure — no DB, no IO —
/// so it unit-tests directly.
/// </summary>
public static class WorldBuilder
{

    /// <summary>
    /// Give every entry that will be stamped an id a reader can group on, where nothing upstream did.
    ///
    /// <para>An intent compiled from a plan carries one on every entry, minted as the compiler fanned it, so
    /// this leaves those alone. Everything else reaching a build lands here: an intent the Configure wizard
    /// stored — where the orbit copies are <em>real, hand-correctable entries</em> rather than derived ones, so
    /// nothing recorded says entry 1 is entry 0's mirror — and one assembled by hand in a fixture or a
    /// one-off driver. Both get their list index as the unit and image 0, which is the honest reading of a
    /// list that was never an orbit: separate things, not images of one thing.</para>
    ///
    /// <para>Note that <c>SymmetryExpander</c> also seeds an id as it fans, and that seeding never reaches a
    /// world: the expander runs inside <c>IntentGenerator.Apply</c>, which <c>MapExportComposer</c> calls
    /// <em>after</em> this build. It is the map.xml projection's own path, and the projection does not read the
    /// id at all.</para>
    /// </summary>
    private static MapIntent WithStampIds(MapIntent intent)
    {
        static StampId Seed(StampId stamp, string kind, int index)
            => !string.IsNullOrEmpty(stamp.Kind) ? stamp
             : new StampId(kind, index.ToString(CultureInfo.InvariantCulture), 0);

        return intent with
        {
            Spawns = [.. intent.Spawns.Select((s, i) => s with { Stamp = Seed(s.Stamp, "spawn", i) })],
            Wools = intent.Wools?.Select((w, i) => w with { Stamp = Seed(w.Stamp, "wool", i) }).ToList(),
            Destroyables = intent.Destroyables?.Select((d, i) => d with { Stamp = Seed(d.Stamp, "destroyable", i) }).ToList(),
            Cores = intent.Cores?.Select((c, i) => c with { Stamp = Seed(c.Stamp, "core", i) }).ToList(),
            ControlPoints = intent.ControlPoints?.Select((p, i) => p with { Stamp = Seed(p.Stamp, "controlpoint", i) }).ToList(),
            Flags = intent.Flags?.Select((flag, f) => flag with
            {
                Posts = [.. flag.Posts.Select((post, i) => post with
                {
                    Stamp = !string.IsNullOrEmpty(post.Stamp.Kind) ? post.Stamp : new StampId("flagpost", $"{f}-{i}", 0),
                })],
            }).ToList(),
            Structures = intent.Structures is not { } structures ? null : new StructureIntent
            {
                RedstoneLines = [.. structures.RedstoneLines.Select((l, i) => l with { Stamp = Seed(l.Stamp, "redstoneline", i) })],
                IronCubes = [.. structures.IronCubes.Select((c, i) => c with { Stamp = Seed(c.Stamp, "ironcube", i) })],
                Walls = [.. structures.Walls.Select((w, i) => w with { Stamp = Seed(w.Stamp, "wall", i) })],
                Chests = [.. structures.Chests.Select((c, i) => c with { Stamp = Seed(c.Stamp, "chest", i) })],
            },
        };
    }

    /// <summary>The world a layout and an intent build. The layout is read with the intent's rooms drawn in
    /// (<see cref="RoomShapes.Project"/>), whichever road it came by; its ground is laid
    /// (<see cref="BuildGround.OfSketch"/>) and built on (<see cref="BuildOn"/>), to the end or to the stage
    /// <paramref name="stopAfter"/> names (<see cref="BuildOptions.StopAfter"/>). <paramref name="placesJson"/> is
    /// the map's places document, which a paint rule held to a place reads.</summary>
    public static BuiltWorld Build(string layoutJson, MapIntent intent, string? stopAfter = null,
                                   string? placesJson = null)
    {
        var woolStyle = BuildOptions.OfSketch(layoutJson, placesJson).Shells.Wool;
        layoutJson = RoomShapes.Project(layoutJson, intent, wool => ShellClearance(wool, woolStyle));
        intent = PgmStudio.Pgm.Sketch.WoolDoors.Settled(WithStampIds(intent), layoutJson);
        return BuildOn(BuildGround.OfSketch(layoutJson), intent,
                       BuildOptions.OfSketch(layoutJson, placesJson) with { StopAfter = stopAfter });
    }

    /// <summary>The layer whose surface is the ground's at a column, or the ground layer where none states it.</summary>
    private static string GroundLayer(IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> surfaceByLayer,
                                      IReadOnlyDictionary<(int X, int Z), int> ground, int x, int z)
    {
        if (ground.TryGetValue((x, z), out var top))
            foreach (var (layer, tops) in surfaceByLayer)
                if (tops.TryGetValue((x, z), out var at) && at == top) return layer;
        return SketchLayer.GroundId;
    }

    /// <summary>The world an intent builds on a laid ground: the rooms, the structures, the goals, the paint,
    /// the carves, the dressing, the markers, the biome and the observer stand, in that order, each reading
    /// what the stages before it placed. Every map the studio builds in full passes through here, whatever
    /// its ground was made by.</summary>
    public static BuiltWorld BuildOn(BuildGround ground, MapIntent intent, BuildOptions options)
    {
        intent = WithStampIds(intent);
        var columns = ground.Columns;
        var thingLayers = ground.ThingLayers;
        var terrain = ground.Terrain;
        var world = terrain.World;
        int Surface(int x, int z) => PositionSnap.SurfaceY((x, z), terrain.Ground, 1);

        // ── Provenance — which pass claimed each column, composited in placement order ────────
        // The rasterizer's own ground claims every column first; every stamp below claims its footprint as
        // Structure over it, so the final answer at a column is whichever pass touched it last. Claimed here
        // rather than derived from the finished blocks, which is exactly what a material-only read cannot do:
        // a plaza the painter finishes in a built-looking material is never reclaimed after this line, so it
        // stays Ground however it is painted.
        var provenance = new WorldProvenance();
        provenance.Claim(terrain.SurfaceTop.Keys, ProvenancePass.Ground);

        // ── The build record — which stage wrote which courses of each column ───────────────────────
        // The ground is the first step, its spans read off the solid runs it was laid from (a run's top is
        // exclusive, so its highest course is one under it). Every later stage is recorded off the world as it
        // writes: StageBegins closes the stage running, files what it set, opens the next, and answers whether
        // the build was asked to stop after the stage it closed (BuildOptions.StopAfter).
        var laidBy = (ground.Enclosures ?? []).DistinctBy(enclosure => enclosure.Id)
            .SelectMany(enclosure => Enclosure.Parts.Select(part => (Stage: enclosure.StageOf(part), enclosure.Id, Part: part)))
            .ToDictionary(entry => entry.Stage, entry => (entry.Id, entry.Part), StringComparer.Ordinal);
        foreach (var (step, courses) in ground.History ?? [])
            if (laidBy.TryGetValue(step, out var by)) provenance.AddStep(step, courses, by.Id, by.Part);
            else provenance.AddStep(step, courses);
        provenance.AddStep("ground", SketchRasterizer.Courses(columns));
        string? stage = null;
        bool StageBegins(string? next)
        {
            var stops = stage is not null && stage == options.StopAfter;
            if (stage is not null) provenance.AddStep(stage, world.EndRecording());
            stage = next;
            if (next is not null && !stops) world.BeginRecording();
            return stops;
        }

        var teams = intent.Teams ?? [];
        var wools = intent.Wools ?? [];
        // The shells this map is finished with — one for every cage, one for every spawn.
        var shells = options.Shells;
        var (woolStyle, spawnStyle) = shells;

        // ── The build ceiling, and the one altitude every goal marker hangs at ──────────────────────
        // Both are the author's rule (BuildCeiling): twenty blocks over the terrain's mean surface, and the
        // markers five over that. The terrain is laid, so the number is known here and written back onto the
        // intent, which is what makes the <max-build-height> the XML declares and the altitude the markers
        // are stamped at one number rather than two agreeing by habit. Where each marker stands is not known
        // here — a marker hangs over a goal nothing has placed yet — so they are collected as they are
        // decided and stamped once the world is finished, and the goals that top out over the ceiling are
        // complained about at the same point.
        var maxBuildHeight = Math.Min(BuildCeiling.Of(BuildCeiling.Surface(terrain.Ground.Values)),
                                      VoxelWorld.MaxHeight - 1);
        intent = intent with { Build = (intent.Build ?? new BuildIntent()) with { MaxHeight = maxBuildHeight } };
        var markerFloor = Math.Clamp(
            maxBuildHeight + BuildCeiling.MarkerOver, 0, VoxelWorld.MaxHeight - GoalMarkerStamper.Size);
        var pendingMarkers = new List<(int X, int Z, int Data, GoalMarkerShape Shape)>();
        var pendingCeiling = new List<(string Kind, string Name, StampId Owner, BlockBox Box)>();

        // Where every room's plinth leaves the ground, cell by cell. A foundation levels a dip in stone so the
        // floor over it spans no air, and the painter finishes stone — but it finishes it against a surface
        // map, and the fill sits above the top that map states, so the plinth stays raw stone under a board
        // that is quartz everywhere else. Collected as the rooms are stamped and folded into the map the
        // painter reads, which is the whole of what makes a room's ground the board's ground.
        var plinths = new Dictionary<(int X, int Z), int>();

        // What the build could not raise as authored, in build order: what the ground's stages were complained
        // of first, then the room loops below, since a region with no house stated IS the building it raises.
        var built = new List<Finding>(ground.Raised ?? []);
        var woolDoors = new HashSet<(int X, int Y, int Z)>();

        // The world as it stands at a stage the build was asked to stop after: what every stage so far laid,
        // with the intent as far as it was resolved, and the world spawn on the ground nearest the origin.
        BuiltWorld Stopped()
        {
            var (x, z) = terrain.Ground.Count > 0
                ? terrain.Ground.Keys.OrderBy(k => (long)k.X * k.X + (long)k.Z * k.Z).ThenBy(k => k.X).ThenBy(k => k.Z).First()
                : (0, 0);
            return new BuiltWorld(world, x, Surface(x, z) + 1, z, intent, provenance, shells,
                                  built.Count > 0 ? built : null, columns, default, terrain.Ground, thingLayers,
                                  ground.Enclosures, woolDoors, terrain.SurfaceByLayer);
        }

        if (options.StopAfter == "ground") return Stopped();
        StageBegins("structures");

        // ── The bedrock of each underground section: its ring and its roof's slab, under the paint, which
        // finishes stone only.
        foreach (var run in (ground.Enclosures ?? []).SelectMany(enclosure => enclosure.BedrockRuns(columns)))
            for (var y = Math.Max(run.YFloor, 0); y < Math.Min(run.YTop, VoxelWorld.MaxHeight); y++)
                world.SetBlock(run.X, y, run.Z, Blocks.Bedrock);

        // ── Wool rooms (framed by their plan piece + entries, or the marker-anchored default) ────────
        var resolvedWools = new List<WoolIntent>(wools.Count);
        var woolFrame = new RoomFrame[wools.Count];
        var woolFloor = new int[wools.Count];
        var woolRooms = new WoolStructure[wools.Count];
        for (var i = 0; i < wools.Count; i++)
        {
            var w = wools[i];
            var slug = ColorSlug(w, teams);
            var shell = RoomStyleScope.StyleOf(w.House, woolStyle, HouseStyle.Wool);
            var frame = WoolFrame(w, woolStyle);
            if (OversizedRoom("wool", w.Owner, frame) is { } oversized) built.Add(oversized);
            // The storey this room was stated for, or the top one where it named none.
            var woolGround = terrain.SurfaceFor(w.Layer);
            var fy = FrameFloor(frame, woolGround, shell);
            var (wings, unjoined) = RoomHouses.Of(w.House, frame, w.Protection, w.Id);
            built.AddRange(unjoined);
            // The house now; what is played in it with the gameplay stage below.
            woolRooms[i] = new WoolStructure
            {
                Frame = frame, FloorY = fy, WoolSlug = slug, Ground = woolGround, Shell = shell, Wings = wings,
                Chests = StampSwitches.On(w.StampsOff, StampSwitches.Loot) ? RoomHouse.Interior(w.House, frame, out _).Chests : [],
            };
            woolDoors.UnionWith(WoolStructureStamper.StampShell(world, woolRooms[i]));
            Raise(plinths, StructureStamper.FoundationTops(
                woolGround, frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ));
            foreach (var wing in wings.Skip(1))
            {
                Raise(plinths, StructureStamper.FoundationTops(woolGround, wing.MinX, wing.MinZ, wing.MaxX + 1, wing.MaxZ + 1));
                provenance.Claim(StructureStamper.FoundationCells(wing.MinX, wing.MinZ, wing.MaxX + 1, wing.MaxZ + 1),
                                 ProvenancePass.Structure, w.Stamp);
            }
            // The cells the shell actually filled, walked from the stamper's own function. A RoomFrame's
            // bounds are grid lines — its Width is MaxX − MinX — so carrying them into a max-inclusive
            // provenance rect claims a row and a column of ground the room never touched, on the +x/+z side
            // of every image alike, which no rotation maps onto its partner.
            provenance.Claim(StructureStamper.FoundationCells(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ),
                             ProvenancePass.Structure, w.Stamp);
            // One marker per wool room — the room is already one entry per orbit image (BoardCompiler fans
            // team-outer), so no orbit math is needed here to keep a mirrored board's markers matching.
            if (StampSwitches.On(w.StampsOff, StampSwitches.Marker))
                pendingMarkers.Add(((frame.MinX + frame.MaxX) / 2, (frame.MinZ + frame.MaxZ) / 2,
                    BlockColors.BlockDamage(slug), GoalMarkerShape.Cube));
            provenance.Claim((frame.MinX + frame.MaxX) / 2, (frame.MinZ + frame.MaxZ) / 2, ProvenancePass.Structure, w.Stamp);
            woolFrame[i] = frame;
            woolFloor[i] = fy;
            resolvedWools.Add(w);   // monuments filled in below, once spawn rooms place them
        }


        // ── Spawn rooms — their houses; the pads and monuments come with the gameplay stage ────────────
        // monLoc[(woolIndex, team)] = the air cell where that team places that wool, filled as the monuments go in.
        var monLoc = new Dictionary<(int Wool, string Team), Pt>();
        var resolvedSpawns = new List<SpawnIntent>(intent.Spawns.Count);
        var spawnRooms = new List<(SpawnStructure Room, string Team, List<(WoolIntent w, int i)> Captured)>();
        for (var spawnIndex = 0; spawnIndex < intent.Spawns.Count; spawnIndex++)
        {
            var s = intent.Spawns[spawnIndex];
            var shell = RoomStyleScope.StyleOf(s.House, spawnStyle, HouseStyle.Spawn);
            var room = SpawnRoom(s, spawnStyle);
            var frame = room.Frame;
            if (OversizedRoom("spawn", s.Team, frame) is { } field) built.Add(field);
            var spawnGround = terrain.SurfaceFor(s.Layer);
            var fy = FrameFloor(frame, spawnGround, shell);
            var (wings, unjoined) = RoomHouses.Of(s.House, frame, s.Protection, s.Id);
            built.AddRange(unjoined);

            var captured = wools.Select((w, i) => (w, i))
                .Where(x => Capturers(x.w, teams).Contains(s.Team)).ToList();
            // The house now; the pad and the monuments with the gameplay stage below.
            var spawnRoom = new SpawnStructure
            {
                Frame = frame, FloorY = fy, TeamColor = WoolDataForTeam(s.Team, teams),
                CapturedWools = [.. captured.Select(x => ColorSlug(x.w, teams))], Shell = shell, Wings = wings,
                Seats = RoomHouse.Interior(s.House, frame, out _).Monuments,
            };
            SpawnStructureStamper.StampShell(world, spawnRoom);
            spawnRooms.Add((spawnRoom, s.Team, captured));
            Raise(plinths, StructureStamper.FoundationTops(
                spawnGround, frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ));
            foreach (var wing in wings.Skip(1))
            {
                Raise(plinths, StructureStamper.FoundationTops(spawnGround, wing.MinX, wing.MinZ, wing.MaxX + 1, wing.MaxZ + 1));
                provenance.Claim(StructureStamper.FoundationCells(wing.MinX, wing.MinZ, wing.MaxX + 1, wing.MaxZ + 1),
                                 ProvenancePass.Structure, s.Stamp);
            }
            provenance.Claim(StructureStamper.FoundationCells(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ),
                             ProvenancePass.Structure, s.Stamp);

            // The spawn's renewable iron: each placeable cube beside the room (WX8); an unplaceable
            // marker stamps nothing — the validator already flagged it (WX9). Each cube is its own claim —
            // it stands apart from the room rather than being part of its shell.
            var ironIndex = 0;
            foreach (var iron in room.Iron)
                if (iron.Placeable)
                {
                    StructureStamper.StampIronCubeAt(world, spawnGround, iron.MinX, iron.MinZ, iron.Size);
                    provenance.ClaimRect(iron.MinX, iron.MinZ, iron.MinX + iron.Size - 1, iron.MinZ + iron.Size - 1,
                        ProvenancePass.Structure,
                        // The spawn's own unit, qualified by which of its cubes this is: one room's iron is
                        // one thing per marker, and both images of it share the unit the room's stamp names.
                        new StampId("ironcube", $"{s.Stamp.Unit}:{ironIndex++}", s.Stamp.Image));
                }

            resolvedSpawns.Add(s with
            {
                // The player stands on the pad — the exported point follows it (WX5).
                Point = new Pt(frame.Pad.CenterX, fy + 1, frame.Pad.CenterZ),
                // Encase the auto-placed spawn room (unless the author drew their own protection).
                Protection = s.Protection.Count > 0 ? s.Protection
                    : [new Rect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)],
            });
        }

        built.AddRange(BedrockBoxes(wools, woolStyle, intent.Spawns, spawnStyle));

        // ── Plan-derived structures (iron cubes, approach walls) ──────────────────────────────────────
        // Stamped after the cubes so an authoritative layout feature (an iron cube beside a spawn) wins any
        // footprint overlap. The room floors are not among them — they are the ground the rooms stand on and
        // were laid before them.
        built.AddRange(StampStructures(world, terrain, intent.Structures));
        ClaimStructures(provenance, intent.Structures);

        // ── Gameplay — what a match is played with, into the structures standing: each room's contents (the
        // wool pad, its chests and entrance line; the team's spawn pad and its monuments), the defence chests and
        // entrance lines, the build-region outline, the goals, the capture points, the flags and the sky markers.
        if (StageBegins("gameplay")) return Stopped();
        for (var i = 0; i < wools.Count; i++)
            WoolStructureStamper.StampContents(world, woolRooms[i]);
        foreach (var (room, team, captured) in spawnRooms)
        {
            var placed = SpawnStructureStamper.StampContents(world, room).Monuments;
            for (var k = 0; k < placed.Count && k < captured.Count; k++)
                monLoc[(captured[k].i, team)] = new Pt(placed[k].X, placed[k].Y, placed[k].Z);
        }
        // Fill each wool's monuments with the derived world locations.
        for (var i = 0; i < wools.Count; i++)
        {
            var w = wools[i];
            var frame = woolFrame[i];
            resolvedWools[i] = w with
            {
                // Encase the auto-placed wool room (unless the author drew their own region).
                Protection = w.Protection.Count > 0
                    ? w.Protection : [new Rect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)],
                // The wool dispenses from the pad — the exported point follows it (WX5).
                Spawn = new Pt(frame.Pad.CenterX, woolFloor[i], frame.Pad.CenterZ),
                // Only teams that actually got a spawn room have a placement cell; a capturer without a
                // spawn has no world location, so skip it rather than emit a phantom monument at (0,0,0).
                Monuments = [.. Capturers(w, teams)
                    .Where(team => monLoc.ContainsKey((i, team)))
                    .Select(team => new MonumentIntent { Team = team, Location = monLoc[(i, team)] })],
            };
        }

        StampMarkings(world, terrain, intent.Structures);

        // ── Build-region outline (ST5) — an unpowered redstone line in the void, one air block clear of the
        // region and of the terrain. Derived here rather than in the compiler because the clearance rule reads
        // the terrain the world actually placed; the areas arrive already fanned, so the marker is symmetric.
        // An enclosure's void is air from the bottom to its roof, so it is void to the marker as the open void is.
        if (intent.Build is { } build)
            BuildMarkerStamper.Stamp(world,
                BlockRects(build.Areas.Where(area => StampSwitches.On(area.StampsOff, StampSwitches.Outline)).Select(area => area.Rect)),
                BlockRects(build.Holes), GroundOverTheBottom(terrain.Ground, ground.Enclosures ?? []));

        // ── Destroyables (DTM) — the box is computed once here and carried on the resolved intent, so the
        // region the generator emits is the volume these blocks were stamped into (OB8).
        // What a goal could not be built as it was authored. Complaints, never refusals: the world is built
        // and the goal stands, in a material the author did not name or over the height players may build to,
        // and that is a thing the caller has to be told rather than a reason to stop.
        // (declared before the room loops above, which contribute WX13.)

        // A wool monument's world position is the air cell the capturing team's spawn stamp produced, so an
        // authored one is replaced rather than honoured. The replacement is reported: a location three write
        // paths take and every read answers is one an author has every reason to believe in.
        for (var i = 0; i < wools.Count; i++)
            foreach (var stated in wools[i].Monuments)
                if (monLoc.TryGetValue((i, stated.Team), out var carried) && !SamePlace(stated.Location, carried))
                    built.Add(new Finding(ObjectiveRules.MonumentDerived,
                        $"wool monument of '{stated.Team}' on the wool of '{wools[i].Owner}' is authored at "
                        + $"({Cell(stated.Location.X)}, {Cell(stated.Location.Y)}, {Cell(stated.Location.Z)})"
                        + $" and built at ({carried.X}, {carried.Y}, {carried.Z})",
                        Severity.Complaint, Subjects: [wools[i].Owner]));

        var resolvedDestroyables = StampDestroyables(
            world, terrain, intent.Destroyables, teams, pendingMarkers, pendingCeiling, provenance,
            built);
        var resolvedCores = StampCores(
            world, terrain, intent.Cores, teams, pendingMarkers, pendingCeiling, provenance,
            built);
        // Before the terrain finish, like the two above it: the finish paints stone and the pad is clay, so a
        // pad already laid is a pad the finish leaves alone. Laid after it, the pad would be painted over.
        List<ControlPointIntent>? resolvedPoints =
            StampControlPoints(world, terrain, intent.ControlPoints, provenance);
        // The board's symmetry, read once: the flag posts and score boxes fan across it, the painter folds every
        // cell into the primary image before a pattern samples it, and the dressing pass fans each prop.
        var symmetry = options.Symmetry;
        // Flags are stated on the intent alone, never fanned by a refinement, so their posts are fanned here: a
        // post's image is a banner PGM looks for as much as the post is.
        var boardSymmetry = intent.Symmetry
            ?? (symmetry.Mode is { } mode ? new SymmetryIntent { Mode = mode, CenterX = symmetry.CenterX, CenterZ = symmetry.CenterZ } : null);
        var resolvedFlags = StampFlags(world, terrain,
            boardSymmetry is null ? intent.Flags : SymmetryExpander.FillFlags(intent.Flags, intent.Teams ?? [], boardSymmetry),
            intent.Teams, provenance);

        // A marker floats over its goal as a cloud does, so the record keeps it aloft and every read takes it the
        // way it takes a cloud: no column's surface, never stood on.
        foreach (var (mx, mz, data, shape) in pendingMarkers)
        {
            GoalMarkerStamper.Stamp(world, mx, mz, markerFloor, data, shape);
            provenance.ClaimAloft(GoalMarkerStamper.Spans(mx, mz, markerFloor, shape));
        }
        resolvedPoints = StampControlPointMarkers(world, resolvedPoints, markerFloor, provenance);
        foreach (var (kind, name, owner, box) in pendingCeiling)
            OverCeiling(built, kind, name, owner, box, maxBuildHeight);

        // ── Terrain finish — dress the raw stone: team-tinted clay walls, quartz rims, grass surface.
        // Runs last so it reads the finished world; touches only stone, so bedrock and every stamp above stay
        // untouched. One pass per layer, each storey against its own surface, so a gallery floor takes its own
        // finish rather than whatever roofs it. The theme is resolved per layer and cell through
        // TerrainThemeScope (a shape override, else the map default);
        // team ownership is read through TeamTerritory — the canonical islands_json decomposition plus
        // the stored/pre-filled IslandTeams — so the tint agrees with configure. A thing's layer on an island of
        // no single team takes the team of the image that drew it.
        // EVERY layer is painted over its own span, made or not. A pass resolves its bands between a floor
        // and a top, and handing it the bedrock course for a storey standing at y20 gives that storey's fill
        // band the twenty courses beneath it — a lower layer's finished ground included. Nothing but the
        // stone-only invariant stood between the two, and that invariant is about what a block IS rather than
        // about which layer may address it: a ground theme filling in plain stone hands its whole column to
        // whatever is drawn above. A layer's limit is its own shapes, so that is what it is given.
        var themeAt = options.ThemeAt;
        built.AddRange(TintOverSharedGround(terrain.SurfaceTop.Keys, intent, themeAt));
        if (StageBegins(WorldProvenance.PaintStage)) return Stopped();
        TerrainPainter.Paint(world, PaintSurface(terrain.SurfaceByLayer, plinths),
                             themeAt,
                             TeamTerritory.DamageAt(terrain.SurfaceTop.Keys, intent, thingLayers, ground.ThingImages),
                             symmetry.Canonical,
                             terrain.FloorByLayer, thingLayers, provenance);

        // ── Carves — the stack's tunnels, chambers and shafts, cut into the finished ground so a cave's walls are
        // the theme's fill and the relief over it stays. Before the dressing, which plants on what is left; never
        // through a course a stamp or a thing holds, so a tunnel runs under a monument and a mouth opens beside a
        // wall. A wool room's or a spawn's protection holds its whole column, as its region does in a match.
        // Each carve is a step of its own, so the record says which carve emptied a block.
        var carveGround = terrain.Ground;
        var heldCourse = HeldBy(provenance, columns, thingLayers);
        var protectedColumn = ProtectedColumns(resolvedWools, resolvedSpawns);
        foreach (var carve in options.Carves)
        {
            if (StageBegins(carve.Stage)) return Stopped();
            CaveCarver.Carve(world, carve.Cut,
                             (x, z) => carveGround.TryGetValue((x, z), out var top) ? top : null,
                             (x, y, z) => protectedColumn.Contains((x, z)) || heldCourse(x, y, z),
                             symmetry.Canonical);
        }

        // ── The generators' ground — the block each spawner's stack lands on, laid into the course under its
        // drop. After the finish for the reason a room's pad is stamped after its shell: the pad is the floor
        // the point sits on rather than whatever the painter laid, and a generator is a place before it is a
        // clock. Nothing is claimed for it — a pad is one course of ground, which the dressing pass may still
        // grow flora beside.
        if (StageBegins("spawner pads")) return Stopped();
        StampSpawnerPads(world, intent);

        // ── Dressing — the terrain's life on top of its finish: flora over the soil, boulders bedded into
        // it, trees standing on it. Runs after the painter because the one
        // fact it needs is what the surface now *is* — soil takes flora, a plaza's quartz does not — and the
        // painter has just decided that per cell. Everything here was placed by hand and every prop is fanned
        // across the symmetry orbit, so two teams face the same rock from the same side.
        // The goals handed to the pass are the RESOLVED ones: their boxes were computed above, so the ground
        // read against a goal is the ground its structure occupies rather than a second derivation of it
        // (OB8, and the reason this call sits after the two stamps).
        // The surface the pass reads is the terrain's, not the board's highest: a thing is not ground.
        // A balloon flying over a field is the top of every column under it, so reading the whole-board tops
        // seats a tree at its envelope and marks the field it flies over as built — and the ground beneath a
        // floating thing is exactly the ground an author decorates.
        var groundTop = terrain.Ground;
        var goals = intent with { Destroyables = resolvedDestroyables, Cores = resolvedCores };
        if (StageBegins("props")) return Stopped();
        var dressed = Decorator.Decorate(world, new DressingContext(
            groundTop,
            options.Props,
            DressingScope.KeptClearAt(world, groundTop, goals, shells, options.KeepClear),
            symmetry,
            DressingScope.GoalGroundAt(goals),
            DressingScope.GoalClearanceAt(goals),
            terrain.SurfaceByLayer,
            DressingScope.WaypointsOf(goals),
            // Where the ground a cell is painted from stops being a meadow and becomes a face (DR-STEEP). The
            // paint is what states it, so the pass is handed the same resolver the painter just ran.
            (layer, x, z) => Materials.CliffAngle(
                themeAt(layer is { Length: > 0 } named ? named : SketchLayer.GroundId, x, z).Theme.Surface.Material),
            // The water the modifier stack made, filled before any prop is placed.
            options.StackWater,
            HeldBy(provenance, columns, thingLayers)));
        // A dressing-placed building is a structure the author chose, not scenery the way a tree or a boulder
        // is — its footprint claims Structure last, over whatever ground
        // provenance the terrain under it carried, the same "later pass wins" rule every stamp above follows.
        // One claim per house per orbit image, so each keeps the owner that names it rather than all of them
        // collapsing into one call with no identity of their own.
        //
        // Claimed from what the pass reported placing, never re-derived from the layout: the pass drops a
        // prop whole when any of its images overlaps something already standing, stands over no ground, or
        // fails its turn, and a claim rebuilt from the author's intent cannot see any of that. Every
        // prop, not only the buildings — each carries the layer that says which pass it was.
        // A cloud floats: it owns the courses it fills and no column, so the house or the field under it
        // keeps its claim.
        foreach (var claim in dressed.Placements)
            if (claim.Aloft is { } aloft) provenance.ClaimAloft(aloft);
            else provenance.Claim(claim.Cells, claim.Pass, claim.Owner);
        foreach (var route in dressed.Laid)
            provenance.AddRoute(route);
        foreach (var clip in dressed.Clips)
            provenance.AddClip(clip);

        // ── A thing's own columns, claimed last over what only ever touched the ground round them ──
        // The rasterizer laid a thing drawn out of layers, so without a claim of its own it reads as the ground
        // under it: a balloon flying over a field draws as that field's surface. It is claimed after the dressing
        // because the passes between work on the terrain, not on the thing: the harbour fills round a hull and
        // claims every column it filled. The claim's pass is the thing's kind and its owner the thing's id.
        // A column a stamp built on is left alone: a room stamped on a deck is a room.
        // Only a column the thing tops is claimed: a claim describes a column's topmost block, so the ground
        // lying over a thing, the cover over an enclosure's roof, stays ground and takes its snow.
        // A column a stamp built on is where the two are in each other's way, and SK18 is raised off exactly
        // this branch, on a shared course rather than a shared column, grouped by the pair so one gantry through
        // one shed is one sentence. The thing's span is the rasterizer's own (`ColumnSegment`), and what stands
        // at the column is the solid run rising off the terrain, which at a column a stamp claimed is the stamp.
        var thingSpans = ThingSpans(columns, thingLayers);
        var thingOf = ground.Things.SelectMany(thing => thing.Layers.Select(layer => (layer, thing)))
                                   .GroupBy(entry => entry.layer, StringComparer.Ordinal)
                                   .ToDictionary(group => group.Key, group => group.First().thing, StringComparer.Ordinal);
        var shared = new Dictionary<(string Thing, string Built, string Unit), (int Cells, int X, int Z)>();
        foreach (var layer in thingLayers)
            if (thingOf.TryGetValue(layer, out var thing) && terrain.SurfaceByLayer.TryGetValue(layer, out var thingCells))
                foreach (var (cell, thingTop) in thingCells)
                    if (!StampedAt(provenance, cell))
                    {
                        if (thingTop >= terrain.SurfaceTop[cell])
                            provenance.Claim(cell.X, cell.Z, ProvenancePasses.Of(thing.Kind),
                                             new StampId(BoardThing.StampKind, thing.Id, 0));
                    }
                    else if (SharesACourse(world, cell, layer, thingSpans, groundTop))
                    {
                        var owner = provenance.OwnerAt(cell.X, cell.Z);
                        var standing = owner is { Kind.Length: > 0 } stamp
                            ? stamp.Unit is { Length: > 0 } unit ? $"{stamp.Kind} '{unit}'" : stamp.Kind
                            : "structure";
                        var key = (thing.Id, Built: standing, Unit: owner?.Unit ?? "");
                        shared[key] = shared.TryGetValue(key, out var seen)
                            ? (seen.Cells + 1, seen.X, seen.Z)
                            : (1, cell.X, cell.Z);
                    }

        foreach (var (key, seen) in shared.OrderByDescending(entry => entry.Value.Cells))
            built.Add(new Finding(SketchRules.ThingInBuilt,
                $"thing '{key.Thing}' and {key.Built} share the courses of {seen.Cells} "
                + $"column{(seen.Cells == 1 ? "" : "s")}, first at ({seen.X}, {seen.Z})",
                Severity.Complaint, Subjects: key.Unit.Length > 0 ? [key.Thing, key.Unit] : [key.Thing]));

        // ── Snow — laid on the ground once every prop stands, so a tree or a house is never taken for ground
        //: only a column still claimed as ground, or as an enclosure open to the sky, takes it, at the terrain's
        // own surface.
        if (StageBegins("snow")) return Stopped();
        var enclosureIds = (ground.Enclosures ?? []).Select(enclosure => enclosure.Id).ToHashSet(StringComparer.Ordinal);
        var snowTop = SnowGround(terrain, groundTop, ground.Enclosures ?? []);
        SnowCover.Lay(world, snowTop,
                      (x, z) => themeAt(GroundLayer(terrain.SurfaceByLayer, snowTop, x, z), x, z).Theme.Snow,
                      (x, z) => provenance.PassAt(x, z) == ProvenancePass.Ground
                                || provenance.OwnerAt(x, z) is { Kind: BoardThing.StampKind } owner && enclosureIds.Contains(owner.Unit));

        // ── Score boxes — air a player walks into, cleared over every pass that lays blocks so nothing grows
        // or is stamped into one. Boxes are stated on the intent alone, so they are fanned by team here.
        if (StageBegins("score boxes")) return Stopped();
        var resolvedBoxes = ClearScoreBoxes(world, intent, boardSymmetry);

        // ── The sky signs, now that every goal is placed ────────────────────────────────────────────
        // The altitude was decided with the terrain; what waited was where each marker stands.
        // ── Biome — the one colour that costs no block. Every chunk the world holds takes its byte from the
        // map's field, folded through the same symmetry the painter uses so a mirrored board answers one
        // biome on both halves. It runs after every pass that could add a chunk, because a chunk that arrives
        // later would otherwise keep the plains it was created with; it writes no blocks, so nothing above
        // cares that it ran at all.
        BiomeScope.Paint(world, options.Biome, symmetry.Canonical);

        // ── Observer stand (floating at the authored Y) ──────────────────────────────────────────────
        if (StageBegins("observer")) return Stopped();
        int spawnX, spawnY, spawnZ;
        ObserverIntent? resolvedObserver = null;
        if (intent.Observer is { } obs)
        {
            var (ox, oz) = PositionSnap.SnapXZ(obs.Point.X, obs.Point.Z);
            var (sides, turnedYaw) = ObserverStandStamper.Sides(ox, oz, obs.Yaw, boardSymmetry?.Mode,
                boardSymmetry?.CenterX ?? 0, boardSymmetry?.CenterZ ?? 0,
                [.. resolvedSpawns.Select(spawn => (spawn.Team, spawn.Point.X, spawn.Point.Z))]);
            var statedFloor = SafeFloor((int)Math.Round(obs.Point.Y, MidpointRounding.AwayFromZero));
            var platformFloor = SafeFloor(ObserverStandStamper.ClearFloorAt(
                world, ObserverStandStamper.Footprint(ox, oz, sides), statedFloor));
            if (platformFloor != statedFloor)
                built.Add(new Finding(ExportRules.ObserverSeated,
                    $"the observer stand at ({ox}, {oz}) is stated at y{statedFloor} "
                    + $"and the layout builds up to y{platformFloor - 1} there",
                    Severity.Complaint, Subjects: ["observer"]));
            // The signs read what the map is: the same gamemode set the <gamemode> elements are written from,
            // so the sign every player lands on and the document PGM parses cannot say different things.
            var authorNames = intent.Meta?.Authors.Select(a => a.Name).Where(name => !string.IsNullOrWhiteSpace(name))
                                    .ToList() ?? [];
            if (authorNames.Count == 0)
                built.Add(new Finding(ExportRules.NoAuthor,
                    "the map has no author in `meta.authors`",
                    Severity.Complaint, Field: "meta.authors", Subjects: ["observer"]));
            ObserverStandStamper.Stamp(world, ox, oz, platformFloor, sides, intent.Meta?.Name ?? "",
                                       authorNames, intent.Gamemodes);
            (spawnX, spawnY, spawnZ) = (ox, platformFloor + 1, oz);
            resolvedObserver = new ObserverIntent { Point = new Pt(ox, platformFloor + 1, oz), Yaw = turnedYaw ?? obs.Yaw };
        }
        else
        {
            // No observer authored: stand the world spawn on a real terrain column (the one nearest origin)
            // rather than at (0, fallback, 0), which would float over the void when nothing is drawn there.
            var (gx, gz) = terrain.Ground.Count > 0
                ? terrain.Ground.Keys.OrderBy(k => (long)k.X * k.X + (long)k.Z * k.Z).ThenBy(k => k.X).ThenBy(k => k.Z).First()
                : (0, 0);
            (spawnX, spawnY, spawnZ) = (gx, Surface(gx, gz) + 1, gz);
        }
        StageBegins(null);

        // `with`, never a fresh MapIntent, for the reason SymmetryExpander already records: a rebuild that
        // names its fields drops every slice added after it was written. This one had dropped WaterLanes —
        // the export re-projects from this copy and the lane generator clears the document before writing, so
        // a lane an author had stored was deleted and never rewritten, on every sketch-built map.
        var resolved = intent with
        {
            Spawns = resolvedSpawns,
            Observer = resolvedObserver ?? intent.Observer,
            Wools = resolvedWools,
            Destroyables = resolvedDestroyables,
            Cores = resolvedCores,
            ControlPoints = resolvedPoints,
            Flags = resolvedFlags,
            ScoreBoxes = resolvedBoxes,
        };

        // One list, in build order: what the build could not raise as authored — a goal over the ceiling, a
        // thing standing in something stamped — then what the dressing pass did not place. All of them
        // are complaints on a world that exists, so a caller reads one channel.
        var colourless = CapturePointsShowColour(world, resolved.ControlPoints).ToList();
        List<Finding>? complaints = built.Count > 0 || dressed.Declines.Count > 0 || colourless.Count > 0
            ? [.. built, .. dressed.Declines, .. colourless]
            : null;
        return new BuiltWorld(world, spawnX, spawnY, spawnZ, resolved, provenance, shells, complaints, columns,
                              dressed, groundTop, thingLayers, ground.Enclosures, woolDoors, terrain.SurfaceByLayer);
    }


    /// <summary>Whether a course holds what the ground did not lay, which no prop and no carve writes over: the courses each stamp
    /// stage set (<see cref="StagedWorld.Stamps"/>), read off the build record, and every thing layer's runs. A
    /// stage's record is per column, from the lowest course it set to the highest.</summary>
    private static Func<int, int, int, bool> HeldBy(
        WorldProvenance provenance, IReadOnlyList<ColumnSegment> columns, IReadOnlySet<string> thingLayers)
    {
        var held = new Dictionary<(int X, int Z), List<(int Floor, int Top)>>();
        void Hold((int X, int Z) cell, int floor, int top)
        {
            if (!held.TryGetValue(cell, out var spans)) held[cell] = spans = [];
            spans.Add((floor, top));
        }
        foreach (var step in provenance.Steps.Where(step => StagedWorld.Stamps.Contains(step.Stage)))
            foreach (var (cell, span) in step.Spans) Hold(cell, span.Floor, span.TopCourse + 1);
        foreach (var ((_, x, z), spans) in ThingSpans(columns, thingLayers))
            foreach (var (floor, top) in spans) Hold((x, z), floor, top);
        return (x, y, z) => held.TryGetValue((x, z), out var spans) && spans.Any(span => y >= span.Floor && y < span.Top);
    }

    /// <summary>Whether a stamp claimed a column: a structure no thing drawn out of layers owns.</summary>
    private static bool StampedAt(WorldProvenance provenance, (int X, int Z) cell) =>
        provenance.PassAt(cell.X, cell.Z) == ProvenancePass.Structure
        && provenance.OwnerAt(cell.X, cell.Z)?.Kind != BoardThing.StampKind;

    /// <summary>Every thing layer's spans, keyed by the layer and the cell — the floor and top the rasterizer
    /// laid each segment at. It is the thing's own record rather than a read of the world, which matters
    /// where a stamp wrote over the courses they share: the blocks there are the stamp's and the span is still
    /// the thing's.</summary>
    private static Dictionary<(string Layer, int X, int Z), List<(int Floor, int Top)>> ThingSpans(
        IReadOnlyList<ColumnSegment> columns, IReadOnlySet<string> thingLayers)
    {
        var spans = new Dictionary<(string Layer, int X, int Z), List<(int Floor, int Top)>>();
        foreach (var segment in columns)
        {
            if (!thingLayers.Contains(segment.Layer)) continue;
            var key = (segment.Layer, segment.Cell.X, segment.Cell.Z);
            if (!spans.TryGetValue(key, out var at)) spans[key] = at = [];
            at.Add((segment.YFloor, segment.YTop));
        }
        return spans;
    }

    /// <summary>Whether the thing on <paramref name="layer"/> and whatever is standing at
    /// <paramref name="cell"/> hold a course together (<c>SK18</c>). What is standing is the solid run rising
    /// off the terrain: a stamp seats on the ground and writes upward, so the run's top is its top — and where
    /// the thing rests on the stamp the run carries straight on into it, which is the two touching.
    /// A thing drawn clear above what it passes over shares the column and no course, and says nothing.</summary>
    private static bool SharesACourse(
        VoxelWorld world, (int X, int Z) cell, string layer,
        IReadOnlyDictionary<(string Layer, int X, int Z), List<(int Floor, int Top)>> thingSpans,
        IReadOnlyDictionary<(int X, int Z), int> groundTop)
    {
        if (!thingSpans.TryGetValue((layer, cell.X, cell.Z), out var spans) || spans.Count == 0) return false;
        if (!groundTop.TryGetValue(cell, out var ground)) return false;

        var standingTop = ground;
        while (standingTop < VoxelWorld.MaxHeight && world.GetBlock(cell.X, standingTop, cell.Z).Id != 0)
            standingTop++;

        // The spans are half-open: a thing floored at the run's top rests on it, which is a shared course.
        return spans.Any(span => span.Floor <= standingTop && ground < span.Top);
    }

    // Stamp the plan-compiled layout structures (already resolved + fanned to block coords) onto the world,
    // each on the ground of the layer it names, and say where the ground made one of them taller than ST4 allows.
    private static List<Finding> StampStructures(VoxelWorld world, BuiltTerrain terrain, StructureIntent? s)
    {
        var said = new List<Finding>();
        if (s is null) return said;
        foreach (var w in s.Walls.Where(wall => StampSwitches.On(wall.StampsOff, StampSwitches.Wall)))
        {
            var cells = w.Cells().ToList();
            var surface = terrain.SurfaceFor(w.Layer);
            var top = StructureStamper.StampWall(world, surface, cells, w.TopY, terrain.FloorFor(w.Layer));

            // The wall's top is one level, taken from the highest ground it crosses, so ground that falls
            // away along the seam leaves it taller at the low end. Said once per wall, at the column a
            // player meets it tallest.
            var proud = StructureStamper.WallCoursesProud(surface, cells, top);
            if (proud > RoomFrames.WallCoursesMax)
                said.Add(new Finding(LayoutRules.WallHeight,
                    $"approach wall '{w.Stamp.Unit}' from ({w.Start.X}, {w.Start.Z}) to ({w.End.X}, {w.End.Z}) "
                    + $"stands {proud} blocks above the ground at its lowest column, "
                    + $"more than {RoomFrames.WallCoursesMax} blocks",
                    Severity.Complaint, Subjects: [w.Stamp.Unit]));
        }
        foreach (var ic in s.IronCubes)
            StructureStamper.StampIronCubeAt(world, terrain.SurfaceFor(ic.Layer), ic.MinX, ic.MinZ, RoomFrames.IronSpan);
        return said;
    }

    // The plan-compiled pieces a match is played with rather than built: the defence chests and the entrance
    // lines, stamped with the gameplay stage.
    private static void StampMarkings(VoxelWorld world, BuiltTerrain terrain, StructureIntent? s)
    {
        if (s is null) return;
        foreach (var chest in s.Chests)
            DefenseChest.Place(world, terrain.SurfaceFor(chest.Layer), chest.X, chest.Z,
                               RoomEdges.OfWord(chest.Facing) ?? RoomEdge.PosZ);
        foreach (var line in s.RedstoneLines)
            StructureStamper.StampRedstoneLine(world, terrain.SurfaceFor(line.Layer), line.X1, line.Z1, line.X2, line.Z2);
    }

    // Provenance for the same plan-derived structures StampStructures just stamped — a separate pass rather
    // than folded into it, so the claim sits beside the stamp call it describes (see the call site) instead
    // of inside a method whose job is placing blocks.
    private static void ClaimStructures(WorldProvenance provenance, StructureIntent? s)
    {
        if (s is null) return;
        foreach (var wall in s.Walls.Where(wall => StampSwitches.On(wall.StampsOff, StampSwitches.Wall)))
            provenance.Claim(wall.Cells(), ProvenancePass.Structure, wall.Stamp);
        foreach (var chest in s.Chests)
            provenance.ClaimRect(chest.X, chest.Z, chest.X, chest.Z, ProvenancePass.Structure, chest.Stamp);
        for (var i = 0; i < s.IronCubes.Count; i++)
        {
            var cube = s.IronCubes[i];
            provenance.ClaimRect(cube.MinX, cube.MinZ, cube.MinX + RoomFrames.IronSpan - 1,
                cube.MinZ + RoomFrames.IronSpan - 1, ProvenancePass.Structure, cube.Stamp);
        }
        for (var i = 0; i < s.RedstoneLines.Count; i++)
        {
            // The run itself, from the stamper's own walk, rather than the bounding rect of its two ends. The
            // two are the same set only while the run is axis-aligned — which is what EntranceRow produces and
            // nothing states as a rule, so a diagonal run would have claimed its whole box.
            var line = s.RedstoneLines[i];
            provenance.Claim(
                StructureStamper.RedstoneLineCells(line.X1, line.Z1, line.X2, line.Z2),
                ProvenancePass.Structure, s.RedstoneLines[i].Stamp);
        }
    }

    // Intent footprints are a fractional corner pair over whole world blocks (max exclusive); the stampers
    // work in integers.
    private static IEnumerable<(int MinX, int MinZ, int MaxX, int MaxZ)> BlockRects(IEnumerable<Rect> rects)
        => rects.Select(r => ((int)Math.Floor(r.MinX), (int)Math.Floor(r.MinZ),
                              (int)Math.Ceiling(r.MaxX), (int)Math.Ceiling(r.MaxZ)));

    // Stamp each destroyable's structure and return the intent with every box resolved. One DestroyableBox
    // call per objective feeds both the blocks and (via the returned intent) the emitted region — the box is
    // never derived twice (OB8). An unknown style is dropped rather than defaulted: the plan validator
    // already errors on it, so reaching here means something upstream skipped the gate, and stamping the
    // wrong structure would hide that. A size with a side under one block, or a block stating none, is dropped the
    // same way (OB46), and so is a core touching the goal's face (OB49).
    private static List<DestroyableIntent>? StampDestroyables(
        VoxelWorld world, BuiltTerrain terrain, List<DestroyableIntent>? destroyables,
        IReadOnlyList<TeamDef> teams, List<(int X, int Z, int Data, GoalMarkerShape Shape)> markers,
        List<(string Kind, string Name, StampId Owner, BlockBox Box)> ceiling, WorldProvenance provenance,
        List<Finding> complaints)
    {
        if (destroyables is null) return null;
        var resolved = new List<DestroyableIntent>(destroyables.Count);
        for (var i = 0; i < destroyables.Count; i++)
        {
            var b = destroyables[i];
            if (!DestroyableStyles.TryParse(b.Style, out var style)) continue;
            if (b.Size is { IsSolid: false } || (style == DestroyableStyle.Block && b.Size is null)) continue;
            if (b.BedrockCore is { } core && !core.StrictlyInside(b.Extent)) continue;
            var owner = b.Stamp;
            // The same anchor→cell rule the compiler fanned this anchor with, so the stamp lands on the
            // block the plan validator measured and on the mirror of its own orbit image.
            var (ax, az) = ObjectiveFootprint.AnchorCell(b.Anchor.X, b.Anchor.Z);
            // A grounded goal's floor is its anchor's own course, whatever the ground there is.
            int? floor = b.Grounded ? (int)Math.Floor(b.Anchor.Y) : null;
            var box = ObjectiveStamper.DestroyableBox(
                terrain.SurfaceFor(b.Layer), ax, az, style, b.Float, size: b.Size, floor: floor);

            // What the goal is actually built in. A material its size is wrong for, or one this studio does
            // not build at all, is corrected rather than refused — and the correction rides into the resolved
            // intent, so the map.xml declares what was laid instead of a name matching nothing in its own
            // region (OB3).
            var (materials, correction) = DestroyableMaterials.Resolve(style, b.Materials, b.Size, b.Core);
            if (correction is not null)
                complaints.Add(new Finding(ObjectiveRules.StyleMaterial,
                    $"monument '{b.GoalName}' {correction}",
                    Severity.Complaint, Subjects: [owner.Unit]));

            ObjectiveStamper.StampDestroyable(world, box, style, DestroyableMaterials.BlockId(materials), b.Core);
            provenance.ClaimRect(box.MinX, box.MinZ, box.MaxX, box.MaxZ, ProvenancePass.Structure, owner);
            ceiling.Add(("monument", b.GoalName, owner, box));

            // A buried bedrock plate under the goal, so the monument cannot be undermined from below and the
            // ground under it cannot be mined away, and the defence chest set into the ground beside it.
            //
            // The plate is buried under the ground THE GOAL resolved on — the box's own floor less the float
            // that lifted it — and not under whatever is highest in the plate's own 5×5. The square is fixed
            // and the goal did not choose it, so on a goal near a lip it overhangs ground that is not the
            // goal's, and a plate reading that square takes its tallest column: one read per objective, used
            // by both, is what stops the two from disagreeing about which ground this goal stands on.
            // A grounded goal stands in the ground it was laid over, so it takes neither: the plate and the chest
            // would stand inside its own box.
            if (!b.Grounded)
            {
                var plate = StructureStamper.Platform(ax, az, box.MinY - b.Float);
                StructureStamper.StampPlatform(world, plate);
                StructureStamper.StampDefenseChest(world, terrain.SurfaceFor(b.Layer), plate.MinX, plate.MinZ, plate.MaxX, plate.MaxZ);
                provenance.ClaimRect(plate.MinX, plate.MinZ, plate.MaxX, plate.MaxZ, ProvenancePass.Structure, owner);
            }

            // One marker per destroyable — already one orbit image per entry (BoardCompiler fans team-outer).
            if (StampSwitches.On(b.StampsOff, StampSwitches.Marker))
                markers.Add((ax, az, WoolDataForTeam(b.Owner, teams), GoalMarkerShape.Cross));
            provenance.Claim(ax, az, ProvenancePass.Structure, owner);

            resolved.Add(b with { Materials = materials, Box = box, Float = b.Grounded ? 0 : b.Float });
        }
        return resolved;
    }

    /// <summary>
    /// Lay each capture point's pad and return the intent with its two boxes resolved — the same one-box rule
    /// the other objectives keep (OB8): the blocks laid here are the blocks the generator scopes its regions
    /// to, so the pad PGM recolours cannot miss the pad a player stands on.
    ///
    /// <para>No build-ceiling entry: the ceiling catches a structure raised over what a player can reach, and
    /// a pad cut into the terrain is by construction under it. The provenance claim it does take, so the
    /// dressing pass does not stand a tree on the hill.</para>
    ///
    /// <para>The marker is not stamped here. Every goal on a board hangs its marker at one altitude and that
    /// altitude is the build ceiling's, which is not known until the last house is standing — so a point's
    /// marker is laid with the rest of them, and its box comes back onto the intent there.</para>
    /// </summary>
    private static List<ControlPointIntent>? StampControlPoints(
        VoxelWorld world, BuiltTerrain terrain, List<ControlPointIntent>? points, WorldProvenance provenance)
    {
        if (points is null) return null;
        var resolved = new List<ControlPointIntent>(points.Count);
        foreach (var point in points)
        {
            var surface = terrain.SurfaceFor(point.Layer);
            var (ax, az) = ObjectiveFootprint.AnchorCell(point.Anchor.X, point.Anchor.Z);
            var size = Math.Clamp(point.Size, ObjectiveDefaults.MinControlPointSize, ObjectiveDefaults.MaxControlPointSize);

            var round = point.Shape == ControlPointShapes.Disc;
            var pad = ControlPointStamper.PadBox(surface, ax, az, size);
            var capture = ControlPointStamper.CaptureBox(pad);
            ControlPointStamper.StampPad(world, pad, surface, Blocks.StainedClay,
                                         BlockColors.BlockDamage(ObjectiveDefaults.ControlPointColor), round);
            ControlPointStamper.ClearCaptureVolume(world, capture, round);
            provenance.ClaimRect(pad.MinX, pad.MinZ, pad.MaxX, pad.MaxZ, ProvenancePass.Structure, point.Stamp);

            resolved.Add(point with { Size = size, PadBox = pad, CaptureBox = capture });
        }
        return resolved;
    }

    /// <summary>Stand each flag's banner at every post, on the ground under it, and claim the cell, so the post
    /// the map names is the banner PGM looks for (<see cref="FlagStamper"/>).</summary>
    private static List<FlagIntent>? StampFlags(
        VoxelWorld world, BuiltTerrain terrain, List<FlagIntent>? flags, List<TeamDef>? teams, WorldProvenance provenance)
    {
        if (flags is null) return null;
        return [.. flags.Select(flag => flag with
        {
            Posts = [.. flag.Posts.Select(post =>
            {
                var banner = FlagStamper.BannerBox(terrain.SurfaceFor(post.Layer), post.At.X, post.At.Z);
                FlagStamper.Stamp(world, banner, flag.BannerColor(teams), post.Yaw);
                provenance.ClaimRect(banner.MinX, banner.MinZ, banner.MaxX, banner.MaxZ, ProvenancePass.Structure, post.Stamp);
                return post with { BannerBox = banner };
            })],
        })];
    }

    /// <summary>Clear every score box to air, fanned by team across <paramref name="symmetry"/>, and answer the
    /// boxes as built, so the map names every box the world cleared.</summary>
    private static List<ScoreBoxIntent>? ClearScoreBoxes(VoxelWorld world, MapIntent intent, SymmetryIntent? symmetry)
    {
        if (intent.ScoreBoxes is not { } authored) return null;
        var boxes = symmetry is not null && intent.Teams is { Count: > 1 } teams
            ? SymmetryExpander.FillScoreBoxes(authored, teams, symmetry)!
            : authored;
        foreach (var box in boxes.Select(score => score.Box))
            for (var x = box.MinX; x <= box.MaxX; x++)
            for (var z = box.MinZ; z <= box.MaxZ; z++)
            for (var y = box.MinY; y <= box.MaxY; y++)
                world.SetBlock(x, y, z, Blocks.Air);
        return boxes;
    }

    /// <summary><b><c>OB29</c> — every capture point whose display regions PGM will not recolour.</b> Colour
    /// is the map's only signal that a point was captured, and PGM leaves a block outside
    /// <c>ColorUtils</c>'s set exactly as it found it, so such a point works and shows nothing.
    ///
    /// <para>Asked <b>last</b>, over the finished world, because the pad is a course of ground like any other
    /// and everything after the stamp can write over it — the terrain finish, a road the dressing pass paved,
    /// a thing laid across it. What PGM reads is the world, so that is what this reads.</para>
    ///
    /// <para><b>The two regions are asked separately</b>, because they are two signals rather than one. The
    /// pad is the progress pie — who is taking the point, and how far along — and the marker is the flat
    /// owner colour a player reads from across the board. A board keeping one and losing the other has lost
    /// exactly half of what a point tells anybody.</para>
    ///
    /// <para>Public for the reason <see cref="MapExportComposer.CheckGoalPlacement"/> is: the question is
    /// about a world and a set of resolved points, and the build is not the only place worth asking it.</para></summary>
    public static IEnumerable<Finding> CapturePointsShowColour(
        VoxelWorld world, IReadOnlyList<ControlPointIntent>? points)
    {
        foreach (var point in points ?? [])
        {
            foreach (var (region, box) in new[]
                     {
                         ("capture pad", point.PadBox),
                         ("objective marker", point.MarkerBox),
                     })
            {
                if (box is not { } display || ColourShows(world, display)) continue;
                yield return new Finding(ObjectiveRules.PointNeverChangesColour,
                    $"the {region} of the capture point from ({display.MinX}, {display.MinZ}) "
                    + $"to ({display.MaxX}, {display.MaxZ}) has no block that takes the team colour",
                    Severity.Complaint, Field: "control_points",
                    Subjects: point.Name.Length > 0 ? [point.Name] : null);
            }
        }
    }

    /// <summary><b><c>PT5</c> — a team tint painted over land more than one team enters.</b> The tint is one
    /// colour per canonical island, which is what makes it readable at all; an island two teams' spawns stand
    /// on therefore wears one team's colour everywhere, and on a board whose land is a single island that is
    /// the whole map.
    ///
    /// <para>Asked of the themes the painter <b>resolves</b>, on the shared island's own cells, rather than of
    /// the registry: a theme nothing applies paints nothing, and the ground layer is the one the island
    /// decomposition is of. The walk stops at the first tinting cell, and a board with no shared island never
    /// takes it.</para></summary>
    private static IEnumerable<Finding> TintOverSharedGround(
        IEnumerable<(int X, int Z)> footprint, MapIntent intent,
        Func<string, int, int, CellPaint> themeAt)
    {
        foreach (var island in TeamTerritory.Shared(footprint, intent))
        {
            if (!island.Cells.Any(cell => Materials.TintsByTeam(themeAt(SketchLayer.GroundId, cell.X, cell.Z).Theme)))
                continue;
            yield return new Finding(TerrainThemeRules.TintOverSharedGround,
                $"island '{island.Island}' of {island.Cells.Count} cells has the spawns of "
                + $"{string.Join(" and ", island.Teams.Select(team => $"'{team}'"))} "
                + "and is painted with a team colour pattern",
                Severity.Complaint, Field: $"islandTeams.{island.Island}", Subjects: [.. island.Teams]);
        }
    }

    /// <summary>Every spawner's pad: the square of ground its stack lands on, in the block the board named,
    /// laid into the course below the drop so the stack rests on the pad rather than beside it.
    ///
    /// <para>A spawner that names no block lays nothing, which is a board that has already built the ground
    /// its generator stands on.</para></summary>
    private static void StampSpawnerPads(VoxelWorld world, MapIntent intent)
    {
        foreach (var spawner in intent.Spawners ?? [])
            if (SpawnerGenerator.Ground(spawner) is { } laid)
                PadStamp.Lay(world, laid.Pad, (int)Math.Floor(spawner.At.Y) - 1, laid.BlockId, laid.Data);
    }

    /// <summary>Whether a display region holds anything PGM will recolour. One block is enough: PGM filters
    /// the region rather than requiring all of it, so a pad of stained clay with a stone kerb still draws its
    /// pie over the clay.</summary>
    private static bool ColourShows(VoxelWorld world, BlockBox box)
    {
        for (var y = box.MinY; y <= box.MaxY; y++)
        for (var z = box.MinZ; z <= box.MaxZ; z++)
        for (var x = box.MinX; x <= box.MaxX; x++)
            if (BlockRoles.IsColorAffected(world.GetBlock(x, y, z).Id)) return true;
        return false;
    }

    /// <summary>
    /// Hang each point's marker at the board's one marker altitude and carry its box back onto the intent,
    /// which the generator emits as the owner display region.
    ///
    /// <para><b>A hill's marker is the one that changes colour.</b> A wool room's and a destroyable's name the
    /// team the goal belongs to and are stamped in that team's dye for the whole match; a point belongs to
    /// nobody until somebody takes it, so its marker is laid in <b>white</b> — the neutral the corpus's own
    /// pads are built in — and PGM repaints it to the holder's colour and restores the white when the point
    /// goes neutral. That only happens because the marker's blocks are inside a region the point displays
    /// through, and it is the owner display region rather than the progress one: the progress display is a
    /// pie swept about the centre of its <em>own</em> bounds, so a marker sharing that region would move the
    /// centre off the pad and wipe the wrong point.</para>
    ///
    /// <para>Wool, because <c>ColorUtils</c> only recolours a closed set of materials and the marker has to
    /// be in it. Every other block in the box is air, so the region PGM enumerates is exactly the marker.</para>
    /// </summary>
    private static List<ControlPointIntent>? StampControlPointMarkers(
        VoxelWorld world, List<ControlPointIntent>? points, int markerFloor, WorldProvenance provenance)
    {
        if (points is null) return null;
        var neutral = BlockColors.BlockDamage(ObjectiveDefaults.ControlPointColor);
        var resolved = new List<ControlPointIntent>(points.Count);
        foreach (var point in points)
        {
            if (!StampSwitches.On(point.StampsOff, StampSwitches.Marker)) { resolved.Add(point); continue; }
            var (ax, az) = ObjectiveFootprint.AnchorCell(point.Anchor.X, point.Anchor.Z);
            GoalMarkerStamper.Stamp(world, ax, az, markerFloor, neutral, GoalMarkerShape.Cross);
            provenance.ClaimAloft(GoalMarkerStamper.Spans(ax, az, markerFloor, GoalMarkerShape.Cross));
            resolved.Add(point with { MarkerBox = GoalMarkerStamper.Box(ax, az, markerFloor) });
        }
        return resolved;
    }

    // Stamp each core's casing + lava and return the intent with every box resolved — the destroyable's
    // shape, and the same one-box rule (OB8). Obsidian is not a knob (DC1): PGM defaults to it and the
    // corpus is effectively unanimous.
    private static List<CoreIntent>? StampCores(
        VoxelWorld world, BuiltTerrain terrain, List<CoreIntent>? cores,
        IReadOnlyList<TeamDef> teams, List<(int X, int Z, int Data, GoalMarkerShape Shape)> markers,
        List<(string Kind, string Name, StampId Owner, BlockBox Box)> ceiling, WorldProvenance provenance,
        List<Finding> complaints)
    {
        if (cores is null) return null;
        var resolved = new List<CoreIntent>(cores.Count);
        for (var i = 0; i < cores.Count; i++)
        {
            var c = cores[i];
            var owner = c.Stamp;
            var (ax, az) = ObjectiveFootprint.AnchorCell(c.Anchor.X, c.Anchor.Z);
            var box = ObjectiveStamper.CoreBox(terrain.SurfaceFor(c.Layer), ax, az, c.Size, c.Height, c.Float);
            ObjectiveStamper.StampCore(world, box, Blocks.Obsidian, c.Shell, c.OpenTop);
            provenance.ClaimRect(box.MinX, box.MinZ, box.MaxX, box.MaxZ, ProvenancePass.Structure, owner);
            ceiling.Add(("core", c.GoalName, owner, box));

            // The defence chest a destroyable stands over, and no plate: a core is won by digging under it
            // until the lava leaks, so bedrock at a fixed depth is a floor across the objective's own rules
            // (the author's ruling). The dig is bounded by the terrain the board actually has.
            var (plateMinX, plateMinZ, plateMaxX, plateMaxZ) =
                ObjectiveFootprint.Centred(ax, az, StructureStamper.PlatformSize, StructureStamper.PlatformSize);
            StructureStamper.StampDefenseChest(world, terrain.SurfaceFor(c.Layer), plateMinX, plateMinZ, plateMaxX, plateMaxZ);
            provenance.ClaimRect(plateMinX, plateMinZ, plateMaxX, plateMaxZ, ProvenancePass.Structure, owner);

            // One marker per core — same already-fanned-per-orbit-image reasoning as the destroyable's.
            if (StampSwitches.On(c.StampsOff, StampSwitches.Marker))
                markers.Add((ax, az, WoolDataForTeam(c.Owner, teams), GoalMarkerShape.Cross));
            provenance.Claim(ax, az, ProvenancePass.Structure, owner);

            resolved.Add(new CoreIntent
            {
                Owner = c.Owner, Name = c.Name, Anchor = c.Anchor,
                Lava = c.Lava, LavaHeight = c.LavaHeight, OpenTop = c.OpenTop,
                Float = c.Float, Leak = c.Leak, Box = box,
            });
        }
        return resolved;
    }

    /// <summary>A goal standing over the height players may build to (OB23). The blocks above the line can
    /// still be broken, so nothing is unwinnable; what is wrong is that a goal is contested from ground
    /// nobody may build up to reach.</summary>
    private static void OverCeiling(
        List<Finding> complaints, string kind, string name, StampId owner, BlockBox box, int maxBuildHeight)
    {
        if (box.MaxY <= maxBuildHeight) return;
        complaints.Add(new Finding(ObjectiveRules.OverBuildCeiling,
            $"{kind} '{name}' tops out at y{box.MaxY}, more than the build ceiling of y{maxBuildHeight}",
            Severity.Complaint, Subjects: [owner.Unit]));
    }

    /// <summary>The XZ footprints (min/max inclusive) of the renewable iron cubes — the regions the map.xml
    /// renewables wiring covers so the mined ore regrows (ST2): every placeable spawn-side cube (WX8) plus
    /// any legacy <see cref="IronCube.Renew"/> directives an older stored intent still carries. Empty when
    /// there are none.</summary>
    public static IReadOnlyList<(int MinX, int MinZ, int MaxX, int MaxZ)> RenewableCubeFootprints(
        MapIntent intent, RoomShells shells)
    {
        var footprints = new List<(int MinX, int MinZ, int MaxX, int MaxZ)>();
        foreach (var s in intent.Spawns)
            foreach (var iron in SpawnRoom(s, shells.Spawn).Iron)
                if (iron.Placeable)
                    footprints.Add((iron.MinX, iron.MinZ, iron.MinX + iron.Size - 1, iron.MinZ + iron.Size - 1));
        if (intent.Structures is { } structures)
            footprints.AddRange(structures.IronCubes.Where(c => c.Renew).Select(c =>
                (c.MinX, c.MinZ, c.MinX + RoomFrames.IronSpan - 1, c.MinZ + RoomFrames.IronSpan - 1)));
        return footprints;
    }

    // A shell's roof sits at floorY + its style's top layer, so the floor must leave that much headroom below
    // the world ceiling — clamp every structure floor here so an author-elevated island can't push a stamp
    // past 255. A taller shell clamps lower, which is why the style is read rather than assumed.
    /// <summary>A floor low enough that the shell over it cannot run past the world ceiling. A gable's ridge
    /// climbs with the footprint it spans, so the headroom is reserved against that rather than against the
    /// flat answer — otherwise a tall roof near the top of the world is clipped instead of lowered.</summary>
    internal static int SafeFloor(
        int y, HouseStyle? style = null, int width = 0, int depth = 0, RoomEdge? front = null)
        => Math.Clamp(y, 1, VoxelWorld.MaxHeight - 1 - (style is null
            ? HouseStyle.MaxTopCourse
            : style.TopCourseOver(width, depth, front)));

    /// <summary>Record a room's plinth against the plinths already recorded, keeping the higher top where two
    /// footprints overlap — which is the level the later fill actually left, since each one levels to its own
    /// footprint's highest column and writes upward.</summary>
    private static void Raise(Dictionary<(int X, int Z), int> plinths, Dictionary<(int X, int Z), int> tops)
    {
        foreach (var (cell, top) in tops)
            if (!plinths.TryGetValue(cell, out var held) || top > held) plinths[cell] = top;
    }

    /// <summary>The surface the painter reads: the terrain's own, with every room's plinth standing on it.
    ///
    /// <para>A plinth is ground the build raised, and the painter finishes ground against a surface map — so
    /// a fill laid above the top that map states is a course it never addresses, and a room's ground stays raw
    /// stone on a board that is painted everywhere else. A cell is raised only in the layer whose
    /// surface it was levelled from, matched by the top the plinth replaced, so a storey standing under a room
    /// on a stacked board keeps its own surface and is painted at it.</para>
    ///
    /// <para>The terrain's own maps are left alone. What reads them afterwards asks where the <em>ground</em>
    /// is — the dressing pass seats a tree on it, the walk prices a step over it — and a plinth is ground with
    /// a building on it, which is not a thing to plant on or route across.</para></summary>
    /// <summary>Every column a wool room's or a spawn's protection covers. Its region runs from the world's bottom to
    /// its top, so no enemy crosses a tunnel cut under it, and a carve leaves the whole column.</summary>
    private static HashSet<(int X, int Z)> ProtectedColumns(IEnumerable<WoolIntent> wools, IEnumerable<SpawnIntent> spawns)
    {
        var columns = new HashSet<(int X, int Z)>();
        foreach (var (minX, minZ, maxX, maxZ) in BlockRects(wools.SelectMany(wool => wool.Protection)
                                                                .Concat(spawns.SelectMany(spawn => spawn.Protection))))
            for (var x = minX; x < maxX; x++)
                for (var z = minZ; z < maxZ; z++) columns.Add((x, z));
        return columns;
    }

    /// <summary>The columns of <paramref name="groundTop"/> that stand on ground reaching down to the void's bottom:
    /// every one but an enclosure's void, which is air from the bottom to the roof over it.</summary>
    private static IReadOnlyDictionary<(int X, int Z), int> GroundOverTheBottom(
        IReadOnlyDictionary<(int X, int Z), int> groundTop, IReadOnlyList<Enclosure> enclosures)
    {
        if (enclosures.Count == 0) return groundTop;
        var hollow = enclosures.SelectMany(enclosure => enclosure.Void).ToHashSet();
        return groundTop.Where(column => !hollow.Contains(column.Key)).ToDictionary(column => column.Key, column => column.Value);
    }

    /// <summary>The surface snow falls on: <paramref name="groundTop"/>, and every column an enclosure's thing tops,
    /// at its top, since a structure open to the sky takes the snow its theme states.</summary>
    private static IReadOnlyDictionary<(int X, int Z), int> SnowGround(
        BuiltTerrain terrain, IReadOnlyDictionary<(int X, int Z), int> groundTop, IReadOnlyList<Enclosure> enclosures)
    {
        if (enclosures.Count == 0) return groundTop;
        var snowTop = new Dictionary<(int X, int Z), int>(groundTop);
        foreach (var layer in enclosures.SelectMany(enclosure => enclosure.Layers).Distinct(StringComparer.Ordinal))
            if (terrain.SurfaceByLayer.TryGetValue(layer, out var tops))
                foreach (var (cell, top) in tops)
                    if (terrain.SurfaceTop.TryGetValue(cell, out var highest) && highest == top) snowTop[cell] = top;
        return snowTop;
    }

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> PaintSurface(
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> byLayer,
        Dictionary<(int X, int Z), int> plinths)
    {
        if (plinths.Count == 0) return byLayer;
        var painted = new Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>>(byLayer.Count);
        foreach (var (layer, tops) in byLayer)
        {
            Dictionary<(int X, int Z), int>? raised = null;
            foreach (var (cell, top) in plinths)
                if (tops.TryGetValue(cell, out var held) && held < top)
                    (raised ??= new Dictionary<(int X, int Z), int>(tops))[cell] = top;
            painted[layer] = raised ?? tops;
        }
        return painted;
    }

    /// <summary>The floor a room shell rests on: the highest surface over the columns its footprint spans —
    /// not the one at its marker, which is a grid line whose side does not survive the symmetry orbit.
    ///
    /// <para><b>The floor course replaces the ground's top block rather than sitting on it.</b> A surface top is
    /// the first <em>air</em> cell over a column, so laying the floor there puts it a block proud of the terrain
    /// and a player steps up on the way in and drops on the way out. One block down is the ground's own top
    /// course, so the room's floor sinks into the platform and comes out flush — and a floor deeper than one
    /// course digs further in, which is what a stack claimed downward is for. It overwrites what it lands on,
    /// the bedrock foundation included, because the foundation is what the building stands on and the floor is
    /// what stands on the foundation.</para></summary>
    public static int FrameFloor(
        RoomFrame frame, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, HouseStyle? style = null)
        => SafeFloor(
            PositionSnap.SurfaceYOver(surfaceTop, frame.MinX, frame.MinZ, frame.MaxX - 1, frame.MaxZ - 1, 1) - 1,
            style, frame.Width, frame.Length,
            // The frame's own door, because a shed and a saltbox climb with the span perpendicular to it: a
            // room whose entry contract puts the door on the long wall reserves more headroom than the same
            // room fronting the short one.
            frame.Doors.Count > 0 ? frame.Doors[0].Edge : null);

    /// <summary>How far over its floor the roof of a wool room standing on a hall's floor lies: its shell's top
    /// course over the frame it is stamped on, so the slab lies on the shell, and the hall's own roof where it
    /// stands on open ground.</summary>
    public static int ShellClearance(WoolIntent wool, HouseStyle? woolStyle)
    {
        if (RoomStyleScope.StyleOf(wool.House, woolStyle, HouseStyle.Wool) is not { } shell)
            return PgmStudio.Pgm.Sketch.Enclosure.LeastClearance;
        var frame = WoolFrame(wool, woolStyle);
        return shell.TopCourseOver(frame.Width, frame.Length, frame.Doors.Count > 0 ? frame.Doors[0].Edge : null);
    }

    /// <summary>The frame the export stamps for a wool: resolved on the region it owns, with its entry
    /// interfaces cutting the doors (WX1/WX6). Shared with the structure preview so the drawn box and the
    /// stamped shell cannot disagree. A wool with no region at all — a partial intent — falls back to the
    /// marker-anchored default. A reflected wool (<see cref="WoolIntent.Reflected"/>) resolves a reflected
    /// frame, so its cage is laid out as the mirror of the one it is an image of.</summary>
    public static RoomFrame WoolFrame(WoolIntent w, HouseStyle? mapStyle) =>
        UnreflectedWoolFrame(w, RoomStyleScope.StyleOf(w.House, mapStyle, HouseStyle.Wool))
            with { Reflected = w.Reflected };

    private static RoomFrame UnreflectedWoolFrame(WoolIntent w, HouseStyle? style) =>
        ResolvedWool(w, style, out _) ?? DefaultFrame(w.Spawn.X, w.Spawn.Z, [], style);

    /// <summary>The frame a wool resolves on its region under the shell <paramref name="style"/> stands it in —
    /// none for open ground — or null with the refusal that stopped it, and null with no refusal where it stands
    /// on no region.</summary>
    internal static RoomFrame? ResolvedWool(WoolIntent w, HouseStyle? style, out Finding? refusal)
    {
        refusal = null;
        if (Ground(w.Protection) is not { } ground) return null;
        var (markerX, markerZ) = PositionSnap.SnapHalfXZ(w.Spawn.X, w.Spawn.Z);
        return RoomFrames.Resolve(
            ground, StatedFootprint(w.House?.Room), style is not null, markerX, markerZ, CageDoors(w), spawn: false,
            out refusal, style?.Doorway.Width);
    }

    /// <summary>The doors a wool room is cut with: its stated ones, or where it states none, one centred on the
    /// side of its region facing the board's centre — an intent read against its layout states one on the side
    /// meeting the most ground (<see cref="PgmStudio.Pgm.Sketch.WoolDoors.Settled"/>).</summary>
    private static List<AskedDoor> CageDoors(WoolIntent w) =>
        w.Doors.Count > 0 ? StatedDoor.Asked(w.Doors) : [new AskedDoor(Toward(w.Protection))];

    // The side of a region facing the board's centre, with no ground to read.
    private static RoomEdge Toward(IReadOnlyList<Rect> regions) =>
        PgmStudio.Pgm.Sketch.WoolDoors.Side(regions, _ => false, (0, 0));

    /// <inheritdoc cref="WoolFrame"/>
    /// <remarks>A spawn resolves its room together with the region's iron markers: each cube stands clear of
    /// the shell in the ring around it, and an unfittable marker comes back unplaceable (WX8/WX9) — nothing
    /// stamps for it. A reflected spawn (<see cref="SpawnIntent.Reflected"/>) resolves a reflected frame, so
    /// its hall and its monument seats are laid out as the mirror of the ones it is an image of.</remarks>
    public static ResolvedRoom SpawnRoom(SpawnIntent s, HouseStyle? mapStyle)
    {
        var room = UnreflectedSpawnRoom(s, RoomStyleScope.StyleOf(s.House, mapStyle, HouseStyle.Spawn));
        return room with { Frame = room.Frame with { Reflected = s.Reflected } };
    }

    private static ResolvedRoom UnreflectedSpawnRoom(SpawnIntent s, HouseStyle? style) =>
        ResolvedSpawn(s, style, out _)
        ?? new ResolvedRoom(DefaultFrame(s.Point.X, s.Point.Z, s.AskedDoors(), style), []);

    /// <summary>The room a spawn resolves on its region under the shell <paramref name="style"/> stands it in,
    /// its iron with it, or null with the refusal that stopped it — null and no refusal where it stands on no
    /// region.</summary>
    internal static ResolvedRoom? ResolvedSpawn(SpawnIntent s, HouseStyle? style, out Finding? refusal)
    {
        refusal = null;
        if (Ground(s.Protection) is not { } ground) return null;
        var (markerX, markerZ) = PositionSnap.SnapHalfXZ(s.Point.X, s.Point.Z);
        return RoomFrames.ResolveRoom(
            ground, StatedFootprint(s.House?.Room), style is not null, markerX, markerZ, s.AskedDoors(), spawn: true,
            [.. s.Iron.Select(iron => PositionSnap.SnapHalfXZ(iron.X, iron.Z))], out refusal, style?.Doorway.Width);
    }

    /// <summary>The complaint a resolved room raises when it is larger than a room (<c>WX13</c>), or null.
    ///
    /// <para>Asked here rather than of the plan, because here is where the frame exists. A region that states
    /// no footprint of its own has one derived from it — the region inset a block on every side — so the
    /// building does not overflow the region, it is the region, and an eighty-block spawn zone raises an
    /// eighty-block hall with nothing anywhere saying so. The plan's own lint sees this only on a plan, and a
    /// hand-authored intent never passes through one.</para></summary>
    private static Finding? OversizedRoom(string kind, string owner, RoomFrame frame)
    {
        if (frame.Width <= RoomFrames.FootprintCap && frame.Length <= RoomFrames.FootprintCap) return null;
        return new Finding(RoomFrameRules.RoomIsAField,
            $"the {kind} room for '{owner}' is {frame.Width} by {frame.Length} blocks, "
            + $"more than {RoomFrames.FootprintCap} by {RoomFrames.FootprintCap} blocks",
            Severity.Complaint, Subjects: [owner]);
    }

    /// <summary>The complaint each kind of room raises when it stands in the studio's own shell (<c>WX14</c>):
    /// one per kind, counting its rooms and naming their units. The shell is compared by what it builds, so a binding
    /// that copies the shipped shell is the shipped shell; open ground (a null shell) raises none.</summary>
    private static IEnumerable<Finding> BedrockBoxes(
        IReadOnlyList<WoolIntent> wools, HouseStyle? woolStyle, IReadOnlyList<SpawnIntent> spawns, HouseStyle? spawnStyle)
    {
        var shippedWools = wools.Where(w => IsShipped(RoomStyleScope.StyleOf(w.House, woolStyle, HouseStyle.Wool), HouseStyle.Wool)).ToList();
        if (shippedWools.Count > 0) yield return Shipped("wool", shippedWools.Count, [.. shippedWools.Select(w => w.Stamp.Unit)]);
        var shippedSpawns = spawns.Where(s => IsShipped(RoomStyleScope.StyleOf(s.House, spawnStyle, HouseStyle.Spawn), HouseStyle.Spawn)).ToList();
        if (shippedSpawns.Count > 0) yield return Shipped("spawn", shippedSpawns.Count, [.. shippedSpawns.Select(s => s.Stamp.Unit)]);

        static bool IsShipped(HouseStyle? style, HouseStyle shipped) =>
            style is not null
            && (ReferenceEquals(style, shipped) || HouseStyleJson.Serialize(style) == HouseStyleJson.Serialize(shipped));

        // Counted by room and named by unit: a room's orbit images are one unit, which is what the canvas
        // highlights, and every image of it stands in the shell.
        static Finding Shipped(string kind, int count, IReadOnlyList<string> stamps)
        {
            var units = stamps.Distinct().ToList();
            var rooms = count == 1 ? $"1 {kind} room has no house of its own"
                                   : $"{count} {kind} rooms have no house of their own";
            return new Finding(RoomFrameRules.BedrockBox,
                rooms,
                Severity.Complaint, Field: $"roomStyles.{kind}", Subjects: units);
        }
    }

    /// <summary>The ground a room stands on: what the region encloses, as one block rect, or null where the
    /// intent states no region. A plan-compiled room owns exactly its piece and this is that rectangle; an
    /// author who drew a complex zone gets the rectangle around it, since a room is framed on one.</summary>
    private static BlockRect? Ground(IReadOnlyList<Rect> region) => region.Count == 0 ? null
        : new BlockRect(
            (int)region.Min(r => r.MinX), (int)region.Min(r => r.MinZ),
            (int)region.Max(r => r.MaxX), (int)region.Max(r => r.MaxZ));

    /// <summary>An intent rect as the block rect the resolver takes, or null where none was stated.</summary>
    private static BlockRect? StatedFootprint(Rect? rect) => rect is { } r
        ? new BlockRect((int)r.MinX, (int)r.MinZ, (int)r.MaxX, (int)r.MaxZ)
        : null;

    // The legacy default: the room a 10×10 piece centred on the integer-snapped marker resolves to — the
    // original 8×8 shell, with the single yaw door for a spawn and for a wool room one facing the board's
    // centre. Also the fallback when an authored piece refuses to frame (the validator gates plan exports, so
    // reaching that fallback means a hand-edited intent — stamping the default beats failing the export).
    private static RoomFrame DefaultFrame(
        double x, double z, IReadOnlyList<AskedDoor> spawnDoors, HouseStyle? style)
    {
        var (anchorX, anchorZ) = PositionSnap.SnapXZ(x, z);
        int minX = anchorX - 5, minZ = anchorZ - 5, maxX = anchorX + 5, maxZ = anchorZ + 5;
        var piece = new BlockRect(minX, minZ, maxX, maxZ);
        IReadOnlyList<AskedDoor> doors = spawnDoors.Count > 0 ? spawnDoors : [new AskedDoor(Toward([new Rect(minX, minZ, maxX, maxZ)]))];
        // The footprint is stated rather than defaulted: this synthetic rect is the room a piece-less marker
        // has always resolved to, so the shell is its own one-block inset and no door gap is taken out of it.
        return RoomFrames.Resolve(piece, new BlockRect(minX + 1, minZ + 1, maxX - 1, maxZ - 1), style is not null,
            anchorX, anchorZ, doors, spawn: spawnDoors.Count > 0, out _, style?.Doorway.Width)!;
    }

    /// <summary>The teams that capture a wool: its authored monument teams, or — when none were authored
    /// (the monument step is auto-wired away for sketch maps) — every team except the owner.</summary>
    private static IReadOnlyList<string> Capturers(WoolIntent w, IReadOnlyList<TeamDef> teams)
        => w.Monuments.Count > 0
            ? [.. w.Monuments.Select(m => m.Team)]
            : [.. teams.Where(t => t.Id != w.Owner).Select(t => t.Id)];

    /// <summary>The wool colour slug: the wool's own colour, else its owner team's colour, else white.</summary>
    private static string ColorSlug(WoolIntent w, IReadOnlyList<TeamDef> teams)
    {
        var raw = !string.IsNullOrWhiteSpace(w.Color)
            ? w.Color
            : teams.FirstOrDefault(t => t.Id == w.Owner)?.Color ?? "white";
        return BlockColors.Normalize(raw);
    }

    /// <summary>The wool/clay data value for a team's display colour. <see cref="BlockColors.BlockDamage"/>
    /// resolves chat-colour team palettes (gold, aqua, dark aqua, …) to their nearest wool.</summary>
    private static int WoolDataForTeam(string teamId, IReadOnlyList<TeamDef> teams)
        => BlockColors.BlockDamage(teams.FirstOrDefault(t => t.Id == teamId)?.Color ?? "white");

    /// <summary>Whether an authored monument stands on the block the build carries it on. Compared as block
    /// cells, because a stated coordinate is a double and the built one is the air cell of a stamp.</summary>
    private static bool SamePlace(Pt stated, Pt carried) =>
        Cell(stated.X) == carried.X && Cell(stated.Y) == carried.Y && Cell(stated.Z) == carried.Z;

    private static int Cell(double at) => (int)Math.Floor(at);
}
