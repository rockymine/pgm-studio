using System.Text.Json;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>Stamps a house, lays it into a world where its plan stands, and lays its paint.</summary>
internal static class LaidHouse
{
    public static Stamp Into(VoxelWorld world, RoomFrame frame, int floorY, HouseStyle style, int color = -1, IReadOnlyList<PaintRuleJson>? paint = null) =>
        Into(world, new BuildingPlan(frame.Footprint), floorY, style, color, frame.Doors, paint);

    public static Stamp Into(VoxelWorld world, BuildingPlan plan, int floorY, HouseStyle style, int color = -1,
        IReadOnlyList<RoomDoor>? doors = null, IReadOnlyList<PaintRuleJson>? paint = null)
    {
        var stated = new StatedHouse(plan, floorY, style, paint, color, doors);
        Laid(world, stated);
        return HouseStamper.Stamp(stated);
    }

    public static WorldProvenance Record(BuildingPlan plan, int floorY, HouseStyle style, IReadOnlyList<PaintRuleJson>? paint = null) =>
        Laid(new VoxelWorld(), new StatedHouse(plan, floorY, style, paint));

    /// <summary>A rule that lays <paramref name="material"/> on every part named.</summary>
    public static PaintRuleJson Paint(TerrainMaterial material, params string[] parts) => Paint(material, null, null, parts);

    /// <summary>A rule that lays <paramref name="material"/> on the parts named, between two courses over the floor.</summary>
    public static PaintRuleJson Paint(TerrainMaterial material, int? from, int? to, params string[] parts)
    {
        List<MaskJson> masks = [new MaskJson { Kind = MaskKinds.Blocks, Parts = [.. parts] }];
        if (from is not null || to is not null) masks.Add(new MaskJson { Kind = MaskKinds.Height, From = from, To = to });
        return new PaintRuleJson
        {
            Id = $"{string.Join("-", parts)}-{from}-{to}", Masks = masks,
            Material = JsonSerializer.Deserialize<JsonElement>(TerrainThemeJson.Serialize(material)),
        };
    }

    private static WorldProvenance Laid(VoxelWorld world, StatedHouse stated)
    {
        var record = new WorldProvenance();
        var placed = new Piece(new PieceId(PieceKinds.House, "house", 0), stated.PlacedBy());
        Placer.Place(world, record, HouseRecipe.Build(stated), placed.Placement, placed.Id);
        PiecePaint.LayOwn(world, record, new MaskSurroundings(world, (x, z) => (x, z), PlacesOf: (id, parts) => PiecePlaces.Of(record, [], null, id, parts)), placed, stated);
        return record;
    }
}
