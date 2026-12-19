using PgmStudio.Build.Stamping;
using PgmStudio.Contracts;
using PgmStudio.Minecraft;
using PgmStudio.Build.Views;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Textures;

namespace PgmStudio.Api.Services;

/// <summary>
/// The library's pictures: what one style paints, and what a whole theme finishes terrain into. Everything here
/// resolves through the real <see cref="TerrainMaterial"/> / <see cref="TerrainPainter"/> and the export's own
/// <see cref="BlockPalette"/>, so a card cannot promise a block the export would not place.
///
/// <para>Two views, because a material varies along two different axes and neither view shows both. The
/// <b>plan</b> view samples one course from above — the axes a voronoi, a noise field and a wall run vary along,
/// which is why those read at a glance and a layer stack renders as one flat colour there. The <b>section</b>
/// view samples one row of columns downward, which is the axis a stack varies along, so grass-over-two-dirt is
/// three bands rather than a green square. <see cref="CardGrid"/> picks the view that shows a given kind
/// something.</para>
///
/// <para>A theme is neither: it is the geometry decision (which bucket claims which course) as much as the
/// materials, so <see cref="ThemeGrid"/> paints a sample plateau through the real painter and cuts it
/// open. The sample is the smallest terrain that exercises every bucket at once — see
/// <see cref="SampleTerrain"/>.</para>
/// </summary>
public static class StylePreview
{
    /// <summary>The team a preview samples: red, on the same 0–15 damage scale a wool/clay tint reads.</summary>
    private const int SampleTeam = 14;

    /// <summary>
    /// A material seen from above over a square of ground, one course deep. The left half samples neutral land
    /// and the right half a team cell, so a tint shows both its colour and its neutral fallback.
    ///
    /// <para><b>The geometry is measured, not synthesised.</b> The square is traced and walked exactly as a
    /// real island is — <see cref="Geometry"/> — so the arc, the bend, the run direction and the inset a cell
    /// reports are the ones a footprint of that shape actually produces. A synthesised arc is what makes a
    /// swatch lie: a wall run drawn off a cell's x column stripes open ground it would never stripe, and a
    /// frame and a laid log read the bend, which a synthesised one leaves at zero, so both draw nothing at
    /// all. An honest swatch shows a wall material hugging the border and flat in the middle, which is the
    /// fact about it worth knowing before it is built.</para></summary>
    public static string PlanSvg(TerrainMaterial material, TerrainBucket bucket = TerrainBucket.Surface,
        int columns = 32, int cell = 4)
        => PlanRaster(material, bucket, columns, cell).Svg();

    /// <summary>
    /// A biome field over a patch of ground, seen from above — a grass block per column, tinted by whatever
    /// the field answers there.
    ///
    /// <para>Grass because it is the block a biome moves most and the one a board is mostly made of, so the
    /// card shows the difference an author is actually choosing between. A <c>solid</c> field is therefore a
    /// flat square of that biome's own green, and a <c>cell</c> or a <c>noise</c> field draws its regions at
    /// the scale it states — which is why the patch is measured in blocks like any other area pattern rather
    /// than at the swatch size a single colour would need.</para>
    /// </summary>
    public static string BiomeCard(BiomeField field, BlockTextureSet? textures)
        => Markup(BiomeGrid(field), top: true, BiomeCell, AreaSpriteCell, textures);

    /// <summary>The same picture as a library card keeps it (<see cref="Image"/>).</summary>
    public static byte[]? BiomeCardImage(BiomeField field, BlockTextureSet? textures)
        => Image(BiomeGrid(field), top: true, BiomeCell, AreaSpriteCell, textures);

    /// <summary>The same patch before an encoding is chosen, so the card's SVG and an agent's PNG are one
    /// derivation.</summary>
    public static CellRaster BiomeRaster(BiomeField field, int columns = BiomeColumns, int cell = BiomeCell)
        => BiomeGrid(field, columns).Colours(cell);

    /// <summary>The biome patch as the blocks it shows: a grass block per column, in the field's biome.</summary>
    public static BlockGrid BiomeGrid(BiomeField field, int columns = BiomeColumns)
        => new(columns, columns, (x, z) => new GridBlock(Blocks.Grass, 0, field.At(x, z)));

