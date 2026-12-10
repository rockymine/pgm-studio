using System.Globalization;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom.Relief;
// Named one by one rather than by namespace: Domain and Geom both carry a Vec3, and this file already means
// Geom's everywhere it says one.
using RoomDoor = PgmStudio.Domain.RoomDoor;
using RoomEdge = PgmStudio.Domain.RoomEdge;
using static PgmStudio.Domain.RoomEdges;   // an alias does not carry extension methods; this does
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Houses;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Minecraft.Dressing;

/// <summary>What the dressing pass places, what it may not touch, and how the map is mirrored — everything the
/// <see cref="Decorator"/> needs about the world beyond the world itself. </summary>
/// <param name="SurfaceTop">The first air Y above each column, the same grid the painter and every stamper
/// read.</param>
/// <param name="Props">What the author placed, in the order they were placed.</param>
/// <param name="KeptClearAt">What keeps a cell clear of everything, or null where nothing does: a spawn, a wool
/// room, a stated structure, a built surface, or a door's approach. A prop that landed on one would break play or
/// read wrong, so the mask is consulted before anything else — and it answers <em>which</em>, because a decline
/// that cannot name what stopped it is one nobody can act on. Not the map contract's <c>protection</c>, which is
/// a region rule about what a player may enter and break; this is a keep-out with no gameplay meaning of its
/// own.</param>
/// <param name="Symmetry">How the map is mirrored, which decides where every prop's other images go and how each
/// one is turned to get there.</param>
/// <param name="IsGoalGround">The ground a destroyable or a core stands on, grown by its clearance — a narrower
/// mask than <paramref name="KeptClearAt"/> and a different question. A goal's ground is not forbidden, it is
/// <b>kept open</b>: grass, fern and flowers grow across it and under a floating monument the way they grow
/// anywhere, because none of them changes what a player can see or reach. What may not stand there is
/// <b>cover</b> — the two-block grass that hides a footstep among it, since an objective is the one thing on a
/// map that wants its approach legible.</param>
/// <param name="IsGoalClearance">The wider mask a <b>placed</b> prop may not rest in: the same goal ground plus a
/// standoff square about each anchor. A tree, a boulder or a building standing here is <c>OB19</c>, and the prop
/// is declined rather than the map refused — a goal is what the map is for, and a prop is removable, so the
/// finding names what dropped and the map still exports. Separate from <paramref name="IsGoalGround"/> because
/// the two answer different questions of different things: that one says what may not <em>hide</em> a goal, this
/// says what may not <em>stand on</em> one.</param>
/// <param name="SurfaceByLayer">Each layer's own surface tops, layer id → its cells. A prop naming a layer
/// seats on that storey rather than on the board's highest, which is what a whole-board reading answers.
/// Absent, every prop seats on <paramref name="SurfaceTop"/>.</param>
/// <param name="Waypoints">The points a route is traced between, so a pass that keeps ground clear of
/// traffic knows where the traffic goes. Absent, nothing is held clear on that account.</param>
/// <param name="CliffAngleAt">The angle from which the theme painting a cell calls its ground a face, by layer
/// and cell — what a prop is kept off a cliff against (<see cref="Incline"/>). Absent, no ground is a
/// cliff.</param>
/// <param name="StackWater">The water the sketch's modifier stack made (<see cref="StackedWater"/>): each wet cell
/// and the height its surface stands at, in the unit of <paramref name="SurfaceTop"/>, so the fill reaches the
/// block under it. It is filled the way a basin is — only the ground lower than the surface, writing into air —
/// over the bed its modifier states, before any prop is placed, and a wet column beside a cell with no ground
/// pours down past it. Absent, none.</param>
/// <param name="Held">Whether the block at a course is one the ground did not lay — a structure's, a thing's —
/// which no prop writes over. Absent, every block the ground holds may be written.</param>
public sealed record DressingContext(
    IReadOnlyDictionary<(int X, int Z), int> SurfaceTop,
    IReadOnlyList<PlacedProp> Props,
    Func<int, int, KeepOut?> KeptClearAt,
    DressingSymmetry Symmetry,
    Func<int, int, bool>? IsGoalGround = null,
    Func<int, int, bool>? IsGoalClearance = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>>? SurfaceByLayer = null,
    IReadOnlyList<(int X, int Z)>? Waypoints = null,
    Func<string?, int, int, int>? CliffAngleAt = null,
    StackedWater? StackWater = null,
    Func<int, int, int, bool>? Held = null)
{
    public DressingContext(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IReadOnlyList<PlacedProp> props)
        : this(surfaceTop, props, (_, _) => null, DressingSymmetry.None) { }

    /// <summary>The surfaces a prop rests on: its own layer's, or the whole board's where it names none.
    /// A board with one layer answers the same map either way, which is why every pass can ask.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> GroundFor(PlacedProp prop) =>
        prop.Layer is { Length: > 0 } layer
            ? SurfaceByLayer?.GetValueOrDefault(layer) ?? Empty
            : SurfaceTop;

    private static readonly IReadOnlyDictionary<(int X, int Z), int> Empty =
        new Dictionary<(int X, int Z), int>();

    /// <summary>Whether a prop names a layer this board has no ground on — the one case where it cannot be
    /// seated where it was asked to and is declined rather than moved.</summary>
    public bool Strands(PlacedProp prop) =>
        prop.Layer is { Length: > 0 } layer && SurfaceByLayer?.ContainsKey(layer) != true;

    /// <summary>Whether the cell is held clear, for the passes that only need the fact.</summary>
    public bool IsKeptClear(int x, int z) => KeptClearAt(x, z) is not null;

    /// <summary>Whether cover may stand on a cell — everything except the ground a goal is read against.</summary>
    public bool AllowsCover(int x, int z) => IsGoalGround is null || !IsGoalGround(x, z);

    /// <summary>Whether a placed prop may rest on a cell — false inside a goal's clearance.</summary>
    public bool AllowsProp(int x, int z) => IsGoalClearance is null || !IsGoalClearance(x, z);

    /// <summary>The board's ways between its waypoints, read once and then held as props are admitted to it
    /// (<see cref="WayThrough"/>). Null where the caller named no waypoints — a preview, a fixture — which is
    /// a board with nothing to close.</summary>
    public WayThrough? Ways() => Waypoints is { Count: > 1 } points ? WayThrough.Of(SurfaceTop, points) : null;

    /// <summary>How steeply the ground under a prop is inclined, and the angle the theme painting that cell
    /// calls a face (<c>DR-STEEP</c>). Null where the caller stated no paint — a preview, a fixture — which is
    /// a board whose ground has no cliff to be on.</summary>
    public (int Degrees, int Cliff)? Incline(PlacedProp prop, int x, int z)
    {
        if (CliffAngleAt is null) return null;
        var ground = GroundFor(prop);
        return ground.Count == 0 ? null
            : (Geom.Algorithms.SurfaceGradient.Degrees(ground, x, z), CliffAngleAt(prop.Layer, x, z));
    }
}

/// <summary> What one pass placed, for a caller that wants to report, claim or preview it rather than only write
/// it. Counted as placed, images included — two mirrored boulders are two boulders. <para><b>Every prop is
/// reported as extents as well as a count</b>, buildings and the rest alike. A tree or a boulder does separate
/// from built ground by material (<see cref="BlockRoles"/>), so the extents look redundant for it — but what
/// material cannot say is that a <em>pass</em> put it there, or which
/// prop it belonged to, and those are the two things a read-back has to prove: a flora prop that landed nothing
/// looks exactly like one that was never authored. Reporting the extents here is what makes the claim a product
/// of the placement rather than a second derivation from the author's intent — see <see cref="PlacementClaim"/>
/// for why that direction is the whole point.</para>
/// <para><b>Claimed</b> — Every prop that landed anything, or null where none did. Read <see cref="Placements"/>
/// instead, which never answers null — the same shape <see cref="Vocabulary.Finding.Subjects"/> carries, so a
/// caller never has to tell an absent list from an empty one.</para>
/// <para><b>Declined</b> — Every whole-prop decline this pass made, or null where nothing was declined — the same
/// null-when-empty convention <paramref name="Claimed"/> carries, for the same reason: a pass that dropped
/// nothing compares equal to one that placed a board with nothing to drop. A path's own per-cell skips are not
/// here — those are the ordinary shape of a route crossing ground the map keeps clear, not a decision an author
/// needs restated one cell at a time — only the whole-prop causes, each of which loses something the author
/// wrote: a house whose wings make no building, a house that collides with something already standing, a house
/// with a cell of its footprint over no ground at all, and a tree or a boulder whose site finds no ground, lands
/// on a column kept clear or already claimed, or stands nearer to the road than its own kind's standoff allows.
/// <para>Each is a <see cref="Finding"/> like every other thing this studio says is wrong: a <c>DR-*</c> rule,
/// one sentence carrying the cell and the cause, the prop's id as its subject, and <see cref="Severity.Decline"/>
/// — the world was built, and some props are not standing in it.</para></para>
/// <para><b>Outlined</b> — Every standing tree's blocks, or null where no tree stands. Read
/// <see cref="TreeOutlines"/>.</para>
/// <para><b>Stamped</b> — Every building's and boulder's stamp, one per orbit image, or null where neither stands.
/// Read <see cref="WholeStamps"/>.</para>
/// <para><b>Builders</b> — Who built the copied trees that stand in the world (<see cref="TreeStyle.Builder"/>),
/// each once in the order first met, or null where none of them names anybody. Read <see cref="TreeBuilders"/>.
/// A tree declined everywhere credits nobody, since it is not in the map.</para>
/// <para><b>Makers</b> — Who built the schematics that stand in the world (<see cref="SchematicStyle.Builder"/>),
/// the same way. Read <see cref="SchematicBuilders"/>.</para></summary>
public readonly record struct DressingPlacement(
    int Plants = 0, int Boulders = 0, int Trees = 0, int PathCells = 0, int FluidCells = 0, int Houses = 0,
    int Chests = 0, int Clouds = 0, int Schematics = 0,
    IReadOnlyList<PlacementClaim>? Claimed = null, IReadOnlyList<Finding>? Declined = null,
    IReadOnlyList<string>? Builders = null, IReadOnlyList<TreeOutline>? Outlined = null,
    IReadOnlyList<ProvenanceRoute>? Routed = null, IReadOnlyList<string>? Makers = null,
    IReadOnlyList<PropStamp>? Stamped = null, IReadOnlyList<ProvenanceClip>? Clipped = null)
{
    /// <summary>Every block a clipped tree, schematic or chest did not land, with what stood there. Never null.</summary>
    public IReadOnlyList<ProvenanceClip> Clips => Clipped ?? [];

    /// <summary>Every building and boulder the pass placed, with every block its stamp sets, one per orbit image.
    /// Never null.</summary>
    public IReadOnlyList<PropStamp> WholeStamps => Stamped ?? [];

    /// <summary>Every tree standing in the world with the blocks it landed, one per distinct trunk column of
    /// its orbit. Never null.</summary>
    public IReadOnlyList<TreeOutline> TreeOutlines => Outlined ?? [];

    /// <summary>Every stroke image the pass laid, with the courses that still carry its block when the pass
    /// ends — what the build record files as its routes. Never null.</summary>
    public IReadOnlyList<ProvenanceRoute> Laid => Routed ?? [];

    /// <summary>Who built the copied trees standing in the world. Never null.</summary>
    public IReadOnlyList<string> TreeBuilders => Builders ?? [];

    /// <summary>Who built the schematics standing in the world. Never null.</summary>
    public IReadOnlyList<string> SchematicBuilders => Makers ?? [];

    /// <summary>Everything this pass actually put down, each with the columns it owns. Never null.</summary>
    public IReadOnlyList<PlacementClaim> Placements => Claimed ?? [];

    /// <summary>What the pass has to say about the props it was given, and why — every prop that did not
    /// land, and every prop that landed as less than itself. Read the severity: a decline is a prop that is
    /// not in the world, a complaint is one that is, in a state worth looking at. Never null.</summary>
    public IReadOnlyList<Finding> Declines => Declined ?? [];

    /// <summary>Just the buildings — what a caller asking about <em>built</em> things wants, since the
    /// report carries the trees and the roads beside them.</summary>
    public IEnumerable<PlacementClaim> Structures =>
        Placements.Where(claim => claim.Pass == ProvenancePass.Structure);
}

