using System.Text;
using PgmStudio.Analysis.Scan;
using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>The outcome of composing a map for export: either a refusal — the status it is answered under, the
/// gate's short label and the findings themselves — or the composed <c>map.xml</c>. For a sketch-originated map
/// <see cref="World"/> also carries the synthesised voxel world so the caller can bundle its region files.
/// <para>A refusal is handed over as findings rather than as a rendered body: this composer sits below
/// <c>Api</c>, and the layer that answers HTTP is the one that renders the envelope, so a caller cannot tell how
/// deep the refusal was raised.</para>
/// <para><b>Doc</b> — The composed map document, on success — what the XML was written from, and what a
/// post-export read (the coverage measure, a headless driver's own analysis) consumes without re-parsing the XML
/// it just wrote.</para>
/// <para><b>Remarks</b> — What the stations asked said that stops nothing, on success, for the route to carry on
/// the response beside the build's own declines.</para></summary>
public sealed record ExportComposition(
    Refusal? Refusal, string? Xml, BuiltWorld? World, Dict? Doc = null, IReadOnlyList<Finding>? Remarks = null);

/// <summary>
/// The shared pipeline behind <c>GET /map/{slug}/xml</c> and <c>GET /map/{slug}/export</c>: the check
/// stations, sketch-intent resolution, and XML composition — so the two routes can't drift, and
/// the reviewed XML is exactly what ships. For a sketch map it builds the world and re-projects the resolved
/// intent (snapped spawns + auto-derived monument locations) so the XML agrees with the world; the build +
/// compose run under one guard, surfacing any failure as a structured error.
///
/// <para>Pure — no DB, no IO. Everything the store would otherwise supply (whether the map is intent-authored,
/// the traversability segments, the stored authoring intent for a sketch map, the cached surface palette and
/// spawn-ore renewables for everything else) is loaded by the caller and handed in, which is what lets a
/// headless driver reach this without reaching a database.</para>
/// </summary>
public static class MapExportComposer
{
    /// <summary><b>isIntent</b> is whether the map was authored through the declarative intent model — gates the
    /// traversability check below (corpus maps have none and export unconditionally).
    /// <para><b>segments</b> — The map's scanned layer segments, for the traversability check. Only read when
    /// <paramref name="isIntent"/> is true; null when the map was never scanned.</para>
    /// <para><b>intent</b> — The stored authoring intent. Required when <paramref name="layoutBytes"/> is not
    /// null — a sketch-originated map resolves it against the world it builds; on any other intent map it is what
    /// the document was composed from.</para>
    /// <para><b>worldBlocks</b> — Every block id the scanned world holds, for a non-sketch intent map's
    /// <c>itemremove</c>. Ignored for a sketch map, which has no scanned world.</para>
    /// <para><b>resources</b> — The cached resource blocks, for a non-sketch intent map's renewables. Ignored for
    /// a sketch map, which derives its own renewable cubes from the world it just built.</para>
    /// <para><b>accounts</b> — The builders the layout names (<see cref="BuilderCredits.Named"/>) that the
    /// caller resolved to accounts, so their credit is written by uuid. Null credits every one by name.</para>
    /// <para><b>banners</b> — The block every banner the world scan found stands in, for a non-sketch intent map's
    /// flags (<see cref="XmlChecks.BannerlessFlags"/>). Ignored for a sketch map, whose build stands its own.</para>
    /// <para><b>zones</b> — The edit pass over a non-sketch intent map's scan, for the dead-ground check. Null
    /// where the map was never scanned.</para>
    /// <para><b>placesJson</b> — The map's places document, which a sketch map's paint rules may be held to.</para>
    /// <para><b>overrideRefusals</b> — Export despite what the stations refuse (<see cref="ExportRules.RefusalsOverridden"/>).</para></summary>
    public static ExportComposition Compose(
        Dict doc, byte[]? layoutBytes, bool isIntent, SegmentIndex? segments, MapIntent? intent,
        IReadOnlyCollection<int>? worldBlocks, IReadOnlyList<(string Type, int X, int Y, int Z)> resources,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null,
        IReadOnlyCollection<(int X, int Y, int Z)>? banners = null, Editability.Result? zones = null,
        string? placesJson = null, bool overrideRefusals = false)
    {
        try
        {
            // Sketch-originated: synthesise the world, re-project the resolved intent so the XML agrees with
            // it, then compose (no scanned surface/resources for a sketch map). Every gate a sketch map is
            // held to is inside that call rather than in front of it, so a driver reaching it directly is
            // judged by the same chain this route is.
            if (layoutBytes is not null)
                return BuildAndCompose(doc, Encoding.UTF8.GetString(layoutBytes), intent!, accounts: accounts,
                                       placesJson: placesJson, overrideRefusals: overrideRefusals);

            // Every check of the composed document (Checks, CheckStation.Xml), then, for an authored map, every
            // check of the walk over the world scanned into the store (CheckStation.Walk). A map that ships its own
            // world has no authored ground to be held to, so it is asked only what PGM refuses at load.
            var stops = new Stops(overrideRefusals);
            var xmlChecks = Checks.Each(CheckStation.Xml,
                new ComposedMap(doc, isIntent ? intent : null, isIntent, isIntent ? banners ?? [] : null,
                    MapXmlComposer.Includes(doc, isIntent)));
            if (stops.At(Refused(xmlChecks)) is { } unloadable) return unloadable;

            try
            {
                IReadOnlyList<(string Gate, Findings Findings)> walkChecks = isIntent
                    ? Checks.Each(CheckStation.Walk, new MapWalk(doc, WorldWalk.Ground(doc, segments), zones))
                    : [];
                if (stops.At(Refused(walkChecks)) is { } cutOff) return cutOff;

                // Other maps get plain XML (they already ship a world). Intent maps additionally get the world's
                // clutter + spawn-ore renewables, both read at scan — never triggering a world scan on export.
                var xml = MapXmlComposer.Compose(doc, isIntent, worldBlocks, resources);
                IReadOnlyList<Finding> asked = [.. xmlChecks.SelectMany(asked => asked.Findings), .. walkChecks.SelectMany(asked => asked.Findings)];
                return new(null, xml, null, Remarks: isIntent || overrideRefusals ? Carried(asked) : null);
            }
            catch (Exception ex) when (stops.Overridden is { } overridden && ex is not DressingParseException)
            {
                return overridden;
            }
        }
        catch (DressingParseException ex)
        {
            // A malformed dressing document is an authoring error, not a reason to export the map bare —
            // refused by name rather than silently read as though nothing had been placed.
            return Refuse("dressing document invalid", [ex.Finding], 422);
        }
        // Anything else is not this gate's to name, so it propagates: the API's middleware logs the trace and
        // answers RQ2, and the headless driver gets the exception it can debug. Catching it here would answer
        // the studio's own fault as the caller's, and this composer has no logger to keep the trace in.
    }

