using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>What each thing an intent states becomes on another side of a symmetric map.</summary>
public static class Images
{
    /// <summary>The <paramref name="k"/>-th image of a position.</summary>
    public static Pt Image(this Pt at, Fold fold, int k)
    {
        var (x, z) = fold.Point(at.X, at.Z, k);
        return at with { X = x, Z = z };
    }

    /// <summary>The <paramref name="k"/>-th image of a point naming a block, each whole coordinate read as the block's.</summary>
    public static Pt BlockImage(this Pt block, Fold fold, int k)
    {
        const double middle = 0.5;
        var inset = new Vec3(double.IsInteger(block.X) ? middle : 0, 0, double.IsInteger(block.Z) ? middle : 0);
        var turned = fold.ImageTurn(k).Transposes() ? new Vec3(inset.Z, 0, inset.X) : inset;
        return Image(block + inset, fold, k) - turned;
    }

    /// <summary>The anchor of the <paramref name="k"/>-th image of a structure, so its footprint is the image of this one's.</summary>
    public static Pt AnchorImage(this Pt anchor, (int Width, int Depth) footprint, Fold fold, int k)
    {
        var (x, z) = fold.Image(ObjectiveFootprint.Anchored(anchor, footprint), k).Centre;
        return anchor with { X = x, Z = z };
    }

    /// <summary>A displacement turned with the <paramref name="k"/>-th image.</summary>
    public static Vec3 Turned(this Vec3 step, Fold fold, int k)
    {
        var (dx, dz) = fold.ImageTurn(k).Linear(step.X, step.Z);
        return step with { X = dx, Z = dz };
    }

    /// <summary>The side a point lies on seen from a column, turned alike for every image of the two.</summary>
    public static Side SideToward(this Fold fold, Column column, Pt point)
    {
        var canonical = fold.Canonical(column.X, column.Z);
        var turn = fold.ImageTurn(Enumerable.Range(0, fold.Order).First(k => fold.ImageCell(canonical.X, canonical.Z, k) == column));
        var (centre, back) = (column.Centre, turn.Inverse());
        return Sides.Toward(back.Linear(centre[0], centre[1]), back.Linear(point.X, point.Z)).Turned(turn);
    }

    /// <summary>The <paramref name="k"/>-th image of a rectangle, unrounded.</summary>
    public static Rectangle Image(this Rectangle rect, Fold fold, int k) => fold.Image(rect, k);

    /// <summary>The <paramref name="k"/>-th image of a ring.</summary>
    public static TRing Image<TRing>(this TRing ring, Fold fold, int k) where TRing : RegionRing =>
        k == 0 ? ring : (TRing)ring.Mapped((x, z) => fold.Point(x, z, k));

    /// <summary>The <paramref name="k"/>-th image of a block volume.</summary>
    public static BlockCuboid Image(this BlockCuboid box, Fold fold, int k) => fold.Image(box, k);

    /// <summary>A size along the axes of the <paramref name="k"/>-th image.</summary>
    public static BlockSize Image(this BlockSize size, Fold fold, int k)
    {
        var (width, depth) = fold.ImageTurn(k).Extent(size.Width, size.Depth);
        return size with { Width = width, Depth = depth };
    }

    /// <summary>The yaw that looks on the <paramref name="k"/>-th image the way <paramref name="yaw"/> looks here, in [0, 360).</summary>
    public static double YawImage(this Fold fold, double yaw, int k) => Math.Round(Heading.Turned(yaw, fold.ImageTurn(k)), 1);

    /// <summary>The door on the <paramref name="k"/>-th image, its wall turned with it.</summary>
    public static StatedDoor Image(this StatedDoor door, Fold fold, int k) =>
        door.Mapped((x, z) => fold.Point(x, z, k), edge => edge.Turned(fold.ImageTurn(k)));

    /// <summary>The house on the <paramref name="k"/>-th image, on whole blocks.</summary>
    public static RoomHouse Image(this RoomHouse house, Fold fold, int k) =>
        k == 0 ? house : house.Mapped(rect => fold.Image(rect, k).Rounded(), fold.ImageTurn(k));

    /// <summary>The chest on the <paramref name="k"/>-th image.</summary>
    public static ChestMarker Image(this ChestMarker chest, Fold fold, int k)
    {
        var (x, z) = fold.ImageCell(chest.X, chest.Z, k);
        return chest with
        {
            X = x, Z = z, Stamp = chest.Stamp.At(k),
            Facing = SideWords.OfWord(chest.Facing)?.Turned(fold.ImageTurn(k)).Word() ?? chest.Facing,
        };
    }

    /// <summary>The middle of the iron cube a marker on the <paramref name="k"/>-th image stands for.</summary>
    public static Pt CubeMiddle(this Pt iron, Fold fold, int k)
    {
        var (x, z) = AuthoredOf(iron, fold, k);
        var cube = fold.Image(RoomFrames.IronCube(x, z), k);
        return iron with { X = cube.CentreX, Z = cube.CentreZ };
    }

    /// <summary>Where a room's marker on the <paramref name="k"/>-th image takes its pad, the image of the authored one's place.</summary>
    public static Pt PadMarker(this Pt marker, Fold fold, int k)
    {
        var (x, z) = AuthoredOf(marker, fold, k);
        if (fold.ImageTurn(k) == Turn.None || !SpawnPad.MixedParity(x, z)) return marker;
        var (padX, padZ) = SpawnPad.SameParity(x, z);
        return (marker with { X = padX, Z = padZ }).Image(fold, k);
    }

    private static (double X, double Z) AuthoredOf(Pt image, Fold fold, int k)
    {
        var (x, z) = fold.ImageTurn(k).Inverse().About(image.X, image.Z, fold.CentreX, fold.CentreZ);
        return Column.OnHalves(x, z);
    }

    /// <summary>The iron cube on the <paramref name="k"/>-th image.</summary>
    public static IronCube Image(this IronCube cube, Fold fold, int k)
    {
        var image = fold.Image(ColumnRect.FromSize(cube.MinX, cube.MinZ, RoomFrames.IronSpan, RoomFrames.IronSpan), k);
        return cube with { MinX = image.MinX, MinZ = image.MinZ, Stamp = cube.Stamp.At(k) };
    }

    /// <summary>The redstone line on the <paramref name="k"/>-th image.</summary>
    public static RedstoneLine Image(this RedstoneLine line, Fold fold, int k)
    {
        var (x1, z1) = fold.ImageCell(line.X1, line.Z1, k);
        var (x2, z2) = fold.ImageCell(line.X2, line.Z2, k);
        return line with { X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, Stamp = line.Stamp.At(k) };
    }

    /// <summary>The wall on the <paramref name="k"/>-th image, each corner on the block corner it lands on.</summary>
    public static WallStructure Image(this WallStructure wall, Fold fold, int k) => wall with
    {
        Points = [.. wall.Points.Select(point =>
        {
            var (x, z) = fold.Point(point[0], point[1], k);
            return new[] { (int)Math.Round(x), (int)Math.Round(z) };
        })],
        Stamp = wall.Stamp.At(k),
    };
}