/// <summary>
/// The dressing pass: the third and last walk over a realized world. The
/// structure stampers seat rooms and objectives on raw stone; the painter rewrites that stone's surface into
/// grass, quartz and clay; this adds the terrain's life on top — a route worn across it, rock bedded into
/// it, trees standing on it, cover growing over it.
///
/// <para>Running <b>after</b> the painter is what makes it tractable rather than merely conventional. The one
/// fact every part of it needs is what the surface now <em>is</em> — soil takes flora, a plaza's quartz does
/// not, a monument's wool certainly does not — and the painter has just decided that per cell. So the pass
/// reads the top block and never re-derives a thing. It is also why it can place non-stone freely: the painter
/// is stone-only and has already run, so nothing written here will be overwritten.</para>
///
/// <para><b>Everything here was placed by hand.</b> A tree is cover and a boulder is a wall, so where each one
/// stands decides how the map plays, and that decision belongs to the author rather than to a density field.
/// The fields that remain are the ones inside a drawn area — which blade of grass, which cobble — where
/// nobody would want to place them one at a time.</para>
///
/// <para><b>Fairness is structural, not a filter.</b> Every prop is generated once, in its own local frame,
/// and then stamped at each image of its orbit, turned by that image's own transform
/// (<see cref="DressingSymmetry"/>). Two teams therefore face the same rock from the same side. Fanning only
/// the position would not do it: mirroring the anchor of a boulder whose lobe points east leaves the lobe
/// pointing east on both halves of the map.</para>
/// </summary>
public static class Decorator
{
    /// <summary>Place everything the author placed, and report what landed — <b>what landed</b>, not what was
    /// asked for: a prop this pass declines is absent from the report, which is what lets a caller claim its
    /// provenance from the return rather than re-deriving it from the document. No props is a no-op, so a map
    /// that never opened the dressing phase exports byte-for-byte as it did before.</summary>
    public static DressingPlacement Decorate(VoxelWorld world, DressingContext context)
    {
        // Order is what keeps the parts from growing through each other. A fluid goes first because it is the one
        // prop that carves the ground — everything after it seats on what it leaves. Then paths, whose paved
        // cells become bare ground for the props above them (a route with a tree in the middle of it is not a
        // route); then buildings, which check every claim but the road's — paths are laid first and a road is
        // meant to run to a porch or a door, so a house at the end of the pavement wins the ground and the
        // path ends at its wall, while one the road runs past is DR-CROSS. Then the big props, each an exclusion for the small
        // ones and each keeping its own stated standoff from the road, and cover last, into whatever is left.
        var claims = new GroundClaims();
        var placed = new DressingPlacement();
        var structures = new List<PlacementClaim>();
        var declined = new List<Finding>();
        var stamps = new List<PropStamp>();
        var clips = new List<ProvenanceClip>();

        // Every pass reports what it covered, and every prop gets a claim of its own — a tree, a boulder, a
        // road and a bed of flora as much as a building. Material can say what a block is; only this can say
        // that a pass put it there and which prop it belonged to, which is what a read-back has to prove
        // Recorded in placement order, so a later prop over an earlier one reads as the later one.
        var propIndex = 0;
        // A schematic is a thing of its own kind, a fixed body, and claims as one; every other dressing prop is grown
        // from its variables and claims as a prop.
        void Cover(Placed result, string kind, string id)
        {
            var pass = kind == PropKinds.Schematic ? ProvenancePass.Schematic : ProvenancePass.Prop;
            for (var image = 0; image < result.Images.Count; image++)
                if (result.Images[image].Count > 0)
                    structures.Add(new PlacementClaim(new StampId(kind, IdOf(id, propIndex), image),
                                                      pass, result.Images[image],
                                                      result.Aloft?[image]));
            foreach (var clip in result.Clipped ?? [])
                clips.Add(new ProvenanceClip(new StampId(kind, IdOf(id, propIndex), clip.Image),
                                             clip.X, clip.Y, clip.Z, clip.Wanted, clip.Stood));
        }
        static string IdOf(string id, int index) =>
            string.IsNullOrEmpty(id) ? index.ToString(CultureInfo.InvariantCulture) : id;

        // A prop naming a storey this board does not have is declined before anything is placed. Seating it
        // on the top surface instead would put it on the one storey the author said they did not mean.
        foreach (var stranded in context.Props.Where(context.Strands))
            declined.Add(new Finding(DressingRules.NoSuchLayer,
                $"prop '{stranded.Id}' names layer '{stranded.Layer}', which has no ground",
                Severity.Decline, Subjects: [stranded.Id]));

        UnheldFaces(context, declined);

        if (context.StackWater is { Columns.Count: > 0 } stackWater)
        {
            var result = PlaceStackWater(world, context, stackWater, claims.On(null), declined);
            Cover(result, PropKinds.Fluid, StackWaterId);
            placed = placed with { FluidCells = placed.FluidCells + result.Count };
            propIndex++;
        }

        foreach (var prop in context.Props.OfType<FluidProp>())
        {
            var result = PlaceFluid(world, context, prop, claims.On(prop.Layer), declined);
            Cover(result, PropKinds.Fluid, prop.Id);
            placed = placed with { FluidCells = placed.FluidCells + result.Count };
            propIndex++;
        }
        // The ways the author drew, image by image, kept for the buildings below: a road is a way through the
        // board and a building may end one but not cross it (DR-CROSS). Paint is not a way, so only a stroke
        // that claims its ground is here.
        var roads = new List<(string Id, IReadOnlyList<(int X, int Z)> Cells)>();
        var strokes = new List<(StampId Owner, bool ClaimsGround, IReadOnlyList<(int X, int Z)> Line, List<LaidBlock> Paved)>();
        foreach (var prop in context.Props.OfType<StrokeProp>())
        {
            var result = PlaceStroke(world, context, prop, claims.On(prop.Layer), out var laid);
            Cover(result, PropKinds.Stroke, prop.Id);
            for (var image = 0; image < laid.Count; image++)
                if (laid[image].Line.Count > 0)
                        strokes.Add((new StampId(PropKinds.Stroke, IdOf(prop.Id, propIndex), image), prop.ClaimsGround,
                                 laid[image].Line, laid[image].Paved));
            if (prop.ClaimsGround)
                foreach (var image in result.Images.Where(cells => cells.Count > 0))
                    roads.Add((prop.Id, image));
            placed = placed with { PathCells = placed.PathCells + result.Count };
            propIndex++;
        }
        // The ways the board is played along, read off the bare terrain and then held as each building is
        // admitted to it. Read only where there is a building to judge, since it walks every waypoint pair.
        var houses = context.Props.OfType<HouseProp>().ToList();
        var ways = houses.Count > 0 ? context.Ways() : null;
        // Buildings standing within a passage of each other are one block of buildings, and the passage is
        // owed round what they make together (DR-PASS). Read before any of them is judged, since a building
        // cannot be grouped with one that has not been placed yet.
        var footings = new List<Footing>();
        foreach (var prop in houses)
            if (prop.Plan() is { } drawn)
                for (var k = 0; k < context.Symmetry.Order; k++)
                    if (TurnedFootprint(drawn, context.Symmetry, k) is { } image)
                        footings.Add(Footing(image, prop.Style));
        var groups = Passage.Grouped(footings).DistinctBy(pair => pair.Own)
            .ToDictionary(pair => pair.Own, pair => pair.Group);

        foreach (var prop in houses)
        {
            var raised = PlaceHouse(world, context, prop, claims.On(prop.Layer), declined, ways, roads, groups, stamps);
            structures.AddRange(raised);
            placed = placed with { Houses = placed.Houses + raised.Count };
        }
        foreach (var prop in context.Props.OfType<ChestProp>())
        {
            var result = PlaceChest(world, context, prop, claims.On(prop.Layer), declined);
            Cover(result, PropKinds.Chest, prop.Id);
            placed = placed with { Chests = placed.Chests + result.Count };
            propIndex++;
        }
        foreach (var prop in context.Props.OfType<BoulderProp>())
        {
            var result = PlaceBoulder(world, context, prop, claims.On(prop.Layer), declined);
            Cover(result, "boulder", prop.Id);
            for (var image = 0; image < (result.Stamps?.Count ?? 0); image++)
                stamps.Add(new PropStamp(new StampId(PropKinds.Boulder, IdOf(prop.Id, propIndex), image), result.Stamps![image]));
            placed = placed with { Boulders = placed.Boulders + result.Count };
            propIndex++;
        }
        var builders = new List<string>();
        var trees = new TreeClaims();
        foreach (var prop in context.Props.OfType<TreeProp>())
        {
            var result = PlaceTree(world, context, prop, claims.On(prop.Layer), trees, declined);
            Cover(result, "tree", prop.Id);
            Outline(trees, context, prop, IdOf(prop.Id, propIndex), result);
            placed = placed with { Trees = placed.Trees + result.Count };
            if (result.Count > 0 && prop.Style.Form == TreeForm.Copied) Credit(builders, prop.Style.Builder);
            propIndex++;
        }
        var makers = new List<string>();
        foreach (var prop in context.Props.OfType<SchematicProp>())
        {
            var result = Fan(world, context, context.GroundFor(prop), (prop.X, prop.Z), TurnedBy(Stamped(prop.Style.BodyCells), prop.Turn),
                claims.On(prop.Layer), prop.RouteStandoff, prop.Id, PropKinds.Schematic, declined);
            Cover(result, PropKinds.Schematic, prop.Id);
            placed = placed with { Schematics = placed.Schematics + result.Count };
            if (result.Count > 0) Credit(makers, prop.Style.Builder);
            propIndex++;
        }
        foreach (var prop in context.Props.OfType<FloraProp>())
        {
            var result = PlaceFlora(world, context, prop, claims.On(prop.Layer));
            Cover(result, "flora", prop.Id);
            placed = placed with { Plants = placed.Plants + result.Count };
            propIndex++;
        }
        foreach (var prop in context.Props.OfType<CloudProp>())
        {
            var result = PlaceCloud(world, context, prop, declined);
            Cover(result, PropKinds.Cloud, prop.Id);
            placed = placed with { Clouds = placed.Clouds + result.Count };
            propIndex++;
        }

        // A stroke's course belongs to whatever wrote it last: a house's floor or a boulder's foot laid over the
        // paving takes the block, so a route keeps only the courses still carrying what it laid.
        var routes = strokes.Select(stroke => new ProvenanceRoute(stroke.Owner, stroke.ClaimsGround, stroke.Line,
            [.. stroke.Paved.Where(course => world.GetBlock(course.X, course.Y, course.Z) == (course.Id, course.Data))
                            .Select(course => (course.X, course.Y, course.Z))])).ToList();

        // Null rather than an empty list when nothing was raised or dropped, so a pass that placed a board
        // with nothing to report compares equal to a pass that was never asked to (the Finding.Subjects rule,
        // for the same reason).
        return placed with
        {
            Claimed = structures.Count > 0 ? structures : null,
            Declined = declined.Count > 0 ? declined : null,
            Builders = builders.Count > 0 ? builders : null,
            Outlined = trees.Trees.Count > 0 ? trees.Trees : null,
            Routed = routes.Count > 0 ? routes : null,
            Makers = makers.Count > 0 ? makers : null,
            Stamped = stamps.Count > 0 ? stamps : null,
            Clipped = clips.Count > 0 ? clips : null,
        };
    }

    /// <summary>Record a placed tree's blocks, one outline per distinct trunk column of its orbit: an image
    /// standing on an earlier image's column is the same tree on the axis, written twice.</summary>
    private static void Outline(TreeClaims trees, DressingContext context, TreeProp tree, string unit, Placed result)
    {
        if (result.Blocks is not { } blocks) return;
        var byAnchor = new Dictionary<(int X, int Z), (int Image, List<(int X, int Y, int Z)> Blocks)>();
        for (var k = 0; k < blocks.Count; k++)
        {
            var anchor = context.Symmetry.ImageCell(tree.X, tree.Z, k);
            if (byAnchor.TryGetValue(anchor, out var first)) first.Blocks.AddRange(blocks[k]);
            else byAnchor[anchor] = (k, [.. blocks[k]]);
        }
        foreach (var (anchor, (image, landed)) in byAnchor)
            trees.Add(new TreeOutline(new StampId("tree", unit, image), anchor, landed));
    }

    // A builder's name, once, however many of their bodies stand.
    private static void Credit(List<string> builders, string? builder)
    {
        if (builder?.Trim() is { Length: > 0 } named && !builders.Contains(named, StringComparer.OrdinalIgnoreCase))
            builders.Add(named);
    }

    /// <summary>What one prop put down: the number it contributes to its own tally — a tree or a boulder
    /// counts its orbit <em>images</em> where a path, a channel or a bed of flora counts <em>cells</em>, which
    /// is the split <see cref="DressingPlacement"/> already reports — and every column it covers, which is what
    /// becomes its claim. Returned together because the claim has to be the placement's own answer rather than
    /// a second walk over the same ground.
    ///
    /// <para>Cells are grouped <b>per orbit image</b>, not pooled: a prop and its own mirror are two images of
    /// one authored thing, and a record that merged them could say a prop landed somewhere without saying
    /// which half. One claim per image is what a building already answers, and what lets a reader pair the two
    /// halves of a board by asking rather than by matching cell sets. A tree also answers the blocks each image
    /// landed, which is what the next tree is held apart from; a cloud the courses each image holds per column; a
    /// prop placed whole every block each image's stamp sets.</para></summary>
    private readonly record struct Placed(int Count, IReadOnlyList<List<(int X, int Z)>> Images,
                                          IReadOnlyList<List<(int X, int Y, int Z)>>? Blocks = null,
                                          IReadOnlyList<Dictionary<(int X, int Z), (int Floor, int TopCourse)>>? Aloft = null,
                                          IReadOnlyList<List<LaidBlock>>? Stamps = null,
                                          IReadOnlyList<Clip>? Clipped = null)
    {
        public static Placed None => new(0, []);
    }

    // ── strokes (DR-PA) ─────────────────────────────────────────────────────────
    /// <summary>Repaint the ground a stroke covers. A stroke adds no cell: it swaps the top block of each
    /// column it crosses, which is why it can run over a slope without becoming a ramp and why a bridge is
    /// still the draw phase's job.
    ///
    /// <para>Only a <see cref="StrokeProp.ClaimsGround"/> claims what it covers. A claim is what later props keep
    /// clear of, and paint is ground rather than a thing standing on it — so a painted forest floor is
    /// planted over and a road is not.</para>
    /// <para><paramref name="laid"/> answers, per image, the cells the centreline runs through from end to end
    /// and every course paved with the block it took, in order along the stroke.</para></summary>
    private static Placed PlaceStroke(VoxelWorld world, DressingContext context, StrokeProp path, GroundClaims.LayerClaims claims,
        out List<(IReadOnlyList<(int X, int Z)> Line, List<LaidBlock> Paved)> laid)
    {
        laid = [];
        var ground = context.GroundFor(path);
        if (path.Points.Count < 2) return Placed.None;
        var images = new List<List<(int X, int Z)>>();
        var centerline = path.Line();
        var stroke = StrokeFill.Cells(path.Points, path.Radius, path.Style, path.Coverage, path.Seed,
                path.Wander, path.WanderLength)
            .OrderBy(cell => Polyline.Nearest(centerline, cell.X + 0.5, cell.Z + 0.5).Arc)
            .ThenBy(cell => cell.X).ThenBy(cell => cell.Z)
            .ToList();

        for (var k = 0; k < context.Symmetry.Order; k++)
        {
        var cells = new List<(int X, int Z)>();
        var paved = new List<LaidBlock>();
        foreach (var cell in stroke)
        {
            var (x, z) = context.Symmetry.ImageCell(cell.X, cell.Z, k);
            // **A stroke is turned away by ground somebody drew, and by nothing else.** The keep-out mask is
            // about things that STAND on ground — a trunk in a doorway, a boulder inside a spawn's
            // protection, a house across the lane players walk out through — and a stroke stands on nothing.
            // It repaints one course of terrain, and in front of a door it IS the lane the approach is being
            // kept clear for. Held to the whole mask a road stopped twenty blocks short of every spawn and
            // tapered away as the approach rect cut across it, which is a road leading nowhere.
            //
            // What it must still respect is a shape that says it is not ground to dress (`KeepClear`, and the
            // stated structures beside it — a room floor, a wall, an iron cube): repainting the top course of
            // a town wall or a flight of stairs is exactly what that word exists to prevent. A stamped column
            // is caught below by the pass's own test, per cell and with no margin, which is the sharper
            // reading of the same question — so the road runs to the wall and stops AT the wall.
            if (context.KeptClearAt(x, z) == KeepOut.Structure) continue;
            if (!ground.TryGetValue((x, z), out var top) || top < 1) continue;

            // A stamp's own block is not a road's to take: the painter only writes terrain, so anything else
            // on top of a column belongs to something the map is played through.
            if (DressingPalette.IsStamp(world.GetBlock(x, top - 1, z).Id)) continue;

            // The pave is a full terrain material, resolved at the cell the way the painter resolves a surface,
            // so a cobbled road is a cell pattern at a small patch size rather than a mode of the stroke —
            // sampled at the orbit's representative, so the images of one stroke are paved alike.
            var (id, data) = path.Pave.Resolve(new BucketContext(x, top - 1, z, TerrainBucket.Surface, 0)
                { Sample = context.Symmetry.Canonical(x, z) });
            world.SetBlock(x, top - 1, z, id, data);
            if (path.ClaimsGround) claims.Claim(x, z, ClaimKind.Paving, path.Id);
            cells.Add((x, z));
            paved.Add(new LaidBlock(x, top - 1, z, id, data));
        }
        images.Add(cells);
        laid.Add((Cells.Along(context.Symmetry.ImageRing(centerline, k)), paved));
        }
        return new Placed(images.Sum(cells => cells.Count), images);
    }

