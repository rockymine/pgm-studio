using PgmStudio.Geom;

namespace PgmStudio.Pgm.Authoring;

using Dict = Dictionary<string, object?>;
using PgmStudio.Intent;

/// <summary>Writes the intent's shops and a <c>&lt;shopkeeper&gt;</c> for each keeper where it stands.</summary>
public static class ShopGenerator
{
    public static void Apply(Dict doc, MapIntent intent, Standing? standing = null)
    {
        standing ??= Standing.Stated(intent);
        doc.Remove("shops");
        doc.Remove("shopkeepers");
        if (intent.Shops is not { Count: > 0 } shops) return;

        var stated = shops.Where(shop => shop.IsWritten).ToList();
        if (stated.Count == 0) return;

        doc["shops"] = stated.Select(shop => (object?)Shop(shop, Categories(shop))).ToList();

        var keepers = new List<object?>();
        keepers.AddRange(Keepers.Of(intent, standing.PointOf, standing.ProtectionOf).Select(stand => Entry(stand, standing)));
        keepers.AddRange(stated.Where(shop => shop.Keeper is { X: null, Stands: true }).Select(shop => InRegion(shop, shop.Keeper!)));
        if (keepers.Count > 0) doc["shopkeepers"] = keepers;
    }

    private static Dict Shop(ShopIntent shop, List<object?> categories)
    {
        var menu = new Dict { ["id"] = IntentNaming.Slug(shop.Id), ["categories"] = categories };
        if (shop.Name.Length > 0) menu["name"] = shop.Name;
        return menu;
    }

    private static Dict Entry(KeeperStand stand, Standing standing)
    {
        var (x, z) = standing.ColumnOf(stand);
        var entry = new Dict
        {
            ["shop"] = IntentNaming.Slug(stand.Shop.Id),
            ["location"] = new Dict { ["x"] = x, ["y"] = standing.FeetOf(stand), ["z"] = z },
        };
        if (stand.Turn is { } turn) entry["yaw"] = turn;
        Label(entry, stand.Keeper);
        return entry;
    }

    private static Dict InRegion(ShopIntent shop, ShopkeeperIntent keeper)
    {
        var entry = new Dict { ["shop"] = IntentNaming.Slug(shop.Id), ["region"] = keeper.Region.Trim() };
        if (keeper.Turn is { } turn) entry["yaw"] = turn;
        Label(entry, keeper);
        return entry;
    }

    /// <summary>The tabs a shop is written with: those carrying an id, a stack to draw and at least one thing
    /// to buy. PGM refuses a category with no <c>&lt;item&gt;</c> child, so a tab whose icons all fall away is
    /// left out for the same reason a shop with no tab is — a menu that cannot load is worse than one that is
    /// not there.</summary>
    private static List<object?> Categories(ShopIntent shop) =>
    [
        .. shop.Categories
            .Where(category => category.IsWritten)
            .Select(category => (Category: category, Icons: category.Items
                .Where(item => item.Material.Trim().Length > 0).Select(Icon).ToList<object?>()))
            .Select(tab =>
            {
                var icon = new Dict { ["material"] = tab.Category.Material.Trim() };
                if (tab.Category.Name.Length > 0) icon["name"] = tab.Category.Name;
                return (object?)new Dict
                {
                    ["id"] = IntentNaming.Slug(tab.Category.Id),
                    ["icon"] = icon,
                    ["icons"] = tab.Icons,
                };
            }),
    ];

    /// <summary>
    /// One purchasable: the stack the menu draws, every payment it costs, and what buying it does.
    ///
    /// <para>Payments are written as stated and in order. PGM takes every one of them, so two entries are a
    /// price in two currencies at once; the writer decides the spelling — one payment rides on the icon
    /// element and several become <c>&lt;payment&gt;</c> children — because an element can only state one of
    /// each attribute. An icon with no payment is free, which is what an empty list already means to PGM.</para>
    /// </summary>
    private static object? Icon(ShopItemIntent item)
    {
        var stack = new Dict { ["material"] = item.Material.Trim() };
        if (item.Amount != 1) stack["amount"] = item.Amount;
        if (item.Name.Length > 0) stack["name"] = item.Name;
        if (item.TeamColor) stack["team_color"] = true;

        var icon = new Dict { ["item"] = stack };
        if (item.Action.Trim().Length > 0) icon["action"] = item.Action.Trim();

        var payments = item.Payments
            .Where(payment => payment.Price > 0 || payment.Currency.Trim().Length > 0)
            .Select(payment =>
            {
                var paid = new Dict { ["price"] = payment.Price, ["currency"] = payment.Currency.Trim() };
                if (payment.Color.Trim().Length > 0) paid["color"] = payment.Color.Trim();
                return (object?)paid;
            }).ToList();
        if (payments.Count > 0) icon["payments"] = payments;
        return icon;
    }

    /// <summary>What the entity is called and what it is — the two statements every keeper makes wherever it
    /// stands. Each is left off where the board says nothing, so PGM's own defaults answer: the shop's id in
    /// grey, on a villager.</summary>
    private static void Label(Dict entry, ShopkeeperIntent keeper)
    {
        if (keeper.Name.Length > 0) entry["name"] = keeper.Name;
        if (keeper.Mob.Trim().Length > 0) entry["mob"] = keeper.Mob.Trim();
    }
}
