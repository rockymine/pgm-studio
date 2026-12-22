using PgmStudio.Build.Dressing;
using PgmStudio.Build.Stamping;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Overlay;

/// <summary>Grows cover inside drawn areas: grass, flowers, crops, cacti and lily pads.</summary>
public static class FloraOperations
{
    /// <summary>Grows an area of cover and its copies on whatever ground is still free.</summary>
    public static void Flora(DressingSite site, PropCopies<FloraProp> copies)
    {
        var area = copies.Prop;
        if (area.Points.Count < 3) return;
        var claims = site.Claims(copies);
        var laying = new Laying(site.World);
        var grown = new List<List<(int X, int Z)>>();
        foreach (var (piece, carry) in copies.Pieces.Zip(copies.Carries))
        {
            var ring = area.Points.Select(point => carry.ToMap(point[0], point[1])).Select(point => new[] { point.X, point.Z }).ToList();
            grown.Add([.. Shape.Inside(ring).OrderBy(cell => cell.Z).Where(cell => Grow(site, area, claims, laying, piece.Id, cell.X, cell.Z))]);
        }
        laying.Lay(site.Log, BuildOperations.Overlay);
        site.Place(copies, new PlacedCopies(grown.Sum(cells => cells.Count), grown), listed: false);
    }

    private static bool Grow(DressingSite site, FloraProp area, GroundClaims.LayerClaims claims, Laying laying, PieceId piece, int x, int z)
    {
        var (context, flora, seed) = (site.Context, area.Spec, area.Seed);
        if (context.KeptClearAt(x, z) is { } kept && kept != KeepOut.Beside) return false;
        var held = claims.At(x, z);
        if (held is { } holder && Overlaps.Of(new Claimant(PieceKinds.Flora), holder.Kind) != Overlap.Shares) return false;
        if (!context.GroundFor(area).TryGetValue((x, z), out var top)) return false;
        if (StandingWater.At(laying, x, top, z) is { } water)
        {
            if (!Lily(flora, seed, x, z, context.Symmetry)) return false;
            laying.Set(piece, x, water + 1, z, Blocks.LilyPad);
            return true;
        }
        if (held is not null || laying.GetBlock(x, top, z).Id != Blocks.Air) return false;

        var (groundId, groundData) = laying.GetBlock(x, top - 1, z);
        var share = DressingPalette.SoilShare(groundId, groundData);
        if (share <= 0 || PickPlant(flora, seed, x, z, share, groundId, groundData, context.Symmetry) is not { } plant) return false;
        if ((plant.Tall || plant.Id == Blocks.Cactus) && !context.AllowsCover(x, z)) return false;
        if (plant.Id == Blocks.Cactus)
        {
            var courses = Stood(flora, seed, x, z, context.Symmetry) ? CactusCourses(laying, seed, x, top, z, context.Symmetry) : 0;
            for (var course = 0; course < courses; course++) laying.Set(piece, x, top + course, z, plant.Id);
            return courses > 0;
        }
        laying.Set(piece, x, top, z, plant.Id, plant.Data);
        if (plant.Tall && top + 1 < VoxelWorld.MaxHeight) laying.Set(piece, x, top + 1, z, plant.Id, DressingPalette.DoublePlantUpper);
        return true;
    }

    private static Plant? PickPlant(FloraSpec flora, uint seed, int x, int z, double soilShare, int groundId,
        int groundData, Fold symmetry)
    {
        var (fx, fz) = symmetry.Canonical(x, z);

        var soil = DressingPalette.SoilOf(groundId);
        if (soil == Soil.Farmland) return Crop(flora, seed, fx, fz);

        if (!Grows(flora, seed, fx, fz, soilShare)) return null;

        if (DressingPalette.KeepsMushroom(groundId, groundData) && PatternNoise.Unit(fx, fz, seed + 51) < flora.MushroomShare)
        {
            var pick = PatternNoise.Unit(fx, fz, seed + 52);
            return DressingPalette.Mushrooms[(int)(pick * DressingPalette.Mushrooms.Length) % DressingPalette.Mushrooms.Length];
        }
        if (soil == Soil.Mycelium) return null;

        if (soil is Soil.Sand or Soil.Clay)
        {
            if (soil == Soil.Sand && Cactus(flora, seed, fx, fz)) return DressingPalette.Cactus;
            return PatternNoise.Unit(fx, fz, seed + 71) < flora.DeadBushShare ? DressingPalette.DeadBush : null;
        }
        if (soil != Soil.Fertile) return null;

        if (flora.TallShare > 0 && PatternNoise.Unit(fx, fz, seed + 61) < flora.TallShare)
            return PatternNoise.Unit(fx, fz, seed + 62) < flora.FernShare
                ? DressingPalette.LargeFern : DressingPalette.TallGrass;

        var flowerField = PatternNoise.Fbm(fx, fz, seed + 33, flora.FlowerScale, 2);
        if (flowerField > 1 - flora.FlowerShare && PatternNoise.Unit(fx, fz, seed + 44) < 0.7)
        {
            var pick = PatternNoise.Unit(fx, fz, seed + 88);
            return DressingPalette.Flowers[(int)(pick * DressingPalette.Flowers.Length) % DressingPalette.Flowers.Length];
        }
        if (groundId == Blocks.Dirt && PatternNoise.Unit(fx, fz, seed + 71) < flora.DeadBushShare) return DressingPalette.DeadBush;
        return PatternNoise.Unit(fx, fz, seed + 21) < flora.FernShare
            ? DressingPalette.Fern : DressingPalette.Grass;
    }

