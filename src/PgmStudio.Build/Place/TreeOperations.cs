using PgmStudio.Build.Dressing;
using PgmStudio.Build.Lay;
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
        var wanted = seats.Zip(owning).GroupBy(copy => copy.Second, copy => copy.First)
            .Select(own => (Piece: copies.Pieces[own.Key], Blocks: own.SelectMany(seat => seat.Body.Select(block => new PartBlock(block.Part!, seat.At(block))))
                .Where(at => at.Block.Y is >= 1 and < VoxelWorld.MaxHeight).ToList())).ToList();
        var standing = wanted.SelectMany(image => image.Blocks).Select(at => at.Block)
            .Where(block => !BlockRead.Of(world, block.X, block.Y, block.Z).IsAir).ToHashSet();

        var asked = wanted.Select(image => (image.Piece, Step(image.Piece, image.Blocks.Where(at => at.Part == StampParts.Foot || !standing.Contains(at.Block))))).ToList();
        var remarks = new List<Finding>();
        var stopped = Asking.Stops(new Space(site.Log, world, Regions: site.Context.Regions), asked, remarks)
                      ?? Asking.Loses(site.Log, [.. wanted.Select(image => (image.Piece, Step(image.Piece, image.Blocks)))], Kept(site.Log, standing), remarks);
        if (stopped is not null)
        {
            site.Answers.Add(stopped);
            return PlacedCopies.None;
        }
        site.Answers.AddRange(remarks);
        return PropSeating.Land(site, copies, site.Claims(copies), seats, owning);

        BuildStep Step(Piece piece, IEnumerable<PartBlock> blocks) => Commit.Step(site.Log, BuildOperations.Place, piece.Id,
            [.. blocks.GroupBy(at => at.Part).Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)[.. part.Select(at => at.Block)]))]);
    }

    /// <summary>What stands, by the piece that keeps it; a stroke only paints the ground, so its blocks are the ground's.</summary>
    private static List<BuildStep> Kept(WorldProvenance record, IEnumerable<LaidBlock> standing) =>
        [.. standing.GroupBy(block => record.BlockAt(block.X, block.Y, block.Z)?.Piece is { } owner && owner.Kind != PieceKinds.Stroke ? owner : GroundSteps.Rest)
            .Select(owner => Commit.Step(record, BuildOperations.Place, owner.Key, [(null, [.. owner])]))];
}