    // ── fluid (DR-WA) ───────────────────────────────────────────────────────────
    /// <summary>Cut a channel and fill it with water or lava. A fluid is the one prop that changes the ground
    /// rather than standing on it: water laid flat reads as blue paint, so it has to sit in a carved bed and fill to a level plane. The bed
    /// is a bowl deepest on the centerline.
    ///
    /// <para><b>Where the line comes from decides what the carve may touch.</b> Derived, a pool's line is the lowest
    /// surface it crosses, and a channel's is the <see cref="Reaches"/> a course flowing from its first point to its
    /// last holds over the lowest surface beside each block of its run, one line the whole way where the symmetry
    /// runs it back onto itself. The carve runs from just above the bed floor to the column's old surface and no
    /// higher, so nothing is written into what was already air and a channel dug across a hollow keeps the hollow.
    /// Every column's surface is then at or above its line, so every block written sits at or below terrain that
    /// was there before. Stated (<see cref="FluidProp.Level"/>), the fill reaches that Y whatever the column beneath
    /// is doing, which is the only way a basin dug out in the sketch holds a fluid: there is no surface up at the
    /// line for a derived one to find. The footprint bounds it either way.</para></summary>
    private static Placed PlaceFluid(VoxelWorld world, DressingContext context, FluidProp fluid,
                                     GroundClaims.LayerClaims claims, List<Finding> declined)
    {
        if (fluid.Shape == FluidShape.Basin) return PlaceBasin(world, context, fluid, claims, declined);
        var ground = context.GroundFor(fluid);
        var pool = fluid.Shape == FluidShape.Pool;
        if (fluid.Points.Count < (pool ? 3 : 2) || fluid.Radius <= 0 || fluid.Depth <= 0) return Placed.None;
        var bed = (pool
            ? FluidBed.PoolCells(fluid.Points, fluid.Radius, fluid.Depth, fluid.Edge, fluid.Seed)
            : FluidBed.Cells(fluid.Points, fluid.Radius, fluid.Depth, fluid.Form, fluid.Edge, fluid.Seed)).ToList();
        if (bed.Count == 0) return Placed.None;
        // How far down a channel's run each bed cell stands, a station a block; a pool has one station.
        List<double[]> centerline = pool ? [] : Centerline.Of(fluid.Points);
        var stationOf = bed.Select(cell => pool ? 0
                               : (int)Math.Round(Polyline.Nearest(centerline, cell.X + 0.5, cell.Z + 0.5).Arc)).ToArray();
        double[] arc = [.. Enumerable.Range(0, stationOf.Max() + 1).Select(station => (double)station)];
        var bothWays = !pool && context.Symmetry.RunsBack(fluid.Points);
        var shore = (pool
            ? FluidBed.PoolShoreCells(fluid.Points, fluid.Shore, fluid.Edge, fluid.ShoreWander, fluid.Seed)
            : FluidBed.ShoreCells(fluid.Points, fluid.Radius, fluid.Form, fluid.Shore, fluid.Edge,
                                  fluid.ShoreWander, fluid.Seed)).ToList();

        // The bank is a full terrain material, so the bed floor and the beach are a voronoi patchwork or any
        // pattern the painter offers, resolved cell by cell exactly as the painter resolves a surface.
        (int Id, int Data) Bank(int x, int y, int z) => fluid.Bank.Resolve(
            new BucketContext(x, y, z, TerrainBucket.Surface, 0) { Sample = context.Symmetry.Canonical(x, z) });

        // The fluid first, every image: carve each bed and fill it to that image's own level line. The columns
        // it wets are remembered so the beach, which comes after, never lays sand over the open fluid where the two
        // overlap across the symmetry fan.
        var images = new List<List<(int X, int Z)>>();
        var wet = new List<(int X, int Z, int Line)>();
        // The tallest bank the carve cut, and where. A cut is bounded below by the bed floor and above by the
        // column's own surface, and nothing bounds how far above the line that surface stands.
        var cutWall = (Courses: 0, At: default((int X, int Z)?), Line: 0);
        // Bed columns a keep-out held uncut and the fill left dry, and the first of them.
        var heldDry = (Count: 0, At: default((int X, int Z, KeepOut For)?));
        for (var image = 0; image < context.Symmetry.Order; image++)
        {
            // Added before the channel is walked and kept even where it finds nothing, so the list index is
            // the orbit image and the beach below can reach the right one.
            var covered = new List<(int X, int Z)>();
            images.Add(covered);
            var cells = new List<(int X, int Z, int SurfaceSolid, int Depth, bool FillOnly, int Station)>(bed.Count);
            var lowest = new double[arc.Length];
            Array.Fill(lowest, double.PositiveInfinity);
            for (var at = 0; at < bed.Count; at++)
            {
                var cell = bed[at];
                var (x, z) = context.Symmetry.ImageCell(cell.X, cell.Z, image);
                if (!ground.TryGetValue((x, z), out var top) || top < 2) continue;
                var surfaceSolid = top - 1;
                // A fluid no more takes a stamp's own block than a path does: the painter writes only terrain, so
                // anything else on a surface belongs to something the map is played through.
                if (DressingPalette.IsStamp(world.GetBlock(x, surfaceSolid, z).Id)) continue;

                // A column something else keeps clear is filled and never cut. The two halves of the pass are
                // different acts on a kept column: carving takes that thing's own ground out from under it,
                // which is what the keep-out is for, while filling puts the fluid in the air beside a hull or
                // a pier standing in it — and a harbour dry under the ship floating in it is not one.
                cells.Add((x, z, surfaceSolid, cell.Depth, context.IsKeptClear(x, z), stationOf[at]));
                lowest[stationOf[at]] = Math.Min(lowest[stationOf[at]], surfaceSolid);
            }
            if (cells.Count == 0) continue;

            // The line the fluid stands at: the author's where they stated one, else this image's own reaches over
            // the surfaces it crosses. A stated line is the same Y at every image, a level plane being level in all
            // of them.
            var lines = Reaches.Floors(arc, Reaches.Low(lowest, null), below: 0, water: 0, bothWays);

            foreach (var (x, z, surfaceSolid, depth, fillOnly, station) in cells)
            {
                var line = fluid.Level is { } stated ? (int)Math.Floor(stated) : (int)lines[station];
                var bedFloor = Math.Max(0, line - depth);
                // Take the material out and fill it: the fluid up to the line, air above it (a bank cut higher
                // than the fluid stands open, not roofed over). The span starts at the lower of the bed floor and the
                // column's own surface and reaches the higher of that surface and the line, so a channel cut into
                // standing ground replaces only what was there while a basin already dug out fills to the line.
                var from = fillOnly ? surfaceSolid + 1 : Math.Min(bedFloor, surfaceSolid) + 1;
                var filled = false;
                for (var y = from; y <= Math.Max(surfaceSolid, line); y++)
                {
                    // Over the column's own surface the pass is filling what was air, and anything standing
                    // there belongs to something else — a hull, a mast, a pier. The fluid goes round it.
                    if (y > surfaceSolid && world.GetBlock(x, y, z).Id != Blocks.Air) continue;
                    world.SetBlock(x, y, z, y <= line ? fluid.FluidBlock : Blocks.Air);
                    filled |= y <= line;
                }
                // A kept column the fill put no fluid in is ground, not fluid: nothing claims it, nothing
                // reads it as the channel's, and the complaint below names it.
                if (fillOnly && !filled)
                {
                    heldDry = (heldDry.Count + 1, heldDry.At ?? (x, z, context.KeptClearAt(x, z)!.Value));
                    continue;
                }
                // The bank floor the shallows show through, laid only where terrain already stood — a bed floor
                // above the ground the column actually has would be a shelf hanging in the basin.
                if (!fillOnly && bedFloor >= 1 && bedFloor <= surfaceSolid)
                { var (id, data) = Bank(x, bedFloor, z); world.SetBlock(x, bedFloor, z, id, data); }
                if (!fillOnly) claims.Claim(x, z, ClaimKind.Fluid, fluid.Id);
                covered.Add((x, z));
                if (line >= 1 && world.GetBlock(x, line, z).Id == fluid.FluidBlock) wet.Add((x, z, line));
                if (!fillOnly && surfaceSolid - line > cutWall.Courses)
                    cutWall = (surfaceSolid - line, (x, z), line);
            }
        }

        // Then the beach, every image: the bank material on the surface just past the fluid, wherever the fluid
        // met carvable land. A shore column that a channel elsewhere already filled is left filled.
        for (var image = 0; image < context.Symmetry.Order; image++)
            foreach (var cell in shore)
            {
                var (x, z) = context.Symmetry.ImageCell(cell.X, cell.Z, image);
                if (claims.Holds(x, z) || context.IsKeptClear(x, z)) continue;
                if (!ground.TryGetValue((x, z), out var top) || top < 1) continue;
                var surfaceSolid = top - 1;
                if (DressingPalette.IsStamp(world.GetBlock(x, surfaceSolid, z).Id)) continue;

                var (id, data) = Bank(x, surfaceSolid, z);
                world.SetBlock(x, surfaceSolid, z, id, data);
                claims.Claim(x, z, ClaimKind.Fluid, fluid.Id);
                if (image < images.Count) images[image].Add((x, z));   // the bank is the channel's, too
            }

        DryEdge(world, ground, wet, fluid, declined);
        SteepBank(cutWall, fluid, declined);
        HeldDry(heldDry, fluid, declined);
        return new Placed(images.Sum(cells => cells.Count), images);
    }

    /// <summary>Fill the hollow inside a basin's ring to its stated level and cut nothing. A column whose
    /// ground stands lower than the line takes the fluid from its surface up to the line, writing only into
    /// air so it goes round whatever stands there; a column at or above the line is the rim, an island or a
    /// shore, and is left as it stands. The ground is therefore the bed and draws the shore, and the ring only
    /// bounds how far the fluid reaches.
    ///
    /// <para>The bank is laid on the floor the fluid covers and on a beach measured out from the fluid itself
    /// (<see cref="FluidBed.BasinShoreCells"/>), so both follow the hollow's own contour. Low ground the ring
    /// stops short of leaves the fluid standing against air, which <c>DR-DRY</c> names.</para></summary>
    private static Placed PlaceBasin(VoxelWorld world, DressingContext context, FluidProp fluid,
                                     GroundClaims.LayerClaims claims, List<Finding> declined)
    {
        if (fluid.Points.Count < 3 || fluid.Level is not { } level) return Placed.None;
        var line = (int)Math.Floor(level);
        var ring = FluidBed.BasinCells(fluid.Points, fluid.Edge, fluid.Seed).ToList();
        return Flood(world, context, fluid, claims, declined, ring, (_, _) => line, context.Symmetry);
    }

    /// <summary>The id the water the modifier stack made is claimed under.</summary>
    private const string StackWaterId = "terraform-water";

    /// <summary>The data bit that makes flowing water a falling column.</summary>
    private const int FallingWater = 8;

    /// <summary>Fill the water the modifier stack made: each wet cell to the block under its surface, through the
    /// same flood a basin uses, then pour it down past any edge of the ground. The cells already stand at every
    /// image of a symmetric board, so nothing is fanned.
    ///
    /// <para>The cells are flooded one bed at a time. A body whose modifier states a bed lies on it, with its beach
    /// measured from its own water; every other body lies on a fluid prop's default bank.</para></summary>
    private static Placed PlaceStackWater(VoxelWorld world, DressingContext context, StackedWater water,
                                          GroundClaims.LayerClaims claims, List<Finding> declined)
    {
        var covered = new List<(int X, int Z)>();
        var beds = water.Beds;
        var bedded = water.Columns.GroupBy(column => beds?.ContainsKey(column.Value.Body) == true ? column.Value.Body : null)
                                  .OrderBy(group => group.Key, StringComparer.Ordinal);
        foreach (var group in bedded)
        {
            var fluid = new FluidProp { Id = StackWaterId, Shape = FluidShape.Basin };
            if (group.Key is { } body) fluid = fluid with { Bank = beds![body] };
            var cells = group.Select(column => column.Key).OrderBy(cell => cell.X).ThenBy(cell => cell.Z).ToList();
            var flooded = Flood(world, context, fluid, claims, declined, cells,
                                (x, z) => water.Columns[(x, z)].Surface - 1, DressingSymmetry.None);
            foreach (var image in flooded.Images) covered.AddRange(image);
        }
        PourOffEdges(world, context, water);
        return new Placed(covered.Count, [covered]);
    }

    /// <summary>Water running off the ground. Each wet column whose water stands in the world and which has a
    /// side with no ground drops a falling column of flowing water into the cell past it, from the height of its
    /// surface down through air to <see cref="StackedWater.FallFloor"/>, stopping on whatever stands in the way.
    /// Nothing is claimed: the fall is in the void, outside the ground every claim and count is made over.</summary>
    private static void PourOffEdges(VoxelWorld world, DressingContext context, StackedWater water)
    {
        foreach (var ((x, z), wet) in water.Columns)
        {
            var lip = wet.Surface - 1;
            if (world.GetBlock(x, lip, z).Id != Blocks.StationaryWater) continue;
            foreach (var (dx, dz) in Sides)
            {
                var (pastX, pastZ) = (x + dx, z + dz);
                if (context.SurfaceTop.ContainsKey((pastX, pastZ))) continue;
                for (var y = lip; y >= water.FallFloor; y--)
                {
                    if (world.GetBlock(pastX, y, pastZ).Id != Blocks.Air) break;
                    world.SetBlock(pastX, y, pastZ, Blocks.Water, FallingWater);
                }
            }
        }
    }

    /// <summary>The flood a basin and the modifier stack's water share. Each cell of <paramref name="ring"/>, at
    /// every image of <paramref name="symmetry"/>, whose ground stands lower than <paramref name="lineAt"/>'s
    /// answer there takes the fluid from its surface up to that line; the floor it covers is laid with the fluid's
    /// bank, and a beach follows the fluid's own contour.</summary>
    private static Placed Flood(VoxelWorld world, DressingContext context, FluidProp fluid, GroundClaims.LayerClaims claims,
                                List<Finding> declined, IReadOnlyList<(int X, int Z)> ring,
                                Func<int, int, int> lineAt, DressingSymmetry symmetry)
    {
        var ground = context.GroundFor(fluid);

        (int Id, int Data) Bank(int x, int y, int z) => fluid.Bank.Resolve(
            new BucketContext(x, y, z, TerrainBucket.Surface, 0) { Sample = symmetry.Canonical(x, z) });

        // Every image is filled before any beach is laid, so a beach never covers fluid another image put there.
        var images = new List<List<(int X, int Z)>>();
        var flooded = new List<HashSet<(int X, int Z)>>();
        var wet = new List<(int X, int Z, int Line)>();
        for (var image = 0; image < symmetry.Order; image++)
        {
            var covered = new List<(int X, int Z)>();
            var drawn = new HashSet<(int X, int Z)>();
            images.Add(covered);
            flooded.Add(drawn);
            foreach (var (cellX, cellZ) in ring)
            {
                var (x, z) = symmetry.ImageCell(cellX, cellZ, image);
                if (!ground.TryGetValue((x, z), out var top) || top < 2) continue;
                var surfaceSolid = top - 1;
                var line = lineAt(cellX, cellZ);
                if (surfaceSolid >= line) continue;
                if (DressingPalette.IsStamp(world.GetBlock(x, surfaceSolid, z).Id)) continue;

                var filled = false;
                for (var y = surfaceSolid + 1; y <= line; y++)
                {
                    if (world.GetBlock(x, y, z).Id != Blocks.Air) continue;
                    world.SetBlock(x, y, z, fluid.FluidBlock);
                    filled = true;
                }
                if (!filled) continue;
                // A kept column is filled round what keeps it and nothing else: no floor laid, no claim.
                if (!context.IsKeptClear(x, z))
                {
                    var (id, data) = Bank(x, surfaceSolid, z);
                    world.SetBlock(x, surfaceSolid, z, id, data);
                    claims.Claim(x, z, ClaimKind.Fluid, fluid.Id);
                }
                covered.Add((x, z));
                drawn.Add((cellX, cellZ));
                if (world.GetBlock(x, line, z).Id == fluid.FluidBlock) wet.Add((x, z, line));
            }
        }

        // The beach is measured in the author's own cells and carried to each image, so the two teams' shores
        // wander alike wherever their ground floods alike.
        for (var image = 0; image < symmetry.Order; image++)
            foreach (var (cellX, cellZ) in FluidBed.BasinShoreCells(flooded[image], fluid.Shore, fluid.ShoreWander, fluid.Seed))
            {
                var (x, z) = symmetry.ImageCell(cellX, cellZ, image);
                if (claims.Holds(x, z) || context.IsKeptClear(x, z)) continue;
                if (!ground.TryGetValue((x, z), out var top) || top < 1) continue;
                var surfaceSolid = top - 1;
                if (DressingPalette.IsStamp(world.GetBlock(x, surfaceSolid, z).Id)) continue;
                if (world.GetBlock(x, surfaceSolid + 1, z).Id == fluid.FluidBlock) continue;

                var (id, data) = Bank(x, surfaceSolid, z);
                world.SetBlock(x, surfaceSolid, z, id, data);
                claims.Claim(x, z, ClaimKind.Fluid, fluid.Id);
                images[image].Add((x, z));
            }

        DryEdge(world, ground, wet, fluid, declined);
        return new Placed(images.Sum(cells => cells.Count), images);
    }

    /// <summary>DR-HELD — bed columns a keep-out held uncut, left without fluid. A kept column is filled and
    /// never cut, so where the line stands no higher than the ground there the bed is the ground as it was,
    /// and the channel carries no fluid across it.</summary>
    private static void HeldDry(
        (int Count, (int X, int Z, KeepOut For)? At) held, FluidProp fluid, List<Finding> declined)
    {
        if (held.At is not { } at) return;
        declined.Add(new Finding(DressingRules.HeldDry,
            $"fluid '{fluid.Id}' is dry across {Wording.Count(held.Count, "column", "columns")} of its bed, "
            + $"first at ({at.X}, {at.Z}), {KeptFor(at.For)}",
            Severity.Complaint, Subjects: [fluid.Id]));
    }

    /// <summary>DR-BANK — a pool that dug a shaft rather than filled a hollow.
    ///
    /// <para>The line is one plane across the whole run, and a bed column whose own surface stands above
    /// it is emptied from just over the bed floor up to that surface. <see cref="FluidProp.Depth"/> bounds how
    /// far <em>below</em> the line the bed goes and nothing at all bounds how far <b>above</b> it the carve
    /// reaches — so a body of water or lava drawn across sloping ground comes out as a straight-sided pit as deep as
    /// the ground falls, whatever depth was asked for.</para>
    ///
    /// <para>Measured against the pool's own depth, because that is the number the author stated: a bank taller
    /// than the fluid is deep is ground taken out rather than fluid put in.</para></summary>
    private static void SteepBank(
        (int Courses, (int X, int Z)? At, int Line) cut, FluidProp fluid, List<Finding> declined)
    {
        var stated = Math.Max(1, (int)Math.Round(fluid.Depth));
        if (cut.At is not { } at || cut.Courses <= stated) return;

        declined.Add(new Finding(DressingRules.SteepBank,
            $"fluid '{fluid.Id}' cuts the ground away {Wording.Count(cut.Courses, "block", "blocks")} high above its "
            + $"level, from y{cut.Line + 1} to y{cut.Line + cut.Courses} at ({at.X}, {at.Z}), "
            + $"more than its depth of {Wording.Count(stated, "block", "blocks")}",
            Severity.Complaint, Subjects: [fluid.Id]));
    }

    /// <summary>DR-DRY — a fluid standing against a hole in its own basin.
    ///
    /// <para>A pool fills the bed it carves. The hollow it sits in was very often dug by something else — a
    /// modifier, a shape's own floor — and the two are separate statements about one lake, so where the
    /// hollow reaches further than the bed does the extra is excavated and never filled: a trench as deep as
    /// the fluid is, running alongside it, with the fluid standing against open air.</para>
    ///
    /// <para><b>Air is only a fault where there is ground to hold a fluid back.</b> A pool that reaches the
    /// board's own edge meets the void, and a wall of water or lava at the world's rim is what a coast is — so a
    /// neighbour with no terrain column at all is passed over, and only a neighbour the board <em>drew</em>
    /// and then left open counts (the author's ruling). Nor is the air over the fluid's own lower reach, which
    /// is the fall a channel steps down by.</para></summary>
    private static void DryEdge(
        VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> ground,
        List<(int X, int Z, int Line)> wet, FluidProp fluid, List<Finding> declined)
    {
        var against = 0;
        (int X, int Y, int Z)? first = null;
        var seen = new HashSet<(int X, int Z)>();
        var lineAt = new Dictionary<(int X, int Z), int>();
        foreach (var (x, z, line) in wet)
            lineAt[(x, z)] = Math.Min(lineAt.GetValueOrDefault((x, z), int.MaxValue), line);

        foreach (var (x, z, line) in wet)
            foreach (var (dx, dz) in Sides)
            {
                var (nx, nz) = (x + dx, z + dz);
                if (!ground.ContainsKey((nx, nz))) continue;             // the void: a coast, not a fault
                if (lineAt.TryGetValue((nx, nz), out var below) && below < line) continue;
                if (world.GetBlock(nx, line, nz).Id != Blocks.Air) continue;
                if (!seen.Add((nx, nz))) continue;
                against++;
                first ??= (nx, line, nz);
            }

        if (against == 0) return;
        var at = $"({first!.Value.X}, {first.Value.Y}, {first.Value.Z})";
        declined.Add(new Finding(DressingRules.DryEdge,
            $"fluid '{fluid.Id}' stands against {Wording.Count(against, "open column", "open columns")} of ground, "
            + $"first at {at}",
            Severity.Complaint, Subjects: [fluid.Id]));
    }

