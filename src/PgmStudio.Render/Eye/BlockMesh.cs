using PgmStudio.Geom;

namespace PgmStudio.Render.Eye;

/// <summary>A block ready to be met by rays: its rectangles with their sprites, facing outward.</summary>
internal sealed class BlockMesh
{
    private readonly record struct Face(Vec3 Origin, Vec3 Along, Vec3 Down, Vec3 Normal, double U0, double V0,
                                        double UAlong, double VAlong, double UDown, double VDown,
                                        BlockSprite Sprite, double Shade)
    {
        public uint Texel(Vec3 point)
        {
            var from = point - Origin;
            double s = from.Dot(Along), t = from.Dot(Down);
            if (s < -1e-9 || s > 1 + 1e-9 || t < -1e-9 || t > 1 + 1e-9) return 0;
            return Sprite.At(U0 + s * UAlong + t * UDown, V0 + s * VAlong + t * VDown);
        }
    }

    private readonly Face[] _faces;

    private readonly Face[][]? _cube;

    /// <summary>Whether no rectangle of it has a sprite.</summary>
    public bool Empty => _faces.Length == 0;

    private readonly bool _blends;

    private BlockMesh(Face[] faces, Face[][]? cube, bool blends) => (_faces, _cube, _blends) = (faces, cube, blends);

    /// <summary>The mesh of <paramref name="quads"/>, leaving out those with no sprite.</summary>
    /// <param name="blends">Whether a texel covers by its alpha.</param>
    public static BlockMesh Of(IReadOnlyList<ModelQuad> quads, Func<ModelQuad, BlockSprite?> spriteOf,
                               bool blends = false)
    {
        var faces = new List<Face>(quads.Count);
        var sides = new List<Face>[6];
        var cube = true;
        foreach (var quad in quads)
        {
            if (spriteOf(quad) is not { } sprite) continue;
            Vec3 origin = quad.Corners[0], along = quad.Corners[1] - origin, down = quad.Corners[3] - origin;
            double alongSquared = along.Dot(along), downSquared = down.Dot(down);
            if (alongSquared < 1e-12 || downSquared < 1e-12) continue;
            var normal = quad.Normal;
            var (u0, v0) = quad.Uv[0];
            var (u1, v1) = quad.Uv[1];
            var (u3, v3) = quad.Uv[3];
            var face = new Face(origin, along * (1 / alongSquared), down * (1 / downSquared), normal, u0, v0,
                u1 - u0, v1 - v0, u3 - u0, v3 - v0, sprite, quad.Shaded ? ShadeOf(quad) : 1.0);
            faces.Add(face);
            if (CoveredSide(quad, normal) is { } side) (sides[side] ??= []).Add(face);
            else cube = false;
        }
        cube &= sides.All(side => side is not null);
        return new BlockMesh([.. faces], cube ? [.. sides.Select(side => side!.ToArray())] : null, blends);
    }

    private static double ShadeOf(ModelQuad quad)
    {
        var (faceX, faceY, faceZ) = quad.Normal;
        var (wide, tall, deep) = (Math.Abs(faceX), Math.Abs(faceY), Math.Abs(faceZ));
        return tall >= wide && tall >= deep ? faceY > 0 ? 1.0 : 0.5 : wide > deep ? 0.6 : 0.8;
    }

    private static int? CoveredSide(ModelQuad quad, Vec3 normal)
    {
        static bool Ends(double value) => Math.Abs(value) < 1e-9 || Math.Abs(value - 1) < 1e-9;
        if (!quad.Corners.All(corner => Ends(corner.X) && Ends(corner.Y) && Ends(corner.Z))) return null;
        var (first, third) = (quad.Corners[0], quad.Corners[2]);
        var span = third - first;
        if (Math.Abs(span.X) + Math.Abs(span.Y) + Math.Abs(span.Z) < 2 - 1e-9) return null;
        for (var axis = 0; axis < 3; axis++)
        {
            var (value, direction) = axis == 0 ? (first.X, normal.X) : axis == 1 ? (first.Y, normal.Y) : (first.Z, normal.Z);
            if (Math.Abs(direction) < 0.99) continue;
            return axis * 2 + (direction > 0 && value > 0.5 ? 1 : direction < 0 && value < 0.5 ? 0 : -1) is var side
                && side >= axis * 2 ? side : null;
        }
        return null;
    }

    /// <summary>Lays into <paramref name="colour"/> what a ray meets in the cell, and says whether it met
    /// anything.</summary>
    /// <param name="local">The ray's origin from the cell's minimum corner.</param>
    /// <param name="axis">The side it entered the cell through.</param>
    /// <param name="joined">Whether that side is shared, and so missing.</param>
    public bool Hit(Vec3 local, Vec3 ray, double entered, int axis, double leaves, bool joined, ref RayColour colour)
    {
        if (_cube is { } cube)
        {
            if (joined) return false;
            var side = axis * 2 + ((axis == 0 ? ray.X : axis == 1 ? ray.Y : ray.Z) > 0 ? 0 : 1);
            var point = local + ray * entered;
            var found = 0u;
            var shade = 1.0;
            foreach (var face in cube[side])
                if (face.Texel(point) is var texel && Covers(texel))
                    (found, shade) = (texel, face.Shade);
            if (found == 0) return false;
            colour.Add(Shade(found, shade), Alpha(found));
            return true;
        }

        var from = joined ? entered + 1e-5 : entered - 1e-5;
        var met = false;
        while (!colour.Full && Nearest(local, ray, from, leaves + 1e-5) is var (at, texel, shade))
        {
            colour.Add(Shade(texel, shade), Alpha(texel));
            met = true;
            from = at + 1e-5;
        }

        return met;
    }

    /// <summary>What a ray meets first between two distances, a colour and how much of it, or null.</summary>
    public (double At, int Colour, double Alpha)? Meet(Vec3 local, Vec3 ray, double from, double to) =>
        Nearest(local, ray, from, to) is var (at, texel, shade) ? (at, Shade(texel, shade), Alpha(texel)) : null;

    private (double At, uint Texel, double Shade)? Nearest(Vec3 local, Vec3 ray, double from, double to)
    {
        (double At, uint Texel, double Shade)? nearest = null;
        foreach (var face in _faces)
        {
            var facing = face.Normal.Dot(ray);
            if (facing > -1e-12) continue;
            var t = (face.Origin - local).Dot(face.Normal) / facing;
            if (t < from || t > to || t > (nearest?.At ?? double.MaxValue) + 1e-9) continue;
            var texel = face.Texel(local + ray * t);
            if (Covers(texel)) nearest = (t, texel, face.Shade);
        }

        return nearest;
    }

    private bool Covers(uint texel) => texel >> 24 >= (_blends ? 1u : 128u);

    private double Alpha(uint texel) => _blends ? (texel >> 24) / 255.0 : 1;

    private static int Shade(uint texel, double shade) =>
        ((int)(((texel >> 16) & 0xFF) * shade) << 16) | ((int)(((texel >> 8) & 0xFF) * shade) << 8)
        | (int)((texel & 0xFF) * shade);
}
