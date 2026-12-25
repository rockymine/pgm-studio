using System.Globalization;
using System.Text;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Render.Colour;
using PgmStudio.Render.Image;

namespace PgmStudio.Render.Isometric;

/// <summary>
/// A built board drawn from above at 2:1 as cubes painted back to front, from one of its four corners: the
/// isometric, every block; the x-ray, only the blocks that line a void the ground roofs, with its ceiling lifted
/// off so the underground is seen into from above; and the void scan, what covered space the board holds, how big, and which
/// of it nothing can walk into. Drawn off the world block by block in the colour the 3-D preview gives it, so what
/// is drawn is what was built. Both pictures take a box, and draw only what is inside it.
///
/// <para>The camera sits at (+∞, +∞, +∞) and never moves; turning the board a quarter at a time about the
/// vertical is what turns the view, so one projection looks from all four corners.</para>
/// </summary>
public static class BoardIsometric
{
    /// <summary>One roofed void: air with solid over it in its own column, and the air that runs into it.</summary>
    /// <param name="Cells">How many blocks of air it holds.</param>
    /// <param name="Min">Its least corner, in the world's own blocks.</param>
    /// <param name="Max">Its greatest corner.</param>
    /// <param name="Sealed">Whether no air under the open sky reaches it.</param>
    /// <param name="Underground">Whether a block of the ground stands over some of its air.</param>
    public sealed record Cavity(int Cells, BlockPlace Min, BlockPlace Max, bool Sealed,
                                bool Underground);

    /// <summary>The smallest roofed void worth naming, in blocks of air.</summary>
    public const int SmallestCavity = 6;

    /// <summary>The tallest run of air a room is. Past it the air is what a cloud, a sky-written letter or an
    /// observer stand roofs, which covers everything under it without being a ceiling.</summary>
    public const int TallestRoom = 24;

    /// <summary>The corners the camera stands at, in the order a quarter turn of the board takes it round —
    /// the south-east, over +x and +z, first.</summary>
    public static readonly IReadOnlyList<string> Corners = ["south-east", "north-east", "north-west", "south-west"];

    // A face keeps the block's own colour on top and falls away on the two flanks, rather than the top being
    // lit: a sculpture in quartz is near white already, and lifting its top flattens it into a silhouette.
    private const double TopLight = 1.0, RightLight = 0.78, LeftLight = 0.55;

    private const int BackgroundRgb = 0xF7F7F4, CaptionRgb = 0x6E6E76, Margin = 30, Foot = 26, CaptionPixel = 2;

    /// <summary>The board from above as a PNG, or null where nothing is drawn.</summary>
    /// <param name="quarter">Which of <see cref="Corners"/> the camera stands at.</param>
    /// <param name="scale">Half a cube's width in pixels.</param>
    /// <param name="within">The box that is drawn, or null for the whole board.</param>
    public static byte[]? Isometric(VoxelWorld world, int quarter, int scale, string name, BlockCuboid? within = null)
    {
        var blocks = Turn(Coloured(world, within), quarter);
        if (blocks.Count == 0) return null;
        var shown = blocks.Where(block => Shows(blocks, block.Key)).ToDictionary();
        return Paint(shown, scale, $"{name} - isometric from the {Corners[Quarter(quarter)]}{Framed(within)}");
    }

