using System.Globalization;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every area of a stored modifier's mask states the fields of an outline in place of its own.</summary>
[Migration(131, "Masks of modifiers hold outlines")]
public sealed class M0131_MasksHoldOutlines : Migration
{
    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"modifiers\"", CarryMasks));

    public override void Down() { }

    internal static void CarryMasks(JsonSpan document, JsonEdits edits)
    {
        if (document.Member("modifiers")?.Value is not { IsArray: true } modifiers) return;
        foreach (var modifier in modifiers.Items)
            if (modifier.Member("mask")?.Value.Member("areas")?.Value is { IsArray: true } areas)
                foreach (var area in areas.Items.Where(area => area.IsObject && area.Member("type") is null)) Carry(area, edits);
    }

    private static void Carry(JsonSpan area, JsonEdits edits)
    {
        var kind = area.Member("kind");
        if (kind is null) edits.Insert(area.Start + 1, area.Members.Count == 0 ? "\"type\":\"ellipse\"" : "\"type\":\"ellipse\",");
        else edits.Rename(kind, "type");
        var word = kind is null ? "ellipse" : kind.Value.Text;
        List<string> unread = [];
        switch (word)
        {
            case "ellipse":
                Centre(area, edits, unread);
                Radii(area, edits, unread);
                if (area.Member("angle") is { } angle) edits.Rename(angle, "turn");
                unread.AddRange(["points", "width"]);
                break;
            case "polygon" or "line":
                if (word == "line") edits.Restate(kind!.Value, "polyline");
                if (area.Member("points") is { } points) edits.Rename(points, "vertices");
                if (word == "line" && area.Member("width") is { } width)
                {
                    edits.Rename(width, "radius");
                    if (width.Value.Number is { } across) edits.Replace(width.Value, (across / 2).ToString("R", CultureInfo.InvariantCulture));
                }
                unread.AddRange(["at", "rx", "rz", "angle", .. word == "line" ? Array.Empty<string>() : ["width"]]);
                break;
            case "board":
                unread.AddRange(["at", "rx", "rz", "angle", "points", "width"]);
                break;
        }
        edits.Remove(area, unread);
    }

    private static void Centre(JsonSpan area, JsonEdits edits, List<string> unread)
    {
        if (area.Member("at") is not { } at) return;
        if (at.Value is not { IsArray: true, Items: [{ Number: not null } x, { Number: not null } z, ..] })
        {
            unread.Add("at");
            return;
        }
        edits.Rename(at, "center_x");
        edits.Cut(at.Value.Start, x.Start);
        edits.Insert(x.Start + x.Length, ",\"center_z\":");
        edits.Cut(x.Start + x.Length, z.Start);
        edits.Cut(z.Start + z.Length, at.Value.End);
    }

    private static void Radii(JsonSpan area, JsonEdits edits, List<string> unread)
    {
        var (along, across) = (area.Member("rx"), area.Member("rz"));
        if (along is { Value.Number: null }) unread.Add("rx");
        else if (along is not null) edits.Rename(along, "radius");
        if (across is null) return;
        if (across.Value.Number is not { } deep || along?.Value.Number == deep) unread.Add("rz");
        else edits.Rename(across, along?.Value.Number is null ? "radius" : "radius_z");
    }
}
