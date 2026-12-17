using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The dressing pass's claims over the build record: who holds a cell of which storey, and how near a claim of one kind stands.</summary>
public sealed class GroundClaimsTests
{
    private const int Top = 10;

    private static readonly IReadOnlyDictionary<(int X, int Z), int> Flat =
        Enumerable.Range(0, 20).SelectMany(x => Enumerable.Range(0, 20).Select(z => (x, z))).ToDictionary(cell => cell, _ => Top);

    private static readonly IReadOnlyDictionary<(int X, int Z), int> High =
        Flat.ToDictionary(cell => cell.Key, _ => Top + 20);

    private static GroundClaims Book(int clearance = DressingRules.StructureClearance) =>
        new(new WorldProvenance(), layer => layer switch { "" or "ground" => Flat, "sky" => High, _ => null }, clearance);

    // A thing's blocks landing in the record, from course `from` to course `to` of each cell.
    private static void Lay(GroundClaims book, string kind, string unit, int from, int to, string? part, params (int X, int Z)[] cells) =>
        book.Record.Claim(cells, cells.ToDictionary(cell => cell, _ => CourseSet.Span(from, to)), ProvenancePass.Prop,
                          new StampId(kind, unit, 0), part);

    [Test]
    public async Task A_cell_is_held_by_the_newest_thing_on_its_ground_and_a_building_takes_paving()
    {
        var book = Book();
        Lay(book, ThingKinds.Stroke, "road", Top - 1, Top - 1, GroundClaims.Paving, (5, 5));
        await Assert.That(book.On(null, ThingKinds.Flora, "f").At(5, 5)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Paving, "road"));

