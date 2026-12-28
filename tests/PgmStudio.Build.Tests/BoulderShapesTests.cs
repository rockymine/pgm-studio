using PgmStudio.Build.Recipes.Boulders;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The blocks a boulder is filled from. A boulder is a glacial erratic —
/// a mass carried here and left standing on the ground — so what these assert is the proportion that reads as
/// weight: the bulk over the surface, a broad foot at it, a rock taller than a step, and a silhouette that is
/// this rock's rather than the form's.
/// </summary>
public sealed class BoulderShapesTests
{
    /// <summary>The blocks a rock of this form and size fills, in its own frame with the ground at y = 0.</summary>
    private static HashSet<BlockPlace> Rock(BoulderForm form, double size, uint seed) =>
        Rock(new BoulderStyle { Form = form, Size = size }, seed);

    /// <summary>The blocks a rock of this recipe fills, in its own frame with the ground at y = 0.</summary>
    private static HashSet<BlockPlace> Rock(BoulderStyle style, uint seed) =>
        [.. BoulderShapes.Body(style, seed, (0, 0)).Select(block => (block.X, block.Y, block.Z))];

    /// <summary>How many courses a rock stands over the ground, and the most blocks it spans across in plan.</summary>
    private static (int Stands, int Across) Extent(HashSet<BlockPlace> rock) =>
        (rock.Max(cell => cell.Y) + 1,
         Math.Max(rock.Max(cell => cell.X) - rock.Min(cell => cell.X), rock.Max(cell => cell.Z) - rock.Min(cell => cell.Z)) + 1);

    [Test]
    public async Task A_low_wide_erratic_is_a_slab_and_a_tall_narrow_one_a_standing_stone()
    {
        foreach (var seed in new uint[] { 3, 11, 29 })
        {
            var slab = Extent(Rock(new BoulderStyle { Size = 6.5, Width = 0.85, Height = 0.25 }, seed));
            var stone = Extent(Rock(new BoulderStyle { Size = 2, Width = 0.75, Height = 3 }, seed));

            await Assert.That(slab.Stands * 3).IsLessThanOrEqualTo(slab.Across).Because("a slab is at least three times as long as it is tall");
            await Assert.That(stone.Stands * 2).IsGreaterThanOrEqualTo(stone.Across * 3).Because("a standing stone is at least half again as tall as it is across");
        }
    }

    [Test]
    public async Task Proportions_of_one_change_nothing()
    {
        foreach (var form in Enum.GetValues<BoulderForm>())
            await Assert.That(Rock(new BoulderStyle { Form = form, Size = 5, Width = 1, Height = 1 }, 7).SetEquals(Rock(form, 5, 7)))
                .IsTrue();
    }

    [Test]
    [Arguments(BoulderForm.Round, 0.25)]
    [Arguments(BoulderForm.Outcrop, 0.3)]
    [Arguments(BoulderForm.Cairn, 0.15)]
    public async Task A_rock_without_a_rough_edge_is_as_rough_as_its_form(BoulderForm form, double share)
    {
        foreach (var seed in new uint[] { 3, 11, 29 })
        {
            await Assert.That(Rock(Rough(form, share), seed).SetEquals(Rock(form, 6, seed))).IsTrue();
            await Assert.That(Rock(Rough(form, share + 0.1), seed).SetEquals(Rock(form, 6, seed))).IsFalse();
        }
    }

    private static BoulderStyle Rough(BoulderForm form, double share) => new() { Form = form, Size = 6, Rough = new StatedRough { Share = share } };

    [Test]
    public async Task Narrow_rocks_lie_on_headings_of_their_own()
    {
        var headings = new HashSet<bool>();
        for (uint seed = 1; seed <= 12; seed++)
        {
            var rock = Rock(new BoulderStyle { Size = 6, Width = 0.4, Height = 0.6 }, seed);
            var alongX = rock.Max(cell => cell.X) - rock.Min(cell => cell.X);
            var alongZ = rock.Max(cell => cell.Z) - rock.Min(cell => cell.Z);
            headings.Add(alongX > alongZ);
        }
        await Assert.That(headings.Count).IsEqualTo(2).Because("some lie longer along x and some along z");
    }

    [Test]
    public async Task An_erratic_stands_on_the_ground_and_is_only_bedded_into_it()
    {
        foreach (var share in new[] { 0.25, 0.5 })
        foreach (var size in new[] { 2.0, 4.0, 7.0, 10.0 })
        {
            var rock = Rock(new BoulderStyle { Size = size, Rough = new StatedRough { Share = share } }, seed: 11);
            var below = rock.Count(cell => cell.Y < 0);

            // Most of the rock is over the surface: a mass a glacier left, not a knuckle of bedrock emerging.
            await Assert.That(below / (double)rock.Count).IsLessThan(0.30);
            await Assert.That(below).IsGreaterThan(0);   // and bedded, so no course shows daylight under it
        }
    }