    /// <summary>The patch a biome card draws, in blocks, and the pixels a block gets — the size an area
    /// pattern's style card uses, since a biome field is read in blocks exactly as one is.</summary>
    private const int BiomeColumns = 60;
    private const int BiomeCell = 2;

    /// <summary>The plan view as the picture it is, before an encoding is chosen — <see cref="CellRaster"/>
    /// is what lets the SVG a card shows and the PNG an agent asks for be one derivation.</summary>
    public static CellRaster PlanRaster(TerrainMaterial material, TerrainBucket bucket = TerrainBucket.Surface,
        int columns = 32, int cell = 4)
        => PlanGrid(material, bucket, columns).Colours(cell);

    /// <summary>The plan view as the blocks it shows, before it is drawn in colours or in sprites.</summary>
    public static BlockGrid PlanGrid(TerrainMaterial material, TerrainBucket bucket = TerrainBucket.Surface,
        int columns = 32)
    {
        var (arc, turn, run, inset) = Geometry(columns);
        return new BlockGrid(columns, columns, (x, z) =>
        {
            var (id, data) = material.Resolve(new BucketContext(
                x, 0, z, bucket, DepthFromTop: 0, TeamOf(x, columns),
                arc.GetValueOrDefault((x, z), -1), HeightFromBottom: 0,
                turn.GetValueOrDefault((x, z), 0), run.GetValueOrDefault((x, z), 0),
                inset.GetValueOrDefault((x, z), -1)));
            return new GridBlock(id, data);
        });
    }

    /// <summary>The swatch square's own outline and inward walk, measured once per picture through the same
    /// <see cref="Geom.Algorithms.GridBoundary"/> the painter's classifier reads — one derivation, so a swatch
    /// cannot answer a cell differently from the world.</summary>
    private static (Dictionary<(int X, int Z), int> Arc, Dictionary<(int X, int Z), int> Turn,
                    Dictionary<(int X, int Z), int> Run, Dictionary<(int X, int Z), int> Inset) Geometry(int columns)
    {
        var cells = new HashSet<(int X, int Z)>();
        for (var x = 0; x < columns; x++)
            for (var z = 0; z < columns; z++) cells.Add((x, z));

        var arc = Geom.Algorithms.GridBoundary.TracePerimeter(cells);
        var window = Geom.Algorithms.GridBoundary.CornerWindow;
        var turn = Geom.Algorithms.GridBoundary.Turns(arc, window)
            .ToDictionary(entry => entry.Key, entry => (int)Math.Round(entry.Value));
        var run = Geom.Algorithms.GridBoundary.Runs(arc, window);
        return (arc, turn, run, Geom.Columns.Of(cells.Select(column => (Geom.Column)column)).StepsIn(Geom.Neighbours.Eight));
    }

    /// <summary>A material cut open downward: each row is one course deeper into the band, so a layer stack's
    /// thicknesses are the bands they are. Same neutral | team split across the columns as the plan view.</summary>
    public static string SectionSvg(TerrainMaterial material, TerrainBucket bucket = TerrainBucket.Surface,
        int columns = 32, int courses = 10, int cell = 4)
        => SectionRaster(material, bucket, columns, courses, cell).Svg();

    /// <summary>The cut-open view as its raster, the <see cref="PlanRaster"/> sibling. The cut stands under
    /// level ground at its top course, so a height stack that follows the ground shows the courses just
    /// under it rather than whatever world Y the picture happens to span.</summary>
    public static CellRaster SectionRaster(TerrainMaterial material, TerrainBucket bucket = TerrainBucket.Surface,
        int columns = 32, int courses = 10, int cell = 4)
        => SectionGrid(material, bucket, columns, courses).Colours(cell);

    /// <summary>The cut-open view as the blocks it shows, before it is drawn in colours or in sprites.</summary>
    public static BlockGrid SectionGrid(TerrainMaterial material, TerrainBucket bucket = TerrainBucket.Surface,
        int columns = 32, int courses = 10)
    {
        var level = new SmoothedGround(Enumerable.Range(0, columns).ToDictionary(x => (x, 0), _ => courses));
        return new(columns, courses, (x, depth) =>
        {
            // A section is a straight wall seen face on, so its geometry is honest by construction: walking
            // along it the arc advances with x, it never bends, and it runs along x the whole way — which is
            // what a laid log needs to lie down at all. The inset across a cut is the distance to its nearer
            // end, the bands a ringed shape shows when it is sliced through the middle. The bottom row is
            // height zero rather than one, so a material that inks its bottom course inks the picture's.
            var (id, data) = material.Resolve(new BucketContext(
                x, courses - 1 - depth, 0, bucket, depth, TeamOf(x, columns),
                PerimeterArc: x, HeightFromBottom: courses - 1 - depth,
                PerimeterTurn: 0, PerimeterRun: Geom.Algorithms.GridBoundary.RunAlongX,
                Inset: Math.Min(x, columns - 1 - x)) { Ground = level });
            return new GridBlock(id, data);
        });
    }