    private static readonly (int Dx, int Dz)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>DR-FACE — a block of a copied body naming a face it has nothing to cling to.
    ///
    /// <para>A copied body is written block for block with the data it was cut with, which is what makes it a
    /// copy — so a block whose data <em>is</em> a direction has to point at something the body actually holds.
    /// A vine states every side it clings to at once; a side naming air is a curtain hanging on nothing, and a
    /// pair of opposite sides is that fault seen from the front as a vine with two faces in one block. A vine
    /// under another vine naming the same side is held by it, which is how a curtain hangs past the leaf it
    /// started on.</para>
    ///
    /// <para>Asked once per body rather than once per prop: a board draws the same tree thirty times and the
    /// fault is in the recipe, not in where it was dropped.</para></summary>
    private static void UnheldFaces(DressingContext context, List<Finding> declined)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var bodies = context.Props.OfType<TreeProp>().Where(tree => tree.Style.Form == TreeForm.Copied)
            .Select(tree => (Key: tree.StyleKey, What: "copied body", Cells: tree.Style.BodyCells.ToList()))
            .Concat(context.Props.OfType<SchematicProp>()
                .Select(made => (Key: made.StyleKey, What: "schematic", Cells: made.Style.BodyCells.ToList())));
        foreach (var (key, what, cells) in bodies)
        {
            if (!seen.Add(key)) continue;
            var body = cells.ToDictionary(cell => (cell.X, cell.Y, cell.Z), cell => (cell.Id, cell.Data));

            var unheld = 0;
            (int X, int Y, int Z)? first = null;
            foreach (var (x, y, z, id, data) in cells)
            {
                if (id != Blocks.Vine) continue;
                foreach (var (bit, dx, dz) in VineFaces)
                {
                    if ((data & bit) == 0) continue;
                    if (body.ContainsKey((x + dx, y, z + dz))) continue;         // a block to cling to
                    // Or the curtain above carrying it, which is how a vine hangs past the leaf it started
                    // on: the run below the first block is held by the run above, face for face.
                    if (body.TryGetValue((x, y + 1, z), out var over)
                        && over.Id == Blocks.Vine && (over.Data & bit) != 0) continue;
                    unheld++;
                    first ??= (x, y, z);
                }
            }
            if (unheld == 0) continue;

            declined.Add(new Finding(DressingRules.UnheldFace,
                $"the {what} '{key}' has {Wording.Count(unheld, "vine side", "vine sides")} with no "
                + $"block behind them, first at ({first!.Value.X}, {first.Value.Y}, {first.Value.Z})",
                Severity.Complaint, Subjects: [key]));
        }
    }

    /// <summary>Which side of its own block each vine bit names, and the step to the block holding it up.
    /// The same four <see cref="BlockGeometry"/> turns through the orbit.</summary>
    private static readonly (int Bit, int Dx, int Dz)[] VineFaces =
        [(1, 0, 1), (2, -1, 0), (4, 0, -1), (8, 1, 0)];

    // ── flora (DR-FL) ───────────────────────────────────────────────────────────
    /// <summary>Grow cover inside a drawn area. One block per cell, in the air above the surface, and only
    /// where the paint beneath accepts it — a plant occupies its own cell and nothing around it, so it needs no
    /// local frame and no turning. Open still water inside the area grows lily pads and nothing else, a fluid's
    /// own water included: a fluid holds its cells against everything but what floats on it.</summary>
    private static Placed PlaceFlora(VoxelWorld world, DressingContext context, FloraProp area, GroundClaims.LayerClaims claims)
    {
        var ground = context.GroundFor(area);
        if (area.Points.Count < 3) return Placed.None;
        var ring = area.Points.Select(point => new[] { point[0], point[1] }).ToList();
        var images = new List<List<(int X, int Z)>>();

        for (var k = 0; k < context.Symmetry.Order; k++)
        {
        var cells = new List<(int X, int Z)>();
        foreach (var (x, z) in Inside(ring, context.Symmetry, k))
        {
            if (context.IsKeptClear(x, z)) continue;
            var held = claims.At(x, z);
            if (held is { Kind: not ClaimKind.Fluid }) continue;
            if (!ground.TryGetValue((x, z), out var top)) continue;
            if (StillWaterAt(world, x, top, z) is { } water)
            {
                if (!Lily(area.Spec, area.Seed, x, z, context.Symmetry)) continue;
                world.SetBlock(x, water + 1, z, DressingPalette.LilyPad, 0);
                cells.Add((x, z));
                continue;
            }
            if (held is not null) continue;                              // a fluid's dry bed and bank grow nothing
            if (world.GetBlock(x, top, z).Id != Blocks.Air) continue;   // something is already there

            var (groundId, groundData) = world.GetBlock(x, top - 1, z);
            var share = DressingPalette.SoilShare(groundId, groundData);
            if (share <= 0) continue;

            if (PickPlant(area.Spec, area.Seed, x, z, share, groundId, groundData, context.Symmetry)
                is not { } plant) continue;
            // Tall grass is the one plant that is cover rather than colour, so it is the one the goal's own
            // ground turns away — the field simply grows its short cover there instead of skipping the cell,
            // which keeps the meadow continuous across a monument instead of ringing it with bare dirt. A
            // cactus is kept off it too, since it hurts whoever stands against it.
            if ((plant.Tall || plant.Id == DressingPalette.CactusBlock) && !context.AllowsCover(x, z)) continue;
            if (plant.Id == DressingPalette.CactusBlock)
            {
                if (!Stood(area.Spec, area.Seed, x, z, context.Symmetry)) continue;
                var courses = CactusCourses(world, area.Seed, x, top, z, context.Symmetry);
                if (courses == 0) continue;
                for (var course = 0; course < courses; course++) world.SetBlock(x, top + course, z, plant.Id, 0);
                cells.Add((x, z));
                continue;
            }
            world.SetBlock(x, top, z, plant.Id, plant.Data);
            if (plant.Tall && top + 1 < VoxelWorld.MaxHeight)
                world.SetBlock(x, top + 1, z, plant.Id, DressingPalette.DoublePlantUpper);
            cells.Add((x, z));
        }
        images.Add(cells);
        }
        return new Placed(images.Sum(cells => cells.Count), images);
    }

    // The cells of one image of a drawn ring. The ring is mirrored point by point rather than the cells being
    // mirrored one at a time, so an area's image is the same area seen from the other side.
    private static IEnumerable<(int X, int Z)> Inside(List<double[]> ring, DressingSymmetry symmetry, int image)
    {
        var turned = symmetry.ImageRing(ring, image);
        double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
        foreach (var point in turned)
        {
            minX = Math.Min(minX, point[0]); maxX = Math.Max(maxX, point[0]);
            minZ = Math.Min(minZ, point[1]); maxZ = Math.Max(maxZ, point[1]);
        }
        for (var z = (int)Math.Floor(minZ); z <= (int)Math.Ceiling(maxZ); z++)
        for (var x = (int)Math.Floor(minX); x <= (int)Math.Ceiling(maxX); x++)
            if (Polygon.PointInRing(x + 0.5, z + 0.5, turned)) yield return (x, z);
    }

    /// <summary>What grows in one cell, or null for bare ground. <see cref="Grows"/> says whether anything grows
    /// at all — a per-cell draw at the coverage, leaned by a clumping field — and a second, coarser field paints
    /// flowers in <em>patches</em>, so an area gets fields of one colour rather than confetti.
    ///
    /// <para><b>Every field is read at the cell folded into the board's primary image</b>, exactly as a
    /// terrain pattern is. A noise field is a function of position, so a
    /// cell and its image sample two different places and grow two different things — one team's meadow thick
    /// where the other's is bare, a fern on one side of a board and nothing on the other. The fold asks the
    /// orbit's representative once, so a cell grows what its image grows. What the cell itself still decides
    /// is what it is made of: <paramref name="soilShare"/> is the paint actually under this block, which is
    /// symmetric already because it was painted through the same fold.</para></summary>
    private static Plant? PickPlant(FloraSpec flora, uint seed, int x, int z, double soilShare, int groundId,
        int groundData, DressingSymmetry symmetry)
    {
        var (fx, fz) = symmetry.Canonical(x, z);

        // Farmland is sown rather than grown wild, so the meadow's density field does not thin it.
        var soil = DressingPalette.SoilOf(groundId);
        if (soil == Soil.Farmland) return Crop(flora, seed, fx, fz);

        if (!Grows(flora, seed, fx, fz, soilShare)) return null;

        // A mushroom keeps by day only to podzol and mycelium, and mycelium carries nothing else.
        if (DressingPalette.KeepsMushroom(groundId, groundData) && PatternNoise.Unit(fx, fz, seed + 51) < flora.MushroomShare)
        {
            var pick = PatternNoise.Unit(fx, fz, seed + 52);
            return DressingPalette.Mushrooms[(int)(pick * DressingPalette.Mushrooms.Length) % DressingPalette.Mushrooms.Length];
        }
        if (soil == Soil.Mycelium) return null;

        // Dry ground grows only what 1.8 lets stand on it: a cactus on sand, a dead bush on sand or clay.
        if (soil is Soil.Sand or Soil.Clay)
        {
            if (soil == Soil.Sand && Cactus(flora, seed, fx, fz)) return DressingPalette.Cactus;
            return PatternNoise.Unit(fx, fz, seed + 71) < flora.DeadBushShare ? DressingPalette.DeadBush : null;
        }
        if (soil != Soil.Fertile) return null;

        if (flora.TallShare > 0 && PatternNoise.Unit(fx, fz, seed + 61) < flora.TallShare)
            return PatternNoise.Unit(fx, fz, seed + 62) < flora.FernShare
                ? DressingPalette.LargeFern : DressingPalette.TallGrass;

        var flowerField = PatternNoise.Fbm(fx, fz, seed + 33, flora.FlowerScale, 2);
        if (flowerField > 1 - flora.FlowerShare && PatternNoise.Unit(fx, fz, seed + 44) < 0.7)
        {
            var pick = PatternNoise.Unit(fx, fz, seed + 88);
            return DressingPalette.Flowers[(int)(pick * DressingPalette.Flowers.Length) % DressingPalette.Flowers.Length];
        }
        if (groundId == Blocks.Dirt && PatternNoise.Unit(fx, fz, seed + 71) < flora.DeadBushShare) return DressingPalette.DeadBush;
        return PatternNoise.Unit(fx, fz, seed + 21) < flora.FernShare
            ? DressingPalette.Fern : DressingPalette.Grass;
    }

    /// <summary>Whether the canonical cell <c>(fx, fz)</c> carries cover at all. Every cell draws for itself
    /// against <see cref="FloraSpec.Coverage"/> thinned by <paramref name="soilShare"/>, so that share of the
    /// ground grows, scattered over the whole area. A clumping field at <see cref="FloraSpec.Scale"/> leans each
    /// cell's odds by up to half the room either side of the share, gathering the cover into thicker and thinner
    /// patches without moving how much of it there is.</summary>
    private static bool Grows(FloraSpec flora, uint seed, int fx, int fz, double soilShare)
    {
        var share = Math.Clamp(flora.Coverage * soilShare, 0, 1);
        var clump = PatternNoise.Field(fx, fz, seed, flora.Scale, flora.Octaves, PatternNoise.NoiseShape.Plain);
        var odds = share + Math.Min(share, 1 - share) * (clump - 0.5);
        return PatternNoise.Unit(fx, fz, seed + 17) < odds;
    }

    /// <summary>The crop the canonical farmland cell <c>(fx, fz)</c> carries, or null where the field is left
    /// unsown. The field is cut into square plots of the cover's <see cref="FloraSpec.Scale"/>, each sown with one
    /// of <see cref="FloraSpec.Crops"/> and standing at <see cref="FloraSpec.Ripeness"/> up to a stage either
    /// side; a fifth of its cells stand a stage behind the plot. A word that names no crop leaves its plot
    /// bare.</summary>
    private static Plant? Crop(FloraSpec flora, uint seed, int fx, int fz)
    {
        if (flora.CropShare <= 0 || PatternNoise.Unit(fx, fz, seed + 91) >= flora.CropShare) return null;
        IReadOnlyList<string> crops = flora.Crops is { Count: > 0 } named ? named : [CropKinds.Wheat];
        var plot = Math.Max(1, flora.Scale);
        var (px, pz) = ((int)Math.Floor(fx / (double)plot), (int)Math.Floor(fz / (double)plot));
        var pick = (int)(PatternNoise.Unit(px, pz, seed + 92) * crops.Count) % crops.Count;
        if (DressingPalette.CropBlock(crops[pick]) is not { } block) return null;

        var stage = (int)Math.Round(Math.Clamp(flora.Ripeness, 0, 1) * DressingPalette.CropRipe, MidpointRounding.AwayFromZero)
            + (int)(PatternNoise.Unit(px, pz, seed + 93) * 3) - 1;
        if (PatternNoise.Unit(fx, fz, seed + 94) < 0.2) stage -= 1;
        return new Plant(block, Math.Clamp(stage, 0, DressingPalette.CropRipe), Tall: false);
    }

    /// <summary>Whether a lily pad floats on the still water at <c>(x, z)</c>: where the cover
    /// <see cref="Grows"/> and a raft field at the cover's patch size clears <c>1 − LilyShare</c>, so the pads gather
    /// in rafts the way flowers gather in fields. Read in the folded frame, so a cell and its every image float
    /// alike.</summary>
    private static bool Lily(FloraSpec flora, uint seed, int x, int z, DressingSymmetry symmetry)
    {
        if (flora.LilyShare <= 0) return false;
        var (fx, fz) = symmetry.Canonical(x, z);
        return Grows(flora, seed, fx, fz, 1)
            && PatternNoise.Fbm(fx, fz, seed + 55, flora.Scale, 2) >= 1 - flora.LilyShare;
    }

    /// <summary>How many courses either side of a column's ground its water surface is looked for: a fluid
    /// stands at the line it fills to, which may be under the old surface where it was cut or over it where it
    /// filled a hollow.</summary>
    private const int WaterReach = 16;

    /// <summary>The course of open still water in this column: its highest block within
    /// <see cref="WaterReach"/> courses of the ground, when that block is a water source with air over it. Lava
    /// grows nothing and floats nothing, and water under anything else is not open.</summary>
    private static int? StillWaterAt(VoxelWorld world, int x, int top, int z)
    {
        for (var y = Math.Min(top + WaterReach, VoxelWorld.MaxHeight - 2); y >= Math.Max(1, top - WaterReach); y--)
        {
            var (id, data) = world.GetBlock(x, y, z);
            if (id == Blocks.Air) continue;
            return IsWater(id) && data == 0 ? y : null;
        }
        return null;
    }

    private static bool IsWater(int blockId) => blockId is Blocks.Water or Blocks.StationaryWater;

    /// <summary>The course a prop standing in water rests on: the first course over the bed under the column's
    /// still water, or the column's own ground where it holds none.</summary>
    private static int BedUnder(VoxelWorld world, int x, int top, int z)
    {
        if (StillWaterAt(world, x, top, z) is not { } y) return top;
        while (y > 1 && IsWater(world.GetBlock(x, y - 1, z).Id)) y--;
        return y;
    }

    /// <summary>Whether the canonical cell <c>(fx, fz)</c> draws a cactus. Read in the folded frame, so a cell
    /// and its every image draw alike.</summary>
    private static bool Cactus(FloraSpec flora, uint seed, int fx, int fz)
        => flora.CactusShare > 0 && PatternNoise.Unit(fx, fz, seed + 81) < flora.CactusShare;

    /// <summary>Whether a cactus drawn at <c>(x, z)</c> stands. Two cacti side by side break each other in 1.8,
    /// so of two neighbours that both draw one, the one whose draw came lower stands and the other does not.
    /// Asked of the neighbours' canonical cells, which are the images of the canonical cell's neighbours, so
    /// every image settles the same pair the same way whatever order the cells are visited in.</summary>
    private static bool Stood(FloraSpec flora, uint seed, int x, int z, DressingSymmetry symmetry)
    {
        var (fx, fz) = symmetry.Canonical(x, z);
        var mine = PatternNoise.Unit(fx, fz, seed + 81);
        foreach (var (dx, dz) in Sides)
        {
            var (nx, nz) = symmetry.Canonical(x + dx, z + dz);
            if (Cactus(flora, seed, nx, nz) && PatternNoise.Unit(nx, nz, seed + 81) <= mine && (nx, nz) != (fx, fz))
                return false;
        }
        return true;
    }

    /// <summary>How many blocks tall a cactus at <c>(x, z)</c> stands: a hashed one to
    /// <see cref="DressingPalette.CactusTallest"/>, cut short at the first course with anything solid beside it,
    /// since a cactus block with a solid neighbour breaks. Zero where even the first course is hemmed in.</summary>
    private static int CactusCourses(VoxelWorld world, uint seed, int x, int top, int z, DressingSymmetry symmetry)
    {
        var (fx, fz) = symmetry.Canonical(x, z);
        var wanted = 1 + (int)(PatternNoise.Unit(fx, fz, seed + 82) * DressingPalette.CactusTallest);
        var courses = 0;
        while (courses < Math.Min(wanted, DressingPalette.CactusTallest) && top + courses < VoxelWorld.MaxHeight)
        {
            var y = top + courses;
            if (world.GetBlock(x, y, z).Id != Blocks.Air) break;
            if (Sides.Any(side => !Open(world.GetBlock(x + side.Dx, y, z + side.Dz).Id))) break;
            courses++;
        }
        return courses;

        static bool Open(int blockId) => blockId == Blocks.Air || BlockRoles.IsFlora(blockId) || BlockRoles.IsLiquid(blockId);
    }

    // ── boulders (DR-SC) ────────────────────────────────────────────────────────
    // ── buildings (DR-HO) ───────────────────────────────────────────────────────
    /// <summary>
    /// Raise a building on the rectangles its author dragged, at every image of its orbit — one or more touching
    /// wings composed into the one <see cref="BuildingPlan"/> <see cref="HouseStamper"/> takes, so an L or a T is
    /// stamped once as one house rather than once per rectangle.
    ///
    /// <para><b>It is not gated on the protected mask, and it never joins it.</b> That mask exists to keep a
    /// scatter off the cells the map is played through — a flower field is generated, so it has to be told
    /// where not to grow. A building is not generated: someone drew this rectangle here, on purpose, and a
    /// refusal would silently drop a placement the author can see on the canvas.</para>
    ///
    /// <para><b>It is gated on what is already standing — except the road.</b> Its cells join the pass's
    /// running claims as <see cref="ClaimKind.Structure"/>, and a footprint that lands on a cell a fluid or an
    /// earlier building holds is refused rather than raised through whatever got there first: two authored
    /// rectangles that overlap are two buildings colliding, and a building is no more owed the ground under
    /// an earlier one than a tree is owed the ground under a building. The one claim it does not check is
    /// <see cref="ClaimKind.Paving"/> — strokes are laid first and a road is meant to run to a porch, so a house
    /// at the end of the pavement stands and the road ends at its wall (the author's ruling). A house the road
    /// runs <em>past</em> is a different fault and is refused by <see cref="RouteCrossing"/>.</para>
    ///
    /// <para>What it does need is ground, and that is physics rather than policy: it seats on the
    /// <b>lowest</b> column of its own footprint, so it settles into a slope rather than standing on stilts
    /// over the low side, and one course down, so the floor sinks into what it stands on the way a room's does.
    /// The rest of that sinking is the excavation: any terrain column rising above the floor inside the
    /// footprint is carved to air before the stamp, so a house on a hillside cuts into the slope with its
    /// rooms intact instead of the hill standing through them.</para>
    ///
    /// <para><b>Decided once for the whole orbit</b>, the same rule every other prop follows: every image has
    /// to have ground under it and no overlap with anything already standing before any of them is raised, so
    /// a building does not stand on one side of a mirrored map and leave a hole where the other team's copy
    /// should be.</para>
    /// </summary>
    private static List<PlacementClaim> PlaceHouse(
        VoxelWorld world, DressingContext context, HouseProp house, GroundClaims.LayerClaims claims,
        List<Finding> declined, WayThrough? ways,
        IReadOnlyList<(string Id, IReadOnlyList<(int X, int Z)> Cells)> roads,
        IReadOnlyDictionary<Footing, Footing> groups, List<PropStamp> stamps)
    {
        var ground = context.GroundFor(house);
        if (house.Plan() is not { } plan)
        {
            // Plan() is Check().Refuses ? null : Read(), so Check()'s refusals are every reason this prop failed
            // to read. Each keeps its own rule id rather than being restated under a DR-* one: the fault is the
            // building's shape, and the id an author looks up is the one that names it.
            foreach (var refusal in house.Check().Refusals)
                declined.Add(new Finding(refusal.Rule,
                    $"building '{house.Id}' makes no building: {refusal.Message}",
                    Severity.Decline, Subjects: [house.Id]));
            return [];
        }

        // A footprint below the floor is a wall with a roof, not a building — declined before any ground
        // is asked about, because no seat makes a 4-deep box a house.
        var footprintX = plan.MaxX - plan.MinX + 1;
        var footprintZ = plan.MaxZ - plan.MinZ + 1;
        if (Math.Min(footprintX, footprintZ) < DressingRules.FootprintMin)
        {
            declined.Add(new Finding(DressingRules.FootprintFloor,
                $"building '{house.Id}' has a footprint of {footprintX} by {footprintZ} blocks, less than "
                + $"{DressingRules.FootprintMin} blocks across its shorter side",
                Severity.Decline, Subjects: [house.Id]));
            return [];
        }

        var images = new List<(BuildingPlan Plan, RoomEdge? Front, int FloorY)>(context.Symmetry.Order);
        var cramped = false;
        for (var k = 0; k < context.Symmetry.Order; k++)
        {
            if (TurnedFootprint(plan, context.Symmetry, k) is not { } image) return [];
            // Two authored rectangles that overlap are two buildings colliding (still MG7's drop); a wing that
            // shares ground with its own prop's other wings is not a second building, and never reaches this
            // set at all — the whole point of the plan being one BuildingPlan rather than one FirstOverlap call
            // per rectangle. Reported once for the whole prop, at whichever image and cell collided first — an
            // author redrawing a second orbit image's clash does not need it named twice.
            // A goal's clearance turns a building away wherever any cell of its floor reaches in, and is
            // asked first: it covers the ground the goal's own structure stamps, which the keep-out mask also
            // holds, and the rule an author looks up for a building beside a goal names the goal.
            if (FirstIn(image, context.AllowsProp) is { } crowded
                && TurnsAway(new Finding(ObjectiveRules.PropInClearance,
                    $"building '{house.Id}' stands on ({crowded.X}, {crowded.Z}), inside the clearance of an objective",
                    Severity.Decline, Subjects: [house.Id]), declined, out var inClearance))
            {
                declined.Add(inClearance!);
                return [];
            }
            // A door's approach turns a building away like it turns a tree away. The rest of the mask does
            // not reach a building — someone drew that rectangle where it is, and a room's own margin is not
            // a reason to lose it — but the lane in front of a door is the one piece of ground the map is
            // played through that a building is big enough to close entirely.
            if (FirstInApproach(image, context) is { } lane
                && TurnsAway(new Finding(DressingRules.KeptClear,
                    $"building '{house.Id}' stands on ({lane.X}, {lane.Z}), "
                    + KeptFor(KeepOut.Approach),
                    Severity.Decline, Subjects: [house.Id]), declined, out var inApproach))
            {
                declined.Add(inApproach!);
                return [];
            }
            if (FirstOverlap(ClaimedCells(image, house.Style), claims) is { } collision)
            {
                declined.Add(new Finding(DressingRules.GroundTaken,
                    $"building '{house.Id}' stands on ({collision.X}, {collision.Z}), "
                    + Claimant(claims.At(collision.X, collision.Z)),
                    Severity.Decline, Subjects: [house.Id]));
                return [];
            }
            var (floorY, bare, rise) = Ground(context, ground, image);
            if (floorY is null)
            {
                declined.Add(new Finding(DressingRules.NoGround,
                    bare is { } column
                        ? $"building '{house.Id}' has no ground under ({column.X}, {column.Z}), a cell inside "
                          + "its footprint"
                        : $"building '{house.Id}' has no ground under any of its cells",
                    Severity.Decline, Subjects: [house.Id]));
                return [];
            }
            // The building seats on its lowest column and the ground over that floor is carved out of the
            // footprint, so a site with more relief across it than the building is tall comes out with its
            // uphill wall below the ground beside it. Sinking into a slope is what the seating rule is for;
            // disappearing into one is a site that was never level enough to build on.
            // Measured against the ridge rather than the eave: a wall below the ground beside it is a house
            // dug into a slope, which is what the seating rule is for, and a roof below it is a house nobody
            // can see. The roof's rise is two courses per pitch over a wing of any ordinary width.
            var buries = SiteLevel.Limit(house.Style);
            if (rise >= buries
                && TurnsAway(new Finding(DressingRules.SiteNotLevel,
                    $"building '{house.Id}' stands on ground that rises {Wording.Count(rise, "block", "blocks")} across "
                    + $"its footprint, at least {Wording.Count(buries, "block", "blocks")}",
                    Severity.Decline, Subjects: [house.Id]), declined, out var notLevel))
            {
                declined.Add(notLevel!);
                return [];
            }
            // The passage is owed around the group this building stands in — itself alone where it stands
            // alone. A complaint, not a decline: the building is in the world and where it stands is
            // something an author or an agent moves, which `sketch/seats` answers forwards.
            var own = Footing(image, house.Style);
            var group = groups.GetValueOrDefault(own, own);
            if (!cramped && Passage.Blocks(group,
                    (x, z) => ground.ContainsKey((x, z)),
                    (x, z) => claims.HoldsKind(x, z, ClaimKind.Structure)) is { } blocked)
            {
                cramped = true;
                var together = group.Holds(own)
                    ? ", along the group of buildings at "
                      + $"x between {group.StampMinX} and {group.StampMaxX}, "
                      + $"z between {group.StampMinZ} and {group.StampMaxZ}"
                    : "";
                declined.Add(new Finding(blocked,
                    blocked == DressingRules.SpansTheLand
                        ? $"building '{house.Id}' stands against the coast on two facing sides{together}"
                        : $"building '{house.Id}' has a side with a passage less than "
                          + $"{DressingRules.PassAroundWidth} blocks wide{together}",
                    Severity.Complaint, Subjects: [house.Id]));
            }

            var front = house.Front is { } edge ? context.Symmetry.TurnEdge(edge, k) : (RoomEdge?)null;
            images.Add((image, front, floorY.Value));
        }

        // Whether a road the author drew runs on past the far wall (DR-CROSS). Per image and per road: a
        // building and a road are both fanned, so the pair that matters is one image of each.
        foreach (var (image, _, _) in images)
        {
            var footprint = ClaimedCells(image, house.Style).ToHashSet();
            foreach (var (road, paving) in roads)
            {
                if (!RouteCrossing.Crosses(paving, footprint)) continue;
                if (!TurnsAway(new Finding(DressingRules.RouteCrossed,
                        $"building '{house.Id}' overlaps road '{road}' and leaves it in more separate runs than before",
                        Severity.Decline, Subjects: [house.Id]), declined, out var crossed)) continue;
                declined.Add(crossed!);
                return [];
            }
        }

        // Whether the board still joins up with the whole building on it (DR-WAY). Asked once for the orbit
        // rather than once per image, because a route round the far side of the map is closed by the images
        // together and by no one of them: the ground taken is what every image stamps.
        if (ways is { HasRoutes: true })
        {
            var footprint = images.SelectMany(seated => ClaimedCells(seated.Plan, house.Style)).Distinct().ToList();
            if (ways.Admit(house.Id, footprint) is { } closed && TurnsAway(closed, declined, out _))
            {
                declined.Add(closed);
                return [];
            }
        }

        var raised = new List<PlacementClaim>(images.Count);
        Excavation? deepest = null;
        for (var k = 0; k < images.Count; k++)
        {
            var (image, front, floorY) = images[k];
            var dug = Excavate(world, ground, image, floorY);
            if (dug.Blocks > 0 && (deepest is null || dug.Deepest > deepest.Value.Deepest)) deepest = dug;
            var extent = ClaimedCells(image, house.Style);
            var before = Columns(world, extent);
            HouseStamper.Stamp(
                world, image, floorY, house.Style,
                doors: front is { } side ? Doorway(house.Style, image, side, context.Symmetry.Reflects(k)) : null,
                reflected: context.Symmetry.Reflects(k));
            stamps.Add(new PropStamp(new StampId(PropKinds.House, house.Id, k), Written(world, extent, before)));

            foreach (var (x, z) in HeldCells(image, house.Style))
                claims.Claim(x, z, ClaimKind.Structure, house.Id);

            // The claim is made here, after the stamp and inside the same loop, so it cannot outlive a drop:
            // every early return above leaves this list empty and the caller claims nothing. The cells are the
            // stamped extent rather than the wall rectangle — a roof's overhang and verge reach past the walls
            // and are as much the building as they are — and they come from HouseStamper's own function, so
            // the claim and the stamp read one derivation instead of two that agree today.
            raised.Add(new PlacementClaim(new StampId("house", house.Id, k), ProvenancePass.Structure,
                                          ClaimedCells(image, house.Style)));
        }

        // What the seat cost the ground, reported once for the orbit at the image that dug deepest, and only
        // past the depth a house settles into a slope by.
        if (deepest is { } carve && carve.Deepest > DressingRules.SettleDepth)
            declined.Add(new Finding(DressingRules.SiteDug,
                $"building '{house.Id}' digs its site {Wording.Count(carve.Deepest, "block", "blocks")} deep at "
                + $"({carve.At.X}, {carve.At.Z}), more than {DressingRules.SettleDepth} blocks, with its floor "
                + $"at y{carve.FloorY}, {Wording.Count(carve.Columns, "column", "columns")} carved and "
                + $"{Wording.Count(carve.Blocks, "block", "blocks")} of ground removed",
                Severity.Complaint, Subjects: [house.Id]));
        return raised;
    }

    /// <summary>Every block of the columns <paramref name="extent"/> names, bottom to top.</summary>
    private static (int Id, int Data)[] Columns(VoxelWorld world, IReadOnlyList<(int X, int Z)> extent)
    {
        var blocks = new (int Id, int Data)[extent.Count * VoxelWorld.MaxHeight];
        for (var at = 0; at < extent.Count; at++)
            for (var y = 0; y < VoxelWorld.MaxHeight; y++)
                blocks[at * VoxelWorld.MaxHeight + y] = world.GetBlock(extent[at].X, y, extent[at].Z);
        return blocks;
    }

    /// <summary>The blocks a stamp set in <paramref name="extent"/>: every one that is not air and differs from what
    /// the columns held <paramref name="before"/> it.</summary>
    private static List<LaidBlock> Written(VoxelWorld world, IReadOnlyList<(int X, int Z)> extent, (int Id, int Data)[] before)
    {
        var written = new List<LaidBlock>();
        for (var at = 0; at < extent.Count; at++)
            for (var y = 0; y < VoxelWorld.MaxHeight; y++)
            {
                var (x, z) = extent[at];
                var block = world.GetBlock(x, y, z);
                if (block.Id != Blocks.Air && block != before[at * VoxelWorld.MaxHeight + y])
                    written.Add(new LaidBlock(x, y, z, block.Id, block.Data));
            }
        return written;
    }

    /// <summary>What a building image takes up, for the passage rule: its stamped extent and the run of its
    /// walls, both read off the same <see cref="ClaimedCells"/> derivation the claim and the route crossing
    /// use.</summary>
    private static Footing Footing(BuildingPlan image, HouseStyle style)
    {
        var stamped = ClaimedCells(image, style);
        return new(stamped.Min(cell => cell.X), stamped.Min(cell => cell.Z),
                   stamped.Max(cell => cell.X), stamped.Max(cell => cell.Z),
                   image.Wings.Min(wing => wing.MinX), image.Wings.Min(wing => wing.MinZ),
                   image.Wings.Max(wing => wing.MaxX), image.Wings.Max(wing => wing.MaxZ));
    }

    /// <summary>Every column one raised image of a building covers: each wing's own rectangle grown by what
    /// the style's roof reaches past its walls, unioned. The union of the wings rather than one box round the
    /// whole plan, because an L or a T has ground in its notch no eave reaches and claiming it would merge two
    /// buildings with clear ground between them into one structure.</summary>
    private static IReadOnlyList<(int X, int Z)> ClaimedCells(BuildingPlan image, HouseStyle style) =>
        [.. image.Wings
            .SelectMany(wing => HouseStamper.StampedCells((wing.MinX, wing.MinZ, wing.MaxX, wing.MaxZ), style))
            .Distinct()];

    /// <summary>The ground a raised building <b>holds</b>: what its stamp writes
    /// (<see cref="ClaimedCells"/>), grown <see cref="DressingRules.StructureClearance"/> blocks outward.
    ///
    /// <para>Every other placement already reserves ground around itself — a goal keeps props off its
    /// standoff, a door keeps its approach open, a tree stands off the road — and a building reserved
    /// nothing, so a verge overhung ground the pass believed free and the next prop seated under it. What is
    /// <em>tested</em> against the claims is the stamped extent rather than this, which is what makes the ring
    /// one block of clearance between two buildings and not two.</para></summary>
    private static IReadOnlyList<(int X, int Z)> HeldCells(BuildingPlan image, HouseStyle style)
    {
        var reach = RulePolicy.Minimal ? 0 : Math.Max(0, DressingRules.StructureClearance);
        return [.. ClaimedCells(image, style)
            .SelectMany(cell => Around(cell.X, cell.Z, reach))
            .Distinct()];

        static IEnumerable<(int X, int Z)> Around(int x, int z, int reach)
        {
            for (var dx = -reach; dx <= reach; dx++)
                for (var dz = -reach; dz <= reach; dz++)
                    yield return (x + dx, z + dz);
        }
    }

    /// <summary>The <paramref name="image"/>-th image of a plan: every wing's own two corners turned round the
    /// orbit and rebuilt as a <see cref="Wing"/>, so a quarter turn swaps each wing's width and depth exactly as
    /// a single-rectangle building's always did — the shape is turned one wing at a time, not merely relocated.
    /// Public so <c>DressingScope</c> reads the same turned plan a build actually stamps rather than re-deriving
    /// it from the corners a second way.
    ///
    /// <para><b>Everything the wing states about itself is carried, and its ridge is turned with it.</b> A wing
    /// keeps its storeys, its roof form, its pitch, its slab and its choice to project, because those are the
    /// building rather than its placement. The ridge axis is the one of them that a quarter turn <em>changes</em>
    /// — a ridge along x comes out along z — and dropping it is what would turn a T into two ranges side by
    /// side, since it is the crossing of two ridges that makes a junction at all.</para></summary>
    public static BuildingPlan TurnedFootprint(BuildingPlan plan, DressingSymmetry symmetry, int image)
    {
        var wings = new List<Wing>(plan.Wings.Count);
        foreach (var wing in plan.Wings)
        {
            // A wing's rectangle is cells, so it takes the cell transform: reflecting its corners as
            // positions and flooring puts the image one block off the ground it is mirrored against.
            var (minX, minZ, maxX, maxZ) =
                symmetry.ImageCellRect(wing.MinX, wing.MinZ, wing.MaxX, wing.MaxZ, image);
            wings.Add(wing with
            {
                MinX = minX, MinZ = minZ, MaxX = maxX, MaxZ = maxZ,
                Spec = wing.Spec with { Ridge = TurnedRidge(wing.Ridge, symmetry, image) },
            });
        }
        return new BuildingPlan(wings);
    }

    /// <summary>A stated ridge axis under the same turn its wing takes, or null where the wing left it to its
    /// own proportions — which turn with it and so need no correction.</summary>
    private static RidgeAxis? TurnedRidge(RidgeAxis? ridge, DressingSymmetry symmetry, int image)
    {
        if (ridge is not { } axis) return null;
        var along = symmetry.TurnEdge(axis == RidgeAxis.AlongX ? RoomEdge.PosX : RoomEdge.PosZ, image);
        return along is RoomEdge.PosX or RoomEdge.NegX ? RidgeAxis.AlongX : RidgeAxis.AlongZ;
    }

    /// <summary>The first of <paramref name="cells"/> already claimed by something else, or null where
    /// nothing collides — the building half of MG7's overlap rule, tested over the whole extent a building
    /// stamps rather than a resting subset, because a building has no other level: the floor it stamps covers
    /// every column of it. The <em>stamped</em> extent and not the ground it holds
    /// (<see cref="HeldCells"/>): the ring is what makes the clearance, and testing it too would spend the
    /// ring twice and hold two buildings two blocks apart.</summary>
    private static (int X, int Z)? FirstOverlap(IEnumerable<(int X, int Z)> cells, GroundClaims.LayerClaims claims)
    {
        foreach (var (x, z) in cells)
            if (claims.HoldsOtherThan(x, z, ClaimKind.Paving)) return (x, z);
        return null;
    }

    // The first cell of a building's footprint standing in a door's approach, or null where it stands clear.
    private static (int X, int Z)? FirstInApproach(BuildingPlan plan, DressingContext context)
    {
        foreach (var (x, z) in plan.Cells())
            if (context.KeptClearAt(x, z) == KeepOut.Approach) return (x, z);
        return null;
    }

    /// <summary>The first cell of a footprint the predicate turns away, or null where it takes all of them.
    /// Reported once for the whole building, like every other whole-prop cause: an author redrawing it does
    /// not need each cell named.</summary>
    private static (int X, int Z)? FirstIn(BuildingPlan plan, Func<int, int, bool> allows)
    {
        foreach (var (x, z) in plan.Cells())
            if (!allows(x, z)) return (x, z);
        return null;
    }

    /// <summary>The course a building's floor sits at — one below the lowest ground its plan covers — or no
    /// floor and the first column of that plan with no ground under it.
    ///
    /// <para><b>Every cell, not any cell.</b> A building seats on its lowest column, so asking whether
    /// <em>any</em> cell has ground would seat a plan with one cell on land and ten over void on that one and
    /// hang off the rest. Nothing else covers it: the passage walk reads the bands <em>outside</em> the
    /// footprint and the excavation skips a missing column rather than refusing it. Half a building on solid
    /// ground is worse than none, so the quantifier is what a refusal is made of and the column it stopped at
    /// is what the refusal names.</para></summary>
    private static (int? Floor, (int X, int Z)? Bare, int Rise) Ground(DressingContext context, IReadOnlyDictionary<(int X, int Z), int> ground, BuildingPlan plan)
    {
        var (lowest, highest, bare) = SiteLevel.Read(ground, plan.Cells());
        if (bare is not null) return (null, bare, 0);
        return lowest == int.MaxValue || lowest < 2
            ? (null, null, 0)
            : (lowest - 1, null, highest - lowest);
    }

    /// <summary>Carve the terrain standing above a building's floor out of its footprint, before the stamp.
    /// A building seats on the lowest column of its plan, so on a hillside or a Hill the higher ground
    /// runs straight through where its rooms will be — and the stamper deliberately never cuts terrain (air
    /// out of a material is a gap left open, not a hole punched), so without this the hill stands inside
    /// the house. The building wins the ground it was drawn on (the author's ruling, the same rule that keeps
    /// a tree from rooting in one): every footprint column is cleared from the floor's own course up to its
    /// old surface, so the house sinks into the slope with its interior intact. Only the wall plan is carved —
    /// the ground under the eaves is outside the building — and a column whose surface carries a stamp is left
    /// whole, the rule every pass keeps. Returns what it removed, which <see cref="DressingRules.SiteDug"/>
    /// reports.</summary>
    private static Excavation Excavate(VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> ground, BuildingPlan plan, int floorY)
    {
        int columns = 0, blocks = 0, deepest = 0;
        (int X, int Z) at = default;
        foreach (var (x, z) in plan.Cells())
        {
            if (!ground.TryGetValue((x, z), out var top)) continue;
            if (DressingPalette.IsStamp(world.GetBlock(x, top - 1, z).Id)) continue;
            var removed = 0;
            for (var y = floorY + 1; y < top; y++)
            {
                if (y is < 1 or >= VoxelWorld.MaxHeight) continue;
                if (world.GetBlock(x, y, z).Id != Blocks.Air) removed++;
                world.SetBlock(x, y, z, Blocks.Air);
            }
            if (removed == 0) continue;
            columns++;
            blocks += removed;
            if (removed > deepest) (deepest, at) = (removed, (x, z));
        }
        return new Excavation(floorY, columns, blocks, deepest, at);
    }

    /// <summary>What <see cref="Excavate"/> took out of one image's footprint: the floor it cut down to, how
    /// many columns it carved, how many blocks of ground went, and the deepest carve and its column.</summary>
    private readonly record struct Excavation(int FloorY, int Columns, int Blocks, int Deepest, (int X, int Z) At);

    /// <summary>The one doorway a chosen wall asks for: fitted to the run of wall the plan actually has facing
    /// that way by the stamper's own <see cref="HouseStamper.Fit"/>, centred on the plan's side and clear of
    /// both corner posts, with a spare block taken from the hand a <paramref name="reflected"/> image swaps.
    /// Stated as a door rather than left to the stamper because the stamper picks the <em>side</em> as well,
    /// and here the side is the author's. Reads the plan's own <see cref="WallSegment"/> rather than a width
    /// and a depth, since on a plan of more than one wing the chosen wall is not the whole of that side.</summary>
    private static IReadOnlyList<RoomDoor> Doorway(HouseStyle style, BuildingPlan plan, RoomEdge front, bool reflected)
    {
        var centreTwice = front.AlongX() ? plan.MinX + plan.MaxX : plan.MinZ + plan.MaxZ;
        if (plan.WallFacing(front, centreTwice / 2) is not { } wall) return [];
        return HouseStamper.Fit(wall, style.Doorway.CutWidth, centreTwice, reflected) is { } fitted
            ? [new RoomDoor(front, fitted.Lo, fitted.Width)]
            : [];
    }

    private static Placed PlaceBoulder(
        VoxelWorld world, DressingContext context, BoulderProp boulder, GroundClaims.LayerClaims claims,
        List<Finding> declined)
    {
        // DR-STEEP — read at the placement rather than at every image of its orbit: the orbit is the same
        // ground turned, and the cell an author moves is the one they wrote.
        var ground = context.GroundFor(boulder);
        var named = boulder.Id.Length > 0 ? boulder.Id : $"boulder@{boulder.X},{boulder.Z}";
        var degrees = SurfaceGradient.Degrees(ground, boulder.X, boulder.Z);
        if (degrees > Boulder.SteepestLie)
        {
            if (TurnsAway(Declined(DressingRules.BoulderOnAFace, named, "boulder",
                    $"stands at ({boulder.X}, {boulder.Z}) on ground inclined {degrees} degrees, more than the "
                    + $"{Boulder.SteepestLie} degrees a boulder lies on"), declined, out var decline))
            {
                declined.Add(decline!);
                return Placed.None;
            }
        }
        else if (context.Incline(boulder, boulder.X, boulder.Z) is { } incline && incline.Degrees >= incline.Cliff)
        {
            declined.Add(new Finding(DressingRules.BoulderOnAFace,
                $"boulder '{named}' stands at ({boulder.X}, {boulder.Z}) on ground inclined "
                + $"{incline.Degrees} degrees, at least the {incline.Cliff} degrees its palette paints as a face",
                Severity.Complaint, Field: "dressing.props", Subjects: [named]));
        }

        // A rock is the one prop that stands in water: it seats on the bed and writes through what floods it,
        // while the fluid keeps its cells against everything else.
        var body = BoulderShapes.Body(boulder.Style.Form, boulder.Style.Reach, boulder.Seed,
            SurfaceGradient.Rise(ground, boulder.X, boulder.Z));
        var cells = Laid(world, ground, boulder, BoulderCells(body, boulder));
        return Fan(world, context, ground, (boulder.X, boulder.Z), cells, claims, boulder.RouteStandoff, boulder.Id, "boulder", declined, wades: true,
            edgeOnRoutes: boulder.RestsItsEdgeOnRoutes, whole: true);
    }

    /// <summary>A laid boulder's cells raised or lowered together so the anchor's own course is where
    /// <c>y = 0</c> lands: <see cref="Fan"/> seats a prop on the lowest column under its lowest cells, and a body
    /// laid on a slope rests lowest on its downhill side, where the ground is lower by the slope.</summary>
    private static List<PropCell> Laid(VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> ground,
                                         BoulderProp boulder, List<PropCell> cells)
    {
        if (cells.Count == 0 || !ground.TryGetValue((boulder.X, boulder.Z), out var anchorTop)) return cells;
        var restsAt = cells.Min(cell => cell.Y);
        var seat = int.MaxValue;
        foreach (var cell in cells)
        {
            var column = (X: boulder.X + cell.X, Z: boulder.Z + cell.Z);
            if (cell.Y == restsAt && ground.TryGetValue(column, out var top))
                seat = Math.Min(seat, BedUnder(world, column.X, top, column.Z));
        }
        if (seat == int.MaxValue) return cells;
        var shift = BedUnder(world, boulder.X, anchorTop, boulder.Z) - seat;
        return shift == 0 ? cells : [.. cells.Select(cell => cell with { Y = cell.Y + shift })];
    }

    /// <summary>A boulder as offsets from its own anchor, before it knows where on the map it goes. The rock's
    /// material and its mossy finish are both decided here, in the boulder's own frame, so a patterned or
    /// weathered rock stays the same rock at every image of its orbit — resolving either against map
    /// coordinates would give two teams the same shape in different colours.</summary>
    private static List<PropCell> BoulderCells(List<(int X, int Y, int Z, bool Buried)> body, BoulderProp boulder)
    {
        var solid = body.Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        var cells = new List<PropCell>(body.Count);
        foreach (var (x, y, z, buried) in body)
        {
            var lit = !buried && !solid.Contains((x, y + 1, z));
            var mossy = boulder.Style.Mossy && lit && PatternNoise.Unit(x, z, boulder.Seed + 3) < MossShare;
            // Depth is measured down from the rock's own crust, not the map's surface, so a layer stack reads
            // as a weathered skin over a core rather than as the terrain bands it would name anywhere else.
            var depth = 0;
            while (solid.Contains((x, y + depth + 1, z))) depth++;
            var (id, data) = mossy
                ? (MossyCobblestone, 0)
                : boulder.Style.Rock.Resolve(new BucketContext(x, y, z, TerrainBucket.Surface, depth));
            // A buried cell may replace ground; one above the ground must find air.
            cells.Add(new PropCell(x, y, z, id, data, buried));
        }
        return cells;
    }

    // ── chests ──────────────────────────────────────────────────────────────────
    /// <summary>Set a chest at every image of its orbit, each fronting its own turn of the stated facing and
    /// holding the stated items. On the ground it is a prop like any other, seated through <see cref="Fan"/>
    /// under every rule a placed prop keeps; at a stated course it stands exactly there, on whatever is under
    /// it — the way a chest is put on a thing — and is declined whole where any image's cell is taken
    /// or has nothing under it.</summary>
    private static Placed PlaceChest(
        VoxelWorld world, DressingContext context, ChestProp chest, GroundClaims.LayerClaims claims, List<Finding> declined)
    {
        List<PropCell> block = [new(0, 0, 0, Blocks.Chest, BlockGeometry.Fronting(chest.Facing), Buried: false)];

        if (chest.Y is not { } stated)
        {
            var ground = context.GroundFor(chest);
            var fanned = Fan(world, context, ground, (chest.X, chest.Z), block, claims, chest.RouteStandoff,
                chest.Id, PropKinds.Chest, declined);
            if (fanned.Count == 0) return fanned;
            for (var image = 0; image < context.Symmetry.Order; image++)
            {
                var (x, z) = context.Symmetry.ImageCell(chest.X, chest.Z, image);
                if (ground.TryGetValue((x, z), out var top) && world.GetBlock(x, top, z).Id == Blocks.Chest)
                    ChestBuilder.Place(world, x, top, z, world.GetBlock(x, top, z).Data, ChestBuilder.Contents(chest.Items));
            }
            return fanned;
        }

        var sites = Images(context, (chest.X, chest.Z), block).ToList();
        foreach (var ((x, z), _) in sites)
        {
            if (world.GetBlock(x, stated, z).Id != Blocks.Air)
            {
                declined.Add(new Finding(DressingRules.GroundTaken,
                    $"chest '{chest.Id}' is stated at ({x}, {stated}, {z}), where {world.GetBlock(x, stated, z).Id} "
                    + "already stands",
                    Severity.Decline, Subjects: [chest.Id]));
                return Placed.None;
            }
            if (world.GetBlock(x, stated - 1, z).Id == Blocks.Air)
            {
                declined.Add(new Finding(DressingRules.NoGround,
                    $"chest '{chest.Id}' is stated at ({x}, {stated}, {z}) with nothing under it",
                    Severity.Decline, Subjects: [chest.Id]));
                return Placed.None;
            }
        }

        var covered = new List<List<(int X, int Z)>>();
        foreach (var ((x, z), turned) in sites)
        {
            ChestBuilder.Place(world, x, stated, z, turned[0].Data, ChestBuilder.Contents(chest.Items));
            claims.Claim(x, z, ClaimKind.Scatter, chest.Id);
            covered.Add([(x, z)]);
        }
        return new Placed(sites.Count, covered);
    }

    // ── clouds ──────────────────────────────────────────────────────────────────
    /// <summary>Float a cloud at every image of its orbit, its base at the stated course. It rests on nothing,
    /// so no ground claim, keep-out or road is asked about; what is asked is whether any of its blocks, at any
    /// image, would land on something already standing — ground, a building, a tree, another cloud — and if so
    /// the whole cloud is turned away (<see cref="DressingRules.PropCut"/>). Where that rule is not enforced the
    /// cloud fills only the air. A block over the top of the world is left out.</summary>
    private static Placed PlaceCloud(VoxelWorld world, DressingContext context, CloudProp cloud, List<Finding> declined)
    {
        var lobes = CloudShapes.Of(cloud.Form, cloud.Reach, cloud.Seed);
        var images = Images(context, (cloud.X, cloud.Z), CloudCells(lobes, cloud.Seed)).ToList();
        var own = new HashSet<(int X, int Y, int Z)>();
        foreach (var (anchor, turned) in images)
            foreach (var cell in turned)
                own.Add((anchor.X + cell.X, cloud.Y + cell.Y, anchor.Z + cell.Z));
        foreach (var (x, y, z) in own.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ThenBy(cell => cell.Z))
        {
            if (y >= VoxelWorld.MaxHeight || world.GetBlock(x, y, z).Id == Blocks.Air) continue;
            if (TurnsAway(Declined(DressingRules.PropCut, cloud.Id, PropKinds.Cloud,
                    $"has a block at ({x}, {y}, {z}), inside {world.GetBlock(x, y, z).Id} already standing"),
                    declined, out var decline))
            {
                declined.Add(decline!);
                return Placed.None;
            }
            break;
        }

        var covered = new List<List<(int X, int Z)>>(images.Count);
        var aloft = new List<Dictionary<(int X, int Z), (int Floor, int TopCourse)>>(images.Count);
        var written = new HashSet<(int X, int Y, int Z)>();
        foreach (var (anchor, turned) in images)
        {
            var spans = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
            foreach (var cell in turned)
            {
                var (x, y, z) = (anchor.X + cell.X, cloud.Y + cell.Y, anchor.Z + cell.Z);
                if (y >= VoxelWorld.MaxHeight) continue;
                if (world.GetBlock(x, y, z).Id != Blocks.Air && !written.Contains((x, y, z))) continue;
                world.SetBlock(x, y, z, cell.Id, cell.Data);
                written.Add((x, y, z));
                spans[(x, z)] = spans.TryGetValue((x, z), out var held)
                    ? (Math.Min(held.Floor, y), Math.Max(held.TopCourse, y))
                    : (y, y);
            }
            covered.Add([.. spans.Keys]);
            aloft.Add(spans);
        }
        return new Placed(images.Count, covered, Aloft: aloft);
    }

    /// <summary>The share of a lobe's own unit past which a cloud block is its rim.</summary>
    private const double CloudRim = 0.72;

    /// <summary>How much of the rim above the base course is left open, so the edge reads ragged.</summary>
    private const double CloudRagged = 0.35;

    /// <summary>A cloud as blocks about its own anchor, base at <c>y = 0</c>. A block with no cloud block under
    /// it is the underside, in light grey stained glass; above that, a block past <see cref="CloudRim"/> of
    /// every lobe it sits in is the rim, in plain glass, a hashed share of it left open above the base course;
    /// every other block is the heart, in white stained glass.</summary>
    private static List<PropCell> CloudCells(IReadOnlyList<BlobLobe> lobes, uint seed)
    {
        var (min, max) = Blob.Bounds(lobes);
        var depth = new Dictionary<(int X, int Y, int Z), double>();
        for (var y = 0; y <= (int)Math.Ceiling(max.Y); y++)
        for (var z = (int)Math.Floor(min.Z); z <= (int)Math.Ceiling(max.Z); z++)
        for (var x = (int)Math.Floor(min.X); x <= (int)Math.Ceiling(max.X); x++)
        {
            var point = new Vec3(x, y, z);
            var quadric = lobes.Min(lobe => Blob.Quadric(lobe, point));
            if (quadric > 1) continue;
            if (y > 0 && quadric > CloudRim && PatternNoise.Unit(x, y, z, seed) < CloudRagged) continue;
            depth[(x, y, z)] = quadric;
        }

        var cells = new List<PropCell>(depth.Count);
        foreach (var ((x, y, z), quadric) in depth)
        {
            var (id, data) = !depth.ContainsKey((x, y - 1, z)) ? (Blocks.StainedGlass, LightGreyGlass)
                : quadric > CloudRim ? (Blocks.Glass, 0)
                : (Blocks.StainedGlass, WhiteGlass);
            cells.Add(new PropCell(x, y, z, id, data, Buried: false));
        }
        return cells;
    }

    private const int WhiteGlass = 0, LightGreyGlass = 8;

    // ── trees (DR-TR) ───────────────────────────────────────────────────────────
    private static Placed PlaceTree(
        VoxelWorld world, DressingContext context, TreeProp tree, GroundClaims.LayerClaims claims, TreeClaims trees,
        List<Finding> declined)
    {
        var ground = context.GroundFor(tree);
        var placed = Fan(world, context, ground, (tree.X, tree.Z), TurnedBy(TreeCells(tree), tree.Turn), claims, tree.RouteStandoff, tree.Id, "tree", declined,
                         apart: trees);

        // DR-ROOT — a trunk out of stone, gravel or clay, asked of a tree that landed: one the pass turned
        // away is not standing anywhere and has nothing to be rooted in. The block is the one under the
        // trunk's own standing level, which the trunk written over it does not change, and it is read at the
        // placement rather than at every image of its orbit — the orbit is the same ground turned, and the
        // cell an author moves is the one they wrote.
        if (placed.Count > 0 && ground.TryGetValue((tree.X, tree.Z), out var standing) && standing > 0)
        {
            var (id, data) = world.GetBlock(tree.X, standing - 1, tree.Z);
            if (!DressingPalette.RootsInto(id))
            {
                var named = tree.Id.Length > 0 ? tree.Id : $"tree@{tree.X},{tree.Z}";
                declined.Add(new Finding(DressingRules.TreeOnBareGround,
                    $"tree '{named}' stands at ({tree.X}, {tree.Z}) on {BlockPalette.Name(id, data)}, "
                    + "which is not soil", Severity.Complaint, Field: "dressing.props", Subjects: [named]));
            }
        }

        return placed;
    }

    /// <summary>How far this tree's crown actually reaches from its own trunk — the farthest a leaf cell of
    /// <see cref="TemplateTree"/> or <see cref="CopiedTree"/> stands from the anchor, horizontally. This is the
    /// same deterministic build the stamp writes with (species, seed, form), read for its geometry rather
    /// than its blocks, so a caller wanting the crown's true reach without a world to measure it — the
    /// point-and-radius foliage render — gets the honest figure
    /// rather than a species-nominal guess, at the cost of nothing more than the same generation the stamp was
    /// always going to run.</summary>
    public static double CanopyRadius(TreeProp tree)
    {
        var (_, leaves) = tree.Style.Form == TreeForm.Copied ? CopiedTree(tree) : TemplateTree(tree);
        var farthest = 0.0;
        foreach (var (x, _, z) in leaves)
        {
            var reach = Math.Sqrt((double)x * x + (double)z * z);
            if (reach > farthest) farthest = reach;
        }
        return farthest;
    }

    /// <summary>A tree as offsets from the block it stands on. A copied tree carries its own blocks and is
    /// written straight out; a template produces the cells that are wood and the cells that are leaf, and this
    /// turns those into blocks in its species' timber. Wood wins where they overlap, so a trunk is never hollowed by its own foliage, and every leaf carries the no-decay bit — a
    /// built map has no growing tree behind its crown, and without the flag the whole thing disappears shortly
    /// after the map loads.</summary>
    private static List<PropCell> TreeCells(TreeProp tree)
    {
        if (tree.Style.Form == TreeForm.Copied) return Stamped(tree.Style.BodyCells);
        var (wood, leaves) = TemplateTree(tree);
        var timber = tree.Style.Timber;
        var leafData = timber.LeafData | DressingPalette.LeafNoDecay;
        var logData = timber.LogData | DressingPalette.LogAllBark;

        var cells = new List<PropCell>(wood.Count + leaves.Count);
        foreach (var (x, y, z) in wood) cells.Add(new PropCell(x, y, z, timber.LogId, logData, Buried: false));
        foreach (var (x, y, z) in leaves)
        {
            if (wood.Contains((x, y, z))) continue;
            cells.Add(new PropCell(x, y, z, timber.LeafId, leafData, Buried: false));
        }
        return cells;
    }

    /// <summary>The vanilla tree: its species' proportions scaled to the prop's height.</summary>
    private static (HashSet<(int X, int Y, int Z)> Wood, IReadOnlyList<(int X, int Y, int Z)> Leaves) TemplateTree(TreeProp tree)
    {
        var built = TreeTemplate.Build(DressingPalette.SpeciesNamed(tree.Style.Species).ShapeAt(tree.Style.Reach), tree.Seed);
        return ([.. built.Wood], built.Leaves);
    }

    /// <summary>The copied tree, block for block. Wood is every log; leaves are every leaf block; what the
    /// author built out of anything else — a slab branch, a wool bough — is neither and is carried by
    /// <see cref="Stamped"/> alone, which is why the crown's reach is measured on the leaves.</summary>
    private static (HashSet<(int X, int Y, int Z)> Wood, IReadOnlyList<(int X, int Y, int Z)> Leaves) CopiedTree(TreeProp tree)
    {
        var wood = new HashSet<(int X, int Y, int Z)>();
        var leaves = new List<(int X, int Y, int Z)>();
        foreach (var (x, y, z, id, _) in tree.Style.BodyCells)
        {
            if (id is Blocks.Log or Blocks.Log2) wood.Add((x, y, z));
            else if (id is Blocks.Leaves or Blocks.Leaves2) leaves.Add((x, y, z));
        }
        return (wood, leaves);
    }

    /// <summary>A body's blocks as the stamp writes them — a copied tree's or a schematic's: every block the
    /// author placed, at its own offset. A leaf takes the no-decay bit and loses the game's check bit, so a
    /// crown stands however the source world happened to save it; every other block is written with the data it
    /// was cut with, and the orbit turns a log's axis and a stair's facing with the body
    /// (<see cref="BlockGeometry.Turned"/>).</summary>
    /// <summary>A body turned clockwise about its anchor by <paramref name="degrees"/>, as the canvas draws it, each
    /// block with a direction turned with it. The prop's own turn, applied before an orbit image's.</summary>
    private static List<PropCell> TurnedBy(List<PropCell> cells, int degrees)
    {
        var quarters = (degrees / 90 % 4 + 4) % 4;
        if (quarters == 0) return cells;
        (int X, int Z) Turn(int dx, int dz)
        {
            for (var quarter = 0; quarter < quarters; quarter++) (dx, dz) = (-dz, dx);
            return (dx, dz);
        }
        return [.. cells.Select(cell =>
        {
            var (x, z) = Turn(cell.X, cell.Z);
            return cell with { X = x, Z = z, Data = BlockGeometry.Turned(cell.Id, cell.Data, Turn) };
        })];
    }

    private static List<PropCell> Stamped(IEnumerable<(int X, int Y, int Z, int Id, int Data)> body)
    {
        var cells = new List<PropCell>();
        foreach (var (x, y, z, id, data) in body)
        {
            if (id == Blocks.Air) continue;
            var written = id is Blocks.Leaves or Blocks.Leaves2
                ? (data & 3) | DressingPalette.LeafNoDecay
                : data;
            cells.Add(new PropCell(x, y, z, id, written, Buried: false));
        }
        return cells;
    }

    // ── the shared prop pipeline ────────────────────────────────────────────────
    /// <summary>One block of a prop, in the prop's own frame: an offset from its anchor, the block it places,
    /// and whether it sits below the surface. <see cref="Buried"/> cells may replace ground — that is what
    /// makes a boulder emerge from the earth rather than rest on it — while the rest must find air.</summary>
    private readonly record struct PropCell(int X, int Y, int Z, int Id, int Data, bool Buried);

    /// <summary>One block of one orbit image of a prop that did not land, and what stood there.</summary>
    private readonly record struct Clip(int Image, int X, int Y, int Z, int Wanted, int Stood);

    private const int MossyCobblestone = 48;

    /// <summary>How much of a mossy boulder's sky-lit faces the moss takes. Mossy cobblestone reads as a rock only
    /// as rare specks beside the stone it grows on; more than that and its veins are all the boulder is.</summary>
    private const double MossShare = 0.1;

    /// <summary>Stamp a prop at every image of its orbit, each turned by that image's own transform, and return
    /// how many landed. <b>Decided once for the whole orbit</b>, not once per image: every image has to seat
    /// before any of them is written, so the prop stands at all of them or none. A rock whose mirror lands a
    /// block nearer a protected column, or on ground the relief left slightly steeper, does not get to stand on
    /// one side of a mirrored board and vanish from the other — the difference a player would actually notice
    /// is not "the edges are a little thinner", it is "the two halves disagree". A prop that
    /// <paramref name="wades"/> writes through water as it does through air, and takes the cells it stands on
    /// from the fluid that held them. A prop held <paramref name="apart"/> is a tree: it passes over the ground
    /// another tree claims, is refused where a block of any image would be on or beside another tree's block by a
    /// face (<see cref="DressingRules.TreesTouch"/>), and answers the blocks each image landed. A prop placed
    /// <paramref name="whole"/> answers every block each image's stamp sets, landed or not, and is held to it by the
    /// World check of <see cref="DressingRules.PropCut"/> rather than by the clip's allowance here.</summary>
    private static Placed Fan(VoxelWorld world, DressingContext context, IReadOnlyDictionary<(int X, int Z), int> ground, (int X, int Z) site,
        List<PropCell> prop, GroundClaims.LayerClaims claims, int routeStandoff, string id, string kind, List<Finding> declined,
        bool wades = false, bool edgeOnRoutes = false, TreeClaims? apart = null, bool whole = false)
    {
        if (prop.Count == 0) return Placed.None;

        var images = new List<((int X, int Z) Anchor, List<PropCell> Turned, int BaseY)>(context.Symmetry.Order);
        foreach (var (anchor, turned) in Images(context, site, prop))
        {
            // Decided once for the whole orbit, so the report is too: whichever image seats first refuses the
            // whole prop, and that is the one image and cell named — a second orbit image failing the same
            // way is not a second entry.
            if (!Seats(world, context, ground, anchor, turned, claims, routeStandoff, id, kind, wades, edgeOnRoutes,
                       apart is not null, declined, out var baseY, out var decline))
            {
                declined.Add(decline!);
                return Placed.None;
            }
            images.Add((anchor, turned, baseY));
        }

        if (apart is not null && Touches(world, apart, images, id, kind, declined, out var touching))
        {
            declined.Add(touching!);
            return Placed.None;
        }

        var covered = new List<List<(int X, int Z)>>();
        var blocks = new List<List<(int X, int Y, int Z)>>();
        var stamped = new List<List<LaidBlock>>();
        var claimKind = apart is null ? ClaimKind.Scatter : ClaimKind.Tree;
        var worst = (Severed: 0, Blocked: 0, Landed: 0, Wanted: 0, At: default((int X, int Y, int Z)?));
        var clipped = new List<Clip>();
        for (var image = 0; image < images.Count; image++)
        {
            var (anchor, turned, baseY) = images[image];
            var cells = new HashSet<(int X, int Z)>();
            var wanted = new HashSet<(int X, int Y, int Z)>(turned.Count);
            var landed = new HashSet<(int X, int Y, int Z)>(turned.Count);
            var stamp = new List<LaidBlock>(whole ? turned.Count : 0);
            (int X, int Y, int Z)? stoppedAt = null;
            foreach (var cell in turned)
            {
                var (wx, wy, wz) = (anchor.X + cell.X, baseY + cell.Y, anchor.Z + cell.Z);
                if (wy is < 1 or >= VoxelWorld.MaxHeight) continue;
                wanted.Add((wx, wy, wz));
                if (whole) stamp.Add(new LaidBlock(wx, wy, wz, cell.Id, cell.Data));
                var there = world.GetBlock(wx, wy, wz).Id;
                // A buried cell takes the ground's own blocks and never a block something built set.
                if (there != Blocks.Air && !(wades && IsWater(there))
                    && (!cell.Buried || context.Held?.Invoke(wx, wy, wz) == true))
                {
                    stoppedAt ??= (wx, wy, wz);
                    if (!whole) clipped.Add(new Clip(image, wx, wy, wz, cell.Id, there));
                    continue;
                }
                world.SetBlock(wx, wy, wz, cell.Id, cell.Data);
                if (wades) claims.ClaimThroughFluid(wx, wz, claimKind, id);
                else claims.Claim(wx, wz, claimKind, id);
                cells.Add((wx, wz));        // a column, once, however many of the prop's blocks stand in it
                landed.Add((wx, wy, wz));
            }
            covered.Add([.. cells]);
            blocks.Add([.. landed]);
            stamped.Add(stamp);

            var (blocked, severed) = Cost(world, wanted, landed);
            // Worst by what came away first, then by how much never landed: the two arms below read the same
            // image, and an orbit's images clip alike, so this only decides which one the finding names.
            if (severed > worst.Severed || (severed == worst.Severed && blocked > worst.Blocked))
                worst = (severed, blocked, landed.Count, wanted.Count, stoppedAt);
        }

        var buried = worst.Wanted > 0 && worst.Blocked >= worst.Wanted * DressingRules.ClipBlockedShare;
        if (!whole && (worst.Severed >= DressingRules.ClipSevered || buried))
        {
            var broken = new List<string>();
            if (worst.Severed >= DressingRules.ClipSevered)
                broken.Add($"{Wording.Count(worst.Severed, "block", "blocks")} cut off from its feet, "
                           + $"at least {DressingRules.ClipSevered}");
            if (buried)
                broken.Add($"{worst.Blocked} of its {worst.Wanted} blocks inside something already standing, "
                           + $"at least {(int)Math.Round(DressingRules.ClipBlockedShare * 100)} percent");
            declined.Add(new Finding(DressingRules.PropCut,
                $"{kind} '{id}' has {string.Join(" and ", broken)}"
                + (worst.At is { } at ? $", first stopped at ({at.X}, {at.Y}, {at.Z})" : "")
                + $", with {Wording.Count(worst.Landed, "block", "blocks")} in the world",
                Severity.Complaint, Subjects: [id]));
        }

        return new Placed(images.Count, covered, apart is null ? null : blocks, Stamps: whole ? stamped : null,
                          Clipped: clipped.Count > 0 ? clipped : null);
    }

    /// <summary>Whether a tree seated at every image of its orbit would put a block on or beside, by a face, a
    /// block of a standing tree or of another image of its own orbit — and the finding naming the first such
    /// block where it would and <see cref="RulePolicy"/> enforces <see cref="DressingRules.TreesTouch"/>. The
    /// blocks asked are the ones the stamp would write: each cell that finds air. Two images on one trunk column
    /// are one tree on the axis and are not asked against each other.</summary>
    private static bool Touches(
        VoxelWorld world, TreeClaims standing, List<((int X, int Z) Anchor, List<PropCell> Turned, int BaseY)> images,
        string id, string kind, List<Finding> remarks, out Finding? decline)
    {
        decline = null;
        var orbit = new TreeClaims();
        foreach (var (anchor, turned, baseY) in images)
        {
            var writes = new List<(int X, int Y, int Z)>(turned.Count);
            foreach (var cell in turned)
            {
                var (wx, wy, wz) = (anchor.X + cell.X, baseY + cell.Y, anchor.Z + cell.Z);
                if (wy is < 1 or >= VoxelWorld.MaxHeight) continue;
                if (cell.Buried || world.GetBlock(wx, wy, wz).Id == Blocks.Air) writes.Add((wx, wy, wz));
            }
            var met = standing.Meets(writes);
            var ownImage = orbit.Trees.Any(image => image.Anchor == anchor) ? null : orbit.Meets(writes);
            if ((met ?? ownImage) is { } meeting
                && TurnsAway(Declined(DressingRules.TreesTouch, id, kind,
                    $"would stand a block on or beside ({meeting.At.X}, {meeting.At.Y}, {meeting.At.Z}), a block of "
                    + (met is not null ? $"tree '{meeting.Tree.Owner.Unit}'" : "its own image")
                    + $" at ({meeting.Tree.Anchor.X}, {meeting.Tree.Anchor.Z})"), remarks, out decline))
                return true;
            orbit.Add(new TreeOutline(new StampId("tree", id, orbit.Trees.Count), anchor, writes));
        }
        return false;
    }

    /// <summary>A prop at every image of its orbit: where each image's anchor lands, and the prop's cells
    /// turned by that image's own transform. A block with a direction in its data turns with the body it
    /// belongs to: a log laid along x on the original lies along z on a quarter-turned image, a stair keeps
    /// climbing toward the same side of the tree it was cut from, and a chest keeps fronting away from what it
    /// was set against.</summary>
    private static IEnumerable<((int X, int Z) Anchor, List<PropCell> Turned)> Images(
        DressingContext context, (int X, int Z) site, List<PropCell> prop)
    {
        for (var image = 0; image < context.Symmetry.Order; image++)
        {
            var k = image;
            yield return (context.Symmetry.ImageCell(site.X, site.Z, k), prop.Select(cell =>
            {
                var (tx, tz) = context.Symmetry.TurnCell(cell.X, cell.Z, k);
                var data = context.Symmetry.Turn(k) is { } turn ? BlockGeometry.Turned(cell.Id, cell.Data, turn) : cell.Data;
                return cell with { X = tx, Z = tz, Data = data };
            }).ToList());
        }
    }

    /// <summary>What the clip cost this prop: the blocks it could not write, plus the blocks it did write that
    /// the clip cut off from its own feet.
    ///
    /// <para>Counted against the prop as it would have stood on open ground rather than in absolute terms,
    /// because a prop is not obliged to be one piece to begin with — a crown gathered at the branch tips is
    /// several. What is asked is which of the parts that <em>were</em> joined to the feet no longer are, so a
    /// rock flattened along a wall reads as a few blocks lost and a crown severed from its trunk reads as the
    /// whole crown. Face adjacency, because a block joined to its neighbour at a corner alone has air on all
    /// six of its own faces and is seen straight past.</para></summary>
    private static (int Blocked, int Severed) Cost(VoxelWorld world, IReadOnlySet<(int X, int Y, int Z)> wanted,
                                                   IReadOnlySet<(int X, int Y, int Z)> landed)
    {
        if (wanted.Count == landed.Count) return (0, 0);
        var whole = Reaching(world, wanted, wanted);
        var left = Reaching(world, landed, landed);
        return (wanted.Count - landed.Count,
                whole.Count(cell => landed.Contains(cell) && !left.Contains(cell)));
    }

    /// <summary>The cells of <paramref name="body"/> that reach the ground under the prop through a chain of
    /// shared faces: those resting on a block the world already had, and everything joined to one of those.
    /// <paramref name="occupied"/> is what counts as solid while the walk runs.</summary>
    private static HashSet<(int X, int Y, int Z)> Reaching(
        VoxelWorld world, IReadOnlySet<(int X, int Y, int Z)> body, IReadOnlySet<(int X, int Y, int Z)> occupied)
    {
        var held = new HashSet<(int X, int Y, int Z)>();
        var frontier = new Queue<(int X, int Y, int Z)>();
        foreach (var cell in body)
        {
            var under = (X: cell.X, Y: cell.Y - 1, Z: cell.Z);
            if (!occupied.Contains(under) && under.Y >= 0
                && world.GetBlock(under.X, under.Y, under.Z).Id != Blocks.Air && held.Add(cell))
                frontier.Enqueue(cell);
        }
        while (frontier.Count > 0)
        {
            var (x, y, z) = frontier.Dequeue();
            foreach (var next in new[] { (x + 1, y, z), (x - 1, y, z), (x, y + 1, z), (x, y - 1, z), (x, y, z + 1), (x, y, z - 1) })
                if (body.Contains(next) && held.Add(next)) frontier.Enqueue(next);
        }
        return held;
    }

    /// <summary>Whether a prop can stand at an anchor, and the Y its own origin sits at — plus, where it
    /// cannot, one sentence naming which resting cell failed and why, for <see cref="Fan"/> to report against
    /// the prop that asked.
    ///
    /// <para>One footprint decides all of it. Ground, occupancy and protection are every one of them asked
    /// only where the prop <b>rests</b> — the cells at its lowest level, a trunk's few blocks or a boulder's
    /// buried underside — and it seats on the lowest column among those, so it sits into a slope rather than
    /// floating over its low side. A resting cell that is already claimed by whatever stood here first — a
    /// building, an earlier boulder — refuses the whole image, which is what stops a
    /// trunk growing through a wall rather than merely losing the handful of blocks the wall happens to cover.
    /// Where <paramref name="apartByBlock"/>, ground another tree claims is passed over: its blocks decide.
    /// The road reaches one step further than occupancy: a prop whose kind states a
    /// <see cref="PlacedProp.RouteStandoff"/> also refuses when a resting cell stands nearer than that many
    /// blocks to the nearest paved cell, so a trunk keeps off the kerb and not merely off the pavement.
    /// A resting cell over something the map is played through refuses it the same way: a trunk on a spawn or
    /// a monument is the fault a wall clipping through the room is. A prop that <paramref name="wades"/> may
    /// rest on a cell a fluid holds, and seats on the bed under its still water.</para>
    ///
    /// <para>What is above may overhang nothing at all — neither ground, nor an earlier prop, nor protection.
    /// Demanding a clear column under a whole volume would ban every tree from a shoreline or an island edge,
    /// would ban two canopies from ever touching (which real cover does constantly), and would make a tree
    /// taller by refusing it: a grown crown widens with height, so testing the whole volume against protection
    /// empties a forest exactly where the objectives it should be covering stand. A canopy overhanging a
    /// monument at y+15 is not a trunk grown through it — a hand-built map's trees overhang its structures
    /// too — so the crown is free to reach wherever it would over open ground.</para></summary>
    private static bool Seats(
        VoxelWorld world, DressingContext context, IReadOnlyDictionary<(int X, int Z), int> tops, (int X, int Z) anchor, List<PropCell> prop,
        GroundClaims.LayerClaims claims, int routeStandoff, string id, string kind, bool wades, bool edgeOnRoutes,
        bool apartByBlock, List<Finding> remarks, out int baseY, out Finding? decline)
    {
        baseY = int.MaxValue;
        decline = null;
        var restsAt = prop.Count == 0 ? 0 : prop.Min(cell => cell.Y);
        // The footprint's outer ring: a resting cell with a side no other resting cell is on. The only cells a
        // kind that rests its edge on routes may set on paving.
        var footprint = prop.Where(cell => cell.Y == restsAt).Select(cell => (cell.X, cell.Z)).ToHashSet();
        bool OnTheRing((int X, int Z) cell) =>
            !footprint.Contains((cell.X + 1, cell.Z)) || !footprint.Contains((cell.X - 1, cell.Z))
            || !footprint.Contains((cell.X, cell.Z + 1)) || !footprint.Contains((cell.X, cell.Z - 1));
        foreach (var cell in prop)
        {
            if (cell.Y != restsAt) continue;
            var ground = (X: anchor.X + cell.X, Z: anchor.Z + cell.Z);
            // Asked before the map's own keep-out mask: a goal's clearance covers the ground its structure
            // stamps, which that mask also holds as built, and the rule an author looks up for a prop beside
            // a goal is the one that names the goal.
            if (!context.AllowsProp(ground.X, ground.Z)
                && TurnsAway(Declined(ObjectiveRules.PropInClearance, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), inside the clearance of an objective"), remarks, out decline))
                return false;
            if (context.KeptClearAt(ground.X, ground.Z) is { } keptFor
                && TurnsAway(Declined(DressingRules.KeptClear, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), {KeptFor(keptFor)}"), remarks, out decline))
                return false;
            if (edgeOnRoutes && claims.At(ground.X, ground.Z) is { Kind: ClaimKind.Paving }
                && !OnTheRing((cell.X, cell.Z))
                && TurnsAway(Declined(DressingRules.RoadStandoff, id, kind,
                    $"rests on the road at ({ground.X}, {ground.Z}) deeper than the outer ring of its footprint"),
                    remarks, out decline))
                return false;
            if (claims.At(ground.X, ground.Z) is { } held && !(wades && held.Kind == ClaimKind.Fluid)
                && !(edgeOnRoutes && held.Kind == ClaimKind.Paving)
                && !(apartByBlock && held.Kind == ClaimKind.Tree)
                && (held.Kind != ClaimKind.Paving
                    || TurnsAway(Declined(DressingRules.GroundTaken, id, kind,
                        $"rests on ({ground.X}, {ground.Z}), {Claimant(held)}"), remarks, out decline)))
            {
                decline ??= Declined(DressingRules.GroundTaken, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), {Claimant(held)}");
                return false;
            }
            if (routeStandoff > 0 && claims.NearerThan(ground.X, ground.Z, ClaimKind.Paving, routeStandoff) is { } road
                && TurnsAway(Declined(DressingRules.RoadStandoff, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), less than {routeStandoff} blocks from the road "
                    + $"at ({road.X}, {road.Z})") with { Edit = MovedOffRoad(id, anchor, ground, road, routeStandoff, claims) },
                    remarks, out decline))
                return false;
            if (!tops.TryGetValue(ground, out var top))
            {
                decline = Declined(DressingRules.NoGround, id, kind, $"has no ground at ({ground.X}, {ground.Z})");
                return false;
            }
            baseY = Math.Min(baseY, wades ? BedUnder(world, ground.X, top, ground.Z) : top);
        }
        if (baseY != int.MaxValue) return true;
        decline = Declined(DressingRules.NoGround, id, kind, "has no cells at its base");
        return false;
    }

    /// <summary>One decline, in the shape everything else in the studio says something is wrong in: the rule,
    /// the prop named by kind and id, what happened, and the prop's id as the subject an editor highlights.
    /// <see cref="Severity.Decline"/> rather than a refusal — the world was built — and rather than a
    /// complaint, because this prop is not standing in it and there is nothing for the author to
    /// ignore.</summary>
    private static Finding Declined(string rule, string id, string kind, string what) =>
        new(rule, $"{kind} '{id}' {what}", Severity.Decline, Subjects: [id]);

    /// <summary>Whether a site turns a prop away for <paramref name="finding"/>. Where <see cref="RulePolicy"/>
    /// does not enforce its rule, the finding is kept once per prop as a complaint and the prop is seated.</summary>
    private static bool TurnsAway(Finding finding, List<Finding> remarks, out Finding? decline)
    {
        if (RulePolicy.Enforces(finding.Rule))
        {
            decline = finding;
            return true;
        }
        decline = null;
        if (!remarks.Any(remark => remark.Rule == finding.Rule && remark.SubjectIds.SequenceEqual(finding.SubjectIds)))
            remarks.Add(finding with { Severity = Severity.Complaint });
        return false;
    }

    /// <summary>The move that takes a prop out of a road's standoff: its anchor carried straight away from
    /// the road, along whichever axis clears the standoff in the fewest blocks — a road running along x is
    /// cleared by a move in z however the nearest paved cell lies — with the direction taken from where the
    /// resting cell stands relative to that cell. Null where no move of the standoff's own length clears it,
    /// which is a prop inside a bend of the road.</summary>
    private static DocumentEdit? MovedOffRoad(string id, (int X, int Z) anchor, (int X, int Z) rests,
                                             (int X, int Z) road, int standoff, GroundClaims.LayerClaims claims)
    {
        var awayX = Math.Sign(rests.X - road.X);
        var awayZ = Math.Sign(rests.Z - road.Z);
        (int StepX, int StepZ)[] directions =
            [(0, awayZ == 0 ? 1 : awayZ), (0, awayZ == 0 ? -1 : -awayZ),
             (awayX == 0 ? 1 : awayX, 0), (awayX == 0 ? -1 : -awayX, 0)];
        (int StepX, int StepZ, int By)? best = null;
        foreach (var (stepX, stepZ) in directions)
            for (var by = 1; by <= standoff + 1; by++)
            {
                if (claims.NearerThan(rests.X + stepX * by, rests.Z + stepZ * by, ClaimKind.Paving, standoff) is not null)
                    continue;
                if (best is null || by < best.Value.By) best = (stepX, stepZ, by);
                break;
            }
        if (best is not { } move) return null;
        var to = (X: anchor.X + move.StepX * move.By, Z: anchor.Z + move.StepZ * move.By);
        return DocumentEdit.Of(DocumentNames.Layout, $"dressing.props[{id}]", DocumentEdit.Move,
            new { x = to.X, z = to.Z },
            $"move `dressing.props[{id}]` {Wording.Count(move.By, "block")} {Direction(move.StepX, move.StepZ)} "
            + $"to ({to.X}, {to.Z})");
    }

    private static string Direction(int stepX, int stepZ) =>
        stepX > 0 ? "east" : stepX < 0 ? "west" : stepZ > 0 ? "south" : "north";

    // What the map is holding a cell for, as the decline's own words.
    private static string KeptFor(KeepOut keptFor) => keptFor switch
    {
        KeepOut.Spawn => "a cell kept clear for a spawn",
        KeepOut.WoolRoom => "a cell kept clear for a wool room",
        KeepOut.Structure => "a cell kept clear for a structure",
        KeepOut.Approach => "a cell kept clear in front of a door",
        _ => "a cell of built ground",
    };

    // What already holds a cell, as the decline's own words: the kind of thing, and which one.
    private static string Claimant((ClaimKind Kind, string Owner)? claim) => claim is not { } held
        ? "a cell another prop claims"
        : held.Kind switch
        {
            ClaimKind.Fluid => $"a cell fluid '{held.Owner}' claims",
            ClaimKind.Paving => $"a cell road '{held.Owner}' claims",
            ClaimKind.Structure => $"a cell building '{held.Owner}' claims",
            ClaimKind.Tree => $"a cell tree '{held.Owner}' claims",
            _ => $"a cell prop '{held.Owner}' claims",
        };
}