    /// <summary>The sketch leg of the export, and the one chain every caller runs so none can drift past
    /// another's gates: refuse a board too large to build, build the world, then <see cref="ComposeBuilt"/>.
    /// <paramref name="decorate"/> runs after the intent is projected and before the document is judged —
    /// where a driver states identity the intent does not carry (name, version, objective, authors).
    /// Exceptions propagate; <see cref="Compose"/> is the caller that turns them into structured errors, and
    /// a headless driver keeps its own crash semantics.
    /// <para><b>Every gate a sketch map is held to is in this chain</b>, so which door a caller came through
    /// cannot change what it is judged by.</para>
    /// <para>The builders' credits (<see cref="BuilderCredits"/>) are added after
    /// <paramref name="decorate"/>, so a person the driver credits is not credited twice;
    /// <paramref name="accounts"/> is <see cref="Compose"/>'s.</para></summary>
    public static ExportComposition BuildAndCompose(
        Dict doc, string layoutJson, MapIntent intent, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null, string? placesJson = null,
        bool overrideRefusals = false)
    {
        // SK2 — a board whose extent is past what the studio will realize is refused before the build, not
        // during it: the cost is paid per column of the extent whether or not ground is drawn there. Asked in
        // the shared leg, so a headless driver is refused by the same measure the HTTP export is, and asked even
        // of an export that overrides refusals, because it guards the machine rather than the map.
        if (SketchLayoutCheck.Check(layoutJson) is { Refuses: true } oversized)
            return Refuse("the board cannot be built as drawn", [.. oversized.Refusals], 422);

        return ComposeBuilt(doc, BuiltWorlds.Of(layoutJson, intent, placesJson: placesJson), intent, layoutJson, decorate, accounts,
                            placesJson, overrideRefusals);
    }

