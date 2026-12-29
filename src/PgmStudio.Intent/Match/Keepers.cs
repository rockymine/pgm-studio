using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent;

/// <summary>A shop keeper where it stands.</summary>
/// <param name="Shop">The shop it opens.</param>
/// <param name="Keeper">What the shop states about it.</param>
/// <param name="Spawn">The spawn it stands beside, or null for a stated place.</param>
/// <param name="Id">The piece it is built as.</param>
/// <param name="X">Where it stands along x, the centre of its block.</param>
/// <param name="Z">Where it stands along z.</param>
/// <param name="Turn">Its facing, or null for PGM's.</param>
public sealed record KeeperStand(ShopIntent Shop, ShopkeeperIntent Keeper, SpawnIntent? Spawn, PieceId Id, double X, double Z, double? Turn);

/// <summary>Where the keepers of a map's shops stand.</summary>
public static class Keepers
{
    private const int FirstOffset = 2;

    private const int OffsetStep = 2;

    /// <summary>The keepers with a column of their own: stated ones once, the rest one a shop at every spawn.</summary>
    /// <param name="intent">The intent, whose unwritten shops have no keeper.</param>
    /// <param name="pointOf">The point players arrive on at a spawn.</param>
    /// <param name="protectionOf">The ground of a spawn's room, which holds its keepers.</param>
    public static IEnumerable<KeeperStand> Of(MapIntent intent, Func<SpawnIntent, Pt> pointOf,
        Func<SpawnIntent, IReadOnlyList<RegionRing>> protectionOf)
    {
        var shops = (intent.Shops ?? []).Where(shop => shop.IsWritten).ToList();
        foreach (var shop in shops)
            if (shop.Keeper is { X: { } x, Z: { } z } placed)
                yield return new KeeperStand(shop, placed, null,
                    new PieceId(PieceKinds.Keeper, IntentNaming.Slug(shop.Id), 0), Centre(x), Centre(z), placed.Turn);

        foreach (var spawn in intent.Spawns)
        {
            var rank = 0;
            foreach (var shop in shops)
                if (shop.Keeper is { Stands: false } keeper)
                    yield return Beside(shop, keeper, spawn, pointOf(spawn), protectionOf(spawn), rank++);
        }
    }

    private static KeeperStand Beside(ShopIntent shop, ShopkeeperIntent keeper, SpawnIntent spawn, Pt point,
        IReadOnlyList<RegionRing> protection, int rank)
    {
        var across = Heading.SideOf(spawn.Turn).Turned(Turn.Anticlockwise);
        var side = rank % 2 == 0 ? across : across.Opposite();

        var stood = Column.Holding(point.X, point.Z);
        var at = stood.Toward(side, Reach(Room(spawn, protection), stood, side, FirstOffset + rank / 2 * OffsetStep));
        return new KeeperStand(shop, keeper, spawn,
            new PieceId(PieceKinds.Keeper, $"{IntentNaming.Slug(shop.Id)}:{spawn.Stamp.Unit}", spawn.Stamp.Image),
            at.Centre[0], at.Centre[1], keeper.Turn ?? Heading.Wrap(side.Opposite().Yaw()));
    }

    private static int Reach(ColumnRect? within, Column from, Side side, int wanted)
    {
        if (within is not { } room) return wanted;
        var toWall = room.Grown(side.Positive() ? 1 : 0).InFrom(side, from);
        return Math.Max(1, Math.Min(wanted, toWall));
    }

    private static ColumnRect? Room(SpawnIntent spawn, IReadOnlyList<RegionRing> protection)
    {
        if (spawn.House?.Room is { } footprint) return RegionSpan.Blocks(footprint).Grown(-1);
        return protection.Bounds() is { } ground ? RegionSpan.Blocks(ground).Grown(-2) : null;
    }

    private static double Centre(double value) => Math.Floor(value) + 0.5;
}