    /// <summary>The blocks round every <see cref="Cavity.Underground"/> void without its ceiling, or null where there are none.</summary>
    /// <param name="ground">The blocks of the ground, or null where nothing tells them apart.</param>
    /// <param name="within">The drawn box; the voids are the whole board's.</param>
    public static (byte[] Png, IReadOnlyList<Cavity> Cavities)? XRay(
        VoxelWorld world, IReadOnlySet<BlockPlace>? ground, int quarter, int scale, string name,
        BlockCuboid? within = null)
    {
        var (blocks, found) = Found(world, ground);
        if (blocks.Count == 0) return null;
        var air = found.Where(entry => entry.Cavity.Underground).SelectMany(entry => entry.Air).ToHashSet();

        var lining = new Dictionary<BlockPlace, int>();
        foreach (var hollow in air)
            foreach (var cell in BlockStep.Faces.Select(face => face.From(hollow)))
                if (blocks.TryGetValue(cell, out var rgb)
                    && (within is not { } box || box.Contains(cell.X, cell.Y, cell.Z))
                    && !(air.Contains((cell.X, cell.Y - 1, cell.Z)) && !air.Contains((cell.X, cell.Y + 1, cell.Z))))
                    lining[cell] = rgb;
        if (lining.Count == 0) return null;

        var turned = Turn(lining, quarter);
        var shown = turned.Where(block => Shows(turned, block.Key)).ToDictionary();
        var cavities = found.Select(entry => entry.Cavity).ToList();
        var caption = $"{name} - x-ray from the {Corners[Quarter(quarter)]}{Framed(within)} - {Summary(cavities)}";
        return (Paint(shown, scale, caption), cavities);
    }