    /// <summary>The leg of the export after the build, over a world already built from any ground — a sketch
    /// layout's (<see cref="BuildAndCompose"/>) or one a board script built with <see cref="WorldBuilder.BuildOn"/>:
    /// ask the World station of it, project the resolved intent, ask the Xml station of the document and the Walk
    /// station of the world, ask the Document station of the stored documents, compose the XML.
    /// <paramref name="intent"/> is the intent as authored, which the document checks read;
    /// <paramref name="layoutJson"/> is the sketch layout the world was built from, or null for a ground that is
    /// not one; <paramref name="placesJson"/> is the map's places document, which a paint rule may be held to.
    /// With <paramref name="overrideRefusals"/> no station's refusal stops the export: each rides on it as a complaint,
    /// and <see cref="ExportRules.RefusalsOverridden"/> names the rules that would have stopped it. Where the export
    /// cannot be written past what a refusal found, the first refusal overridden answers instead.</summary>
    public static ExportComposition ComposeBuilt(
        Dict doc, BuiltWorld built, MapIntent intent, string? layoutJson = null, Action<Dict>? decorate = null,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts = null, string? placesJson = null,
        bool overrideRefusals = false)
    {
        // Every check of the built world (Checks, CheckStation.World), in their order: the goals over the ground the
        // build stood on (OB17), floating over the world just built (OB37, OB38), and the rest. The first gate
        // that refuses names the refusal; a complaint rides on the composition.
        var stops = new Stops(overrideRefusals);
        var worldChecks = Checks.Each(CheckStation.World, built);
        if (stops.At(Refused(worldChecks)) is { } unbuildable) return unbuildable;

        try
        {
            return ComposeChecked(doc, built, intent, layoutJson, decorate, accounts, placesJson, worldChecks, stops);
        }
        catch (Exception ex) when (stops.Overridden is { } overridden && ex is not DressingParseException)
        {
            return overridden;
        }
    }

