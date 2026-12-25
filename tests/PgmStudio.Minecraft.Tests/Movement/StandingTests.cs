using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Minecraft.Tests.Movement;

/// <summary>
/// Where a player stands in a column. The cases are the shapes a board builds, open terrain, a tree and a house,
/// and the two that offer nowhere to stand.
/// </summary>
public sealed class StandingTests
{
    private static int? Standing(params (int Floor, int TopCourse)[] spans)
        => Walk.Standing(spans, []).Select(stand => (int?)stand.Top).FirstOrDefault();

    [Test]
    public async Task Open_terrain_stands_on_its_own_surface()
        => await Assert.That(Standing((0, 18))).IsEqualTo(19);

    [Test]
    public async Task A_wooded_column_stands_on_the_terrain_and_not_on_its_canopy()
        => await Assert.That(Standing((0, 18), (24, 27))).IsEqualTo(19);

    [Test]
    public async Task A_walled_column_stands_on_the_roof_over_a_boxed_in_wall()
        // Terrain to y18, a wall y19-25 on it, an eave at y27 and a roof course at y28.
        => await Assert.That(Standing((0, 18), (19, 25), (27, 27), (28, 28))).IsEqualTo(29);

    [Test]
    public async Task A_wall_top_with_room_over_it_is_somewhere_to_stand()
        => await Assert.That(Standing((0, 18), (19, 25), (28, 28))).IsEqualTo(26);

    [Test]
    public async Task A_room_under_a_roof_stands_on_its_floor()
        => await Assert.That(Standing((0, 19), (28, 28))).IsEqualTo(20);

    [Test]
    public async Task A_crawl_space_is_not_somewhere_to_stand()
        => await Assert.That(Standing((0, 10), (12, 20))).IsEqualTo(21);

    [Test]
    public async Task A_column_solid_to_the_sky_offers_no_place()
        => await Assert.That(Standing((0, 255))).IsNull();

    [Test]
    public async Task The_headroom_a_surface_needs_is_the_one_the_walk_states()
    {
        await Assert.That(Standing((0, 10), (11 + Walk.Headroom, 20))).IsEqualTo(11);
        await Assert.That(Standing((0, 10), (10 + Walk.Headroom, 20))).IsEqualTo(21);
    }
}
