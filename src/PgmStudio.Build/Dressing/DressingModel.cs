using PgmStudio.Build.Dressing;
using System.Text.Json.Serialization;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Build.Painting;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Dressing;

/// <summary>The ground cover a flora overlay scatters, and how thickly. Everything about it is a noise field
/// evaluated per cell, so it adds no state and re-exports identically.</summary>
/// <param name="Coverage">0–1; the share of the eligible ground that carries anything at all, drawn cell by
/// cell so a thin cover is tufts across the whole area rather than one patch.</param>
/// <param name="Scale">The clumping field's feature size in blocks — the size of the thicker and thinner patches
/// the cover gathers into.</param>
/// <param name="Octaves">Octaves of the clumping field; more is cloudier and finer-grained.</param>
/// <param name="FernShare">0–1; how much of the plain cover is fern rather than grass.</param>
/// <param name="FlowerShare">0–1; how much of the ground the flower field claims. Flowers cluster into
/// <em>fields</em> rather than confetti, which is why they have a field of their own.</param>
/// <param name="FlowerScale">The flower field's feature size — how big a patch of one colour gets.</param>
/// <param name="TallShare">0–1; how much of the plain cover is tall (two-block) grass, which is the part of
/// the overlay that hides a player and so stays off a goal's own ground.</param>
/// <param name="DeadBushShare">0–1; how much of the cover on dry ground is dead bush: all the cover sand and
/// clay carry that is not cactus, and this share of the grass and fern on dirt.</param>
/// <param name="CactusShare">0–1; how much of the cover on sand is cactus, each one to
/// <see cref="DressingPalette.CactusTallest"/> blocks tall.</param>
/// <param name="LilyShare">0–1; how much of the open still water inside the area the lily rafts cover — a field
/// at the cover's own patch size cut at 1 − share, so about half the water at 0.5 and all of it at 1. Water
/// only: lava floats nothing.</param>
/// <param name="MushroomShare">0–1; how much of the cover on podzol and mycelium is mushrooms, brown two in
/// three — the two footings a mushroom keeps by day. Podzol grows the rest as any dirt does, and mycelium
/// nothing else.</param>
/// <param name="CropShare">0–1; how much of the farmland inside the area is sown. A field is sown rather than
/// grown wild, so this is a share of the farmland itself and <see cref="Coverage"/> does not thin it; farmland
/// carries a crop or nothing.</param>
/// <param name="Crops">What is sown, one crop to a plot: each square of <see cref="Scale"/> blocks takes one of
/// these, evenly. Unstated is wheat.</param>
/// <param name="Ripeness">0–1; how far the crops have grown, from just sown to ready. Each plot stands up to a
/// stage either side of it, and a fifth of its cells a stage behind the plot, so a field ripens together but
/// not in step.</param>
public sealed record FloraSpec(
    double Coverage = 0.45,
    int Scale = 12,
    int Octaves = 3,
    double FernShare = 0.25,
    double FlowerShare = 0.18,
    int FlowerScale = 18,
    double TallShare = 0.0,
    double DeadBushShare = 0.0,
    double CactusShare = 0.0,
    double LilyShare = 0.0,
    double MushroomShare = 0.0,
    double CropShare = 0.0,
    [property: WordSet(typeof(CropKinds))]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Crops = null,
    double Ripeness = 1.0);

/// <summary>The shape family a boulder takes, each a list of parts of the one boulder brush (see
/// <see cref="BoulderShapes"/>).</summary>
public enum BoulderForm
{
    /// <summary>An erratic: one rounded mass standing on the ground, weathered into broad facets.</summary>
    Round,
    /// <summary>The same mass broken up: angular and heavily weathered.</summary>
    Angular,
    /// <summary>Wide, flat parts with their middle at the surface: a low outcrop.</summary>
    Outcrop,
    /// <summary>Three shrinking stones stacked up: a cairn.</summary>
    Cairn,
}