    // ComposeBuilt past its world checks: write the document, ask the rest of the stations, compose the XML.
    private static ExportComposition ComposeChecked(
        Dict doc, BuiltWorld built, MapIntent intent, string? layoutJson, Action<Dict>? decorate,
        IReadOnlyDictionary<string, (string Uuid, string Name)>? accounts, string? placesJson,
        IReadOnlyList<(string Gate, Findings Findings)> worldChecks, Stops stops)
    {
        var goals = built.ResolvedIntent;
        IntentGenerator.Apply(doc, goals);
        decorate?.Invoke(doc);
        BuilderCredits.Apply(doc, built.Dressing.TreeBuilders, built.Dressing.SchematicBuilders, accounts);

        // Every check of the document the slices have just written (CheckStation.Xml), then every check of the walk
        // over the world this export writes, bridged where that document grants building (CheckStation.Walk). Both
        // read the spawns, wools and goals the slices emit, so neither can be asked before them.
        var xmlChecks = Checks.Each(CheckStation.Xml, new ComposedMap(doc, goals, Authored: true,
            Includes: MapXmlComposer.Includes(doc, isIntent: true)));
        if (stops.At(Refused(xmlChecks)) is { } unloadable) return unloadable;
        var walkChecks = Checks.Each(CheckStation.Walk, MapWalk.Built(built, doc));
        if (stops.At(Refused(walkChecks)) is { } cutOff) return cutOff;

        // Every check of the stored documents (Checks, CheckStation.Document), the ones GET /findings answers, so a
        // refusal the sketch shows is the refusal that stops its export. The board's play rules refuse here as they
        // always have; every other document check rides on the export as a complaint, the way a rule is raised first.
        var documentChecks = Checks.Each(CheckStation.Document, new MapDocuments(intent, layoutJson, placesJson));
        var play = documentChecks.FirstOrDefault(asked => asked.Gate == DocumentChecks.PlayGate);
        if (stops.At(play.Findings is { Refuses: true } ? Refuse(play.Gate, [.. play.Findings.Refusals]) : null) is { } unplayable)
            return unplayable;

        var renewCubes = WorldBuilder.RenewableCubeFootprints(goals, built.Shells);
        var sketchXml = MapXmlComposer.Compose(doc, isIntent: true, worldBlocks: null, resources: [], renewCubes);
        return new(null, sketchXml, built, doc, Carried([
            .. xmlChecks.SelectMany(asked => asked.Findings),
            .. walkChecks.SelectMany(asked => asked.Findings),
            .. documentChecks.SelectMany(asked => asked.Gate == DocumentChecks.PlayGate
                ? (IEnumerable<Finding>)asked.Findings : asked.Findings.Select(finding => finding.AsComplaint())),
            .. worldChecks.SelectMany(asked => asked.Findings)]));
    }

    /// <summary>What an export that went ahead carries: every finding the stations raised, each refusal among
    /// them as a complaint, and ahead of them one <see cref="ExportRules.RefusalsOverridden"/> naming the rules that
    /// refused, where any did. A refusal reaches here only from an export asked to override them.</summary>
    private static IReadOnlyList<Finding> Carried(IReadOnlyList<Finding> raised)
    {
        var refused = raised.Where(finding => finding.Refuses).Select(finding => finding.Rule).Distinct().ToList();
        if (refused.Count == 0) return raised;
        var overridden = new Finding(ExportRules.RefusalsOverridden,
            $"exported though {string.Join(", ", refused)} refuse{(refused.Count == 1 ? "s" : "")} the map", Severity.Complaint);
        return [overridden, .. raised.Select(finding => finding.AsComplaint())];
    }

    /// <summary>Which refusal stops an export. Without an override the first one does; with one none does, and the
    /// first is kept as <see cref="Overridden"/>, which answers in place of an export that cannot be written past
    /// what that refusal found.</summary>
    private sealed class Stops(bool overrideRefusals)
    {
        public ExportComposition? Overridden { get; private set; }

        public ExportComposition? At(ExportComposition? refusal)
        {
            if (refusal is null || !overrideRefusals) return refusal;
            Overridden ??= refusal;
            return null;
        }
    }

    private static ExportComposition Refuse(string error, IReadOnlyList<Finding> findings, int status = 409) =>
        new(new Refusal(status, error, findings), null, null);

    /// <summary>The refusal the first refusing gate of <paramref name="asked"/> names, or null where none
    /// refuses.</summary>
    private static ExportComposition? Refused(IReadOnlyList<(string Gate, Findings Findings)> asked) =>
        Checks.FirstRefusing(asked) is { } refusing ? Refuse(refusing.Gate, refusing.Refusals) : null;

    // ── OB17 — objective placement, over the ground the rasterizer actually produced ──────────────────────