        Lay(book, ThingKinds.House, "house", Top - 1, Top + 4, null, (5, 5));
        await Assert.That(book.On(null, ThingKinds.Flora, "f").At(5, 5)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Structure, "house"));
    }

    [Test]
    public async Task A_road_under_a_crown_keeps_its_cell_and_paint_holds_nothing()
    {
        var book = Book();
        Lay(book, ThingKinds.Stroke, "road", Top - 1, Top - 1, GroundClaims.Paving, (5, 5));
        Lay(book, ThingKinds.Tree, "crown", Top + 4, Top + 6, null, (5, 5));
        Lay(book, ThingKinds.Stroke, "paint", Top - 1, Top - 1, null, (6, 5));

        await Assert.That(book.On(null, ThingKinds.Boulder, "rock").At(5, 5)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Paving, "road"));
        await Assert.That(book.On(null, ThingKinds.Boulder, "rock").At(6, 5)).IsNull();

        Lay(book, ThingKinds.Tree, "crown", Top + 4, Top + 6, null, (7, 5));
        await Assert.That(book.On(null, ThingKinds.Boulder, "rock").At(7, 5)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Tree, "crown"));
    }

    [Test]
    public async Task A_thing_holds_its_own_cells_before_its_claims_land()
    {
        var book = Book();
        var road = book.On(null, ThingKinds.Stroke, "road", GroundClaims.Paving);
        road.Claim(5, 5);

        await Assert.That(road.At(5, 5)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Paving, "road"));
        await Assert.That(book.On(null, ThingKinds.Boulder, "rock").At(5, 5)).IsNull();
    }

    [Test]
    public async Task A_standoff_is_kept_at_its_own_distance_and_broken_inside_it()
    {
        var book = Book();
        Lay(book, ThingKinds.Stroke, "road", Top - 1, Top - 1, GroundClaims.Paving, (10, 10));
        var claims = book.On(null, ThingKinds.Tree, "t");

        await Assert.That(claims.NearerThan(12, 10, ClaimKind.Paving, 3)).IsEqualTo(((int, int)?)(10, 10));
        await Assert.That(claims.NearerThan(13, 10, ClaimKind.Paving, 3)).IsNull();
        await Assert.That(claims.NearerThan(12, 12, ClaimKind.Paving, 3)).IsNotNull();
        await Assert.That(claims.NearerThan(13, 13, ClaimKind.Paving, 3)).IsNull();
    }

    [Test]
    public async Task A_standoff_only_measures_to_its_own_kind()
    {
        var book = Book();
        Lay(book, ThingKinds.Fluid, "channel", Top - 3, Top - 1, null, (10, 10));
        Lay(book, ThingKinds.Boulder, "rock", Top - 1, Top + 1, null, (11, 10));

        await Assert.That(book.On(null, ThingKinds.Tree, "t").NearerThan(12, 10, ClaimKind.Paving, 3)).IsNull();
    }

    [Test]
    public async Task A_storey_holds_only_its_own_ground()
    {
        var book = Book();
        Lay(book, ThingKinds.Fluid, "river", Top - 3, Top - 1, null, (7, 7));

        await Assert.That(book.On("ground", ThingKinds.Tree, "t").Holds(7, 7)).IsTrue();
        await Assert.That(book.On("sky", ThingKinds.Tree, "t").Holds(7, 7)).IsFalse();
        await Assert.That(book.On("sky", ThingKinds.Tree, "t").NearerThan(7, 7, ClaimKind.Fluid, 4)).IsNull();
        await Assert.That(book.On("cave", ThingKinds.Tree, "t").Holds(7, 7)).IsFalse();
    }

    [Test]
    public async Task A_rock_takes_a_cell_from_the_water_and_from_nothing_else()
    {
        var book = Book();
        Lay(book, ThingKinds.Fluid, "pond", Top - 3, Top - 1, null, (3, 3));
        Lay(book, ThingKinds.Stroke, "road", Top - 1, Top - 1, GroundClaims.Paving, (4, 3));
        var rock = book.On(null, ThingKinds.Boulder, "rock");
        rock.ClaimThroughFluid(3, 3);
        rock.ClaimThroughFluid(4, 3);

        await Assert.That(rock.At(3, 3)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Scatter, "rock"));
        await Assert.That(rock.At(4, 3)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Paving, "road"));
    }

    [Test]
    public async Task A_building_holds_its_clearance_round_what_it_stamps()
    {
        var book = Book(clearance: 1);
        Lay(book, ThingKinds.House, "house", Top - 1, Top + 4, null, (5, 5), (6, 5));
        var rock = book.On(null, ThingKinds.Boulder, "rock");

        await Assert.That(rock.At(4, 4)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Structure, "house"));
        await Assert.That(rock.At(7, 6)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Structure, "house"));
        await Assert.That(rock.At(8, 5)).IsNull();
        rock.Claim(4, 4);
        await Assert.That(rock.HolderAt(4, 4)).IsNull();
    }

    [Test]
    public async Task Claims_with_no_clearance_hold_only_what_was_claimed()
    {
        var book = Book(clearance: 0);
        Lay(book, ThingKinds.House, "house", Top - 1, Top + 4, null, (5, 5));

        await Assert.That(book.On(null, ThingKinds.Tree, "t").Holds(5, 5)).IsTrue();
        await Assert.That(book.On(null, ThingKinds.Tree, "t").Holds(6, 5)).IsFalse();
    }

    [Test]
    public async Task Only_the_overlaps_the_table_names_are_shared()
    {
        await Assert.That(Overlaps.Of(new Claimant(ThingKinds.Boulder, Wades: true), ClaimKind.Fluid)).IsEqualTo(Overlap.Shares);
        await Assert.That(Overlaps.Of(new Claimant(ThingKinds.Boulder), ClaimKind.Fluid)).IsEqualTo(Overlap.Refused);
        await Assert.That(Overlaps.Of(new Claimant(ThingKinds.House), ClaimKind.Paving)).IsEqualTo(Overlap.Shares);
        await Assert.That(Overlaps.Of(new Claimant(ThingKinds.House), ClaimKind.Structure)).IsEqualTo(Overlap.Refused);
        await Assert.That(Overlaps.Of(new Claimant(ThingKinds.Tree), ClaimKind.Paving)).IsEqualTo(Overlap.Taken);
        await Assert.That(Overlaps.Of(new Claimant(ThingKinds.Tree, ApartByBlock: true), ClaimKind.Tree)).IsEqualTo(Overlap.Shares);
        await Assert.That(Overlaps.Of(new Claimant(ThingKinds.Flora), ClaimKind.Fluid)).IsEqualTo(Overlap.Shares);
    }
}
