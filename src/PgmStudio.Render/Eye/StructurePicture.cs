using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Render.Eye;

/// <summary>
/// A block volume seen from outside, drawn with the game's own sprites: a building, a tree or a boulder as a
/// three-quarter view over a diorama of the ground it stands on. It is <see cref="EyeScene"/>'s picture with
/// the eye placed by the volume's size rather than by a player's position, so a card and an in-game picture
/// show one block one way.
/// </summary>
public static class StructurePicture
{
    /// <summary>Degrees the eye is turned from looking south, so a front on the −z wall is in view.</summary>
    private const double Yaw = 30;

    /// <summary>Degrees the eye looks down from the horizon.</summary>
    private const double Pitch = 28;

    /// <summary>The horizontal field of view, narrow enough that the volume keeps its proportions.</summary>
    private const double Fov = 36;

    /// <summary>How much clear sky is left round the volume, as a share of its bounding sphere.</summary>
    private const double Breathing = 1.08;

    /// <summary>The blocks of <paramref name="world"/> inside <paramref name="box"/>, drawn from the
    /// three-quarter eye that fits the whole box in a <paramref name="pixelsWide"/> ×
    /// <paramref name="pixelsHigh"/> frame, as a PNG. A box with no block in it draws as sky.</summary>
    public static byte[] Png(VoxelWorld world, BlockCuboid box, BlockTextureSet textures, int pixelsWide, int pixelsHigh)
    {
        var courses = CourseSet.Span(box.MinY, box.LastY);
        var scene = EyeScene.Of(world.Cut(box.Footprint.Cells().Select(column => (column, courses))), textures);
        return scene.Draw(Camera(box, pixelsWide, pixelsHigh), pixelsWide, pixelsHigh).Png();
    }

    /// <summary>The eye that looks at the middle of <paramref name="box"/> from far enough that the box's own
    /// bounding sphere fits the frame's narrower side.</summary>
    public static EyeCamera Camera(BlockCuboid box, int pixelsWide, int pixelsHigh)
    {
        var radius = new Vec3(box.Width, box.Height, box.Depth).Length * 0.5 * Breathing;
        var camera = new EyeCamera(0, 0, 0, Yaw, Pitch, Fov);
        var distance = EyeScene.Lens.Of(camera, pixelsWide, Math.Min(pixelsWide, pixelsHigh)).DistanceToHold(radius);
        var (x, y, z) = box.Middle() - Heading.Direction(Yaw, Pitch) * distance;
        return camera with { X = x, Y = y, Z = z };
    }
}