    /// <summary> <b><c>WX11</c> — every stamped structure the ground beside it falls away from.</b> A
    /// foundation seals the column under the whole footprint and levels it at the footprint's own highest, so
    /// where the cell beside a building sits well below the floor it stands on, what the building shows the
    /// world is a sheer face of bedrock: a wall nobody drew, at a height nobody chose.
    /// <para><b>Ground the board drew, and only that.</b> A neighbour that is void is the edge of the map
    /// rather than a face, and a structure at the rim is where the board stops — the same line <c>DR-DRY</c>
    /// draws for water meeting the void. Measuring against it reported the floor's own height above y=0 as
    /// though it were a step, so every structure at the rim raised one and the number it carried was its
    /// altitude.</para>
    /// <para><b>And only what lays a foundation is asked</b> (<see cref="StructureStamper.FoundationKinds"/>),
    /// from the floor <see cref="StructureStamper.FoundationLevel"/> levels it to — the stamp's own reading,
    /// which is the height of every cell in the footprint because the stamp levelled them to it. A placed
    /// building lays none: it seats on its lowest column and digs the rest out. A bedrock wall, a redstone
    /// line and a goal's buried plate level nothing either, so against a footprint that spans a step — a wall sitting on the seam between two pieces —
    /// the maximum belongs to one row and the neighbour that wins is beside the other, and the drop reported
    /// is between two cells that never meet.</para>
    /// <para>Read off the provenance rather than the intent, so it covers every stamping of such a thing by
    /// the identity each already recorded. A complaint: a building on a ledge is a real thing to draw, and
    /// the world builds either way.</para>
    /// <para>A room is measured on the ground it stands on: the layer its wool or spawn names
    /// (<see cref="BuiltWorld.SurfaceFor"/>), so a room on a hall's floor meets the hall's floor and not the ground
    /// over the roof, and otherwise the <b>terrain's</b> tops — <see cref="BuiltWorld.Surface"/>. Not the board's
    /// highest: what stands over a cell is not what a building beside it steps down to, and a balloon flying over a
    /// field would read as a fifty-block plinth under the room beside it.</para>
    /// <para>Each finding states the edit that settles it: a Level modifier at the structure's own floor over
    /// a ring two cells past its footprint on every side.</para></summary>
    public static Findings CheckStructureSites(BuiltWorld world)
    {
        var layers = new Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>>(StringComparer.Ordinal);
        foreach (var (stamp, layer) in (world.ResolvedIntent.Wools ?? []).Select(wool => (wool.Stamp, wool.Layer))
                     .Concat(world.ResolvedIntent.Spawns.Select(spawn => (spawn.Stamp, spawn.Layer))))
            if (layer is { Length: > 0 }) layers[$"{stamp.Kind}:{stamp.Unit}:{stamp.Image}"] = world.SurfaceFor(layer);
        return CheckStructureSites(world.Surface, world.Provenance, layers);
    }

    /// <summary>The same, measuring each structure on <paramref name="surface"/> or, where
    /// <paramref name="layers"/> names its stamp, on the ground of the layer it stands on.</summary>
    public static Findings CheckStructureSites(
        IReadOnlyDictionary<(int X, int Z), int> surface, WorldProvenance provenance,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>>? layers = null)
    {
        var byOwner = new Dictionary<string, List<(int X, int Z)>>();
        foreach (var (cell, pass, owner) in provenance.Claims)
        {
            if (pass != ProvenancePass.Structure || owner is not { } stamp) continue;
            // Only what lays a foundation. The fault here is a foundation's own face, measured from the
            // floor the foundation levels to. See StructureStamper.FoundationKinds.
            if (!StructureStamper.FoundationKinds.Contains(stamp.Kind)) continue;
            var identity = $"{stamp.Kind}:{stamp.Unit}:{stamp.Image}";
            if (!byOwner.TryGetValue(identity, out var cells)) byOwner[identity] = cells = [];
            cells.Add(cell);
        }

        var findings = new List<Finding>();
        foreach (var (identity, cells) in byOwner.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var footprint = cells.ToHashSet();
            var ground = layers?.GetValueOrDefault(identity) ?? surface;
            var floor = StructureStamper.FoundationLevel(ground, cells);
            int worst = 0, atX = 0, atZ = 0;
            foreach (var (x, z) in cells)
                foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                {
                    if (footprint.Contains((nx, nz))) continue;
                    // Only ground the board drew is measured against. A neighbour with no ground is where the
                    // board stops, not a face the structure presents to it: there is nothing to bring up to
                    // the building and nothing for a player to fail to climb. Comparing against it also has
                    // no drop to state — the fall would be the floor's own height above y=0, which is the
                    // structure's altitude wearing the name of a step.
                    if (!ground.TryGetValue((nx, nz), out var beside)) continue;
                    var drop = floor - beside;
                    if (drop > worst) (worst, atX, atZ) = (drop, nx, nz);
                }

            if (worst <= 1) continue;
            findings.Add(new Finding(RoomFrameRules.StructureOnAPlinth,
                $"{identity.Replace(":", " ")} stands {worst} blocks above the ground beside it at "
                + $"({atX}, {atZ}), more than 1 block",
                Severity.Complaint, Subjects: [identity], Edit: BenchEdit(identity, cells, floor)));
        }
        return findings;
    }