    /// <summary>An area pattern is a <em>field</em>, so a swatch has to be wide enough to hold several of
    /// whatever it repeats — a voronoi with ten-block cells shown over twenty blocks is two cells and reads as a
    /// blotch. These sample four times the ground at half the pixel size, which keeps the picture the same size
    /// on the card while showing enough of the pattern to recognise it.</summary>
    private static bool IsAreaPattern(string kind) =>
        kind is MaterialKind.Voronoi or MaterialKind.Cell
             or MaterialKind.Noise or MaterialKind.Turbulence or MaterialKind.Electric;

    /// <summary>The kinds that vary along the perimeter <em>rather than</em> across the ground — a wall run's
    /// stripes, a frame's inked courses, a log lying along the face. Read off the vocabulary rather than listed
    /// again, so a kind added to the painter lands in the right view without a second table agreeing to it.
    /// Reading position as well disqualifies it: a checkerboard tiles the face on a wall and the ground
    /// everywhere else, and the ground is the case worth showing.</summary>
    private static bool IsWallPattern(string kind) =>
        MaterialVocabulary.Of(kind) is { } info
        && info.Reads.Any(fact => fact is CellFact.Arc or CellFact.Bend)
        && !info.Reads.Contains(CellFact.Position);

    /// <summary>The one view that shows a given kind what it does. A layer stack varies with depth, so it gets
    /// the section. A wall pattern varies along a perimeter, so it gets the section too — <b>an elevation is
    /// what a wall material is seen as</b>, and a wall run
    /// drawn in plan is a striped border round a flat middle: true, and useless for choosing between two of
    /// them. Everything else varies across the ground and gets the plan view.</summary>
    public static byte[]? Card(string kind, TerrainMaterial material, BlockTextureSet? textures)
    {
        var (grid, top, area) = CardGrid(kind, material);
        return Image(grid, top, area ? 2 : 5, area ? AreaSpriteCell : SpriteCell, textures);
    }

    /// <summary>The pixels a block takes in a sprite card: about one image pixel to one screen pixel on a
    /// library card, so the picture is neither enlarged into blocks nor shrunk into moiré.</summary>
    private const int SpriteCell = 12;

    /// <summary>The pixels a block takes in an area pattern's wider patch, for the same card width.</summary>
    private const int AreaSpriteCell = 5;

    /// <summary>The pixels a block takes in an editor's larger views.</summary>
    private const int EditorSpriteCell = 10, EditorAreaSpriteCell = 4;

    /// <summary>A grid of blocks as the markup a card or an editor shows: drawn with the game's sprites where
    /// <paramref name="textures"/> are given, as an image of a PNG at <paramref name="spriteCell"/> pixels a
    /// block, and otherwise as an SVG of palette colours at <paramref name="flatCell"/>.</summary>
    public static string Markup(BlockGrid grid, bool top, int flatCell, int spriteCell, BlockTextureSet? textures)
        => textures is null
            ? grid.Colours(flatCell).Svg()
            : $"<img class=\"block-picture\" alt=\"\" width=\"{grid.Columns * spriteCell}\" height=\"{grid.Rows * spriteCell}\" "
              + $"src=\"data:image/png;base64,{Convert.ToBase64String(grid.SpritePng(textures, top, spriteCell))}\">";

    /// <summary>A grid of blocks as the picture a library card keeps: a PNG of its sprites at
    /// <paramref name="spriteCell"/>, or SVG text of palette colours at <paramref name="flatCell"/> where there are
    /// no <paramref name="textures"/>.</summary>
    public static byte[]? Image(BlockGrid grid, bool top, int flatCell, int spriteCell, BlockTextureSet? textures)
        => textures is null ? LibraryCards.Svg(grid.Colours(flatCell).Svg()) : grid.SpritePng(textures, top, spriteCell);

