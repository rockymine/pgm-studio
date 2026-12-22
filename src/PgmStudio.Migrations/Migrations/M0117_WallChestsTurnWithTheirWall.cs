using System.Globalization;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Moves the stored copies of an approach wall's chests onto their images, save one an author moved.</summary>
[Migration(117, "An approach wall's chests turn with their wall")]
public sealed class M0117_WallChestsTurnWithTheirWall : Migration
{
    private const string Needle = "\"chests\"";

    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var boards = StoredSymmetry.OfMaps(conn, tx);
        StoredJson.RewriteMaps(conn, tx, Needle,
            slug => (document, edits) => CarryChests(document, edits, boards.GetValueOrDefault(slug, Fold.None)));
        StoredJson.RewriteComposed(conn, tx, Needle,
            layout => (document, edits) => CarryChests(document, edits, StoredSymmetry.OfLayout(layout)));
    });

    public override void Down() { }

    internal static void CarryChests(JsonSpan intent, JsonEdits edits, Fold board)
    {
        if (intent.Member("structures")?.Value.Member("chests")?.Value is not { IsArray: true } chests) return;
        board = StoredSymmetry.OfIntent(intent, board);

        var walls = chests.Items.Select(Read).OfType<Chest>().GroupBy(chest => chest.Wall, StringComparer.Ordinal);
        foreach (var wall in walls)
        {
            var authored = wall.Where(chest => chest.Image == 0).OrderBy(chest => chest.Index).ToList();
            foreach (var copy in wall.Where(chest => chest.Image > 0 && chest.Image < board.Order).GroupBy(chest => chest.Image))
            {
                var copies = copy.OrderBy(chest => chest.Index).ToList();
                if (!copies.Select(chest => chest.Index).SequenceEqual(authored.Select(chest => chest.Index))) continue;
                var images = authored.Select(chest => board.ImageCell(chest.At.X, chest.At.Z, copy.Key)).ToList();
                if (!CountedFromTheLowEnd(copies, images)) continue;
                foreach (var (chest, (x, z)) in copies.Zip(images))
                {
                    if (chest.At == (x, z)) continue;
                    edits.Replace(chest.Stored.Member("x")!.Value, x.ToString(CultureInfo.InvariantCulture));
                    edits.Replace(chest.Stored.Member("z")!.Value, z.ToString(CultureInfo.InvariantCulture));
                }
            }
        }
    }

    private static bool CountedFromTheLowEnd(List<Chest> copies, List<(int X, int Z)> images) =>
        copies.Zip(images).All(pair => Beside(pair.First, pair.Second))
        || copies.Zip(Enumerable.Reverse(images)).All(pair => Beside(pair.First, pair.Second));

    private static bool Beside(Chest chest, (int X, int Z) image)
    {
        var (along, across) = (Math.Abs(chest.At.X - image.X), Math.Abs(chest.At.Z - image.Z));
        if (!chest.AlongX) (along, across) = (across, along);
        return along <= 1 && across == 0;
    }

    private static Chest? Read(JsonSpan stored)
    {
        if (StoredSymmetry.Stamp(stored) is not var (unit, image) || StoredSymmetry.Block(stored) is not { } at) return null;
        var dash = unit.LastIndexOf('-');
        if (dash < 1 || !int.TryParse(unit.AsSpan(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index)) return null;
        var alongX = stored.Member("facing")?.Value.Text is "north" or "south";
        return new Chest(stored, unit[..dash], index, image, at, alongX);
    }

    private sealed record Chest(JsonSpan Stored, string Wall, int Index, int Image, (int X, int Z) At, bool AlongX);
}
