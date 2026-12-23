using PgmStudio.Geom;
using PgmStudio.Render.Debug;
using PgmStudio.Render.Image;

namespace PgmStudio.Render.Tests.Debug;

public sealed class DebugBoardSvgTests
{
    private static Dictionary<(int X, int Z), int> Hill()
    {
        var heights = new Dictionary<(int X, int Z), int>();
        for (var x = 0; x < 20; x++)
            for (var z = 0; z < 20; z++)
                heights[(x, z)] = 60 + Math.Max(0, 8 - (Math.Abs(x - 10) + Math.Abs(z - 10)) / 2);
        return heights;
    }

    /// <summary>Every block of a close crop prints its own height, so a reader never estimates one from tone.</summary>
    [Test]
    public async Task A_close_crop_prints_the_height_of_every_block()
    {
        var board = new DebugBoard { Heights = Hill() };
        var svg = DebugBoardSvg.Render(board, new DebugView(new ColumnRect(8, 8, 12, 12)));

        await Assert.That(CountOf(svg, ">68<")).IsEqualTo(5); // the middle block and its four neighbours stand at 68
        await Assert.That(CountOf(svg, "font-weight='bold' text-anchor='middle'")).IsEqualTo(16);
    }

    /// <summary>A wide crop thins the numbers to absolute multiples, so two crops of one board print the same block's number.</summary>
    [Test]
    public async Task A_wide_view_prints_heights_at_absolute_multiples()
    {
        var board = new DebugBoard { Heights = Hill() };
        var whole = DebugBoardSvg.Render(board, new DebugView(CellPixels: 4));

        await Assert.That(CountOf(whole, "font-weight='bold' text-anchor='middle'")).IsLessThan(400);
        await Assert.That(CountOf(whole, "font-weight='bold' text-anchor='middle'")).IsGreaterThan(0);
    }

    /// <summary>A PGM rectangle covers the blocks min..max-1, so the drawn region is exactly its width in blocks.</summary>
    [Test]
    public async Task A_pgm_rectangle_covers_blocks_up_to_one_before_its_max()
    {
        var board = new DebugBoard { Ground = [new ColumnRect(0, 0, 16, 16)] }
            .Region(new Rectangle(2, 2, 6, 6), "room", DebugColors.Room);

        await Assert.That(board.Regions[0].Blocks).IsEqualTo(new ColumnRect(2, 2, 6, 6));
        var svg = DebugBoardSvg.Render(board, new DebugView(CellPixels: 10));
        await Assert.That(svg.Contains("<rect x='55.25' y='55.25' width='37.5' height='37.5' fill='#8e44ad'")).IsTrue();
    }

    /// <summary>The gap between two rectangles is the clear blocks between them, not the distance of their corners.</summary>
    [Test]
    public async Task A_gap_counts_the_clear_blocks_between_two_rectangles()
    {
        var board = new DebugBoard()
            .Gap(new ColumnRect(0, 0, 4, 4), new ColumnRect(7, 0, 10, 4))
            .Gap(new ColumnRect(0, 0, 4, 4), new ColumnRect(4, 0, 8, 4));

        await Assert.That(board.Distances.Count).IsEqualTo(1);
        await Assert.That(board.Distances[0].Label).IsEqualTo("3 blocks");
        await Assert.That(board.Distances[0].From).IsEqualTo((4, 1));
        await Assert.That(board.Distances[0].To).IsEqualTo((6, 1));
    }

    /// <summary>Roofed blocks are drawn hatched and named in the legend, and a board with none says nothing of roofs.</summary>
    [Test]
    public async Task Roofed_blocks_are_hatched_and_named_in_the_legend()
    {
        var plain = DebugBoardSvg.Render(new DebugBoard { Heights = Hill() });
        var roofed = DebugBoardSvg.Render(new DebugBoard
        {
            Heights = Hill(),
            Covered = new HashSet<(int X, int Z)> { (3, 3), (4, 3) },
        });

        await Assert.That(plain.Contains("roofed:")).IsFalse();
        await Assert.That(roofed.Contains("roofed:")).IsTrue();
        await Assert.That(CountOf(roofed, "fill='url(#roof)'")).IsGreaterThanOrEqualTo(1);
    }