    /// <summary>The blocks a style's card shows: the grid, whether it is seen from above, and whether it is an
    /// area pattern's wide patch.</summary>
    public static (BlockGrid Grid, bool Top, bool Area) CardGrid(string kind, TerrainMaterial material)
        => kind == MaterialKind.Banded || IsWallPattern(kind)
            ? (SectionGrid(material, columns: 24, courses: 12), false, false)
         : IsAreaPattern(kind) ? (PlanGrid(material, columns: 60), true, true)
         : (PlanGrid(material, columns: 24), true, false);

    /// <summary>Both views of one material, for an editor previewing an edit as it is made.</summary>
    public static MaterialPreviewDto Views(TerrainMaterial material, BlockTextureSet? textures)
        => IsAreaPattern(TerrainThemeComposer.KindOf(material))
            ? new(Markup(PlanGrid(material, columns: 72), true, 2, EditorAreaSpriteCell, textures),
                  Markup(SectionGrid(material, columns: 72, courses: 24), false, 2, EditorAreaSpriteCell, textures))
            : new(Markup(PlanGrid(material), true, 4, EditorSpriteCell, textures),
                  Markup(SectionGrid(material), false, 4, EditorSpriteCell, textures));

    /// <summary>A whole theme: the sample plateau cut open, plus one plan swatch per themeable bucket.</summary>
    public static ThemePreviewDto ThemeViews(TerrainTheme theme, BlockTextureSet? textures) => new(
        ThemeCard(theme, textures),
        new Dictionary<string, string>
        {
            [ThemeBuckets.Rim] = Swatch(theme, TerrainBucket.Rim, textures),
            [ThemeBuckets.Surface] = Swatch(theme, TerrainBucket.Surface, textures),
            [ThemeBuckets.Wall] = Swatch(theme, TerrainBucket.Wall, textures),
            [ThemeBuckets.Fill] = Swatch(theme, TerrainBucket.Fill, textures),
        });

    private static string Swatch(TerrainTheme theme, TerrainBucket bucket, BlockTextureSet? textures)
        => Markup(PlanGrid(theme.MaterialFor(bucket), bucket), true, 4, EditorSpriteCell, textures);

    /// <summary>The sample plateau painted with <paramref name="theme"/> and cut open along its middle row: what
    /// the theme actually finishes terrain into, geometry decisions included. Each column is resolved by the same
    /// <see cref="TerrainPainter.ColumnBlocks"/> the export writes from, so a rim depth, a disabled wall or a
    /// bedrock floor moves the picture exactly as it moves the world.</summary>
    public static string ThemeCard(TerrainTheme theme, BlockTextureSet? textures)
        => Markup(ThemeGrid(theme), top: false, 8, SpriteCell, textures);

    /// <summary>The same picture as a library card keeps it (<see cref="Image"/>).</summary>
    public static byte[]? ThemeCardImage(TerrainTheme theme, BlockTextureSet? textures)
        => Image(ThemeGrid(theme), top: false, 8, SpriteCell, textures);

    /// <summary>The theme's cut plateau as its raster, the <see cref="PlanRaster"/> sibling.</summary>
    public static CellRaster ThemeSectionRaster(TerrainTheme theme, int cell = 8)
        => ThemeGrid(theme).Colours(cell);

    /// <summary>The theme's cut plateau as the blocks it shows.</summary>
    public static BlockGrid ThemeGrid(TerrainTheme theme)
    {
        var courses = new GridBlock?[SampleTerrain.Width, SampleTerrain.Height];
        for (var x = 0; x < SampleTerrain.Width; x++)
        {
            if (!SampleTerrain.Profile.TryGetColumn((x, SampleTerrain.SectionRow), out var column)) continue;
            foreach (var (y, id, data) in TerrainPainter.ColumnBlocks(
                         x, SampleTerrain.SectionRow, column, theme, TeamOf(x, SampleTerrain.Width),
                         ground: SampleTerrain.Profile.Ground))
                if (y >= 0 && y < SampleTerrain.Height) courses[x, y] = new GridBlock(id, data);
        }
        // The raster's rows run downward and a course index runs upward, so the top row is the tallest course.
        return new BlockGrid(SampleTerrain.Width, SampleTerrain.Height,
            (x, row) => courses[x, SampleTerrain.Height - 1 - row]);
    }

