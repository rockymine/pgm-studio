using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Image;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Eye;

/// <summary>Where an eye stands and where it looks. <paramref name="Yaw"/> is the game's own: 0 looks south
/// (+z), 90 west (−x), 180 north, −90 east, within (−180, 180]. <paramref name="Pitch"/> is degrees below the horizon, negative
/// looking up. <paramref name="Fov"/> is the horizontal field of view in degrees.</summary>
public readonly record struct EyeCamera(double X, double Y, double Z, double Yaw, double Pitch, double Fov = 70);

/// <summary>What one pixel's ray hits, <paramref name="Ground"/> the highest ground at or below it, or null.</summary>
public readonly record struct EyeHit(BlockPlace Block, BlockPlace? Ground);

/// <summary>The ground a set of rays hit, each column at its highest hit, <paramref name="OverVoid"/> where the
/// others reach ground level.</summary>
public sealed record EyeArea(IReadOnlyDictionary<Column, int> Columns, int Sky,
                             IReadOnlyDictionary<Column, int> OverVoid);

/// <summary>One block and the share of the picture's pixels it fills.</summary>
public readonly record struct SeenBlock(int Id, int Data, double Share);

/// <summary>A drawn picture and what is in it: <paramref name="Rgb"/> three bytes a pixel, the blocks hit by
/// share of the frame, the share that is sky, and the share drawn in a palette colour because no sprite
/// names that block.</summary>
public sealed record EyePicture(int Width, int Height, byte[] Rgb, IReadOnlyList<SeenBlock> Seen,
                                double Sky, double Untextured)
{
    public byte[] Png() => PngWriter.Encode(Width, Height, Rgb);
}

/// <summary>
/// A built world seen from a player's eye, drawn with the game's own block sprites.
///
/// <para>Every other read draws a block as one colour, which is the right answer for a plan and the wrong
/// one for a finish: two noisy blocks of one colour are one calm grey in a flat picture and static on the
/// ground, and the sprite is what a player looks at. This draws the sprite, in perspective, at the height a
/// player's eye stands — and <c>flat</c> draws the same frame with every sprite replaced by its own mean, so
/// the difference texture makes is itself a picture.</para>
///
/// <para>A ray is walked cell by cell through a dense copy of the world. A cube shows the sprite of the face
/// the ray entered through, shaded by which way that face points; a plant is two crossed quads; a texel
/// with no alpha lets the ray through, which is what makes leaves and glass read as they do. A slab, a
/// stair, a fence, a pane, a wall or a chest fills only the boxes <see cref="BlockShape"/> names for it, a
/// fence, a pane or a wall reaching out to the neighbours it meets, and a chest wearing its front on the side
/// it looks toward. A torch is crossed quads like a plant; a carpet, a wire, a ladder, a vine, a lily pad, a
/// rail and a pressure plate are sheets, and a door, a trapdoor, a sign, a button, a lever and a flower pot are
/// boards and boxes of their own, all drawn but neither stood on nor in the way of a line of sight. A hopper,
/// a cauldron, an anvil, a bed, a cake, a snow layer and the like are boxes with body to them. Far ground fades into the sky,
/// and a block no sprite is named for is drawn in its palette colour and counted as such.</para>
/// </summary>
public sealed class EyeScene
{
    private const int SkyRgb = 0x9EC0F2;
    /// <summary>How far a ray is followed once it is in the world: sixteen chunks of render distance, with no
    /// fog before it — the game as it is played with fog off. Counted from where the ray enters the world's box,
    /// so an eye raised over the board sees as far into it as one standing on it.</summary>
    private const double FarEnough = 256;

    /// <summary>How far over a thing's top a framing eye rises, looking for a place in the air that sees it.</summary>
    private const int HoverHighest = 43;

    private readonly ushort[] _cells;
    private readonly Material[] _materials;

    private readonly BlockCuboid _box;
    private readonly Column _corner;
    private readonly IReadOnlyDictionary<Column, CourseSet> _floating;

    /// <summary>How one block is drawn. <paramref name="Solid"/> is whether it stands in the way — a cube or a
    /// shape with body to it, not a plant or a sheet — and <paramref name="Ground"/> whether it is solid ground
    /// a player stands on rather than a tree's crown.</summary>
    private sealed record Material(int Id, int Data, FaceForm Form, BlockSprite? Top, BlockSprite? Side,
                                   bool Untextured, bool Solid, bool Ground, CellBox[]? Boxes, Grain Grain,
                                   BlockSprite? Front = null, Side Facing = Side.North);

    private EyeScene(ushort[] cells, Material[] materials, BlockCuboid box, Column corner,
                     IReadOnlyDictionary<Column, CourseSet>? floating)
    {
        _floating = floating ?? new Dictionary<Column, CourseSet>();
        _cells = cells; _materials = materials;
        _box = box; _corner = corner;
    }

