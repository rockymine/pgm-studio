using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Eye;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>State files and models in the game's own form, read into rectangles.</summary>
public sealed class BlockModelSetTests
{
    /// <summary>A half box under a parent's shape, its sides naming textures through two references, and the
    /// state that turns it.</summary>
    private static BlockModelSet Set(string variant) => BlockModelSet.Of(
        new Dictionary<string, string> { ["stone"] = "{\"variants\":{\"normal\":" + variant + "}}" },
        new Dictionary<string, string>
        {
            ["half"] = """
                {"textures":{"side":"#all"},"elements":[{"from":[0,0,0],"to":[16,8,8],"faces":{
                  "north":{"texture":"#side"},"up":{"texture":"#side","uv":[0,0,16,4]}}}]}
                """,
            ["stone"] = """{"parent":"block/half","textures":{"all":"blocks/stone"}}""",
        });

    private static ModelQuad Facing(IReadOnlyList<ModelQuad> quads, double x, double y, double z) =>
        quads.Single(quad => quad.Normal.Dot(new Vec3(x, y, z)) > 0.99);

    private static GameState Stone => new("stone", new Dictionary<string, string>());

    [Test]
    public async Task A_model_takes_its_parents_shape_and_follows_the_texture_references()
    {
        var quads = Set("""{"model":"stone"}""").Find(Stone)!;

        await Assert.That(quads.Select(quad => quad.Texture)).IsEquivalentTo(["stone", "stone"]);
        await Assert.That(Facing(quads, 0, 0, -1).Corners.Max(corner => corner.Y)).IsEqualTo(0.5);
    }

    [Test]
    public async Task A_stated_cut_of_the_texture_is_used_for_the_side()
    {
        var up = Facing(Set("""{"model":"stone"}""").Find(Stone)!, 0, 1, 0);

        await Assert.That(up.Uv[2]).IsEqualTo((1.0, 0.25));
    }

    [Test]
    public async Task A_turn_about_the_vertical_moves_the_box_round_the_cell()
    {
        var turned = Set("""{"model":"stone","y":90}""").Find(Stone)!;

        var side = Facing(turned, 1, 0, 0);
        await Assert.That(side.Corners.Min(corner => corner.X)).IsEqualTo(1.0);
    }

    [Test]
    public async Task A_locked_turn_leaves_the_texture_where_it_lies()
    {
        var quads = Set("""{"model":"stone","y":90,"uvlock":true}""").Find(Stone)!;

        var up = Facing(quads, 0, 1, 0);
        for (var corner = 0; corner < 4; corner++)
            await Assert.That(up.Uv[corner]).IsEqualTo((up.Corners[corner].X, up.Corners[corner].Z));
    }

    [Test]
    public async Task The_first_model_of_a_list_is_taken()
    {
        var quads = Set("""[{"model":"stone"},{"model":"half"}]""").Find(Stone)!;

        await Assert.That(quads.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_state_the_pack_does_not_hold_has_no_model()
    {
        var found = Set("""{"model":"stone"}""").Find(new GameState("dirt", new Dictionary<string, string>()));

        await Assert.That(found).IsNull();
    }

    [Test]
    public async Task A_box_turned_an_eighth_is_stretched_to_reach_the_corners()
    {
        var element = new ModelElement(new Vec3(8, 0, 0), new Vec3(8, 16, 16),
            new Dictionary<string, ModelFace> { ["east"] = new("cross") },
            new ModelRotation(new Vec3(8, 8, 8), 'y', 45, Rescale: true));

        var corners = element.Quads().Single().Corners;

        await Assert.That(corners.Min(corner => corner.X)).IsEqualTo(0).Within(1e-9);
        await Assert.That(corners.Max(corner => corner.Z)).IsEqualTo(1).Within(1e-9);
    }
}