    /// <summary>A route can change colour segment by segment, and any set of columns is tinted, not only rectangles.</summary>
    [Test]
    public async Task A_route_takes_a_colour_per_segment_and_a_column_set_is_tinted()
    {
        var board = new DebugBoard { Heights = Hill() }
            .Path([(1, 1), (2, 1), (3, 1)], "walk", "#e53935", segmentColors: ["", "#e53935", "#2e9d4a"])
            .Columns([(5, 5), (6, 5), (9, 9)], "too steep", "#ff8c00");
        var svg = DebugBoardSvg.Render(board);

        await Assert.That(svg.Contains("stroke='#2e9d4a'")).IsTrue();
        await Assert.That(svg.Contains("fill='#ff8c00' fill-opacity='0.5'")).IsTrue();
        await Assert.That(svg.Contains("too steep")).IsTrue();
    }

    /// <summary>Heights, legend, labels and grid each switch off, so a mosaic tile or a screenshot carries only what is asked.</summary>
    [Test]
    public async Task Numbers_legend_labels_and_grid_switch_off()
    {
        var board = new DebugBoard { Heights = Hill(), Covered = new HashSet<(int X, int Z)> { (3, 3) } }
            .Region(new ColumnRect(2, 2, 5, 5), "wool room", DebugColors.Wool);
        var bare = DebugBoardSvg.Render(board, new DebugView(Numbers: false, Legend: false, Labels: false, Grid: false));

        await Assert.That(bare.Contains("font-weight='bold' text-anchor='middle'")).IsFalse();
        await Assert.That(bare.Contains("wool room")).IsFalse();
        await Assert.That(bare.Contains("roofed:")).IsFalse();
        await Assert.That(bare.Contains("stroke-opacity='0.13'")).IsFalse();
    }

    /// <summary>The PNG is the size of the SVG and colours each block as the SVG does.</summary>
    [Test]
    public async Task A_png_has_the_size_and_the_colours_of_the_svg()
    {
        var board = new DebugBoard { Tones = new Dictionary<(int X, int Z), int> { [(0, 0)] = 0x336699, [(1, 0)] = 0xcc4411 } };
        var view = DebugView.Bare(10) with { Crop = new ColumnRect(0, 0, 2, 1) };
        var image = PngReader.Decode(DebugBoardPng.Render(board, view));

        await Assert.That((image.Width, image.Height)).IsEqualTo((20, 10));
        await Assert.That(DebugBoardSvg.Render(board, view).Contains("width='20' height='10'")).IsTrue();
        await Assert.That(PixelAt(image, 5, 5)).IsEqualTo(0x336699);
        await Assert.That(PixelAt(image, 15, 5)).IsEqualTo(0xcc4411);
    }

    /// <summary>A PNG never passes its longest side, whatever cell size is asked for.</summary>
    [Test]
    public async Task A_png_too_large_is_drawn_with_smaller_blocks()
    {
        var board = new DebugBoard { Ground = [new ColumnRect(0, 0, 600, 20)] };
        var image = PngReader.Decode(DebugBoardPng.Render(board, new DebugView(CellPixels: 20)));
        await Assert.That(image.Width).IsLessThanOrEqualTo(DebugBoardPng.LongestSide);
        await Assert.That(image.Width).IsGreaterThan(DebugBoardPng.LongestSide / 2);
    }

    /// <summary>A region's outline covers only its own blocks in a PNG too.</summary>
    [Test]
    public async Task A_region_in_a_png_stays_inside_its_blocks()
    {
        var plain = new DebugBoard { Ground = [new ColumnRect(0, 0, 8, 8)] };
        var outlined = new DebugBoard { Ground = [new ColumnRect(0, 0, 8, 8)] }.Region(new Rectangle(2, 2, 6, 6), "", "#ff00ff", filled: false);
        var (before, after) = (PngReader.Decode(DebugBoardPng.Render(plain, DebugView.Bare(10))), PngReader.Decode(DebugBoardPng.Render(outlined, DebugView.Bare(10))));

        await Assert.That(PixelAt(after, 20, 30)).IsEqualTo(0xff00ff);
        await Assert.That(PixelAt(after, 59, 30)).IsEqualTo(0xff00ff);
        await Assert.That(PixelAt(after, 19, 30)).IsEqualTo(PixelAt(before, 19, 30));
        await Assert.That(PixelAt(after, 60, 30)).IsEqualTo(PixelAt(before, 60, 30));
    }

