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
                               double Top = 1);

/// <summary>A world read once for drawing.</summary>
/// <param name="Cells">Each cell's slot in the materials, 0 for air.</param>
/// <param name="Materials">How each kind of block is drawn.</param>
/// <param name="Box">The volume the cells cover.</param>
/// <param name="Corner">The map column the box starts at.</param>
internal sealed record SceneBlocks(ushort[] Cells, Material[] Materials, BlockCuboid Box, Column Corner)
{
    /// <summary>The blocks of <paramref name="world"/>, each shape and sprite from <paramref name="textures"/>,
    /// <paramref name="flat"/> in each sprite's mean colour.</summary>
    public static SceneBlocks Of(VoxelWorld world, BlockTextureSet textures, bool flat)
    {
        if (world.ChunkBounds is not { } bounds) return new SceneBlocks([], [null!], default, default);
        var topSection = world.Chunks.Values.Max(chunk => Array.FindLastIndex(chunk.Ids, section => section is not null));
        var corner = new Column(bounds.MinX, bounds.MinZ);
        var box = new BlockCuboid(0, 0, 0, bounds.Width, Math.Min(VoxelWorld.MaxHeight, (topSection + 1) * 16 + 16), bounds.Depth);

        var cells = new ushort[box.Size.Volume];
        var materials = new List<Material> { null! };
        var index = new Dictionary<(int Id, int Data, uint Tint, string Around), ushort>();
        var sprites = new BlockSprites(textures, flat);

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
                    if (id is Blocks.Air or Blocks.PistonMoving or Blocks.EndPortal) continue;
                    var column = square.At(i & 255);
                    var ((x, z), y) = (column, sy * 16 + (i >> 8));
                    var (nibble, around) = BlockNeighbours.Of(world, x, y, z, id, data?[i] ?? 0);
                    var dye = id is Blocks.StandingBanner or Blocks.WallBanner ? BannerColor(chunk, (x, y, z)) : null;
                    var tint = dye is not null
                        ? (uint)Blocks.PackedRgb(Blocks.Wool, WoolColors.DamageOf(dye))
                        : BlockSprites.Tint(id, nibble, world.GetBiome(x, z), x, z);
                    var key = (id, nibble, tint, around is null ? "" : GameState.KeyOf(around));
                    if (!index.TryGetValue(key, out var slot))
                    {
                        slot = (ushort)materials.Count;
                        index[key] = slot;
                        materials.Add(Describe(id, nibble, around, tint, sprites));
                    }
                    var (localX, localZ) = corner.OffsetTo(column);
                    cells[box.IndexOf((localX, y, localZ))] = slot;
                }
            }
        }
        return new SceneBlocks(cells, [.. materials], box, corner);
    }

    private static string? BannerColor(VoxelWorld.ChunkData chunk, BlockPlace at) =>
        chunk.TileEntities.FirstOrDefault(tile => tile.Get<NbtInt>("x")?.Value == at.X
            && tile.Get<NbtInt>("y")?.Value == at.Y && tile.Get<NbtInt>("z")?.Value == at.Z)?.Get<NbtInt>("Base") is { } dye
            ? WoolColors.AtDyeDamage(dye.Value) : null;

    private static Material Describe(int id, int data, IReadOnlyDictionary<string, string>? around, uint tint,
                                     BlockSprites sprites)
    {
        var lookedPast = Blocks.Is(id, data, BlockTag.LookedPast);
        var ground = !lookedPast && id is not (Blocks.Leaves or Blocks.Leaves2);
        if (id == Blocks.Barrier)
            return new Material(id, data, BlockMesh.Of([], _ => null), Untextured: false, !lookedPast, ground, Kind: 0);
        var mesh = sprites.Quads(id, data, around) is { } quads
            ? BlockMesh.Of(quads, quad => sprites.Get(quad.Texture, quad.Tinted ? tint : 0xFFFFFF), Blends(id))
            : null;
        if (mesh is { Empty: false })
            return new Material(id, data, mesh, Untextured: false, !lookedPast, ground, KindOf(id, data),
                Blocks.Is(id, BlockTag.Liquid) ? HandModels.Height(data, around) / 16 : 1);

        var colour = sprites.Solid((uint)Blocks.PackedRgb(id, data));
        var whole = new ModelElement(new Vec3(0, 0, 0), new Vec3(16, 16, 16),
            ModelElement.Sides.ToDictionary(side => side, side => new ModelFace("")));
        return new Material(id, data, BlockMesh.Of([.. whole.Quads()], _ => colour), Untextured: true, !lookedPast,
            ground, Kind: 0);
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
