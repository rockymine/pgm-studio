using PgmStudio.Build.Render;
using PgmStudio.Build.Builder;
using PgmStudio.Minecraft.Movement;
using System.Text;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>A path painted along a line, walked down its centreline, with the courses the record says its image owns, its steps, materials and gaps.</summary>
public static class PathRead
{
    /// <summary>One block of the centreline: where a player's feet are, whether it is paved and with what, and the height difference from the station before.</summary>
    public readonly record struct Station(
        int X, int Z, int? Ground, bool Paved, string? Material, int? Difference, string Word);

    /// <summary>One surface block the road is paved with, and how many of its stations carry it.</summary>
    public sealed record Run(string Material, int Cells);

    /// <summary>A stretch the paving does not reach, from the first station of the gap to the last.</summary>
    public sealed record Gap(int FromX, int FromZ, int ToX, int ToZ, int Cells);

    /// <summary>The walk and what it adds up to. <see cref="Images"/> is how many the orbit has, so a caller
    /// reading one knows what else there is to read.</summary>
    public sealed record Walked(
        string Id, int Image, int Images, IReadOnlyList<Station> Stations, int Paved,
        int Up, int Down, int GreatestDifference, IReadOnlyList<string> Events,
        IReadOnlyList<Run> Materials, int MaterialRuns, IReadOnlyList<Gap> Gaps);

    /// <summary>One image of a path, walked, or null where no path of the id has a line.</summary>
    public static Walked? Of(BuiltWorld built, string id, int image)
    {
        var routes = Lines(built).Where(piece => piece.Id.Unit == id)
            .OrderBy(piece => piece.Id.Image).ToList();
        if (routes.Count == 0) return null;
        var route = routes.FirstOrDefault(each => each.Id.Image == image)
                    ?? (image > routes[^1].Id.Image ? routes[^1] : routes[0]);
        image = route.Id.Image;

        var paved = built.Provenance.BlocksOf(route.Id).Keys.ToHashSet();
        var stations = new List<Station>();
        int? before = null;
        var line = route.Shape!.Centreline();
        foreach (var (cell, standing) in line.Zip(HeightDifference.StandingAlong(new Space(built.Provenance, built.World, Surface: built.Surface), route.Id, line)))
        {
            var ground = standing ?? (built.Surface.TryGetValue(cell, out var shaped) ? HeightDifference.LeftOf(built.Provenance, cell, shaped) : null);
            int? step = before is { } prior && ground is { } here ? here - prior : null;
            stations.Add(new Station(cell.X, cell.Z, ground, paved.Contains(cell),
                ground is null ? null : Material(built, cell, ground.Value),
                step, ground is null ? "void" : step is { } delta ? PgmStudio.Minecraft.Movement.Step.Word(delta) : "walk"));
            before = ground;
        }

        var events = stations.Where(station => LineHeights.Kind(station.Word, station.Difference) is not null)
            .Select(station => $"{LineHeights.Event(station.Word, station.Difference!.Value)} at ({station.X}, {station.Z})")
            .ToList();

        var totals = LineHeights.Count(stations.Select(station => station.Difference ?? 0));

        return new Walked(id, image, routes.Count, stations,
            stations.Count(station => station.Paved),
            totals.Up, totals.Down, totals.Greatest,
            events, Materials(stations), Runs(stations), Gaps(stations));
    }

    /// <summary>The ids of the paths with a line, in the order they were painted.</summary>
    public static IReadOnlyList<string> Ids(BuiltWorld built) =>
        [.. Lines(built).Select(piece => piece.Id.Unit).Distinct()];

    private static IEnumerable<Piece> Lines(BuiltWorld built) =>
        built.Provenance.Pieces.Where(piece => piece.Id.Kind == PieceKinds.Path && piece.Shape is not null);

    private static string? Material(BuiltWorld built, Column cell, int ground) =>
        BlockRead.Top(built.World, cell.X, cell.Z, ground - 1) is { } top ? $"{top.Id}:{top.Data} {Blocks.Name(top.Id, top.Data)}" : null;

    /// <summary>What the road is paved with, most of it first — the blocks under its paved stations. A road
    /// crossing a patterned surface carries several, which is the reading a single "material" cannot give.</summary>
    private static List<Run> Materials(IReadOnlyList<Station> stations)
    {
        var cells = new Dictionary<string, int>();
        foreach (var station in stations)
            if (station.Paved && station.Material is { } material)
                cells[material] = cells.GetValueOrDefault(material) + 1;
        return [.. cells.OrderByDescending(entry => entry.Value).Select(entry => new Run(entry.Key, entry.Value))];
    }

    /// <summary>How many unbroken runs of one material the paving falls into — one is a road of a single
    /// block, and a count near its own length is a road speckled over a patterned ground.</summary>
    private static int Runs(IReadOnlyList<Station> stations)
    {
        var runs = 0;
        string? held = null;
        foreach (var station in stations)
        {
            if (!station.Paved || station.Material is not { } material) { held = null; continue; }
            if (material != held) runs++;
            held = material;
        }
        return runs;
    }

    /// <summary>Every stretch the paving does not reach, each from its first station to its last.</summary>
    private static List<Gap> Gaps(IReadOnlyList<Station> stations)
    {
        var gaps = new List<Gap>();
        for (var i = 0; i < stations.Count; i++)
        {
            if (stations[i].Paved) continue;
            var from = i;
            while (i + 1 < stations.Count && !stations[i + 1].Paved) i++;
            gaps.Add(new Gap(stations[from].X, stations[from].Z, stations[i].X, stations[i].Z, i - from + 1));
        }
        return gaps;
    }

    /// <summary>The walk as text: stations, materials, paving gaps and non-walk stations.</summary>
    public static string Render(Walked walked)
    {
        var text = new StringBuilder();
        var first = walked.Stations.Count > 0 ? walked.Stations[0] : default;
        var last = walked.Stations.Count > 0 ? walked.Stations[^1] : default;
        text.Append($"PATH '{walked.Id}' image {walked.Image} of {walked.Images}")
            .Append($": {walked.Stations.Count} stations from ({first.X}, {first.Z}) to ({last.X}, {last.Z}), ")
            .Append($"{walked.Paved} paved\n");

        text.Append($"  {WorldReadCatalog.Heights}\n");
        text.Append("  station        ground  paved  material                       difference\n");
        foreach (var station in walked.Stations)
            text.Append($"  ({station.X,5}, {station.Z,5})  {station.Ground?.ToString() ?? "",6}  ")
                .Append($"{(station.Paved ? "yes" : "no"),5}  {station.Material ?? "",-28}  ")
                .Append($"{LineHeights.Cell(station.Word, station.Difference)}\n");

        text.Append($"up {walked.Up}, down {walked.Down}, greatest difference {walked.GreatestDifference}: ")
            .Append(walked.Events.Count == 0 ? "walked end to end" : string.Join("; ", walked.Events))
            .Append('\n');
        text.Append("materials: ")
            .Append(walked.Materials.Count == 0 ? "(none paved)"
                : string.Join(", ", walked.Materials.Select(run => $"{run.Cells} × {run.Material}"))
                  + $", in {walked.MaterialRuns} run(s)")
            .Append('\n');
        text.Append("unpaved: ")
            .Append(walked.Gaps.Count == 0 ? "(none)"
                : string.Join(", ", walked.Gaps.Select(gap =>
                    $"{gap.Cells} at ({gap.FromX}, {gap.FromZ})..({gap.ToX}, {gap.ToZ})")))
            .Append('\n');
        return text.ToString();
    }
}