    /// <summary>The world ready to be looked at, <paramref name="flat"/> in each sprite's mean colour.</summary>
    /// <param name="floating">Courses that are drawn and are no ground.</param>
    public static EyeScene Of(VoxelWorld world, BlockTextureSet textures, bool flat = false,
                              IReadOnlyDictionary<Column, CourseSet>? floating = null)
    {
        if (world.ChunkBounds is not { } bounds) return new EyeScene([], [null!], default, default, floating);
        var topSection = world.Chunks.Values.Max(chunk => Array.FindLastIndex(chunk.Ids, section => section is not null));
        var corner = new Column(bounds.MinX, bounds.MinZ);
        var box = new BlockCuboid(0, 0, 0, bounds.Width, Math.Min(VoxelWorld.MaxHeight, (topSection + 1) * 16 + 16), bounds.Depth);

        var cells = new ushort[box.Size.Volume];
        var materials = new List<Material> { null! };
        var index = new Dictionary<(int Id, int Data, uint Tint, Joins Joins), ushort>();
        var sprites = new BlockSprites(textures, flat);
        var joining = new List<BlockPlace>();

        foreach (var ((chunkX, chunkZ), chunk) in world.Chunks)
        {
            var square = ColumnRect.FromSize(chunkX, chunkZ, 1, 1).Scaled(16);
            for (var sy = 0; sy < chunk.Ids.Length; sy++)
            {
                if (chunk.Ids[sy] is not { } ids) continue;
                var data = chunk.Data[sy];
                for (var i = 0; i < 4096; i++)
                {
                    int id = ids[i];
                    if (id == 0) continue;
                    var column = square.At(i & 255);
                    var ((x, z), y) = (column, sy * 16 + (i >> 8));
                    int nibble = data?[i] ?? 0;
                    if (Blocks.Is(id, BlockTag.Door))
                    {
                        var (otherId, otherData) = world.GetBlock(x, y + ((nibble & 8) != 0 ? -1 : 1), z);
                        nibble = BlockShape.DoorData(nibble, otherId == id ? otherData : 0);
                    }
                    var faces = id == 175 && (nibble & 8) != 0
                        ? BlockFaces.UpperHalf(world.GetBlock(x, y - 1, z).Data)
                        : id is Blocks.StandingBanner or Blocks.WallBanner && BannerColor(chunk, (x, y, z)) is { } dye
                            ? BlockFaces.Banner(dye)
                            : BlockFaces.Of(id, nibble);
                    if (faces is { Form: FaceForm.Hidden }) continue;
                    var tint = Tint(faces, id, nibble, world.GetBiome(x, z), x, z);
                    if (!index.TryGetValue((id, nibble, tint, Joins.None), out var slot))
                    {
                        slot = (ushort)materials.Count;
                        index[(id, nibble, tint, Joins.None)] = slot;
                        materials.Add(Describe(id, nibble, faces, tint, sprites));
                    }
                    var (localX, localZ) = corner.OffsetTo(column);
                    cells[box.IndexOf((localX, y, localZ))] = slot;
                    if (BlockShape.Joining(id) != JoinKind.None) joining.Add((localX, y, localZ));
                }
            }
        }
        Join(cells, materials, index, joining, box);
        return new EyeScene(cells, [.. materials], box, corner, floating);
    }

    private static void Join(ushort[] cells, List<Material> materials,
        Dictionary<(int Id, int Data, uint Tint, Joins Joins), ushort> index, List<BlockPlace> joining,
        BlockCuboid box)
    {
        Material? Neighbour(BlockPlace of, Side side) =>
            of.Column.Toward(side) is var at && box.Contains(at.X, of.Y, at.Z)
                && cells[box.IndexOf((at.X, of.Y, at.Z))] is var slot and > 0 ? materials[slot] : null;

        var tints = index.ToDictionary(entry => entry.Value, entry => entry.Key.Tint);
        var updates = new List<(int Cell, ushort Slot)>();
        foreach (var block in joining)
        {
            var at = box.IndexOf(block);
            var material = materials[cells[at]];
            var kind = BlockShape.Joining(material.Id);
            var joins = kind != JoinKind.Stair ? Joins.None
                : BlockShape.StairCorner(material.Data, side => Neighbour(block, side) is { } next
                    && BlockShape.Joining(next.Id) == JoinKind.Stair ? next.Data : null);
            foreach (var (join, side) in (ReadOnlySpan<(Joins, Side)>)
                     [(Joins.North, Side.North), (Joins.South, Side.South), (Joins.West, Side.West), (Joins.East, Side.East)])
                if (kind != JoinKind.Stair && Neighbour(block, side) is { } neighbour
                    && BlockShape.Meets(kind, neighbour.Id, neighbour is { Form: FaceForm.Cube, Boxes: null }))
                    joins |= join;
            if (joins == Joins.None) continue;
            var key = (material.Id, material.Data, tints[cells[at]], joins);
            if (!index.TryGetValue(key, out var slot))
            {
                slot = (ushort)materials.Count;
                index[key] = slot;
                materials.Add(material with { Boxes = BlockShape.Of(material.Id, material.Data, joins) });
            }
            updates.Add((at, slot));
        }
        foreach (var (cell, slot) in updates) cells[cell] = slot;
    }

    private static string? BannerColor(VoxelWorld.ChunkData chunk, BlockPlace at) =>
        chunk.TileEntities.FirstOrDefault(tile => tile.Get<NbtInt>("x")?.Value == at.X
            && tile.Get<NbtInt>("y")?.Value == at.Y && tile.Get<NbtInt>("z")?.Value == at.Z)?.Get<NbtInt>("Base") is { } dye
            ? WoolColors.AtDyeDamage(dye.Value) : null;

    private static uint Tint(BlockFaces? faces, int id, int data, byte biome, int x, int z) =>
        BlockSprites.Tint(faces, id, data, biome, x, z);

