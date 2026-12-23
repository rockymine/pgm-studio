using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What the line round the build areas is built of, far under the ground players stand on.</summary>
public static class OutlineRecipe
{
    /// <summary>Air blocks kept between the line and both the build areas and the ground.</summary>
    public const int Clearance = 1;

    /// <summary>How far out from the edge of a build area the line runs.</summary>
    public const int Offset = Clearance + 1;

    /// <summary>The course the line lies on.</summary>
    public const int Course = 1;

    /// <summary>The piece of the line.</summary>
    public static readonly PieceId Piece = new(PieceKinds.Outline, "build", 0);

    /// <summary>The line as unpowered wire.</summary>
    public static Stamp Build(OutlineSettings outline) =>
        new([StampPart.Of(StampParts.Outline, outline.Columns.Select(cell => new BlockPlace(cell.X, 0, cell.Z)), Blocks.RedstoneWire)]);

    /// <summary>The line: along each edge that faces the void, round the corner where two meet.</summary>
    public static OutlineSettings Along(Columns areas, Columns holes, Columns ground)
    {
        var build = areas.Except(holes);
        var taken = build.Union(ground);
        var facing = Sides.All.ToDictionary(side => side, side => build.Except(taken.Shifted(side.Opposite(), 1)));
        var line = Sides.All.Aggregate(Columns.Empty, (all, side) => all.Union(facing[side].Shifted(side, Offset)));
        foreach (var across in new[] { Side.West, Side.East })
            foreach (var along in new[] { Side.North, Side.South })
                for (var step = 1; step <= Offset; step++)
                {
                    var corner = facing[across].Intersect(facing[along]);
                    line = line.Union(corner.Shifted(across, step).Shifted(along, Offset)).Union(corner.Shifted(across, Offset).Shifted(along, step));
                }
        return new(line.Except(taken.Grown(Clearance, Neighbours.Eight)));
    }
}
