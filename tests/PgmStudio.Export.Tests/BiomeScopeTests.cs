using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using fNbt;
using PgmStudio.Export;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Builder;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>The biomes of a built map: what a column carries, the same on every image, and the step that says so.</summary>
public sealed class BiomeScopeTests
{
    private static string Layout(string biome) => """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"land","type":"rectangle","operation":"add","min_x":4,"min_z":4,"max_x":24,"max_z":24,"floor":0,"height":8}],
            "groups":[{"id":"half","mirrors":true,"shapeIds":["land"]}]}}],
         "biome":BIOME}
        """.Replace("BIOME", biome);

    private static BuiltWorld Build(string biome) =>
        WorldBuilder.Build(Layout(biome), new MapIntent { Symmetry = new Fold(FoldMode.Rot180) });

    /// <summary>The biome a region file carries for a column.</summary>
    private static byte BiomeAt(VoxelWorld world, int x, int z)
        => AnvilRegion.FromWorld(world).First(c => c.ChunkX == (x >> 4) && c.ChunkZ == (z >> 4))
            .Level.Get<NbtByteArray>("Biomes")!.Value[((z & 15) << 4) | (x & 15)];

    [Test]
    public async Task A_board_stating_no_field_stays_plains_and_has_no_biome_step()
    {
        var built = Build("null");

        await Assert.That(BiomeAt(built.World, 8, 8)).IsEqualTo(Biome.Plains);
        await Assert.That(built.Provenance.Steps.Any(step => step.Piece.Kind == PieceKinds.Biome)).IsFalse();
    }

    [Test]
    public async Task Every_column_answers_the_stated_field_and_the_log_says_so_once()
    {
        var built = Build("""{"kind":"solid","id":37}""");

        await Assert.That(built.World.Columns.All(column => built.World.GetBiome(column.X, column.Z) == Biome.Mesa)).IsTrue();
        await Assert.That(BiomeAt(built.World, -8, -8)).IsEqualTo(Biome.Mesa);

        var step = built.Provenance.Steps.Single(step => step.Piece.Kind == PieceKinds.Biome);
        await Assert.That((step.Stage, step.Operation)).IsEqualTo((BuildStages.Populate, BuildOperations.Paint));
        await Assert.That(step.Columns).IsEmpty();
    }

    [Test]
    public async Task A_mirrored_board_answers_the_same_biome_at_a_cell_and_at_its_image()
    {
        var world = Build("""{"kind":"cell","seed":7,"cellSize":8,"jitter":100,"palette":[2,5]}""").World;

        await Assert.That(world.Columns.Select(column => world.GetBiome(column.X, column.Z)).Distinct().Count()).IsEqualTo(2);
        await Assert.That(world.Columns.Where(column => world.GetBiome(column.X, column.Z) != world.GetBiome(-1 - column.X, -1 - column.Z))).IsEmpty();
    }

    /// <summary>The field comes off the layout's own key, which is where a map states it.</summary>
    [Test]
    public async Task The_field_is_read_off_the_layout()
    {
        const string layout = """
        {"layers":[{"base_y":0,"layout":{"shapes":[]}}],
         "biome":{"kind":"solid","id":2}}
        """;

        await Assert.That(BiomeScope.FieldOf(layout)?.At(4, 4)).IsEqualTo(Biome.Desert);
        await Assert.That(BiomeScope.FieldOf("""{"layers":[]}""")).IsNull();
    }
}