    private static Material Describe(int id, int data, BlockFaces? faces, uint tint, BlockSprites sprites)
    {
        var boxes = BlockShape.Of(id, data);
        var sheet = BlockShape.Sheet(boxes);
        var detail = sheet || BlockShape.Detail(id);
        var ground = faces is not { Form: FaceForm.Cross } && !detail && id is not (Blocks.Leaves or Blocks.Leaves2);
        if (faces is { } known && sprites.Get(known.Top, tint) is { } top)
        {
            var side = known.Form == FaceForm.Cross ? top
                : sprites.Get(known.Side, known.SideOverlay is null ? tint : 0xFFFFFF, known.SideOverlay, tint) ?? top;
            var front = known.Front is { } named ? sprites.Get(named, tint) : null;
            return new Material(id, data, known.Form, top, side, Untextured: false,
                                Solid: known.Form == FaceForm.Cube && !detail, ground, boxes, known.Grain, front,
                                known.Facing);
        }
        var colour = sprites.Solid((uint)Blocks.PackedRgb(id, data));
        return new Material(id, data, FaceForm.Cube, colour, colour, Untextured: true, Solid: !detail, ground, boxes,
                            Grain.Up);
    }

    private Column Local(Column onMap) => _corner.OffsetTo(onMap);

    private Column OnMap(Column local) => local.Shifted(_corner.X, _corner.Z);

    private Vec3 Offset => new(_corner.X, 0, _corner.Z);

    /// <summary>The eye height of a player on the highest ground of a column with room to stand, or null.</summary>
    public double? EyeAt(int x, int z) => GroundAt(x, z) is { } top ? top + 1 + Sight.EyeHeight : null;

    /// <summary>The height of the top block a player stands on in a column, or null.</summary>
    public int? GroundAt(int x, int z) => StandingTop(Local((x, z)));

    /// <summary>An eye at <paramref name="fromX"/>, <paramref name="fromZ"/> turned to look at the middle of
    /// whatever stands at <paramref name="atX"/>, <paramref name="atZ"/>, or tipped
    /// <paramref name="pitch"/> degrees down where that is given. It stands at <paramref name="eyeY"/> where
    /// that is given, on the ground where there is some, and otherwise hovers level with the thing's middle —
    /// the view from over the void beside a board.</summary>
    public EyeCamera Facing(int fromX, int fromZ, int atX, int atZ, double fov = 70, double? eyeY = null,
                            double? pitch = null)
    {
        var (_, _, middle) = Extent(Local((atX, atZ)));
        var eye = eyeY ?? EyeAt(fromX, fromZ) ?? middle;
        var camera = Toward(new Column(fromX, fromZ).At(eye), new Column(atX, atZ).At(middle), fov);
        return pitch is { } tipped ? camera with { Pitch = tipped } : camera;
    }

    /// <summary>
    /// A camera that sees what stands at <paramref name="atX"/>, <paramref name="atZ"/>, or null where no
    /// place near it does.
    ///
    /// <para>It stands on ground within <paramref name="nearest"/> to <paramref name="farthest"/> blocks of
    /// the thing — farther for a large one, so the thing fits — with room for a player over it, and it keeps
    /// only a place that sees the thing's middle, both flanks and its top with nothing solid in between and
    /// nothing solid in the first three blocks in front of the eye. Of those it takes the one standing on the
    /// ground the thing stands on, at about ten blocks.</para>
    ///
    /// <para>Where no ground sees it — a goal floating over the void, a thing walled in by its own hill — the
    /// eye hovers instead: it rises over the thing's top a few blocks at a time and takes the lowest place in
    /// the air that sees it the same way.</para>
    /// </summary>
    public EyeCamera? Frame(int atX, int atZ, int nearest = 7, int farthest = 14, double fov = 62)
    {
        var at = Local((atX, atZ));
        if (!_box.Footprint.Contains(at)) return null;
        var (baseY, topY, middle) = Extent(at);
        var body = at.Within(6).Cells().Count(column => StandingTop(column) is { } top && top > baseY + 1);
        var reach = Math.Max(1.6, Ellipse.RadiusOf(body) + 0.5);

        int closest = Math.Max(nearest, (int)reach + 4), furthest = Math.Max(farthest, (int)reach + 12);

        bool Sees(Vec3 eye, Vec3 way)
        {
            var (target, flank) = (at.At(middle), way.Turned(Turn.Clockwise) * 1.5);
            Vec3[] sights = [target, target + flank, target - flank, at.At(topY + 0.9)];
            return !sights.Any(sight => Blocked(eye, sight, reach)) && !Crowded(eye, way);
        }

        var origin = new Vec3(at.X, 0, at.Z);
        (double Score, Vec3 Eye)? best = null;
        foreach (var way in RoundAbout)
            for (var distance = closest; distance <= furthest; distance++)
            {
                var spot = origin + way * distance;
                var column = Column.Holding(spot.X, spot.Z);
                if (StandingTop(column) is not { } ground) continue;
                var eye = column.At(ground + 1 + Sight.EyeHeight);
                if (!Sees(eye, way)) continue;
                var score = -Math.Abs(ground - baseY) * 1.5 - Math.Abs(distance - 10) * 0.4;
                if (best is null || score > best.Value.Score) best = (score, eye);
            }

        for (var lift = 3; best is null && lift <= HoverHighest; lift += 4)
            foreach (var way in RoundAbout)
                for (var distance = closest; distance <= furthest; distance++)
                {
                    var eye = origin + way * distance + new Vec3(0.5, topY + lift, 0.5);
                    if (At(Column.BlockHolding(eye.X, eye.Y, eye.Z)) is not null || !Sees(eye, way)) continue;
                    var score = -Math.Abs(distance - 10) * 0.4;
                    if (best is null || score > best.Value.Score) best = (score, eye);
                }

        if (best is not { Eye: var found }) return null;
        return Toward(found + Offset, new Column(atX, atZ).At(middle), fov);
    }

