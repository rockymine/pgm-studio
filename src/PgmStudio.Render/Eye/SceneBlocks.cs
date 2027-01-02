using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Eye;

/// <summary>How one block is drawn.</summary>
/// <param name="Solid">Whether it stands in the way of sight.</param>
/// <param name="Ground">Whether a player stands on it, leaves aside.</param>
/// <param name="Kind">What it shares no side with, or 0.</param>
/// <param name="Top">How high its shared sides reach, from 0 to 1.</param>
internal sealed record Material(int Id, int Data, BlockMesh Mesh, bool Untextured, bool Solid, bool Ground, int Kind,
                               double Top = 1)
{
    /// <summary>How many cells above its own block this part of it stands.</summary>
    public int Raised { get; init; }
}

/// <summary>A world read once for drawing.</summary>
/// <param name="Cells">Each cell's slot in the materials, 0 for air.</param>
/// <param name="Materials">How each kind of block is drawn.</param>
/// <param name="Box">The volume the cells cover.</param>
/// <param name="Corner">The map column the box starts at.</param>
internal sealed record SceneBlocks(ushort[] Cells, Material[] Materials, BlockCuboid Box, Column Corner)
{
    /// <summary>The armour stands drawn among the blocks.</summary>
    public IReadOnlyList<Figure> Figures { get; init; } = [];

    /// <summary>The blocks of <paramref name="world"/>, each shape and sprite from <paramref name="textures"/>,
    /// <paramref name="flat"/> in each sprite's mean colour.</summary>
    public static SceneBlocks Of(VoxelWorld world, BlockTextureSet textures, bool flat, IEnumerable<NbtCompound>? figures = null)
    {
        var sprites = new BlockSprites(textures, flat);
        var drawn = Eye.Figures.Of(figures ?? world.Chunks.Values.SelectMany(chunk => chunk.Entities), textures, sprites);
        if (world.ChunkBounds is not { } bounds) return new SceneBlocks([], [null!], default, default) { Figures = drawn };
        var topSection = world.Chunks.Values.Max(chunk => Array.FindLastIndex(chunk.Ids, section => section is not null));
        var corner = new Column(bounds.MinX, bounds.MinZ);
        var box = new BlockCuboid(0, 0, 0, bounds.Width, Math.Min(VoxelWorld.MaxHeight, (topSection + 1) * 16 + 16), bounds.Depth);

        var cells = new ushort[box.Size.Volume];
        var materials = new List<Material> { null! };
        var index = new Dictionary<(int Id, int Data, uint Tint, string Around, string Held), ushort>();
        var reaches = new Dictionary<ushort, (BlockMesh? Over, BlockMesh? Under)>();
        var spilling = new List<(int At, ushort Slot)>();

        foreach (var ((chunkX, chunkZ), chunk) in world.Chunks)
        {
            var square = ColumnRect.FromSize(chunkX, chunkZ, 1, 1).Scaled(16);
            var tiles = Tiles(chunk);
            for (var sy = 0; sy < chunk.Ids.Length; sy++)
            {
                if (chunk.Ids[sy] is not { } ids) continue;
                var data = chunk.Data[sy];
                for (var i = 0; i < 4096; i++)
                {
                    int id = ids[i];
                    if (id is Blocks.Air or Blocks.PistonMoving or Blocks.EndPortal) continue;
                    var column = square.At(i & 255);
                    var ((x, z), y) = (column, sy * 16 + (i >> 8));
                    var (nibble, around) = BlockNeighbours.Of(world, x, y, z, id, data?[i] ?? 0);
                    var tile = tiles is null ? null : tiles.GetValueOrDefault((x, y, z));
                    if (tile is not null && id == Blocks.FlowerPot) around = new Dictionary<string, string> { ["contents"] = TileReads.PotContents(tile) };
                    var tint = BlockSprites.Tint(id, nibble, world.GetBiome(x, z), x, z);
                    var key = (id, nibble, tint, around is null ? "" : GameState.KeyOf(around), tile is null ? "" : Held(id, tile));
                    if (!index.TryGetValue(key, out var slot))
                    {
                        slot = (ushort)materials.Count;
                        index[key] = slot;
                        var (material, over, under) = Describe(id, nibble, around, tile, tint, sprites, textures);
                        materials.Add(material);
                        if (over is not null || under is not null) reaches[slot] = (over, under);
                    }
                    var (localX, localZ) = corner.OffsetTo(column);
                    var cell = box.IndexOf((localX, y, localZ));
                    cells[cell] = slot;
                    if (reaches.ContainsKey(slot)) spilling.Add((cell, slot));
                }
            }
        }
        Spill(cells, materials, box, reaches, spilling);
        return new SceneBlocks(cells, [.. materials], box, corner)
        {
            Figures = drawn,
        };
    }

    private static Dictionary<BlockPlace, NbtCompound>? Tiles(VoxelWorld.ChunkData chunk)
    {
        if (chunk.TileEntities.Count == 0) return null;
        var tiles = new Dictionary<BlockPlace, NbtCompound>();
        foreach (var tile in chunk.TileEntities)
            if (tile.Get<NbtInt>("x") is { } x && tile.Get<NbtInt>("y") is { } y && tile.Get<NbtInt>("z") is { } z)
                tiles[(x.Value, y.Value, z.Value)] = tile;
        return tiles;
    }