    [Test]
    public async Task An_erratic_carries_its_weight_low_and_stands_taller_than_it_is_bedded()
    {
        foreach (var size in new[] { 4.0, 7.0, 10.0 })
        {
            var rock = Rock(BoulderForm.Round, size, seed: 11);
            var stands = rock.Max(cell => cell.Y) + 1;
            var wide = rock.Max(cell => cell.X) - rock.Min(cell => cell.X) + 1;

            // Tall enough to take cover behind rather than step over, and never a pole.
            await Assert.That(stands).IsGreaterThan((int)size);
            await Assert.That(stands / (double)wide).IsGreaterThan(0.4);
            await Assert.That(stands / (double)wide).IsLessThan(1.0);

            // The foot is nearly the rock's whole width, which is what reads as weight rather than balance.
            var foot = rock.Where(cell => cell.Y == 0).ToList();
            await Assert.That(foot.Max(cell => cell.X) - foot.Min(cell => cell.X) + 1)
                .IsGreaterThan((int)(wide * 0.75));

            // And its bulk is in the lower half of what stands above the ground.
            var lower = rock.Count(cell => cell.Y >= 0 && cell.Y < stands / 2.0);
            await Assert.That(lower / (double)rock.Count(cell => cell.Y >= 0)).IsGreaterThan(0.5);
        }
    }

    [Test]
    public async Task Two_rocks_of_one_form_and_size_are_not_the_same_rock()
    {
        // The lobes are thrown out on bearings hashed from the rock's own seed, so a scatter of erratics is a
        // scatter of shapes rather than one shape stamped over and over.
        var first = Rock(BoulderForm.Round, 7, seed: 11);
        var again = Rock(BoulderForm.Round, 7, seed: 11);
        var other = Rock(BoulderForm.Round, 7, seed: 23);

        await Assert.That(first.SetEquals(again)).IsTrue();          // and a seed always builds the same rock
        await Assert.That(first.SetEquals(other)).IsFalse();
        var differing = first.Union(other).Count(cell => first.Contains(cell) != other.Contains(cell));
        await Assert.That(differing / (double)first.Count).IsGreaterThan(0.1);
    }

    [Test]
    public async Task An_outcrop_is_the_one_form_that_emerges_from_the_ground()
    {
        // An outcrop is bedrock showing through, so its middle stays at the surface where an erratic's is
        // lifted clear of it — and it is far wider than it is tall either way.
        var outcrop = Rock(BoulderForm.Outcrop, 7, seed: 11);
        var erratic = Rock(BoulderForm.Round, 7, seed: 11);

        await Assert.That(outcrop.Count(cell => cell.Y < 0) / (double)outcrop.Count)
            .IsGreaterThan(erratic.Count(cell => cell.Y < 0) / (double)erratic.Count);
        var wide = outcrop.Max(cell => cell.X) - outcrop.Min(cell => cell.X) + 1;
        await Assert.That((outcrop.Max(cell => cell.Y) + 1) / (double)wide).IsLessThan(0.35);
    }

    [Test]
    public async Task A_rock_is_one_body_and_no_block_of_it_hangs_in_the_air()
    {
        // Erosion breaks the rock's outline; it may not break the rock. A block joined to the mass at a corner
        // alone has air on all six faces and is seen through as a chip floating beside the boulder.
        static IEnumerable<BlockPlace> Faces(BlockPlace cell)
        {
            yield return (cell.X + 1, cell.Y, cell.Z);
            yield return (cell.X - 1, cell.Y, cell.Z);
            yield return (cell.X, cell.Y + 1, cell.Z);
            yield return (cell.X, cell.Y - 1, cell.Z);
            yield return (cell.X, cell.Y, cell.Z + 1);
            yield return (cell.X, cell.Y, cell.Z - 1);
        }

        foreach (var form in Enum.GetValues<BoulderForm>())
        foreach (var size in new[] { 2.0, 4.0, 7.0, 10.0 })
        for (uint seed = 1; seed <= 6; seed++)
        {
            var rock = Rock(form, size, seed);
            await Assert.That(rock.Count(cell => !Faces(cell).Any(rock.Contains))).IsEqualTo(0);

            var pending = new HashSet<BlockPlace>(rock);
            var pieces = 0;
            while (pending.Count > 0)
            {
                var start = pending.First();
                pending.Remove(start);
                var queue = new Queue<BlockPlace>([start]);
                while (queue.Count > 0)
                    foreach (var next in Faces(queue.Dequeue()))
                        if (pending.Remove(next)) queue.Enqueue(next);
                pieces++;
            }
            await Assert.That(pieces).IsEqualTo(1);
        }
    }

    [Test]
    public async Task No_block_of_a_rock_touches_it_at_one_side_only()
    {
        foreach (var form in Enum.GetValues<BoulderForm>())
        foreach (var size in new[] { 2.0, 4.0, 6.0 })
        for (uint seed = 1; seed <= 60; seed++)
        {
            var rock = Rock(form, size, seed);

            var single = rock.Where(cell => Beside(cell).Count(rock.Contains) == 1).ToList();
            await Assert.That(single).IsEmpty();
            await Assert.That(Reached(rock).Count).IsEqualTo(rock.Count).Because($"{form} {size} {seed} is one piece");
        }
    }

    private static IEnumerable<BlockPlace> Beside(BlockPlace cell)
    {
        var (x, y, z) = cell;
        return [(x + 1, y, z), (x - 1, y, z), (x, y + 1, z), (x, y - 1, z), (x, y, z + 1), (x, y, z - 1)];
    }

    /// <summary>The blocks of the rock reached from one of them through faces.</summary>
    private static HashSet<BlockPlace> Reached(HashSet<BlockPlace> rock)
    {
        var reached = new HashSet<BlockPlace> { rock.First() };
        var open = new Queue<BlockPlace>(reached);
        while (open.TryDequeue(out var cell))
            foreach (var next in Beside(cell))
                if (rock.Contains(next) && reached.Add(next))
                    open.Enqueue(next);
        return reached;
    }
}