    private static readonly Vec3[] RoundAbout = [.. Enumerable.Range(0, 16).Select(turn => new Vec3(1, 0, 0).Turned(turn / 16.0))];

    /// <summary>A camera outside a box that holds all of it, an angle left out being one that sees the box.</summary>
    public EyeCamera Around(BlockCuboid box, double? yaw, double? pitch, double fov, int pixelsWide, int pixelsHigh)
    {
        var half = new Vec3(box.Width, box.Height, box.Depth) * 0.5;
        var middle = new Vec3(box.CentreX, box.MinY + half.Y, box.CentreZ) - Offset;
        Vec3[] sights = [middle, .. BoxTop.Select(toward => middle + half.Scaled(toward))];

        (int Seen, EyeCamera Camera)? best = null;
        foreach (var down in pitch is { } tipped ? [tipped] : BoxPitches)
            foreach (var facing in yaw is { } turned ? [turned] : BoxYaws)
            {
                var camera = Holding(box, facing, down, fov, pixelsWide, pixelsHigh);
                var eye = new Vec3(camera.X, camera.Y, camera.Z) - Offset;
                var seen = sights.Count(sight => !Blocked(eye, sight, half.Length));
                if (seen > (best?.Seen ?? -1)) best = (seen, camera);
            }
        return best!.Value.Camera;
    }

    /// <summary>The camera turned as asked that looks at the middle of a box and holds all of it, with a
    /// little air round it.</summary>
    public static EyeCamera Holding(BlockCuboid box, double yaw, double pitch, double fov, int pixelsWide, int pixelsHigh)
    {
        var camera = new EyeCamera(0, 0, 0, yaw, pitch, fov);
        var back = Lens.Of(camera, pixelsWide, pixelsHigh).DistanceToHold(box);
        var (x, y, z) = box.Middle() - Heading.Direction(yaw, pitch) * back;
        return camera with { X = x, Y = y, Z = z };
    }

    private static readonly double[] BoxPitches = [38, 52, 66], BoxYaws = [135, -135, -45, 45];

    private static readonly Vec3[] BoxTop = [new(1, 1, 1), new(-1, 1, 1), new(1, 1, -1), new(-1, 1, -1)];

    private static EyeCamera Toward(Vec3 eye, Vec3 at, double fov)
    {
        var yaw = Heading.YawTo(eye.X, eye.Z, at.X, at.Z);
        var pitch = Heading.PitchTo(eye.X, eye.Y, eye.Z, at.X, at.Y, at.Z);
        return new EyeCamera(eye.X, eye.Y, eye.Z, yaw, pitch, fov);
    }

    private (int Base, int Top, double Middle) Extent(Column at)
    {
        List<int> Tops(int reach, bool hanging) =>
            [.. at.Within(reach).Cells().Select(column => StandingTop(column, hanging)).OfType<int>()];

        var hanging = Tops(1, hanging: false).Count == 0;
        var ring = Tops(4, hanging);
        var near = Tops(1, hanging);
        ring.Sort();
        var baseY = ring.Count > 0 ? ring[ring.Count / 4] : 0;
        var topY = near.Count > 0 ? near.Max() : baseY + 2;
        return (baseY, topY, (baseY + topY) / 2.0 + 1);
    }

    private Material? At(BlockPlace block) =>
        _box.Contains(block.X, block.Y, block.Z) && _cells[_box.IndexOf(block)] is var slot and > 0 ? _materials[slot] : null;

    private bool Solid(BlockPlace block) => At(block) is { Solid: true };

    private int? StandingTop(Column at, bool hanging = false)
    {
        if (!_box.Footprint.Contains(at)) return null;
        for (var y = _box.Height - 3; y >= 0; y--)
            if (At((at.X, y, at.Z)) is { Ground: true } && (hanging || !Hangs(at, y)))
                return !Solid((at.X, y + 1, at.Z)) && !Solid((at.X, y + 2, at.Z)) ? y : null;
        return null;
    }

    private bool Hangs(Column at, int y) => _floating.TryGetValue(OnMap(at), out var courses) && courses.Contains(y);

    private bool Blocked(Vec3 from, Vec3 to, double reach)
    {
        var way = to - from;
        var length = way.Length;
        var steps = (int)(length * 4);
        for (var i = 1; i < steps; i++)
        {
            var along = (double)i / steps;
            if ((1 - along) * length < reach) break;
            var point = from + way * along;
            if (Solid(Column.BlockHolding(point.X, point.Y, point.Z))) return true;
        }
        return false;
    }

