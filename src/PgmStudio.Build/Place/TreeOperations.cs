using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Places trees: a species' own shape or a copied body.</summary>
public static class TreeOperations
{
    /// <summary>Places a tree and its copies where the criteria of trees hold for each.</summary>
    public static void Tree(DressingSite site, PropCopies<TreeProp> copies)
    {
        var placed = Placed(site, copies);
        site.Place(copies, placed);
        if (placed.Count > 0 && copies.Prop.Style.Form == TreeForm.Copied) PropOperations.Credit(site.TreeBuilders, copies.Prop.Style.Builder);
    }

    private static PlacedCopies Placed(DressingSite site, PropCopies<TreeProp> copies)
    {
        var (world, tree, body) = (site.World, copies.Prop, TreeBodies.Of(copies.Prop));
        if (body.Count == 0) return PlacedCopies.None;
        var ground = site.Context.GroundFor(tree);
        var restsAt = body.Min(block => block.Y);
        var seats = new List<SeatedCopy>();
        foreach (var (anchor, turned) in PropSeating.Turned(copies, body))
        {
            var under = turned.Where(block => block.Y == restsAt).Select(block => anchor.Shifted(block.X, block.Z)).ToList();
            if (under.Where(column => !ground.ContainsKey(column)).Select(column => (Column?)column).FirstOrDefault() is { } bare)
            {
                site.Answers.Add(PropAnswers.Declined(DressingRules.NoGround, tree.Id, PieceKinds.Tree, $"has no ground at ({bare.X}, {bare.Z})"));
                return PlacedCopies.None;
            }
            seats.Add(new SeatedCopy(anchor, turned, under.Min(column => ground[column])));
        }

        var owning = seats.Select(seat => seats.FindIndex(earlier => earlier.Anchor == seat.Anchor)).ToList();
        var asked = seats.Zip(owning, (seat, owner) => (Seat: seat, Owner: owner)).GroupBy(copy => copy.Owner, copy => copy.Seat)
            .Select(own =>
            {
                var piece = copies.Pieces[own.Key];
                var parts = own.SelectMany(seat => seat.Body.Select(block => (Foot: block.Y == restsAt, Block: seat.At(block))))
                    .Where(at => at.Block.Y is >= 1 and < VoxelWorld.MaxHeight
                                 && (at.Foot || world.GetBlock(at.Block.X, at.Block.Y, at.Block.Z).Id == Blocks.Air))
                    .GroupBy(at => at.Foot ? StampParts.Foot : null)
                    .Select(part => (part.Key, (IReadOnlyList<LaidBlock>)[.. part.Select(at => at.Block)])).ToList();
                return (piece, Commit.Step(site.Log, BuildOperations.Place, piece.Id, parts));
            }).ToList();
        if (Asking.Stops(new Space(site.Log, world, Regions: site.Context.Regions), asked, site.Answers) is { } stopped)
        {
            site.Answers.Add(stopped);
            return PlacedCopies.None;
        }
        return PropSeating.Land(site, copies, site.Claims(copies), seats, owning, foot: restsAt);
    }
}