    /// <summary>The void scan as text: every roofed void the board holds, largest first, with its size, its
    /// bounds and whether anything can walk into it.</summary>
    public static string VoidText(IReadOnlyList<Cavity> cavities, int blocks)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"roofed voids  {cavities.Count}  ({cavities.Count(cavity => cavity.Sealed)} sealed)  of {blocks} blocks\n");
        text.Append(CultureInfo.InvariantCulture,
            $"a void is air with solid over it in its own column, {SmallestCavity} blocks or more, no run taller than {TallestRoom}\n\n");
        if (cavities.Count == 0) return text.Append("nothing roofed\n").ToString();
        text.Append("cells   x range          y range      z range          roofed by  reached\n");
        foreach (var cavity in cavities)
            text.Append(CultureInfo.InvariantCulture,
                $"{cavity.Cells,5}   {cavity.Min.X,5}..{cavity.Max.X,-6}  {cavity.Min.Y,4}..{cavity.Max.Y,-5}  "
                + $"{cavity.Min.Z,5}..{cavity.Max.Z,-6}  {(cavity.Underground ? "ground   " : "a build  ")}  "
                + $"{(cavity.Sealed ? "SEALED - nothing walks in" : "open")}\n");
        return text.ToString();
    }

    /// <summary>Every roofed void of the board, largest first, and how many blocks it holds.</summary>
    /// <param name="ground">The blocks of the ground, or null where nothing tells them apart.</param>
    public static (IReadOnlyList<Cavity> Cavities, int Blocks) Scan(
        VoxelWorld world, IReadOnlySet<BlockPlace>? ground)
    {
        var (blocks, found) = Found(world, ground);
        return ([.. found.Select(entry => entry.Cavity)], blocks.Count);
    }

    private static (Dictionary<BlockPlace, int> Blocks,
                    List<(Cavity Cavity, HashSet<BlockPlace> Air)> Found) Found(
        VoxelWorld world, IReadOnlySet<BlockPlace>? ground)
    {
        var blocks = Coloured(world, within: null);
        return (blocks, blocks.Count == 0 ? [] : Voids(blocks, ground));
    }

    /// <summary>The voids in a caption's words — the pixel font has no comma, and the bounds are the text
    /// twin's to give.</summary>
    private static string Summary(IReadOnlyList<Cavity> cavities) => cavities.Count == 0
        ? "nothing roofed"
        : string.Create(CultureInfo.InvariantCulture,
            $"{cavities.Count} roofed voids - {cavities.Count(cavity => cavity.Sealed)} sealed");

    /// <summary>The box a picture was framed to, in a caption's words; nothing for the whole board.</summary>
    private static string Framed(BlockCuboid? within) => within is not { } box
        ? ""
        : string.Create(CultureInfo.InvariantCulture,
            $" - x {box.MinX}..{box.LastX} y {box.MinY}..{box.LastY} z {box.MinZ}..{box.LastZ}");

    private static readonly int[] MoldColours = [0xC8603C, 0x3C7EC8, 0x57A043, 0xC8A32E, 0x8A5BB5, 0x2F9E94, 0xC0527A, 0x7A7A7A];

    /// <summary>What was taken away, solid, one colour an entry.</summary>
    /// <returns>The picture, or null where the box holds no block.</returns>
    /// <param name="removed">The blocks each piece took away, a piece and its copies as one entry.</param>
    /// <param name="quarter">Which of <see cref="Corners"/> the camera stands at.</param>
    /// <param name="scale">Half a cube's width in pixels.</param>
    /// <param name="upsideDown">Whether the lowest block is drawn highest.</param>
    /// <param name="within">The box that is drawn, or null for the whole board.</param>
    public static byte[]? Mold(IReadOnlyList<IReadOnlyCollection<BlockPlace>> removed,
        int quarter, int scale, string name, bool upsideDown, BlockCuboid? within = null)
    {
        var coloured = new Dictionary<BlockPlace, int>();
        for (var index = 0; index < removed.Count; index++)
            foreach (var cell in removed[index])
                if (within is not { } box || box.Contains(cell.X, cell.Y, cell.Z))
                    coloured[upsideDown ? new BlockPlace(cell.X, -cell.Y, cell.Z) : cell] = MoldColours[index % MoldColours.Length];
        if (coloured.Count == 0) return null;
        var turned = Turn(coloured, quarter);
        var shown = turned.Where(block => Shows(turned, block.Key)).ToDictionary();
        var view = upsideDown ? "mold upside down" : "mold";
        return Paint(shown, scale, $"{name} - {view} from the {Corners[Quarter(quarter)]}{Framed(within)}");
    }

    /// <summary>For each piece, how many blocks it took away, between which heights, and its floor's columns by height.</summary>
    public static string MoldText(IReadOnlyList<(string Piece, IReadOnlyCollection<BlockPlace> Blocks)> removed)
    {
        var text = new StringBuilder("blocks taken away, and the floor: the columns by the height of their lowest taken block\n\n");
        foreach (var (piece, blocks) in removed)
        {
            var floor = blocks.GroupBy(cell => (cell.X, cell.Z)).Select(column => column.Min(cell => cell.Y))
                .GroupBy(height => height).OrderBy(height => height.Key);
            text.Append(CultureInfo.InvariantCulture,
                $"{piece}  {blocks.Count} blocks  y {blocks.Min(cell => cell.Y)}..{blocks.Max(cell => cell.Y)}\n  floor  ");
            text.AppendJoin(", ", floor.Select(height => $"y{height.Key} x{height.Count()}")).Append('\n');
        }
        return text.ToString();
    }

    // ── the blocks ─────────────────────────────────────────────────────────────────

    private static Dictionary<BlockPlace, int> Coloured(VoxelWorld world, BlockCuboid? within)
    {
        var blocks = new Dictionary<BlockPlace, int>();
        foreach (var (x, z, runs) in WorldColumns.Of(world, within))
        {
            var biome = world.GetBiome(x, z);
            foreach (var run in runs)
            {
                var rgb = BiomeColours.PackedRgb(run.BlockId, run.BlockData, biome, x, z);
                for (var y = run.YBottom; y <= run.YTopCourse; y++) blocks[(x, y, z)] = rgb;
            }
        }
        return blocks;
    }

    private static int Quarter(int quarter) => ((quarter % 4) + 4) % 4;

    private static Dictionary<BlockPlace, int> Turn(Dictionary<BlockPlace, int> blocks, int quarter)
    {
        var turn = Turns.Quarters(quarter);
        var turned = new Dictionary<BlockPlace, int>(blocks.Count);
        foreach (var ((x, y, z), rgb) in blocks)
        {
            var (turnedX, turnedZ) = turn.Direction(x, z);
            turned[(turnedX, y, turnedZ)] = rgb;
        }
        return turned;
    }

    private static readonly BlockStep[] SeenFaces = [new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)];

    private static bool Shows<T>(Dictionary<BlockPlace, T> blocks, BlockPlace cell)
    {
        foreach (var face in SeenFaces)
            if (!blocks.ContainsKey(face.From(cell))) return true;
        return false;
    }

    // ── painting ───────────────────────────────────────────────────────────────────

    private static byte[] Paint(Dictionary<BlockPlace, int> shown, int scale, string caption)
    {
        int across = scale, down = Math.Max(1, scale / 2), up = scale;
        int leftmost = int.MaxValue, rightmost = int.MinValue, topmost = int.MaxValue, bottommost = int.MinValue;
        foreach (var cell in shown.Keys)
        {
            var (x, y) = Drawn(cell);
            leftmost = Math.Min(leftmost, x);
            rightmost = Math.Max(rightmost, x);
            topmost = Math.Min(topmost, y);
            bottommost = Math.Max(bottommost, y);
        }
        (leftmost, rightmost, topmost, bottommost) = (leftmost - across, rightmost + across, topmost - up, bottommost + 2 * down);

        // A caption wider than the drawing is set at half size rather than stretching the picture round it.
        var drawn = rightmost - leftmost + Margin * 2;
        var captionPixel = Raster.TextWidth(caption, CaptionPixel) + Margin * 2 <= drawn ? CaptionPixel : 1;
        var width = Math.Max(drawn, Margin * 2 + Raster.TextWidth(caption, captionPixel));
        var height = bottommost - topmost + Margin * 2 + Foot;
        var pixels = new byte[width * height * 3];
        Raster.FillRect(pixels, width, height, 0, 0, width, height, BackgroundRgb);

        (double Light, List<(int Row, int Left, int Right)> Spans)[] faces =
        [
            (TopLight, Spans([(0, -up), (across, down - up), (0, 2 * down - up), (-across, down - up)])),
            (RightLight, Spans([(across, down - up), (across, down), (0, 2 * down), (0, 2 * down - up)])),
            (LeftLight, Spans([(-across, down - up), (-across, down), (0, 2 * down), (0, 2 * down - up)])),
        ];
        int originX = Margin - leftmost, originY = Margin - topmost;
        foreach (var cell in shown.Keys.OrderBy(cell => cell.X + cell.Y + cell.Z))
        {
            var (drawnX, drawnY) = Drawn(cell);
            int anchorX = originX + drawnX, anchorY = originY + drawnY;
            foreach (var (light, spans) in faces)
            {
                var face = Shade(shown[cell], light);
                foreach (var (row, left, right) in spans)
                    for (var column = left; column < right; column++)
                    {
                        int pixelX = anchorX + column, pixelY = anchorY + row;
                        if (pixelX < 0 || pixelY < 0 || pixelX >= width || pixelY >= height) continue;
                        Raster.Set(pixels, width, pixelX, pixelY, face);
                    }
            }
        }
        Raster.DrawText(pixels, width, height, Margin, height - Foot + 6, caption, CaptionRgb, captionPixel);
        return PngWriter.Encode(width, height, pixels);

        (int X, int Y) Drawn(BlockPlace cell) => ((cell.X - cell.Z) * across, (cell.X + cell.Z) * down - cell.Y * up);
    }

    /// <summary>The rows and runs a polygon fills, relative to its own origin, the right end exclusive — a cube
    /// face is filled once here and stamped at every cube.</summary>
    private static List<(int Row, int Left, int Right)> Spans((int X, int Y)[] points)
    {
        var spans = new List<(int Row, int Left, int Right)>();
        int lowest = points.Min(point => point.Y), highest = points.Max(point => point.Y);
        for (var row = lowest; row <= highest + 1; row++)
        {
            var centre = row + 0.5;
            var crossings = new List<double>();
            for (var index = 0; index < points.Length; index++)
            {
                var (fromX, fromY) = points[index];
                var (toX, toY) = points[(index + 1) % points.Length];
                if ((fromY <= centre && centre < toY) || (toY <= centre && centre < fromY))
                    crossings.Add(fromX + (centre - fromY) * (toX - fromX) / (toY - fromY));
            }
            crossings.Sort();
            for (var index = 0; index + 1 < crossings.Count; index += 2)
            {
                int left = (int)Math.Floor(crossings[index] + 0.5), right = (int)Math.Floor(crossings[index + 1] + 0.5);
                if (right > left) spans.Add((row, left, right));
            }
        }
        return spans;
    }

    private static int Shade(int rgb, double light) =>
        (Channel(rgb >> 16, light) << 16) | (Channel(rgb >> 8, light) << 8) | Channel(rgb, light);

    private static int Channel(int value, double light) => Math.Clamp((int)((value & 0xFF) * light), 0, 255);

    // ── the void scan ──────────────────────────────────────────────────────────────

    private static List<(Cavity Cavity, HashSet<BlockPlace> Air)> Voids(
        Dictionary<BlockPlace, int> blocks, IReadOnlySet<BlockPlace>? ground)
    {
        var columns = new Dictionary<Column, List<int>>();
        foreach (var (x, y, z) in blocks.Keys)
        {
            if (!columns.TryGetValue((x, z), out var heights)) columns[(x, z)] = heights = [];
            heights.Add(y);
        }
        foreach (var heights in columns.Values) heights.Sort();

        var plan = ColumnRect.Around(columns.Keys).Grown(1);
        var lowY = columns.Values.Min(heights => heights[0]) - 1;
        var box = plan.Box(lowY, columns.Values.Max(heights => heights[^1]) + 1);
        int plane = plan.Area, size = box.Size.Volume;

        const byte Solid = 1, Roofed = 2, Held = 3;
        var state = new byte[size];
        var sky = new byte[size];
        Array.Fill(sky, (byte)1);
        var hollow = new List<int>();
        var roofed = new List<int>();
        foreach (var ((x, z), heights) in columns)
        {
            var column = plan.IndexOf((x, z));
            int low = heights[0], high = heights[^1];
            for (var y = low; y <= high; y++) sky[(y - lowY) * plane + column] = 0;
            foreach (var y in heights) state[(y - lowY) * plane + column] = Solid;
            for (var index = 0; index + 1 < heights.Count; index++)
            {
                int below = heights[index], above = heights[index + 1];
                if (above - below == 1) continue;
                var room = above - below - 1 <= TallestRoom;
                for (var y = below + 1; y < above; y++)
                {
                    var at = (y - lowY) * plane + column;
                    hollow.Add(at);
                    if (!room) continue;
                    roofed.Add(at);
                    state[at] = Roofed;
                }
            }
        }

        var corner = new BlockPlace(box.MinX, box.MinY, box.MinZ);
        int[] steps = [.. BlockStep.Faces.Select(face => box.IndexOf(face.From(corner)) - box.IndexOf(corner))];
        var flooding = new Stack<int>(hollow.Where(index => steps.Any(step => sky[index + step] == 1)).ToList());
        foreach (var index in flooding) sky[index] = 1;
        while (flooding.Count > 0)
        {
            var index = flooding.Pop();
            foreach (var step in steps)
            {
                var ahead = index + step;
                if (sky[ahead] == 0 && state[ahead] != Solid)
                {
                    sky[ahead] = 1;
                    flooding.Push(ahead);
                }
            }
        }

        var found = new List<(Cavity Cavity, HashSet<BlockPlace> Air)>();
        roofed.Sort();
        foreach (var start in roofed)
        {
            if (state[start] != Roofed) continue;
            state[start] = Held;
            var pending = new Stack<int>([start]);
            var held = new List<int>();
            while (pending.Count > 0)
            {
                var index = pending.Pop();
                held.Add(index);
                foreach (var step in steps)
                {
                    var ahead = index + step;
                    if (ahead < 0 || ahead >= size || state[ahead] != Roofed) continue;
                    state[ahead] = Held;
                    pending.Push(ahead);
                }
            }
            if (held.Count < SmallestCavity) continue;

            var air = held.Select(box.At).ToHashSet();
            found.Add((new Cavity(air.Count,
                (air.Min(cell => cell.X), air.Min(cell => cell.Y), air.Min(cell => cell.Z)),
                (air.Max(cell => cell.X), air.Max(cell => cell.Y), air.Max(cell => cell.Z)),
                !held.Any(index => sky[index] == 1),
                ground is null || air.Any(cell => ground.Contains((cell.X, cell.Y + 1, cell.Z)))), air));
        }
        // Stable, so two voids of one size keep the order the scan met them in and a world reads back the
        // same way twice.
        return [.. found.OrderByDescending(entry => entry.Cavity.Cells)];
    }
}