/// <summary>
/// Which of the two trees a <see cref="TreeProp"/> is. They are different things, not settings of one thing.
///
/// <para>A <see cref="Template"/> is the vanilla tree: a trunk of a known height under a canopy of a known
/// profile, per species. It is what a player reads as "an oak", and it is what most maps want. A
/// <see cref="Copied"/> tree is whatever an author built, so the studio describes it with no numbers at
/// all.</para>
/// </summary>
public enum TreeForm
{
    /// <summary>The vanilla tree of a named species.</summary>
    Template,
    /// <summary>A tree an author built by hand, cut out of a world and carried block by block as the recipe's
    /// own <see cref="TreeStyle.Body"/>, with the <see cref="TreeStyle.Cut"/> that says where. It has no species,
    /// no wood and no knob: what it looks like is what was built, and the studio's part is only to seat it, turn
    /// it round the symmetry and keep its leaves.</summary>
    Copied,
}

/// <summary>What a tree is made of: the log and leaf blocks, named once. It is a species' own row rather than
/// a field on it because a wood is a pair of blocks and a species is a silhouette, and the two are asked for
/// separately — the crown is cut from the profile, the blocks it is written in from here.</summary>
public sealed record TreeWood(string Name, int LogId, int LogData, int LeafId, int LeafData);

/// <summary>A vanilla tree species as data: its wood and its proportions. A species is a row, not a class — the
/// profile is a radius table (<see cref="CanopyProfiles"/>), so adding one adds no code.
/// <para><b>Height</b> — The species' natural height in blocks: trunk plus canopy. A prop scales from
/// it.</para></summary>
public sealed record TreeSpecies(
    string Name,
    TreeWood Wood,
    CanopyProfile Profile,
    double Height,
    double CanopyRadius,
    double Lean = 0,
    bool WideTrunk = false)
{
    /// <summary>This species' proportions at <paramref name="height"/> blocks tall. Height scales the canopy
    /// with the trunk, so a small oak is a small oak rather than a full canopy on a stump — and the trunk is
    /// then whatever is left under a canopy of that size, so the tree really is the height it was asked for.</summary>
    public TemplateShape ShapeAt(double height)
    {
        var wanted = Math.Clamp(height, 4, 60);
        var radius = CanopyRadius * (wanted / Height);
        var trunk = Math.Max(1, wanted - CanopyProfiles.Rise(Profile, radius));
        return new TemplateShape(trunk, radius, Profile, Lean * (wanted / Height), WideTrunk);
    }
}

/// <summary>The blocks behind <see cref="BoulderForm"/>: every form is parts of the one boulder brush
/// (<see cref="Boulder"/>), so a form is a list of parts and not a code path.</summary>
public static class BoulderShapes
{
    /// <summary>The blocks of a boulder of <paramref name="style"/>: its form at its reach, every part narrowed by
    /// its width and raised by its height (<see cref="Proportioned"/>), as offsets from its anchor with the first
    /// course over the ground at <c>y = 0</c>, laid on ground rising <paramref name="rise"/> blocks per block
    /// (<see cref="Boulder.Laid(IReadOnlyList{BoulderPart}, uint, ValueTuple{double, double})"/>). Only the largest
    /// piece joined face to face is answered.</summary>
    public static List<(int X, int Y, int Z, bool Buried)> Body(BoulderStyle style, uint seed, (double X, double Z) rise) =>
        Boulder.Laid(Proportioned(Of(style.Form, style.Reach, seed), style.Proportion), seed, rise);

    /// <summary><paramref name="parts"/> with each part's width taken by <paramref name="proportion"/>'s width, and
    /// its height and the height its centre stands at taken by its height.</summary>
    public static IReadOnlyList<BoulderPart> Proportioned(IReadOnlyList<BoulderPart> parts, (double Width, double Height) proportion) =>
        [.. parts.Select(part =>
        {
            var stretch = part.Stretch ?? new Geom.Vec3(1, 1, 1);
            return part with
            {
                Stretch = new Geom.Vec3(stretch.X * proportion.Width, stretch.Y * proportion.Height, stretch.Z),
                Offset = new Geom.Vec3(part.Offset.X, part.Offset.Y * proportion.Height, part.Offset.Z),
            };
        })];

