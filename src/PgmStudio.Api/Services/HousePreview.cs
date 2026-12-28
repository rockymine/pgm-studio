using System.Text.Json;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Build.Recipes.WoolSpawns;
using PgmStudio.Build.Paint;
using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Contracts;
using PgmStudio.Intent;
using PgmStudio.Minecraft;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build;
using PgmStudio.Build.Lay;

namespace PgmStudio.Api.Services;

/// <summary>A house stamped on a sample room, for its library card and its editor.</summary>
public static class HousePreview
{
    /// <summary>The room a preview is stamped into, at the piece one of the four
    /// <see cref="HouseFootprints"/> names — whose frame resolves to the shell inside it (WX1). One door on
    /// the −z wall, cut at the width <paramref name="style"/>'s doorway states (WX7), so a section taken from the
    /// front shows a doorway and the courses around it; the marker at the piece centre gives the 2×2 pad.</summary>
    private static RoomFrame SampleOf(HouseStyle style, string? footprint)
    {
        var (width, depth) = HouseFootprints.PieceOf(footprint);
        // A whole-number marker in both axes: the pad is square, so a piece whose axes differ in parity is
        // refused outright where the marker is taken as the piece centre (WX3).
        var piece = new ColumnRect(0, 0, width, depth);
        return RoomFrames.Resolve(piece, footprint: null, shellBound: true,
                width / 2, depth / 2, RoomFrames.EntryDoors([new(0, 0, width, 0)], piece), spawn: false, out _,
                style.Doorway.Width)
            ?? throw new InvalidOperationException(
                $"the {footprint} sample piece ({width}×{depth}) does not resolve to a shell");
    }

    /// <summary>Red, on the 0–15 damage scale a room's tint reads — the same sample colour the theme cards
    /// use.</summary>
    private const int SampleColor = 14;

    private const int FloorY = 16;

    /// <summary>How far outside the shell a picture reaches: enough to show an eave overhanging it, and the
    /// ground it stands on either side.</summary>
    private const int Margin = 2;

    /// <summary>The form a paint is shown on where the library holds none of its name.</summary>
    public static HouseStyle Sample { get; } = new()
    {
        Foundation = new Foundation { Footing = true },
        Storeys =
        [
            new Storey { Clear = 4, Windows = new WindowStyle { Form = WindowForm.Pane } },
            new Storey { Clear = 3, Windows = new WindowStyle { Form = WindowForm.Pane } },
        ],
        Beams = 1,
    };

    /// <summary>The card of a house on the shell <paramref name="footprint"/> names.</summary>
    public static LibraryCard CardOf(HouseStyle style, IReadOnlyList<PaintRuleJson> paint, PictureSprites sprites, string? footprint = null)
    {
        var shell = HouseFootprints.Canonical(footprint);
        return StructureCard.Card($"house-card/{shell}", $"{HouseStyleJson.Serialize(style)}{JsonSerializer.Serialize(paint)}", sprites,
            volume: () =>
            {
                var sample = SampleOf(style, shell);
                return (Stamped(style, paint, sample), Outer(style, sample));
            });
    }

    private static BlockCuboid CutTo(HouseStyle style, BlockCuboid whole, string? part)
    {
        var eave = FloorY + style.WallCourses;
        return RoomParts.Canonical(part) switch
        {
            RoomParts.Floor => whole with { MaxY = FloorY + 1 },
            RoomParts.Wall => whole with { MinY = FloorY, MaxY = eave + 1 },
            RoomParts.Roof => whole with { MinY = eave - RoofField.MaxEaveDrop },
            _ => whole,
        };
    }

    /// <summary>The sample room's blocks as an editor turns them, for the one part it has open.</summary>
    public static TurnablePreviewDto Turnable(HouseStyle style, IReadOnlyList<PaintRuleJson> paint, string? footprint = null, string? part = null)
    {
        var sample = SampleOf(style, footprint);
        return new TurnablePreviewDto(WorldColumnPayload.Of(Stamped(style, paint, sample), within: CutTo(style, Outer(style, sample), part)));
    }

    private static VoxelWorld Stamped(HouseStyle style, IReadOnlyList<PaintRuleJson> paint, RoomFrame sample)
    {
        var world = new VoxelWorld();
        var record = new WorldProvenance();
        var tops = sample.Footprint.Grown(Margin).CellsAlongZ().ToDictionary(column => column, _ => FloorY);
        PreviewGround.Lay(world, record, tops, y => y == FloorY - 1 ? Blocks.Grass : Blocks.Dirt, floor: 1);

        var house = StatedHouse.OfRoom(sample, [], FloorY, style, paint, SampleColor);
        var room = new Piece(new PieceId(PieceKinds.House, "preview", 0), house.PlacedBy(),
            Settings: new HouseSettings(house));
        var pad = new Piece(new PieceId(PieceKinds.WoolSpawn, "preview", 0), new Placement(new Frame(sample.Pad.Footprint.Centre), new Height.Absolute(FloorY)), room.Id,
            Settings: new WoolSpawnSettings(new PadSettings(sample.Pad.Size, WoolColors.AtDamage(SampleColor)), [], [], []));
        foreach (var piece in new[] { room, pad }) Placer.Place(world, record, RecipeCatalogue.Build(piece), piece);
        PiecePaint.LayOwn(world, record, new MaskSurroundings(world, (x, z) => (x, z), PlacesOf: (id, parts) => PiecePlaces.Of(record, [], null, id, parts)), room, house);
        return world;
    }

    private static BlockCuboid Outer(HouseStyle style, RoomFrame sample) => sample.Footprint.Grown(Margin).Box(
        FloorY - style.Foundation.Depth, FloorY + style.TopCourseOver(sample.Width, sample.Length, sample.Doors[0].Edge));
}
