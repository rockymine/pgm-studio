using PgmStudio.Build.Place;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Render;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>
/// What the dressing pass records about the things it puts down: every piece, not only its buildings. A tree
/// separates from built ground by material, but what material cannot say is that a pass put it there, or which
/// piece it belonged to, so a flora piece that landed nothing would look exactly like one that was never
/// authored. Every piece answers for its own columns.
/// </summary>
public sealed class DressingProvenanceTests
{
    private static readonly PieceId Grown = new(PieceKinds.Tree, "t", 0);

    private static (VoxelWorld World, Dictionary<Column, int> SurfaceTop) Plateau(int size = 48)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<Column, int>();
        for (var z = -size / 2; z < size / 2; z++)
            for (var x = -size / 2; x < size / 2; x++)
            {
                for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
                world.SetBlock(x, 7, z, Blocks.Grass);
                top[(x, z)] = 8;
            }
        return (world, top);
    }

    private static PieceGround Context(
        Dictionary<Column, int> top, IReadOnlyList<PlacedPiece> placements, FoldMode symmetry = FoldMode.None)
        => new(top, placements, new Fold(symmetry));

    private static DressingPlacement Dress(IReadOnlyList<PlacedPiece> placements, FoldMode symmetry = FoldMode.None)
    {
        var (world, top) = Plateau();
        return PieceGround.Decorate(world, Context(top, placements, symmetry));
    }

    [Test]
    [Arguments("tree")] [Arguments("boulder")]
    public async Task Every_kind_of_piece_claims_the_columns_it_covered(string kind)
    {
        var placed = Dress([
            new TreePiece { Id = "t1", X = 6, Z = 6, Seed = 5 },
            new BoulderPiece { Id = "b1", X = -8, Z = 8, Seed = 3 },
        ]);

        var claims = placed.Placements.Where(entry => entry.Piece.Kind == kind).ToList();

        await Assert.That(claims).IsNotEmpty();
        await Assert.That(claims.Sum(claim => claim.Cells.Count)).IsGreaterThan(0);
        await Assert.That(claims.Select(claim => claim.Piece.Built).Distinct()).IsEquivalentTo(new[] { false });
    }

    [Test]
    public async Task A_piece_carries_the_id_its_author_gave_it()
    {
        // The whole point of recording it: a read-back can name which piece a column belonged to, which is
        // what makes "this piece landed nothing" a thing the record can prove rather than a thing nobody sees.
        var placed = Dress([new TreePiece { Id = "oak-by-the-gate", X = 4, Z = 4, Seed = 1 }]);

        await Assert.That(placed.Placements.Select(claim => claim.Piece))
                    .Contains(new PieceId("tree", "oak-by-the-gate", 0));
    }

    [Test]
    public async Task A_building_is_a_structure_and_a_tree_beside_it_is_not()
    {
        // Both are the dressing pass's, and a material test would call the house's spruce posts a grove — the
        // layer is what keeps a reader asking for buildings from being handed the tree.
        var placed = Dress([
            new HousePiece
            {
                Id = "h1",
                Wings = [new AuthoredWing([[0, 0], [8, 8]])],
                Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
            },
            new TreePiece { Id = "t1", X = -10, Z = -10, Seed = 5 },
        ]);

        await Assert.That(placed.Placements.Single(c => c.Piece.Kind == "house").Piece.Built)
                    .IsTrue();
        await Assert.That(placed.Placements.Single(c => c.Piece.Kind == "tree").Piece.Built)
                    .IsFalse();
        await Assert.That(placed.Structures.Select(c => c.Piece.Kind)).IsEquivalentTo(new[] { "house" });
    }

    [Test]
    public async Task A_piece_that_landed_nothing_claims_nothing()
    {
        // The case the record exists to make visible: no claim at all, rather than a claim over bare ground.
        var (world, top) = Plateau();
        var blocked = new PieceGround(top, [new TreePiece { Id = "t1", X = 4, Z = 4, Seed = 5 }],
                                          Fold.None,
                                          Regions: new Dictionary<string, Columns> { [PlayRegions.KeptClear] = Columns.Of([new Column(4, 4)]) });

        var placed = PieceGround.Decorate(world, blocked);

        await Assert.That(placed.Trees).IsEqualTo(0);
        await Assert.That(placed.Placements).IsEmpty();
        await Assert.That(placed.Declines.Single().Rule).IsEqualTo(DressingRules.KeptClear);
    }

    [Test]
    public async Task A_mirrored_piece_claims_each_of_its_images_apart()
    {
        // One authored thing, two images — and the record says which half is which, exactly as a building's
        // does. Merging them would say the piece landed somewhere without saying on which side.
        var placed = Dress([new TreePiece { Id = "t1", X = 8, Z = 8, Seed = 5 }], symmetry: FoldMode.Rot180);

        await Assert.That(placed.Trees).IsEqualTo(2);
        await Assert.That(placed.Placements.Count).IsEqualTo(2);
        await Assert.That(placed.Placements.Select(claim => claim.Piece.Identity).Distinct().Count()).IsEqualTo(1);
        await Assert.That(placed.Placements.Select(claim => claim.Piece.Image).Order())
                    .IsEquivalentTo(new[] { 0, 1 });

        var authored = placed.Placements.Single(claim => claim.Piece.Image == 0);
        var mirror = placed.Placements.Single(claim => claim.Piece.Image == 1);
        await Assert.That(authored.Cells.All(cell => cell is { X: > 0, Z: > 0 })).IsTrue();
        await Assert.That(mirror.Cells.All(cell => cell is { X: < 0, Z: < 0 })).IsTrue();
    }

    [Test]
    public async Task Every_piece_that_stands_is_listed_at_each_of_its_images_with_its_height()
    {
        var placed = Dress([
            new HousePiece { Id = "h1", Wings = [new AuthoredWing([[2, 2], [10, 8]])], Style = new HouseStyle(), RecipeKey = "cottage" },
            new TreePiece { Id = "t1", X = 16, Z = 16, Turn = 90, Seed = 5, RecipeKey = "oak" },
            new BoulderPiece { Id = "b1", X = -16, Z = 16, Seed = 3 },
            new ChestPiece { Id = "c1", X = 4, Z = 18 },
            new CloudPiece { Id = "s1", X = -10, Z = 4, Height = new Height.Absolute(60), Seed = 4 },
        ], symmetry: FoldMode.Rot180);

        var listed = placed.Record!.Pieces.ToDictionary(piece => piece.Id, piece => piece with { Settings = null });
        await Assert.That(listed.Keys).IsEquivalentTo(placed.Placements.Select(claim => claim.Piece));
        await Assert.That(listed.Count).IsEqualTo(10);

        await Assert.That(listed[new PieceId(PieceKinds.House, "h1", 0)])
            .IsEqualTo(new Piece(new PieceId(PieceKinds.House, "h1", 0), new Placement(new Frame((6, 5)), new Height.Absolute(7)), Recipe: "cottage"));
        await Assert.That(listed[new PieceId(PieceKinds.House, "h1", 1)].Placement.Frame.Turn).IsEqualTo(Turn.HalfTurn);
        await Assert.That(listed[new PieceId(PieceKinds.Tree, "t1", 1)])
            .IsEqualTo(new Piece(new PieceId(PieceKinds.Tree, "t1", 1), new Placement(new Frame((-17, -17), Turn.Anticlockwise), new Height.Absolute(8), Writes.Yield), Recipe: "oak"));
        await Assert.That(listed[new PieceId(PieceKinds.Cloud, "s1", 0)].Placement.Height).IsEqualTo(new Height.Absolute(60));
    }
}