    /// <summary>The parts of a boulder of the given form at <paramref name="size"/> blocks of reach, each set from
    /// the anchor on the ground course.
    ///
    /// <para><b>A boulder is an erratic: it stands on the ground and is bedded into it rather than emerging
    /// from it.</b> A rock a glacier left is a mass dropped on a surface, so its middle is lifted until only
    /// <see cref="Bed"/> of its height is under the ground. The one form that genuinely emerges is
    /// <see cref="BoulderForm.Outcrop"/>, and it is the one whose middle stays at the surface.</para>
    ///
    /// <para>The silhouette is <paramref name="seed"/>ed: the brush draws each part's lumps by seed, and a
    /// form of several parts throws its smaller parts out on hashed bearings.</para></summary>
    public static IReadOnlyList<BoulderPart> Of(BoulderForm form, double size, uint seed) => form switch
    {
        BoulderForm.Angular => Erratic(size, AngularLumps),
        BoulderForm.Outcrop =>
        [
            Part(size, 1.2, 1.45, 0.55, 1.2, 0, 0, 0),
            Part(size, 1.2, 0.8, 0.42, 0.7, Cos(seed, 3) * size * 0.7, size * 0.16, Sin(seed, 3) * size * 0.7),
        ],
        BoulderForm.Cairn =>
        [
            Part(size, CairnLumps, 0.9, 0.62, 0.9, 0, size * 0.35, 0),
            Part(size, CairnLumps, 0.6, 0.45, 0.6, -size * 0.15, size * 1.1, size * 0.1),
            Part(size, CairnLumps, 0.36, 0.3, 0.36, -size * 0.3, size * 1.7, size * 0.2),
        ],
        _ => Erratic(size, 1),
    };

    /// <summary>The share of an erratic's height that stands below the ground: enough to bed it, not enough
    /// to bury it. It is a share rather than a course count, so a rock of any size stands in one
    /// proportion.</summary>
    public const double Bed = 0.25;

    /// <summary>How lumpy an angular rock is against the brush's own lumps: broken rather than weathered.</summary>
    public const double AngularLumps = 2;

    /// <summary>How lumpy a cairn's stones are: stacked stones are rounder than a fallen rock.</summary>
    public const double CairnLumps = 0.6;

    /// <summary>A rock a glacier moved: one mass a little narrower than it is long, lifted so only
    /// <see cref="Bed"/> of its height is buried.</summary>
    private static IReadOnlyList<BoulderPart> Erratic(double size, double lumps)
    {
        const double tall = 0.95;
        return [Part(size, lumps, 1, tall, 0.92, 0, size * tall * (1 - 2 * Bed), 0)];
    }

    // A bearing per part, hashed off the rock's own seed so every image of its orbit turns together.
    private static double Cos(uint seed, int part) => Math.Cos(Bearing(seed, part));
    private static double Sin(uint seed, int part) => Math.Sin(Bearing(seed, part));
    private static double Bearing(uint seed, int part) => PatternNoise.Unit(part, 61, seed) * Math.PI * 2;

    /// <summary>One part of a rock of <paramref name="size"/> blocks of reach, its half-reach on each axis that
    /// share of the size, its centre at the offset.</summary>
    private static BoulderPart Part(double size, double lumps, double across, double up, double along,
                                    double x, double y, double z) =>
        new(2 * size, lumps, new Geom.Vec3(across, up, along), new Geom.Vec3(x, y, z));
}

/// <summary>The four cumulus puffs a <see cref="CloudProp"/> takes. Each is a list of lobes, not a code path —
/// see <see cref="CloudShapes"/>.</summary>
public enum CloudForm
{
    /// <summary>A middling main lobe with five piled round it, one standing tall to the side.</summary>
    Heap,
    /// <summary>The widest, flattest main lobe, long and low, with one tall lobe on its shoulder.</summary>
    Bank,
    /// <summary>A small main lobe crowded by five others, so no one lobe leads.</summary>
    Cluster,
    /// <summary>A long main lobe carrying two tall lobes, one to either side of its middle.</summary>
    Twin,
}

/// <summary>The lobe lists behind <see cref="CloudForm"/>: domes centred on one flat base, each a
/// <c>(x, z, span, rise)</c> in the form's own unit, the first the main lobe. A dome is an ellipsoid of radii
/// <c>span</c>, <c>rise</c> and <see cref="Depth"/> × <c>span</c> cut at its middle, so every cloud has the
/// flat underside a cumulus has and a lumpy silhouette above it. No form answers itself across either axis.</summary>
public static class CloudShapes
{
    /// <summary>How much shallower a lobe is across than along.</summary>
    public const double Depth = 0.86;