    private static string Held(int id, NbtCompound tile) => id switch
    {
        Blocks.StandingSign or Blocks.WallSign => string.Join('\n', Enumerable.Range(1, 4)
            .Select(line => tile.Get<NbtString>($"Text{line}")?.Value)),
        Blocks.StandingBanner or Blocks.WallBanner =>
            $"{tile.Get<NbtInt>("Base")?.Value} {tile.Get<NbtList>("Patterns")}",
        Blocks.MobHead => $"{HeadOf(tile)} {TileReads.SkinHash(tile)}",
        _ => "",
    };

    private static (int Kind, int Rotation) HeadOf(NbtCompound tile) =>
        (tile.Get<NbtByte>("SkullType")?.Value ?? TileReads.PlayerHead, tile.Get<NbtByte>("Rot")?.Value ?? 0);

    private static void Spill(ushort[] cells, List<Material> materials, BlockCuboid box,
                              Dictionary<ushort, (BlockMesh? Over, BlockMesh? Under)> reaches, List<(int At, ushort Slot)> spilling)
    {
        var made = new Dictionary<(ushort Slot, int Raised), ushort>();
        foreach (var (at, slot) in spilling)
        {
            var (over, under) = reaches[slot];
            foreach (var (mesh, raised) in ((BlockMesh?, int)[])[(over, 1), (under, -1)])
            {
                var beside = at + raised * box.Footprint.Area;
                if (mesh is null || beside < 0 || beside >= cells.Length || cells[beside] != 0) continue;
                if (!made.TryGetValue((slot, raised), out var part))
                {
                    part = (ushort)materials.Count;
                    made[(slot, raised)] = part;
                    materials.Add(materials[slot] with { Mesh = mesh, Solid = false, Ground = false, Raised = raised });
                }
                cells[beside] = part;
            }
        }
    }

    private static (Material Material, BlockMesh? Over, BlockMesh? Under) Describe(int id, int data,
        IReadOnlyDictionary<string, string>? around, NbtCompound? tile, uint tint, BlockSprites sprites,
        BlockTextureSet textures)
    {
        var lookedPast = Blocks.Is(id, data, BlockTag.LookedPast);
        var ground = !lookedPast && id is not (Blocks.Leaves or Blocks.Leaves2);
        Material Plain(BlockMesh mesh, bool untextured = false, int kind = 0, double top = 1) =>
            new(id, data, mesh, untextured, !lookedPast, ground, kind, top);

        if (id == Blocks.Barrier) return (Plain(BlockMesh.Of([], _ => null)), null, null);
        if (sprites.Quads(id, data, around, tile is null || id != Blocks.MobHead ? null : HeadOf(tile)) is { } quads)
        {
            var own = tile is null ? null : EntitySprites.Of(id, tile, textures)
                .ToDictionary(made => made.Key, made => sprites.Own(made.Value));
            BlockSprite? SpriteOf(ModelQuad quad) => own is not null && own.TryGetValue(quad.Texture, out var made)
                ? made : sprites.Get(quad.Texture, quad.Tinted ? tint : 0xFFFFFF);
            var mesh = BlockMesh.Of(quads, SpriteOf, Blends(id));
            if (!mesh.Empty)
            {
                BlockMesh? Beyond(int cells)
                {
                    if (!quads.Any(quad => quad.Corners.Any(corner => cells > 0 ? corner.Y > 1 + 1e-9 : corner.Y < -1e-9)))
                        return null;
                    var shift = new Vec3(0, cells, 0);
                    return BlockMesh.Of([.. quads.Select(quad => quad with { Corners = [.. quad.Corners.Select(corner => corner - shift)] })],
                        SpriteOf, Blends(id));
                }

                var liquid = Blocks.Is(id, BlockTag.Liquid) ? HandModels.Height(data, around) / 16 : 1;
                return (Plain(mesh, kind: KindOf(id, data), top: liquid), Beyond(1), Beyond(-1));
            }
        }

        var colour = sprites.Solid((uint)Blocks.PackedRgb(id, data));
        var whole = new ModelElement(new Vec3(0, 0, 0), new Vec3(16, 16, 16),
            ModelElement.Sides.ToDictionary(side => side, side => new ModelFace("")));
        return (Plain(BlockMesh.Of([.. whole.Quads()], _ => colour), untextured: true), null, null);
    }

    private static bool Blends(int id) => id is Blocks.Water or Blocks.StationaryWater or Blocks.Ice
        or Blocks.StainedGlass or Blocks.StainedGlassPane or Blocks.NetherPortal or Blocks.SlimeBlock;

    private static int KindOf(int id, int data) => id switch
    {
        Blocks.Water or Blocks.StationaryWater => Blocks.Water * 16,
        Blocks.Lava or Blocks.StationaryLava => Blocks.Lava * 16,
        Blocks.StainedGlass => id * 16 + data,
        Blocks.Glass or Blocks.Ice or Blocks.SlimeBlock => id * 16,
        _ => 0,
    };
}