    private bool Crowded(Vec3 eye, Vec3 way)
    {
        for (var step = 1; step <= 3; step++)
            foreach (var lift in (double[])[-1.0, 0.0, 0.6])
            {
                var ahead = eye - way * step;
                if (At(Column.BlockHolding(ahead.X, ahead.Y + lift, ahead.Z)) is not null) return true;
            }
        return false;
    }

    /// <summary>How far apart, in any one channel, two neighbouring pixels' first rays may land before both
    /// are drawn from every ray. Below it the pixel's other rays would only repeat what its first one found.</summary>
    private const int SettledWithin = 8;

    /// <summary>The picture <paramref name="camera"/> sees, <paramref name="pixelsWide"/> by
    /// <paramref name="pixelsHigh"/>, each pixel the mean of <paramref name="supersample"/>² rays where it
    /// differs from a neighbour and its first ray alone where it does not — an edge, a far texture or a leaf
    /// is averaged, an open stretch of one colour is not cast four times over. What the picture holds is
    /// counted from every pixel's first ray.</summary>
    public EyePicture Draw(EyeCamera camera, int pixelsWide, int pixelsHigh, int supersample = 2)
    {
        var rgb = new byte[pixelsWide * pixelsHigh * 3];
        var first = new int[pixelsWide * pixelsHigh];
        var hits = new int[_materials.Length];
        var sky = 0;
        var lens = Lens.Of(camera, pixelsWide, pixelsHigh);
        var origin = new Vec3(camera.X, camera.Y, camera.Z) - Offset;
        var lockObject = new object();
        var firstOffset = 0.5 / supersample;

        Parallel.For(0, pixelsHigh, row =>
        {
            var rowHits = new int[_materials.Length];
            var rowSky = 0;
            for (var column = 0; column < pixelsWide; column++)
            {
                var (colour, slot, _) = Cast(origin, lens.Ray((column + firstOffset, row + firstOffset)));
                first[row * pixelsWide + column] = colour;
                if (slot > 0) rowHits[slot]++; else rowSky++;
            }
            lock (lockObject)
            {
                for (var i = 0; i < hits.Length; i++) hits[i] += rowHits[i];
                sky += rowSky;
            }
        });

        Parallel.For(0, pixelsHigh, row =>
        {
            for (var column = 0; column < pixelsWide; column++)
            {
                var colour = first[row * pixelsWide + column];
                if (supersample > 1 && !Settled(first, pixelsWide, pixelsHigh, column, row))
                {
                    int red = (colour >> 16) & 0xFF, green = (colour >> 8) & 0xFF, blue = colour & 0xFF;
                    for (var sy = 0; sy < supersample; sy++)
                        for (var sx = 0; sx < supersample; sx++)
                        {
                            if (sx == 0 && sy == 0) continue;
                            var (sample, _, _) = Cast(origin,
                                lens.Ray((column + (sx + 0.5) / supersample, row + (sy + 0.5) / supersample)));
                            red += (sample >> 16) & 0xFF; green += (sample >> 8) & 0xFF; blue += sample & 0xFF;
                        }
                    var samples = supersample * supersample;
                    colour = (red / samples << 16) | (green / samples << 8) | blue / samples;
                }
                var at = (row * pixelsWide + column) * 3;
                rgb[at] = (byte)(colour >> 16); rgb[at + 1] = (byte)(colour >> 8); rgb[at + 2] = (byte)colour;
            }
        });

        var total = (double)pixelsWide * pixelsHigh;
        var seen = new Dictionary<(int Id, int Data), int>();
        var untextured = 0;
        for (var slot = 1; slot < hits.Length; slot++)
        {
            if (hits[slot] == 0) continue;
            var material = _materials[slot];
            seen[(material.Id, material.Data)] = seen.GetValueOrDefault((material.Id, material.Data)) + hits[slot];
            if (material.Untextured) untextured += hits[slot];
        }
        return new EyePicture(pixelsWide, pixelsHigh, rgb,
            [.. seen.OrderByDescending(entry => entry.Value)
                    .Select(entry => new SeenBlock(entry.Key.Id, entry.Key.Data, entry.Value / total))],
            sky / total, untextured / total);
    }

    /// <summary>Whether every pixel around <paramref name="column"/>, <paramref name="row"/> — the eight that
    /// touch it — took a first colour within <see cref="SettledWithin"/> of its own.</summary>
    private static bool Settled(int[] first, int pixelsWide, int pixelsHigh, int column, int row)
    {
        var own = first[row * pixelsWide + column];
        for (var y = Math.Max(0, row - 1); y <= Math.Min(pixelsHigh - 1, row + 1); y++)
            for (var x = Math.Max(0, column - 1); x <= Math.Min(pixelsWide - 1, column + 1); x++)
            {
                var other = first[y * pixelsWide + x];
                if (Math.Abs(((other >> 16) & 0xFF) - ((own >> 16) & 0xFF)) > SettledWithin
                    || Math.Abs(((other >> 8) & 0xFF) - ((own >> 8) & 0xFF)) > SettledWithin
                    || Math.Abs((other & 0xFF) - (own & 0xFF)) > SettledWithin) return false;
            }
        return true;
    }