    private static readonly (double X, double Z, double Span, double Rise)[][] Puffs =
    [
        [(0, 0, 11, 5), (-6, -3, 7, 8), (5, 2, 8, 7), (10, -2, 5, 4), (-11, 3, 5, 4), (2, -7, 5, 5)],
        [(0, 0, 13, 4), (-4, 4, 8, 8), (7, -3, 7, 6), (-12, -2, 6, 4), (13, 3, 5, 4)],
        [(0, 0, 9, 6), (-7, 2, 8, 5), (6, -4, 6, 8), (12, 2, 5, 4), (-13, -3, 4, 4), (0, 8, 5, 4)],
        [(0, 0, 12, 5), (-8, -4, 6, 7), (6, 5, 7, 8), (-14, 3, 5, 4), (11, -5, 4, 4)],
    ];

    /// <summary>The lobes of a cloud of <paramref name="form"/> whose main lobe spans <paramref name="size"/>
    /// blocks, in the cloud's own frame with its base at <c>y = 0</c>. <paramref name="seed"/> picks one of the
    /// eight ways the puff can lie — four quarter turns, mirrored or not — so two clouds of one form near each
    /// other are not one cloud stamped twice.</summary>
    public static IReadOnlyList<BlobLobe> Of(CloudForm form, double size, uint seed)
    {
        var puff = Puffs[Math.Clamp((int)form, 0, Puffs.Length - 1)];
        var scale = size / puff[0].Span;
        var turn = (int)(seed % 4);
        var mirrored = seed / 4 % 2 == 1;
        var lobes = new List<BlobLobe>(puff.Length);
        foreach (var (lobeX, lobeZ, span, rise) in puff)
        {
            var (x, z) = (mirrored ? -lobeX : lobeX, lobeZ);
            for (var quarter = 0; quarter < turn; quarter++) (x, z) = (-z, x);
            var (alongX, alongZ) = turn % 2 == 0 ? (span, span * Depth) : (span * Depth, span);
            lobes.Add(new BlobLobe(new Geom.Vec3(x * scale, 0, z * scale),
                                   new Geom.Vec3(alongX * scale, rise * scale, alongZ * scale)));
        }
        return lobes;
    }
}

/// <summary>
/// A prop's recipe, named once and referenced by every placement that wears it.
///
/// <para><b>What is placed is a position; what it is made of is a recipe.</b> A board carries 618 trees over
/// 75 distinct recipes and 247 boulders over a handful, so a knob per placement is the same answer written out
/// hundreds of times — and one an author cannot change without editing hundreds of placements. A placement
/// therefore names a key into <see cref="DressingDoc.Styles"/>, the way a shape names a key into the layout's
/// theme registry, and the registry is what a library row is pulled into.</para>
///
/// <para><b>The registry is the document's, not the library's.</b> The world export reads a stored document and
/// has no database to resolve a library row against, and a shipped map must build the same way next year as it
/// did today. So a library row is <em>pulled in</em> — copied into the registry under a key — and the key is
/// what every placement carries. Editing the library row changes the next pull, not a map already written.</para>
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TreeStyle), "tree")]
[JsonDerivedType(typeof(BoulderStyle), "boulder")]
[JsonDerivedType(typeof(HouseStyleRef), "house")]
[JsonDerivedType(typeof(SchematicStyle), PieceKinds.Schematic)]
public abstract record PropStyle;

/// <summary>A body of blocks carried block for block: <c>[x, y, z, id, data]</c> rows, offsets from the body's
/// foot at <c>(0, 0, 0)</c>, every block at <c>y 0</c> resting on the ground. What a copied tree and a
/// schematic both carry.</summary>
public static class PropBody
{
    /// <summary>The rows as cells, dropping any row that does not carry five numbers. A document is read by
    /// hand as often as by a tool, and a short row is a slip rather than a reason to refuse the whole recipe.</summary>
    public static IEnumerable<(int X, int Y, int Z, int Id, int Data)> Cells(IReadOnlyList<int[]>? body) =>
        (body ?? []).Where(row => row.Length >= 5).Select(row => (row[0], row[1], row[2], row[3], row[4]));

    /// <summary>The first place the body states a block at a second time, or null where every place is stated once.</summary>
    public static (int X, int Y, int Z)? Twice(IReadOnlyList<int[]>? body)
    {
        var seen = new HashSet<(int, int, int)>();
        foreach (var cell in Cells(body))
            if (!seen.Add((cell.X, cell.Y, cell.Z))) return (cell.X, cell.Y, cell.Z);
        return null;
    }