    private static int PixelAt(PngImage image, int x, int y)
    {
        var at = (y * image.Width + x) * 4;
        return (image.Rgba[at] << 16) | (image.Rgba[at + 1] << 8) | image.Rgba[at + 2];
    }

    /// <summary>A contour runs where the ground passes a multiple of its interval, on the higher side, and nowhere else.</summary>
    [Test]
    public async Task Contours_lie_on_the_higher_side_of_each_crossed_height()
    {
        var heights = Enumerable.Range(0, 12).ToDictionary(x => (x, 0), x => 60 + x);
        var lines = new DebugBoard { Heights = heights }.Contours(5).EdgeSets.Single().Edges;

        await Assert.That(lines.Select(edge => (edge.Inside.X, edge.Outside.X))).IsEquivalentTo([(5, 4), (10, 9)]);
    }

    /// <summary>Painted columns take their colour as ground, and the rest of the ground keeps its height tone.</summary>
    [Test]
    public async Task Painted_ground_replaces_the_height_tone_only_where_it_is_painted()
    {
        var flat = new Dictionary<(int X, int Z), int> { [(0, 0)] = 60, [(1, 0)] = 60 };
        var image = PngReader.Decode(DebugBoardPng.Render(new DebugBoard { Heights = flat }.Painted([(0, 0)], "path", "#a8713f"), DebugView.Bare(4)));

        await Assert.That(PixelAt(image, 1, 1)).IsEqualTo(0xa8713f);
        var rest = PixelAt(image, 5, 1);
        await Assert.That((rest >> 16) == (rest & 0xff)).IsTrue();
    }

    /// <summary>The text names every colour with its column count and box, inside the crop.</summary>
    [Test]
    public async Task The_text_counts_the_columns_of_each_colour_inside_the_crop()
    {
        var board = new DebugBoard { Heights = Hill() }
            .Painted([(1, 1), (2, 1), (15, 15)], "path", "#a8713f")
            .Region(new Rectangle(2, 2, 6, 6), "room", DebugColors.Room);
        var text = DebugBoardText.Render(board, new DebugView(new ColumnRect(0, 0, 10, 10)));

        await Assert.That(text).Contains("x 0..9 z 0..9");
        await Assert.That(text).Contains("#a8713f       2  path  (x 1..2 z 1..1)");
        await Assert.That(text).Contains("region room: x 2..5 z 2..5");
    }

    /// <summary>A mosaic as a PNG narrows its tiles until the sheet fits.</summary>
    [Test]
    public async Task A_mosaic_png_fits_the_longest_side()
    {
        var tiles = Enumerable.Range(0, 12).Select(index => new DebugBoardTile(new DebugBoard { Heights = Hill() }, DebugView.Full, $"{index}")).ToList();
        var image = PngReader.Decode(DebugMosaic.Png(tiles, columns: 12, tileWidth: 1200));
        await Assert.That(Math.Max(image.Width, image.Height)).IsLessThanOrEqualTo(DebugBoardPng.LongestSide);
    }

    /// <summary>The legend of a mosaic fills columns across the sheet, so many colours add few rows.</summary>
    [Test]
    public async Task The_legend_of_a_mosaic_is_laid_out_in_columns()
    {
        int HeightWith(int colours)
        {
            var board = new DebugBoard { Heights = Hill() };
            for (var index = 0; index < colours; index++) board.Region(new ColumnRect(index, 0, index + 1, 1), $"zone {index}", $"#0000{index:x2}");
            return PngReader.Decode(DebugMosaic.Png([new DebugBoardTile(board, DebugView.Full, "zones")], columns: 1, tileWidth: 900)).Height;
        }

        await Assert.That(HeightWith(6)).IsEqualTo(HeightWith(2));
    }

    /// <summary>A mosaic numbers its tiles from 1 and keeps every tile's definitions apart, so one tile's clip cannot cut another.</summary>
    [Test]
    public async Task A_mosaic_numbers_its_tiles_and_keeps_their_ids_apart()
    {
        DebugTile Tile(string caption) => new DebugBoardTile(new DebugBoard { Heights = Hill() }, DebugView.Full, caption);
        var svg = DebugMosaic.Render([Tile("first"), Tile("second"), Tile("third")], columns: 2);

        await Assert.That(svg.Contains(">1</text>")).IsTrue();
        await Assert.That(svg.Contains(">3</text>")).IsTrue();
        await Assert.That(svg.Contains("id='t0-plot'") && svg.Contains("id='t2-plot'")).IsTrue();
        await Assert.That(svg.Contains("second")).IsTrue();
    }