    /// <summary>The change that meets a structure on falling ground: a Level modifier at the structure's own
    /// floor over a ring two cells past its footprint, so the ground beside it is level with it rather than
    /// under it. It does not fan under the symmetry: every image of a structure states its own.</summary>
    private static DocumentEdit BenchEdit(string identity, List<(int X, int Z)> cells, int floor)
    {
        int minX = cells.Min(cell => cell.X) - 2, maxX = cells.Max(cell => cell.X) + 2;
        int minZ = cells.Min(cell => cell.Z) - 2, maxZ = cells.Max(cell => cell.Z) + 2;
        var unit = identity.Split(':') is { Length: 3 } parts ? $"{parts[1]}-{parts[2]}" : identity;
        return DocumentEdit.Of(DocumentNames.Layout, "modifiers", DocumentEdit.Add,
            new
            {
                id = $"bench-{unit}", op = ModifierOps.Level, top = floor,
                mask = new
                {
                    areas = new[]
                    {
                        new
                        {
                            kind = MaskKinds.Polygon,
                            points = new[] { new[] { minX, minZ }, new[] { maxX, minZ }, new[] { maxX, maxZ }, new[] { minX, maxZ } },
                        },
                    },
                    mirror = false,
                },
            },
            $"add a Level modifier at {floor} over x between {minX} and {maxX}, z between {minZ} and {maxZ} "
            + "to `modifiers`");
    }

    /// <summary>
    /// <b><c>OB17</c> — every goal that stands where a goal may not: over the void, inside a spawn room, or
    /// inside a wool room.</b> Asked against the ground the rasterizer actually produced rather than the
    /// plan's rectangles, so it reads the world about to be written; a map begun in Sketch never passes the
    /// compile gate at all, which is what makes this the only reading every map gets.
    ///
    /// <para>Public because the export is not the only place worth asking it. It refuses here, where a map in
    /// that state cannot be shipped; <c>POST …/sketch/columns</c> asks the same question of the same build and
    /// carries the answer as complaints, so an author hears it while drawing rather than at the door.</para>
    /// </summary>
    public static Findings CheckGoalPlacement(
        IReadOnlyList<ColumnSegment> columns, MapIntent goals, RoomShells shells)
    {
        var groundColumns = columns.Select(column => (column.X, column.Z)).ToHashSet();
        bool IsLand(int x, int z) => groundColumns.Contains((x, z));
        var findings = ObjectivePlacement.Check(PlacedGoals(goals), IsLand, KeepOuts(goals, shells)).ToList();

        // A wool monument over the void the same way: it is not a PlacedGoal — its room is its own keep-out,
        // which the footprint check would misread as the goal reaching into it — but a monument with no
        // column under it can be neither reached nor won, and only this gate sees the resolved location.
        foreach (var wool in goals.Wools ?? [])
            foreach (var monument in wool.Monuments)
                if (!IsLand((int)Math.Floor(monument.Location.X), (int)Math.Floor(monument.Location.Z)))
                    findings.Add(new Finding(ObjectiveRules.WoolMonumentOverVoid,
                        $"wool monument of '{monument.Team}' on the wool of '{wool.Owner}' has void under it at "
                        + $"({(int)Math.Floor(monument.Location.X)}, {(int)Math.Floor(monument.Location.Z)})",
                        Subjects: [wool.Owner]));

        findings.AddRange(GoalsSharingGround(goals));
        return findings;
    }