    /// <summary>One view of a material as PNG bytes, or null for a view name that is not one — the same two
    /// views <see cref="Views"/> answers, in palette colours.</summary>
    public static byte[]? MaterialPng(TerrainMaterial material, string view, int scale = 1)
    {
        var wide = IsAreaPattern(TerrainThemeComposer.KindOf(material));
        return view switch
        {
            "plan" => (wide ? PlanRaster(material, columns: 72, cell: 2) : PlanRaster(material))
                .Scaled(scale).Png(),
            "section" => (wide
                ? SectionRaster(material, columns: 72, courses: 24, cell: 2)
                : SectionRaster(material)).Scaled(scale).Png(),
            _ => null,
        };
    }

    /// <summary>The views <see cref="MaterialPng"/> answers, first being the one it draws unasked.</summary>
    public static readonly string[] MaterialPngViews = ["plan", "section"];

    /// <summary>One view of a theme as PNG bytes — <c>section</c> for the cut plateau, or a bucket name for
    /// its swatch — or null for a view name that is neither.</summary>
    public static byte[]? ThemePng(TerrainTheme theme, string view, int scale = 1) => view switch
    {
        "section" => ThemeSectionRaster(theme).Scaled(scale).Png(),
        ThemeBuckets.Rim => Swatch(theme, TerrainBucket.Rim, scale),
        ThemeBuckets.Surface => Swatch(theme, TerrainBucket.Surface, scale),
        ThemeBuckets.Wall => Swatch(theme, TerrainBucket.Wall, scale),
        ThemeBuckets.Fill => Swatch(theme, TerrainBucket.Fill, scale),
        _ => null,
    };

    private static byte[] Swatch(TerrainTheme theme, TerrainBucket bucket, int scale) =>
        PlanRaster(theme.MaterialFor(bucket), bucket).Scaled(scale).Png();

    /// <summary>The views <see cref="ThemePng"/> answers: the cut plateau first, then one swatch per bucket.
    /// The buckets come from <see cref="ThemeBuckets.All"/> rather than a second list of the same words.</summary>
    public static readonly string[] ThemePngViews = ["section", .. ThemeBuckets.All];

    // The right half of any preview is team-owned land, the left neutral.
    private static int TeamOf(int x, int columns) => x < columns / 2 ? -1 : SampleTeam;

    /// <summary>
    /// The terrain every theme preview is cut from: two plateaus at different heights, void on both sides, five
    /// rows deep so the middle row's neighbours are real. That is the smallest shape in which all five buckets
    /// appear at once — the outer columns are void-facing edges (rim capping a full-height wall), the step
    /// between the plateaus is a terrain-facing edge (the <c>wallOnTerrainFaces</c> and <c>rimEdges</c> knobs
    /// are visible there and nowhere else: a void-only rim caps the outer columns and leaves the step bare),
    /// the plateau interiors are surface over fill, and the bottom course is bedrock. The profile is classified once by the real <see cref="TerrainProfile"/> rather than asserted, so
    /// the preview's geometry is the export's; it is theme-agnostic, so one instance serves every theme.
    /// </summary>
    private static class SampleTerrain
    {
        public const int Width = 16;
        public const int Depth = 5;
        /// <summary>The tallest course drawn — the high plateau's surface top.</summary>
        public const int Height = 13;
        private const int LowTop = 8;
        private const int StepAt = Width / 2;
        /// <summary>The row the section cuts along: the middle, so every neighbour it reads exists.</summary>
        public const int SectionRow = Depth / 2;

        public static TerrainProfile Profile { get; } = Build();

        private static TerrainProfile Build()
        {
            var world = new VoxelWorld();
            var surfaceTop = new Dictionary<(int X, int Z), int>();
            for (var x = 0; x < Width; x++)
            {
                var top = x < StepAt ? Height : LowTop;
                for (var z = 0; z < Depth; z++)
                {
                    for (var y = 0; y < top; y++) GroundWriter.Set(world, x, y, z, Blocks.Stone);
                    surfaceTop[(x, z)] = top;
                }
            }
            return new TerrainProfile(world, surfaceTop);
        }
    }
}
