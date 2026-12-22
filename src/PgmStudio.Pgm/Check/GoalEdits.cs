using PgmStudio.Geom;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;

/// <summary>Whether the block rules let each core and monument be broken where it stands, and let a core's lava flow out.</summary>
public static class GoalEdits
{
    /// <summary>Every goal the block rules keep from being completed, with the first column that refuses it.</summary>
    /// <param name="data">The map document.</param>
    /// <param name="zones">The editable columns of the same map, its y=0 layer read.</param>
    public static Findings Check(Dict data, Editability.Result zones)
    {
        if (!zones.HasY0) return Findings.None;
        var regions = DocAccess.DictOf(data, "regions");
        var findings = new List<Finding>();

        List<(int X, int Z)> Cells(object? reference) =>
            [.. (RegionFootprint.Of(reference, regions, zones.Over) ?? Columns.Empty).Select(column => (column.X, column.Z))];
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

        foreach (var core in DocAccess.ListOf(data, "cores").OfType<Dict>())
        {
            var id = core.GetValueOrDefault("id") as string ?? "a core";
            var material = core.GetValueOrDefault("material") as string is { Length: > 0 } stated ? stated : "obsidian";
            var cells = Cells(core.GetValueOrDefault("region"));
            if (cells.Count == 0) continue;
            Unbreakable($"core {id}", cells, material, needed: 1);

            var around = cells.SelectMany(cell => ((Column)cell).Beside(Neighbours.Eight).Prepend(cell)).Select(column => (column.X, column.Z)).Distinct().ToList();
            if (around.All(cell => Refused(cell, true, "lava")))
            {
                var (x, z) = cells[0];
                findings.Add(new Finding(EditZoneRules.HeldLava,
                    $"core {id}: the block rule refuses lava in all {Wording.Count(around.Count, "column", "columns")} "
                    + $"under and beside it, from x {x}, z {z}",
                    Severity.Complaint, Subjects: [$"{x},{z}"]));
            }
        }

        foreach (var destroyable in DocAccess.ListOf(data, "destroyables").OfType<Dict>())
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
}