    /// <summary><b><c>OB37</c>, <c>OB38</c> — every monument and core floats over the ground under it.</b> A goal on
    /// the floor is trivially covered and a core on it cannot leak, so under each column of its structure there is at
    /// least its <c>float</c> of air before whatever stands below; and every one of those columns has a block at y 0,
    /// or PGM's void rule refuses breaking the goal's block and placing the lava it lets out. Asked of the world as
    /// built, so a tree, a house or a wall standing under a goal is seen, and skipped for a goal switching its
    /// <c>floatCheck</c> off. A grounded monument stands on the ground by statement, so only its void is asked. The defence chest the build stands on the ground under every goal is the goal's own
    /// supply, reached through the gap, so it counts as the gap.</summary>
    public static Findings CheckGoalsFloat(VoxelWorld world, MapIntent goals)
    {
        var findings = new List<Finding>();
        void Ask(string kind, string name, BlockBox? structure, int? floats, string[]? off)
        {
            if (structure is not { } box || !StampSwitches.On(off, StampSwitches.FloatCheck)) return;
            var shortest = int.MaxValue;
            var bare = new List<(int X, int Z)>();
            for (var x = box.MinX; x <= box.MaxX; x++)
            for (var z = box.MinZ; z <= box.MaxZ; z++)
            {
                var lowest = Enumerable.Range(box.MinY, box.MaxY - box.MinY + 1)
                    .Where(y => world.GetBlock(x, y, z).Id != Blocks.Air).DefaultIfEmpty(-1).Min();
                if (lowest < 0) continue;
                var air = 0;
                for (var y = lowest - 1; y > 0 && Clear(world.GetBlock(x, y, z).Id); y--) air++;
                shortest = Math.Min(shortest, air);
                if (WorldChecks.OverTheVoid(world, x, z)) bare.Add((x, z));
            }
            if (floats is { } wanted && shortest < wanted)
                findings.Add(new Finding(ObjectiveRules.FloatShort,
                    $"{kind} '{name}' at ({box.MinX}, {box.MinY}, {box.MinZ}) has {shortest} blocks of air under it, "
                    + $"less than its float of {wanted}", Subjects: [name], Measured: new Measurement(shortest, Low: wanted)));
            if (bare.Count > 0)
                findings.Add(new Finding(ObjectiveRules.VoidUnderGoal,
                    $"{kind} '{name}' has {bare.Count} of its columns with nothing at y 0, first at ({bare[0].X}, 0, {bare[0].Z})",
                    Subjects: [name]));
        }
        static bool Clear(int block) => block is Blocks.Air or Blocks.Chest;
        foreach (var goal in goals.Destroyables ?? [])
            Ask("monument", goal.GoalName, goal.Box, goal.Grounded ? null : goal.Float, goal.StampsOff);
        foreach (var core in goals.Cores ?? [])
            Ask("core", core.GoalName, core.Box, core.Float, core.StampsOff);
        return findings;
    }