    private static bool Grows(FloraSpec flora, uint seed, int fx, int fz, double soilShare)
    {
        var share = Math.Clamp(flora.Coverage * soilShare, 0, 1);
        var clump = PatternNoise.Field(fx, fz, seed, flora.Scale, flora.Octaves, PatternNoise.NoiseShape.Plain);
        var odds = share + Math.Min(share, 1 - share) * (clump - 0.5);
        return PatternNoise.Unit(fx, fz, seed + 17) < odds;
    }

    private static Plant? Crop(FloraSpec flora, uint seed, int fx, int fz)
    {
        if (flora.CropShare <= 0 || PatternNoise.Unit(fx, fz, seed + 91) >= flora.CropShare) return null;
        IReadOnlyList<string> crops = flora.Crops is { Count: > 0 } named ? named : [CropKinds.Wheat];
        var plot = Math.Max(1, flora.Scale);
        var (px, pz) = ((int)Math.Floor(fx / (double)plot), (int)Math.Floor(fz / (double)plot));
        var pick = (int)(PatternNoise.Unit(px, pz, seed + 92) * crops.Count) % crops.Count;
        if (DressingPalette.CropBlock(crops[pick]) is not { } block) return null;

        var stage = (int)Math.Round(Math.Clamp(flora.Ripeness, 0, 1) * DressingPalette.CropRipe, MidpointRounding.AwayFromZero)
            + (int)(PatternNoise.Unit(px, pz, seed + 93) * 3) - 1;
        if (PatternNoise.Unit(fx, fz, seed + 94) < 0.2) stage -= 1;
        return new Plant(block, Math.Clamp(stage, 0, DressingPalette.CropRipe), Tall: false);
    }

    private static bool Lily(FloraSpec flora, uint seed, int x, int z, Fold symmetry)
    {
        if (flora.LilyShare <= 0) return false;
        var (fx, fz) = symmetry.Canonical(x, z);
        return Grows(flora, seed, fx, fz, 1)
            && PatternNoise.Fbm(fx, fz, seed + 55, flora.Scale, 2) >= 1 - flora.LilyShare;
    }

    private static bool Cactus(FloraSpec flora, uint seed, int fx, int fz)
        => flora.CactusShare > 0 && PatternNoise.Unit(fx, fz, seed + 81) < flora.CactusShare;

    // Minecraft 1.8: two cacti side by side break each other.
    private static bool Stood(FloraSpec flora, uint seed, int x, int z, Fold symmetry)
    {
        var (fx, fz) = symmetry.Canonical(x, z);
        var mine = PatternNoise.Unit(fx, fz, seed + 81);
        foreach (var beside in new Column(x, z).Beside())
        {
            var (nx, nz) = symmetry.Canonical(beside.X, beside.Z);
            if (Cactus(flora, seed, nx, nz) && PatternNoise.Unit(nx, nz, seed + 81) <= mine && (nx, nz) != (fx, fz))
                return false;
        }
        return true;
    }

    private static int CactusCourses(Laying world, uint seed, int x, int top, int z, Fold symmetry)
    {
        var (fx, fz) = symmetry.Canonical(x, z);
        var wanted = 1 + (int)(PatternNoise.Unit(fx, fz, seed + 82) * DressingPalette.CactusTallest);
        var courses = 0;
        while (courses < Math.Min(wanted, DressingPalette.CactusTallest) && top + courses < VoxelWorld.MaxHeight)
        {
            var y = top + courses;
            if (world.GetBlock(x, y, z).Id != Blocks.Air) break;
            if (new Column(x, z).Beside().Any(side => !Open(world.GetBlock(side.X, y, side.Z).Id))) break;
            courses++;
        }
        return courses;

        static bool Open(int blockId) => blockId == Blocks.Air || Blocks.Is(blockId, BlockTag.Growing | BlockTag.Liquid);
    }
}
