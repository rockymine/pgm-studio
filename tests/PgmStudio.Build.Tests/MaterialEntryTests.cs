using System.Reflection;
using System.Text.Json.Serialization;
using PgmStudio.Build.Painting;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>Every kind of material is a list of entries and a pattern picking one of them, or one block.</summary>
public sealed class MaterialEntryTests
{
    private static readonly TerrainMaterial First = new SolidMaterial(1), Second = new SolidMaterial(2), Last = new SolidMaterial(3);

    private static readonly TerrainMaterial[] EveryKind =
    [
        First,
        new BandedMaterial(new BandStack([new(First, 2), new(Second, 3)], BandEnding.HandOver), Beyond: Last),
        new TeamTintedMaterial(159, First),
        new VoronoiMaterial(7, 9, [new(First, 1), new(Second, 2), new(Last, 1)]),
        new CellMaterial(7, 5, 80, 2, [First, Second, Last]),
        new NoiseMaterial(7, 6, 2, [First, Second, Last]),
        new TurbulenceMaterial(7, 6, 2, [First, Second, Last]),
        new ElectricMaterial(7, 6, 2, [First, Second, Last]),
        new WallRunMaterial([new(First, 2), new(Second, 3)]),
        new WallDiagonalMaterial([new(First, 2), new(Second, 3)]),
        new CheckerMaterial(2, First, Second),
        new LogCheckerMaterial(2, 17),
        new LaidLogMaterial(17),
        new WallFrameMaterial(First, Second),
    ];

    private static IEnumerable<BucketContext> Positions() =>
        from x in Enumerable.Range(-20, 40)
        from z in Enumerable.Range(-20, 40)
        select new BucketContext(x, (x + z) & 15, z, TerrainBucket.Wall, z & 7, PerimeterArc: x + 20, HeightFromBottom: 3);

    [Test]
    public async Task The_samples_cover_every_stored_kind()
    {
        var stored = typeof(TerrainMaterial).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(kind => kind.DerivedType);
        await Assert.That(EveryKind.Select(material => material.GetType())).IsEquivalentTo(stored);
    }

    /// <summary>The published schema names every type of the family by its stored kind.</summary>
    [Test]
    public async Task Every_type_of_the_family_is_a_stored_kind()
    {
        var stored = typeof(TerrainMaterial).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(kind => kind.DerivedType);
        var family = typeof(TerrainMaterial).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(TerrainMaterial)));
        await Assert.That(family).IsEquivalentTo(stored);
    }

    [Test]
    public async Task A_pattern_picks_only_from_its_entries_and_reaches_each_of_them()
    {
        foreach (var material in EveryKind.Where(kind => kind is not TeamTintedMaterial && kind.Block() is null))
        {
            var picked = Positions().Select(position => material.Pick(in position)).Distinct();
            await Assert.That(picked).IsEquivalentTo(material.Entries().Select(entry => entry.Material))
                .Because(material.GetType().Name);
        }
    }

    [Test]
    public async Task A_kind_without_entries_lays_the_block_it_states()
    {
        foreach (var material in EveryKind.Where(kind => kind.Entries().Count == 0))
            await Assert.That(Positions().Select(position => material.Resolve(in position).Id).Distinct())
                .IsEquivalentTo([material.Block()!.Value.Id]).Because(material.GetType().Name);
    }

    [Test]
    public async Task A_nested_entry_answers_as_it_would_alone()
    {
        var nested = new CheckerMaterial(3, new NoiseMaterial(7, 6, 2, [First, Second]), Last);
        foreach (var position in Positions())
            await Assert.That(nested.Resolve(in position)).IsEqualTo(nested.Pick(in position)!.Resolve(in position));
    }
}