    /// <summary><b><c>OB24</c> — two goals built into the same blocks.</b> Asked over the resolved boxes,
    /// which is the only reading that knows how big each structure came out: a plan states a marker and a
    /// style, and the volume around it is settled by the stamper.
    ///
    /// <para>The cause is nearly always the orbit rather than the author's hand. A goal occupies its own
    /// position <em>and every image of it</em>, so a second goal drawn where the symmetry maps the first
    /// lands inside it — and the plan, which reads the two as distinct placements at distinct coordinates,
    /// has nothing to object to. The boxes are what disagree, and they only exist here.</para></summary>
    private static IEnumerable<Finding> GoalsSharingGround(MapIntent goals)
    {
        var placed = PlacedBoxes(goals).ToList();
        for (var i = 0; i < placed.Count; i++)
            for (var j = i + 1; j < placed.Count; j++)
            {
                if (!placed[i].Box.Intersects(placed[j].Box)) continue;
                yield return new Finding(ObjectiveRules.GoalsShareGround,
                    $"the {placed[i].Kind} '{placed[i].Name}' {Span(placed[i].Box)} and "
                    + $"the {placed[j].Kind} '{placed[j].Name}' {Span(placed[j].Box)} overlap",
                    Subjects: [placed[i].Name, placed[j].Name]);
            }
    }

    /// <summary>A box as a reader checks it in-game: the two corners, nothing else. The record's own
    /// <c>ToString</c> prints its derived widths too, which is three numbers of noise per corner in a
    /// sentence whose whole job is a coordinate.</summary>
    private static string Span(BlockBox box) =>
        $"from ({box.MinX}, {box.MinY}, {box.MinZ}) to ({box.MaxX}, {box.MaxY}, {box.MaxZ})";

    /// <summary>Every destroyable and core as the volume it was stamped into, named as a player meets it.</summary>
    private static IEnumerable<(string Kind, string Name, BlockBox Box)> PlacedBoxes(MapIntent goals)
    {
        foreach (var destroyable in goals.Destroyables ?? [])
            if (destroyable.Box is { } box)
                yield return ("monument", destroyable.GoalName, box);
        foreach (var core in goals.Cores ?? [])
            if (core.Box is { } box)
                yield return ("core", core.GoalName, box);
    }

    // Every destroyable/core as ground rather than as a marker, from the resolved intent's own stamped box —
    // the ground kept open is then the ground the structure occupies by construction (OB8), the same reason
    // the compile-time reading resolves the footprint from the piece rather than trusting the marker.
    private static IEnumerable<PlacedGoal> PlacedGoals(MapIntent goals)
    {
        foreach (var destroyable in goals.Destroyables ?? [])
            if (destroyable.Box is { } box)
                yield return new PlacedGoal("monument", destroyable.GoalName, Rect(box));
        foreach (var core in goals.Cores ?? [])
            if (core.Box is { } box)
                yield return new PlacedGoal("core", core.GoalName, Rect(box));
    }

    // The stamped rooms a goal may not reach into: every spawn's and every wool's resolved frame, read
    // through the same public frame resolution WorldBuilder itself stamps by, so the export gate can
    // never disagree with the world it just built.
    private static List<GoalKeepOut> KeepOuts(MapIntent goals, RoomShells shells)
    {
        var keepOuts = new List<GoalKeepOut>();
        foreach (var spawn in goals.Spawns)
        {
            var frame = WorldBuilder.SpawnRoom(spawn, shells.Spawn).Frame;
            keepOuts.Add(new GoalKeepOut("spawn", spawn.Team, new ColumnRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)));
        }
        foreach (var wool in goals.Wools ?? [])
        {
            var frame = WorldBuilder.WoolFrame(wool, shells.Wool);
            keepOuts.Add(new GoalKeepOut("wool room", wool.Owner, new ColumnRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)));
        }
        return keepOuts;
    }

    // ObjectiveFootprint/ObjectivePlacement speak the stamper's inclusive block box; ColumnRect's max is
    // exclusive (the same conversion BoardValidator's compile-time reading makes).
    private static ColumnRect Rect(BlockBox box) => new(box.MinX, box.MinZ, box.MaxX + 1, box.MaxZ + 1);

}