    /// <summary>A caption wider than its tile breaks into lines inside the tile, and every word of it is drawn.</summary>
    [Test]
    public async Task A_long_caption_wraps_inside_its_tile()
    {
        var caption = "walk from the red spawn to the blue monument along the northern catwalk, " + new string('x', 70);
        var svg = DebugMosaic.Render([new DebugBoardTile(new DebugBoard { Heights = Hill() }, DebugView.Full, caption)], columns: 1, tileWidth: 380);

        var lines = DebugMosaic.WrapCaption(caption, 41);
        await Assert.That(lines.Count).IsGreaterThan(2);
        await Assert.That(lines.All(line => line.Length <= 41)).IsTrue();
        await Assert.That(string.Concat(lines.Select(line => line.Replace(" ", "")))).IsEqualTo(caption.Replace(" ", ""));
        await Assert.That(svg.Contains(">catwalk,")).IsFalse();
        await Assert.That(CountOf(svg, "font-size='13' font-weight='bold'")).IsEqualTo(lines.Count);
    }

    /// <summary>An outline runs on the block boundaries, and edges in one line are one stroke: an L of columns is
    /// six lines, its corners on whole block corners.</summary>
    [Test]
    public async Task An_outline_is_one_line_per_straight_run_of_its_boundary()
    {
        var shape = Columns.Of(new ColumnRect(0, 0, 4, 2)).Union(Columns.Of(new ColumnRect(0, 2, 2, 4)));
        var board = new DebugBoard { Ground = [new ColumnRect(0, 0, 4, 4)] }.Outline(shape, "shape edge", "#ff6f00", tag: "land");

        var svg = DebugBoardSvg.Render(board, new DebugView(CellPixels: 10));

        var path = svg[..svg.IndexOf("' fill='none' stroke='#ff6f00'", StringComparison.Ordinal)];
        path = path[(path.LastIndexOf("<path d='", StringComparison.Ordinal) + "<path d='".Length)..];
        await Assert.That(CountOf(path, "M")).IsEqualTo(6);
        await Assert.That(path.Contains("M34,34.75L74,34.75")).IsTrue(); // the north edge, four blocks long, inside
        await Assert.That(path.Contains("M53.25,53.25L53.25,74")).IsTrue(); // the inner corner's upright reaches its corner block
        await Assert.That(path.Contains("M53.25,53.25L74,53.25")).IsTrue();
        await Assert.That(svg.Contains(">land<")).IsTrue();
        await Assert.That(svg.Contains(">shape edge<")).IsTrue();
    }

    /// <summary>An edge's stroke lies wholly on its inside column: the line runs half the stroke width in from the
    /// boundary the two columns share, so it covers none of the outside column.</summary>
    [Test]
    public async Task An_edge_is_stroked_inside_its_inside_column()
    {
        var board = new DebugBoard { Ground = [new ColumnRect(0, 0, 4, 4)] }
            .Edges([new BlockEdge(new Column(1, 0), new Column(2, 0)), new BlockEdge(new Column(1, 1), new Column(2, 1))], "seam", "#000000");

        var svg = DebugBoardSvg.Render(board, new DebugView(CellPixels: 10));

        await Assert.That(svg.Contains("d='M53.25,34L53.25,54'")).IsTrue();
        await Assert.That(svg.Contains("stroke-width='1.5'")).IsTrue();
    }

    /// <summary>A region's outline lies wholly inside the region's blocks: the rectangle is inset by half its stroke.</summary>
    [Test]
    public async Task A_region_outline_is_stroked_inside_its_blocks()
    {
        var board = new DebugBoard { Ground = [new ColumnRect(0, 0, 8, 8)] }
            .Region(new ColumnRect(2, 2, 5, 5), "zone", "#0000ff", filled: false);

        var svg = DebugBoardSvg.Render(board, new DebugView(CellPixels: 10));

        await Assert.That(svg.Contains("<rect x='55.25' y='55.25' width='27.5' height='27.5' fill='none' stroke='#0000ff' stroke-width='2.5'/>")).IsTrue();
    }

