using PgmStudio.Analysis.Region;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

using Dict = Dictionary<string, object?>;

/// <summary>Whether the block rules let each core and monument be broken, and each core leak, in the material it is made of.</summary>
public static class GoalEdits
{
    /// <summary>Every goal the block rules keep from being completed; empty without a scan of the blocks at y 0.</summary>
    public static Findings Check(Dict data, Editability.Result zones)
    {
        if (!zones.HasY0) return Findings.None;
        var regions = MapDoc.AsDict(data.GetValueOrDefault("regions"));
        var bounds = ((double)zones.MinX, (double)zones.MinZ, (double)zones.MaxX, (double)zones.MaxZ);
        var findings = new List<Finding>();

        List<(int X, int Z)> Cells(object? reference)
        {
            var mask = Editability.RegionMask(reference, regions, bounds, zones.MinX, zones.MinZ, zones.Width, zones.Height);
            var cells = new List<(int X, int Z)>();
            if (mask is null) return cells;
            for (var i = 0; i < mask.Length; i++)
                if (mask[i]) cells.Add((zones.MinX + i % zones.Width, zones.MinZ + i / zones.Width));
            return cells;
        }
        bool Void((int X, int Z) cell) => zones.VoidAt(cell.X, cell.Z) ?? true;
        bool Refused((int X, int Z) cell, bool place, string material) =>
            Editability.Lets(data, cell, Void(cell), place, material) == false;

        void Unbreakable(string what, List<(int X, int Z)> cells, string material, double needed)
        {
            var refused = cells.Where(cell => Refused(cell, false, material)).ToList();
            if (refused.Count == 0) return;
            var (x, z) = refused[0];
            findings.Add(new Finding(EditZoneRules.UnbreakableGoal,
                $"{what}: the block rule refuses breaking {material} in "
                + $"{Wording.Count(refused.Count, "column", "columns")} of {cells.Count}, first at x {x}, z {z}",
                cells.Count - refused.Count < needed ? Severity.Refusal : Severity.Complaint, Subjects: [$"{x},{z}"]));
        }

        foreach (var core in MapDoc.AsList(data.GetValueOrDefault("cores")).OfType<Dict>())
        {
            var id = core.GetValueOrDefault("id") as string ?? "a core";
            var material = core.GetValueOrDefault("material") as string is { Length: > 0 } stated ? stated : "obsidian";
            var cells = Cells(core.GetValueOrDefault("region"));
            if (cells.Count == 0) continue;
            Unbreakable($"core {id}", cells, material, needed: 1);

            var around = cells.SelectMany(c => Ring(c)).Distinct().ToList();
            if (around.All(cell => Refused(cell, true, "lava")))
            {
                var (x, z) = cells[0];
                findings.Add(new Finding(EditZoneRules.HeldLava,
                    $"core {id}: the block rule refuses lava in all {Wording.Count(around.Count, "column", "columns")} "
                    + $"under and beside it, from x {x}, z {z}",
                    Severity.Complaint, Subjects: [$"{x},{z}"]));
            }
        }

        foreach (var destroyable in MapDoc.AsList(data.GetValueOrDefault("destroyables")).OfType<Dict>())
        {
            var materials = (destroyable.GetValueOrDefault("materials") as string ?? "obsidian")
                .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var cells = Cells(destroyable.GetValueOrDefault("region"));
            var completion = destroyable.GetValueOrDefault("completion") as double? ?? 1.0;
            if (cells.Count > 0 && materials.Length > 0)
                Unbreakable($"monument {destroyable.GetValueOrDefault("id") as string ?? ""}".TrimEnd(), cells, materials[0],
                    needed: completion * cells.Count);
        }

        return findings;
    }

    /// <summary>A column and the eight round it: where lava let out of a core's casing lands first.</summary>
    private static IEnumerable<(int X, int Z)> Ring((int X, int Z) cell)
    {
        for (var dx = -1; dx <= 1; dx++)
            for (var dz = -1; dz <= 1; dz++)
                yield return (cell.X + dx, cell.Z + dz);
    }
}
