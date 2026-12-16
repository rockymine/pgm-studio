using PgmStudio.Build.Dressing;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The dressing pass's claims over the build record: who holds a cell of which storey, and how near a claim of one kind stands.</summary>
public sealed class GroundClaimsTests
{
    private static GroundClaims.LayerClaims On(GroundClaims book, string? layer, string kind, string unit) => book.On(layer, kind, unit);

    [Test]
    public async Task A_later_claim_yields_to_what_holds_the_cell_and_a_building_takes_paving()
    {
        var book = new GroundClaims(new WorldProvenance());
        On(book, null, PropKinds.Stroke, "road").Claim(5, 5, 0);
        On(book, null, PropKinds.Boulder, "rock").Claim(5, 5, 0);
        await Assert.That(book.On(null, PropKinds.Flora, "f").At(5, 5)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Paving, "road"));

        On(book, null, PropKinds.House, "house").Take(5, 5, 0);
        await Assert.That(book.On(null, PropKinds.Flora, "f").At(5, 5)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Structure, "house"));
        await Assert.That(book.Record.HolderAt(null, 5, 5)).IsEqualTo((ColumnClaim?)new ColumnClaim(ProvenancePass.Structure, new StampId(PropKinds.House, "house", 0)));
    }

    [Test]
    public async Task The_claims_are_the_record_steps_hold()
    {
        var record = new WorldProvenance();
        new GroundClaims(record).On("ground", PropKinds.Fluid, "river").Claim(7, 7, 1);
        record.AddStep(new BuildStep("props", BuildStepKinds.Props, new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()));

        await Assert.That(record.Steps[^1].Holds[("ground", 7, 7)].Owner).IsEqualTo(new StampId(PropKinds.Fluid, "river", 1));
        await Assert.That(new GroundClaims(record).On("ground", PropKinds.Tree, "t").HoldsKind(7, 7, ClaimKind.Fluid)).IsTrue();
    }

    [Test]
    public async Task A_standoff_is_kept_at_its_own_distance_and_broken_inside_it()
    {
        var book = new GroundClaims(new WorldProvenance());
        On(book, null, PropKinds.Stroke, "road").Claim(10, 10, 0);
        var claims = book.On(null, PropKinds.Tree, "t");

        await Assert.That(claims.NearerThan(12, 10, ClaimKind.Paving, 3)).IsEqualTo(((int, int)?)(10, 10));
        await Assert.That(claims.NearerThan(13, 10, ClaimKind.Paving, 3)).IsNull();
        await Assert.That(claims.NearerThan(12, 12, ClaimKind.Paving, 3)).IsNotNull();
        await Assert.That(claims.NearerThan(13, 13, ClaimKind.Paving, 3)).IsNull();
    }

    [Test]
    public async Task A_standoff_only_measures_to_its_own_kind()
    {
        var book = new GroundClaims(new WorldProvenance());
        On(book, null, PropKinds.Fluid, "channel").Claim(10, 10, 0);
        On(book, null, PropKinds.Boulder, "rock").Claim(11, 10, 0);

        await Assert.That(book.On(null, PropKinds.Tree, "t").NearerThan(12, 10, ClaimKind.Paving, 3)).IsNull();
    }

    [Test]
    public async Task A_storey_holds_only_its_own_ground()
    {
        var book = new GroundClaims(new WorldProvenance());
        On(book, "ground", PropKinds.Fluid, "river").Claim(7, 7, 0);

        await Assert.That(book.On("ground", PropKinds.Tree, "t").Holds(7, 7)).IsTrue();
        await Assert.That(book.On("sky", PropKinds.Tree, "t").Holds(7, 7)).IsFalse();
        await Assert.That(book.On("sky", PropKinds.Tree, "t").NearerThan(7, 7, ClaimKind.Fluid, 4)).IsNull();
        await Assert.That(book.On(null, PropKinds.Tree, "t").Holds(7, 7)).IsFalse();
    }

    [Test]
    public async Task A_rock_takes_a_cell_from_the_water_and_from_nothing_else()
    {
        var book = new GroundClaims(new WorldProvenance());
        On(book, null, PropKinds.Fluid, "pond").Claim(3, 3, 0);
        On(book, null, PropKinds.Stroke, "road").Claim(4, 3, 0);
        var rock = book.On(null, PropKinds.Boulder, "rock");
        rock.ClaimThroughFluid(3, 3, 0);
        rock.ClaimThroughFluid(4, 3, 0);

        await Assert.That(rock.At(3, 3)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Scatter, "rock"));
        await Assert.That(rock.At(4, 3)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Paving, "road"));
    }

    [Test]
    public async Task A_building_holds_its_clearance_round_what_it_stamps()
    {
        var book = new GroundClaims(new WorldProvenance(), clearance: 1);
        var house = book.On(null, PropKinds.House, "house");
        house.Take(5, 5, 0);
        house.Take(6, 5, 0);
        var rock = book.On(null, PropKinds.Boulder, "rock");

        await Assert.That(rock.At(4, 4)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Structure, "house"));
        await Assert.That(rock.At(7, 6)).IsEqualTo(((ClaimKind, string)?)(ClaimKind.Structure, "house"));
        await Assert.That(rock.At(8, 5)).IsNull();
        rock.Claim(4, 4, 0);
        await Assert.That(book.Record.HolderAt(null, 4, 4)).IsNull();
    }

    [Test]
    public async Task Claims_with_no_clearance_hold_only_what_was_claimed()
    {
        var book = new GroundClaims(new WorldProvenance(), clearance: 0);
        book.On(null, PropKinds.House, "house").Take(5, 5, 0);

        await Assert.That(book.On(null, PropKinds.Tree, "t").Holds(5, 5)).IsTrue();
        await Assert.That(book.On(null, PropKinds.Tree, "t").Holds(6, 5)).IsFalse();
    }

    [Test]
    public async Task Only_the_overlaps_the_table_names_are_shared()
    {
        await Assert.That(Overlaps.Of(new Claimant(PropKinds.Boulder, Wades: true), ClaimKind.Fluid)).IsEqualTo(Overlap.Shares);
        await Assert.That(Overlaps.Of(new Claimant(PropKinds.Boulder), ClaimKind.Fluid)).IsEqualTo(Overlap.Refused);
        await Assert.That(Overlaps.Of(new Claimant(PropKinds.House), ClaimKind.Paving)).IsEqualTo(Overlap.Shares);
        await Assert.That(Overlaps.Of(new Claimant(PropKinds.House), ClaimKind.Structure)).IsEqualTo(Overlap.Refused);
        await Assert.That(Overlaps.Of(new Claimant(PropKinds.Tree), ClaimKind.Paving)).IsEqualTo(Overlap.Taken);
        await Assert.That(Overlaps.Of(new Claimant(PropKinds.Tree, ApartByBlock: true), ClaimKind.Tree)).IsEqualTo(Overlap.Shares);
        await Assert.That(Overlaps.Of(new Claimant(PropKinds.Flora), ClaimKind.Fluid)).IsEqualTo(Overlap.Shares);
    }
}