    /// <summary>The block the ray through pixel <paramref name="px"/>, <paramref name="py"/> of a
    /// <paramref name="pixelsWide"/> × <paramref name="pixelsHigh"/> picture from <paramref name="camera"/>
    /// hits — the same ray <see cref="Draw"/> casts through that pixel's middle — or null for sky.</summary>
    public EyeHit? Pick(EyeCamera camera, int pixelsWide, int pixelsHigh, int px, int py)
    {
        var origin = new Vec3(camera.X, camera.Y, camera.Z) - Offset;
        var (_, slot, cell) = Cast(origin, Lens.Of(camera, pixelsWide, pixelsHigh).Ray((px + 0.5, py + 0.5)));
        if (slot == 0) return null;
        BlockPlace? ground = null;
        var column = OnMap(cell.Column);
        for (var y = cell.Y; y >= 0; y--)
            if (At((cell.X, y, cell.Z)) is { Ground: true } && !Hangs(cell.Column, y))
            {
                ground = (column.X, y, column.Z);
                break;
            }
        return new EyeHit((column.X, cell.Y, column.Z), ground);
    }

    /// <summary>The ground <paramref name="pixels"/>' rays hit in a <paramref name="pixelsWide"/> ×
    /// <paramref name="pixelsHigh"/> picture from <paramref name="camera"/>: each column once, at the highest
    /// block a ray hit in it. Ground hidden behind a hill is not in it, because no ray reached it, and a pixel of
    /// sky adds nothing but to <see cref="EyeArea.Sky"/>.
    ///
    /// <para>A pixel of sky whose ray points down is met with a level plane instead — the median height of the
    /// columns the same pixels hit, else of the board's ground — and the cell it crosses that plane in is kept in
    /// <see cref="EyeArea.OverVoid"/> where that column holds no block, so a mark drawn over the void beside a
    /// board still says where it is. A ray
    /// pointing up, or meeting the plane farther into the world than a drawn ray is followed, stays sky
    /// alone.</para></summary>
    public EyeArea Project(EyeCamera camera, int pixelsWide, int pixelsHigh, IReadOnlyList<(int X, int Y)> pixels)
    {
        var origin = new Vec3(camera.X, camera.Y, camera.Z) - Offset;
        var lens = Lens.Of(camera, pixelsWide, pixelsHigh);
        var columns = new Dictionary<Column, int>();
        var missed = new List<Vec3>();
        var lockObject = new object();
        Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, pixels.Count, 4096), range =>
        {
            var found = new Dictionary<Column, int>();
            var skyward = new List<Vec3>();
            for (var i = range.Item1; i < range.Item2; i++)
            {
                var (px, py) = pixels[i];
                var ray = lens.Ray((px + 0.5, py + 0.5));
                var (_, slot, cell) = Cast(origin, ray);
                if (slot == 0) { skyward.Add(ray); continue; }
                var key = OnMap(cell.Column);
                if (!found.TryGetValue(key, out var y) || cell.Y > y) found[key] = cell.Y;
            }
            lock (lockObject)
            {
                missed.AddRange(skyward);
                foreach (var (key, y) in found)
                    if (!columns.TryGetValue(key, out var kept) || y > kept) columns[key] = y;
            }
        });

        var overVoid = new Dictionary<Column, int>();
        if (missed.Count > 0 && (columns.Count > 0 ? Median(columns.Values) : BoardGround) is { } level)
        {
            var plane = level + 1.0;
            foreach (var ray in missed)
            {
                if (ray.Y >= 0) continue;
                var along = (plane - origin.Y) / ray.Y;
                if (along <= 0 || along - (EnterBox(origin, ray) ?? 0) > FarEnough) continue;
                var crossed = origin + ray * along;
                var column = Column.Holding(crossed.X, crossed.Z);
                if (Empty(column)) overVoid[OnMap(column)] = level;
            }
        }
        return new EyeArea(columns, missed.Count, overVoid);
    }

    private bool Empty(Column at)
    {
        if (!_box.Footprint.Contains(at)) return true;
        for (var y = 0; y < _box.Height; y++)
            if (_cells[_box.IndexOf((at.X, y, at.Z))] != 0) return false;
        return true;
    }

    /// <summary>The median height of the board's standing ground, or null for a board with none.</summary>
    private int? BoardGround
    {
        get
        {
            if (_boardGroundKnown) return _boardGround;
            _boardGround = Median(_box.Footprint.Cells().Select(column => StandingTop(column)).OfType<int>());
            _boardGroundKnown = true;
            return _boardGround;
        }
    }
    private int? _boardGround;
    private bool _boardGroundKnown;

    private static int? Median(IEnumerable<int> heights)
    {
        var sorted = heights.Order().ToList();
        return sorted.Count == 0 ? null : sorted[sorted.Count / 2];
    }

    /// <summary>A camera for one picture size: its three axes and half the width it sees at distance 1.</summary>
    public readonly record struct Lens(Vec3 Forward, Vec3 Right, Vec3 Up, double Half, int Wide, int High)
    {
        public static Lens Of(EyeCamera camera, int pixelsWide, int pixelsHigh)
        {
            var forward = Heading.Direction(camera.Yaw, camera.Pitch);
            var right = Heading.Direction(camera.Yaw, 0).Turned(Turn.Clockwise);
            var up = right.Cross(forward);
            if (up.Y < 0) up *= -1;
            return new Lens(forward, right, up, Math.Tan(camera.Fov * Math.PI / 360), pixelsWide, pixelsHigh);
        }

        /// <summary>How far back from the middle of a box all eight of its corners lie inside the frame, and a
        /// share of air more.</summary>
        public double DistanceToHold(BlockCuboid box)
        {
            var half = new Vec3(box.Width, box.Height, box.Depth) * 0.5;
            var back = 0.0;
            foreach (var toward in Corners)
            {
                var corner = half.Scaled(toward);
                var across = Math.Abs(corner.Dot(Right)) / Half;
                var up = Math.Abs(corner.Dot(Up)) / (Half * High / Wide);
                back = Math.Max(back, Math.Max(across, up) - corner.Dot(Forward));
            }
            return back * Air;
        }

        private const double Air = 1.06;

        private static readonly Vec3[] Corners =
            [.. from x in new[] { -1, 1 } from y in new[] { -1, 1 } from z in new[] { -1, 1 } select new Vec3(x, y, z)];

        /// <summary>The unit ray through a point counted in pixels from the picture's top-left corner.</summary>
        public Vec3 Ray((double Across, double Down) pixel)
        {
            var (across, down) = pixel;
            var sideways = (across / Wide * 2 - 1) * Half;
            var lift = (1 - down / High * 2) * Half * High / Wide;
            var ray = Forward + Right * sideways + Up * lift;
            var norm = ray.Length;
            return new(ray.X / norm, ray.Y / norm, ray.Z / norm);
        }
    }

    private (int Colour, int Slot, BlockPlace Cell) Cast(Vec3 origin, Vec3 ray)
    {
        if (_cells.Length == 0) return (SkyRgb, 0, default);
        // Start where the ray enters the world's box, for an eye standing outside it.
        var entry = EnterBox(origin, ray);
        if (entry is not { } start) return (SkyRgb, 0, default);
        var position = origin + ray * start;
        int cellX = Math.Clamp(Column.AxisHolding(position.X), 0, _box.LastX);
        int cellY = Math.Clamp(Column.AxisHolding(position.Y), 0, _box.LastY);
        int cellZ = Math.Clamp(Column.AxisHolding(position.Z), 0, _box.LastZ);
        int stepX = ray.X > 0 ? 1 : -1, stepY = ray.Y > 0 ? 1 : -1, stepZ = ray.Z > 0 ? 1 : -1;
        double deltaX = ray.X == 0 ? double.MaxValue : Math.Abs(1 / ray.X);
        double deltaY = ray.Y == 0 ? double.MaxValue : Math.Abs(1 / ray.Y);
        double deltaZ = ray.Z == 0 ? double.MaxValue : Math.Abs(1 / ray.Z);
        double nextX = ray.X == 0 ? double.MaxValue : start + (ray.X > 0 ? cellX + 1 - position.X : position.X - cellX) * deltaX;
        double nextY = ray.Y == 0 ? double.MaxValue : start + (ray.Y > 0 ? cellY + 1 - position.Y : position.Y - cellY) * deltaY;
        double nextZ = ray.Z == 0 ? double.MaxValue : start + (ray.Z > 0 ? cellZ + 1 - position.Z : position.Z - cellZ) * deltaZ;
        var travelled = start;
        var axis = start > 0 ? EntryAxis(origin, ray, start) : -1;

        var at = _box.IndexOf((cellX, cellY, cellZ));
        int rowOn = stepZ * _box.Width, courseOn = stepY * _box.Footprint.Area;
        while (travelled - start < FarEnough)
        {
            var slot = _cells[at];
            if (slot > 0 && axis >= 0 && Hit(_materials[slot], origin, ray, travelled, axis, new Vec3(cellX, cellY, cellZ),
                    Math.Min(nextX, Math.Min(nextY, nextZ))) is { } colour)
                return (colour, slot, (cellX, cellY, cellZ));

            if (nextX < nextY && nextX < nextZ) { cellX += stepX; at += stepX; travelled = nextX; nextX += deltaX; axis = 0; }
            else if (nextY < nextZ) { cellY += stepY; at += courseOn; travelled = nextY; nextY += deltaY; axis = 1; }
            else { cellZ += stepZ; at += rowOn; travelled = nextZ; nextZ += deltaZ; axis = 2; }
            if (!_box.Contains(cellX, cellY, cellZ))
                return (SkyRgb, 0, default);
        }
        return (SkyRgb, 0, default);
    }

    private double? EnterBox(Vec3 origin, Vec3 ray)
    {
        double near = 0, far = double.MaxValue;
        foreach (var (start, direction, size) in (ReadOnlySpan<(double, double, int)>)
                 [(origin.X, ray.X, _box.Width), (origin.Y, ray.Y, _box.Height), (origin.Z, ray.Z, _box.Depth)])
        {
            if (Math.Abs(direction) < 1e-12)
            {
                if (start < 0 || start >= size) return null;
                continue;
            }
            var first = (0 - start) / direction;
            var second = (size - start) / direction;
            near = Math.Max(near, Math.Min(first, second));
            far = Math.Min(far, Math.Max(first, second));
        }
        return near <= far ? near + (near > 0 ? 1e-6 : 0) : null;
    }

    private static int EntryAxis(Vec3 origin, Vec3 ray, double at)
    {
        static double Off(double place) => Math.Abs(place - Math.Round(place));
        var point = origin + ray * at;
        double fx = Off(point.X), fy = Off(point.Y), fz = Off(point.Z);
        return fx <= fy && fx <= fz ? 0 : fy <= fz ? 1 : 2;
    }

    private static int? Hit(Material material, Vec3 origin, Vec3 ray,
        double entered, int axis, Vec3 cell, double leaves)
    {
        if (material.Form == FaceForm.Cross) return Plant(material, origin, ray, entered, leaves, cell);
        if (material.Boxes is { } boxes) return Shaped(material, boxes, origin, ray, entered, axis, leaves, cell);

        var point = origin + ray * entered - cell;
        var (sprite, u, v, shade) = Face(material, axis, point, ray);
        if (sprite is null) return null;
        var texel = sprite.At(u, v);
        if (texel >> 24 < 128) return null;
        return Shade(texel, shade);
    }

    private static int? Shaped(Material material, CellBox[] boxes, Vec3 origin,
        Vec3 ray, double entered, int axis, double leaves, Vec3 cell)
    {
        var local = origin - cell;
        double nearest = double.MaxValue;
        int? colour = null;
        foreach (var box in boxes)
        {
            double near = entered, far = leaves;
            var face = axis;
            var missed = false;
            foreach (var (start, direction, low, high, which) in (ReadOnlySpan<(double, double, double, double, int)>)
                     [(local.X, ray.X, box.MinX, box.MaxX, 0), (local.Y, ray.Y, box.MinY, box.MaxY, 1),
                      (local.Z, ray.Z, box.MinZ, box.MaxZ, 2)])
            {
                if (Math.Abs(direction) < 1e-12)
                {
                    var at = start + direction * entered;
                    if (at < low || at > high) missed = true;
                    continue;
                }
                double first = (low - start) / direction, second = (high - start) / direction;
                if (Math.Min(first, second) > near) { near = Math.Min(first, second); face = which; }
                far = Math.Min(far, Math.Max(first, second));
            }
            if (missed || near > far || near >= nearest) continue;
            var point = local + ray * near;
            var (sprite, u, v, shade) = Face(material, face, point, ray);
            if (sprite is null) continue;
            var texel = sprite.At(Math.Clamp(u, 0, 0.9999), Math.Clamp(v, 0, 0.9999));
            if (texel >> 24 < 128) continue;
            nearest = near;
            colour = Shade(texel, shade);
        }
        return colour;
    }

    /// <summary>The sprite the face across <paramref name="face"/>'s axis shows, where on it a point in the cell
    /// falls, and the shade a face pointing that way takes. The end sprite goes on the two faces the grain runs
    /// out of, and on a block lying down the side sprite is turned so its grain runs along the block — the bark
    /// of a beam runs the way the beam does. A block with a front wears it on the side it looks toward.</summary>
    private static (BlockSprite? Sprite, double U, double V, double Shade) Face(
        Material material, int face, Vec3 point, Vec3 ray)
    {
        var shade = face switch { 1 => ray.Y < 0 ? 1.0 : 0.5, 0 => 0.6, _ => 0.8 };
        if (material.Front is { } front && face != 1)
        {
            // A ray travelling toward +x meets the face on a cell's west side, and one toward +z its north side.
            var side = face == 0 ? ray.X > 0 ? Side.West : Side.East : ray.Z > 0 ? Side.North : Side.South;
            if (side == material.Facing)
                return face == 0 ? (front, point.Z, 1 - point.Y, shade) : (front, point.X, 1 - point.Y, shade);
        }
        return (material.Grain, face) switch
        {
            (Grain.AlongX, 0) => (material.Top, point.Z, 1 - point.Y, shade),
            (Grain.AlongX, 1) => (material.Side, point.Z, point.X, shade),
            (Grain.AlongX, _) => (material.Side, 1 - point.Y, point.X, shade),
            (Grain.AlongZ, 2) => (material.Top, point.X, 1 - point.Y, shade),
            (Grain.AlongZ, 1) => (material.Side, point.X, point.Z, shade),
            (Grain.AlongZ, _) => (material.Side, 1 - point.Y, point.Z, shade),
            (_, 1) => (material.Top, point.X, point.Z, shade),
            (_, 0) => (material.Side, point.Z, 1 - point.Y, shade),
            _ => (material.Side, point.X, 1 - point.Y, shade),
        };
    }

    private static int? Plant(Material material, Vec3 origin, Vec3 ray,
        double entered, double leaves, Vec3 cell)
    {
        if (material.Top is not { } sprite) return null;
        var local = origin + ray * entered - cell;
        double? nearest = null;
        uint colour = 0;
        foreach (var (sign, offset) in (ReadOnlySpan<(int, double)>)[(1, 0.0), (-1, 1.0)])
        {
            var denominator = ray.X - sign * ray.Z;
            if (Math.Abs(denominator) < 1e-12) continue;
            var along = (offset - (local.X - sign * local.Z)) / denominator;
            if (along < 0 || along > leaves - entered) continue;
            var (qx, qy, _) = local + ray * along;
            if (qx < 0 || qx > 1 || qy < 0 || qy > 1) continue;
            var texel = sprite.At(qx, 1 - qy);
            if (texel >> 24 < 128 || (nearest is { } seen && along >= seen)) continue;
            nearest = along; colour = texel;
        }
        return nearest is null ? null : Shade(colour, 0.9);
    }

    private static int Shade(uint texel, double shade) =>
        ((int)(((texel >> 16) & 0xFF) * shade) << 16) | ((int)(((texel >> 8) & 0xFF) * shade) << 8)
        | (int)((texel & 0xFF) * shade);
}