    /// <summary>How many courses the body stands, or nought where it carries none.</summary>
    public static int Height(IReadOnlyList<int[]>? body)
    {
        var courses = Cells(body).Select(cell => cell.Y).ToList();
        return courses.Count > 0 ? courses.Max() - courses.Min() + 1 : 0;
    }
}

/// <summary>Where in a world a copied tree was cut: the world's directory and the foot's position there, and
/// when, where the cut recorded it. A pull from the tree library carries it into a map's recipe.</summary>
public sealed record WorldCut(string World, int X, int Y, int Z, DateTime? At = null);

/// <summary>A hand-built body, as a recipe: a body of blocks the map states as it is, stamped block for block and
/// turned round the symmetry. What an author or an agent built by hand rather than pulled from the library —
/// a copied body that names no cut is read as one.</summary>
public sealed record SchematicStyle : PropStyle
{
    /// <summary>The blocks, as <see cref="PropBody"/> rows. Leaves take the no-decay bit as a copied tree's
    /// do.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int[]>? Body { get; init; }

    /// <summary>Who built it, as a Minecraft name; a map it stands on credits them
    /// (<see cref="DressingPlacement.SchematicBuilders"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Builder { get; init; }

    [JsonIgnore] public IEnumerable<(int X, int Y, int Z, int Id, int Data)> BodyCells => PropBody.Cells(Body);

    [JsonIgnore] public int BodyHeight => PropBody.Height(Body);
}

/// <summary>
/// One tree, as a recipe — and one of <b>two</b> trees, which <see cref="Form"/> picks.
///
/// <para>A <see cref="TreeForm.Template"/> tree is vanilla: <see cref="Species"/> names its wood, its canopy
/// profile and its proportions, and <see cref="Height"/> scales the lot. A <see cref="TreeForm.Copied"/> tree
/// is the blocks an author placed, carried in <see cref="Body"/>. Each form reads only its own fields, so the
/// ones it does not read are inert rather than wrong.</para>
/// </summary>
public sealed record TreeStyle : PropStyle
{
    public TreeForm Form { get; init; } = TreeForm.Template;

    /// <summary>Copied only — the tree's blocks as <see cref="PropBody"/> rows, the foot being the lowest wood
    /// block. Leaves carry whatever data they were cut with; the stamp sets the no-decay bit and clears the
    /// game's own check bit, so a copied crown neither rots nor depends on how it was saved.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int[]>? Body { get; init; }

    [JsonIgnore] public IEnumerable<(int X, int Y, int Z, int Id, int Data)> BodyCells => PropBody.Cells(Body);

    /// <summary>Copied only — where the body was cut. A copied recipe a document states without one is read as
    /// a <see cref="SchematicStyle"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorldCut? Cut { get; init; }

    /// <summary>Copied only — who built the tree in the world it was cut from, as a Minecraft name. A pull
    /// carries it from the library's cut, and a map the tree stands on credits them as a contributor for its
    /// trees (<see cref="DressingPlacement.TreeBuilders"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Builder { get; init; }

    [JsonIgnore] public int BodyHeight => PropBody.Height(Body);

    /// <summary>Template only — a row in <see cref="DressingPalette.Species"/>: the wood, the canopy profile
    /// and the proportions of one vanilla species. A template stating none grows as the first row, the oak; a
    /// copied tree states none, since it is made of the blocks it was cut with.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Species { get; init; }

    /// <summary>Overall height in blocks: on a template it scales the species' proportions; on a copy it is
    /// the courses the body stands, read off the blocks rather than stated.</summary>
    public double Height { get; init; } = 12;

    /// <summary>How tall this tree is built, held to the range the editor offers.
    ///
    /// <para>The bound is load-bearing rather than tidiness. A tree's cost is superlinear in its reach — the
    /// sample patch a preview cuts is quadratic in it — so a height of 999 asks for a patch hundreds of blocks
    /// on a side. Holding the value here covers every caller instead of each guarding its own input, and means
    /// a stored recipe that is out of range still builds something.</para></summary>
    [JsonIgnore] public double Reach => Math.Clamp(Form == TreeForm.Copied ? BodyHeight : Height, 5, 40);