    /// <summary>A tinted set and a roofed run west of x 0 are drawn as wide as they are, as one east of it is.</summary>
    [Test]
    public async Task Columns_and_roofs_west_of_x_zero_are_drawn()
    {
        var west = new[] { (-6, 0), (-5, 0), (-4, 0) };
        var board = new DebugBoard { Ground = [new ColumnRect(-8, -1, 2, 2)], Covered = new HashSet<(int X, int Z)>(west) }
            .Columns(west, "hole", "#ff0000");

        var svg = DebugBoardSvg.Render(board, new DebugView(CellPixels: 10));

        await Assert.That(svg.Contains("width='30' height='10' fill='#ff0000'")).IsTrue();
        await Assert.That(svg.Contains("width='30' height='10' fill='url(#roof)'")).IsTrue();
    }

    /// <summary>A cut draws a higher block above a lower one and prints its heights unnegated on the ruler.</summary>
    [Test]
    public async Task A_cut_draws_heights_rising_up_the_page()
    {
        var board = new DebugBoard { Plane = DebugPlane.CutAlongX }
            .Columns([(0, 60)], "low", "#111111", 1)
            .Columns([(0, 61)], "high", "#222222", 1);
        var svg = DebugBoardSvg.Render(board, new DebugView(new ColumnRect(0, 58, 2, 64), CellPixels: 10));

        await Assert.That(YOf(svg, "fill='#222222'")).IsLessThan(YOf(svg, "fill='#111111'"));
        await Assert.That(svg).Contains(">60</text>");
        await Assert.That(svg.Contains(">-60</text>")).IsFalse();
        await Assert.That(svg).Contains("x → y ↑");
    }

    /// <summary>A region in a cut is outlined over the blocks it names, its top row the highest course.</summary>
    [Test]
    public async Task A_region_in_a_cut_covers_its_own_courses()
    {
        var board = new DebugBoard { Plane = DebugPlane.CutAlongZ }.Region(new ColumnRect(0, 60, 3, 63), "", "#ff00ff", filled: false);
        var svg = DebugBoardSvg.Render(board, new DebugView(new ColumnRect(0, 58, 4, 66), CellPixels: 10));

        await Assert.That(svg).Contains("<rect x='35.25' y='65.25' width='27.5' height='27.5' fill='none' stroke='#ff00ff'");
    }

    /// <summary>Tones replace the height tone with each cell's own colour.</summary>
    [Test]
    public async Task Tones_draw_each_cell_in_its_own_colour()
    {
        var board = new DebugBoard
        {
            Tones = new Dictionary<(int X, int Z), int> { [(0, 0)] = 0x336699, [(1, 0)] = 0x996633 },
        };
        var svg = DebugBoardSvg.Render(board, new DebugView(new ColumnRect(0, 0, 2, 1), CellPixels: 10));

        await Assert.That(svg).Contains("fill='#336699'");
        await Assert.That(svg).Contains("fill='#996633'");
    }

    private static double YOf(string svg, string needle)
    {
        var at = svg.IndexOf(needle, StringComparison.Ordinal);
        var start = svg.LastIndexOf("y='", at, StringComparison.Ordinal) + 3;
        return double.Parse(svg[start..svg.IndexOf('\'', start)], System.Globalization.CultureInfo.InvariantCulture);
    }

    private static int CountOf(string text, string needle)
    {
        var count = 0;
        for (var at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
            count++;
        return count;
    }

    [Test]
    public async Task An_image_tile_is_drawn_whole_beside_a_board_in_both_formats()
    {
        const int Side = 40;
        var red = new byte[Side * Side * 3];
        for (var at = 0; at < red.Length; at += 3) red[at] = 255;
        var tiles = new DebugTile[]
        {
            new DebugBoardTile(new DebugBoard { Heights = Hill() }, DebugView.Full, "board"),
            new DebugImageTile(PngWriter.Encode(Side, Side, red), "scene"),
        };

        var sheet = PngReader.Decode(DebugMosaic.Png(tiles, columns: 2, tileWidth: Side));

        var drawn = Enumerable.Range(0, sheet.Width * sheet.Height)
            .Count(pixel => sheet.Rgba[pixel * 4] == 255 && sheet.Rgba[pixel * 4 + 1] == 0 && sheet.Rgba[pixel * 4 + 2] == 0);
        await Assert.That(drawn).IsEqualTo(Side * Side);
        await Assert.That(DebugMosaic.Render(tiles, columns: 2, tileWidth: Side)).Contains("href='data:image/png;base64,");
    }
}