    /// <summary>The blocks this tree is made of: its species' wood. Read on a template, which is the form that
    /// builds its own blocks — a copied tree is written in the blocks it was cut with.</summary>
    [JsonIgnore] public TreeWood Timber => DressingPalette.SpeciesNamed(Species).Wood;
}

/// <summary>One boulder, as a recipe: a glacial erratic's form, its reach, its width and height against the form's
/// own, what it is cut from and whether moss takes its sky-lit faces.</summary>
public sealed record BoulderStyle : PropStyle
{
    public BoulderForm Form { get; init; } = BoulderForm.Round;

    /// <summary>How far the rock reaches from its centre, in blocks. A boulder is an erratic — a mass a glacier
    /// carried and left — so the default is a rock a player takes cover behind rather than one they step
    /// over.</summary>
    public double Size { get; init; } = 4;

    /// <summary>That reach held to the range the editor offers, for the reason <see cref="TreeStyle.Reach"/>
    /// holds a tree's: it sizes both the lobes built and the sample patch a preview cuts.</summary>
    [JsonIgnore] public double Reach => Math.Clamp(Size, 2, 10);

    /// <summary>How wide the rock is against the form's own width, 1 the form's own: under 1 a slab or a blade,
    /// as long as <see cref="Size"/> and narrower. Each rock lies on a heading of its own.</summary>
    public double Width { get; init; } = 1;

    /// <summary>How tall the rock is against the form's own height, 1 the form's own: under 1 a slab, over 1 a
    /// standing stone. It raises every part and where it stands, so a cairn stays stacked and an erratic stays
    /// bedded by the same share.</summary>
    public double Height { get; init; } = 1;

    /// <summary>The narrowest and widest <see cref="Width"/> a rock is built at.</summary>
    public const double MinWidth = 0.25, MaxWidth = 1;

    /// <summary>The lowest and tallest <see cref="Height"/> a rock is built at.</summary>
    public const double MinHeight = 0.25, MaxHeight = 3;

    /// <summary><see cref="Width"/> and <see cref="Height"/> held to the range the editor offers.</summary>
    [JsonIgnore] public (double Width, double Height) Proportion =>
        (Math.Clamp(Width, MinWidth, MaxWidth), Math.Clamp(Height, MinHeight, MaxHeight));

    /// <summary>What the rock is cut from — a full terrain material, resolved in the boulder's <em>own</em>
    /// frame rather than the map's, so a mottled rock carries the same mottling to every image of its orbit
    /// instead of sampling whatever the world pattern happens to say where each image landed.</summary>
    public TerrainMaterial Rock { get; init; } = DefaultRock;

    /// <summary>The rock a placement naming no recipe is cut from: stone, cobblestone and andesite in shards
    /// a few blocks across, stone taking half of them. Two tone families — grey stone and cobble — so it
    /// reads against sand, grass, dirt, red sand and any single clay, which is what keeps a rock a rock
    /// (<see cref="DressingRules.BoulderInTheGroundsTone"/>). Fixed rather than seeded per prop, so every
    /// boulder on a board is cut from the same rock and the mottling lines up across an orbit.</summary>
    public static readonly TerrainMaterial DefaultRock = new CellMaterial(
        Seed: 53, CellSize: 4, Jitter: 2, Warp: 3,
        Palette:
        [
            new SolidMaterial(Minecraft.Palette.Blocks.Stone),
            new SolidMaterial(Minecraft.Palette.Blocks.Cobblestone),
            new SolidMaterial(Minecraft.Palette.Blocks.Stone, 5),
            new SolidMaterial(Minecraft.Palette.Blocks.Stone),
        ]);

    /// <summary>Whether moss creeps onto the sky-lit faces — the rock's own micro-flora, laid over whatever
    /// <see cref="Rock"/> resolved.</summary>
    public bool Mossy { get; init; } = true;
}

/// <summary>A building's shell, as a registry entry. The shell itself is a <see cref="Houses.HouseStyle"/> —
/// the stamper's own type, which a room style composes to — so this is the wrapper that lets one registry hold
/// all three kinds under one discriminator rather than three registries differing only in what they hold.</summary>
public sealed record HouseStyleRef : PropStyle
{
    public Houses.HouseStyle Shell { get; init; } = new();
}
