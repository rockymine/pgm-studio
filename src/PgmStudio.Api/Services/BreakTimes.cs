using System.Globalization;
using System.Text;
using PgmStudio.Contracts;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>Break times of the monuments and cores of a map.</summary>
internal static class BreakTimes
{
    private const string Hand = "hand";

    /// <summary>A line for each goal's material, and one for each material a mode change makes of it.</summary>
    public static IReadOnlyList<MapReportBreakDto> Of(MapIntent intent, Standing standing)
    {
        var held = TeamsGenerator.SpawnKitItems(intent, standing);
        var goals = (intent.Destroyables ?? []).Select(goal => (Name: goal.GoalName, Materials: goal.Counted))
            .Concat((intent.Cores ?? []).Select(core => (Name: core.GoalName, Materials: ObjectiveDefaults.Materials)));
        return
        [
            .. goals.SelectMany(goal => goal.Materials.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(material => (Material: material.Trim(), After: (string?)null))
                .Concat(ObjectiveModes.For(intent).Select(mode => (mode.Material, After: (string?)mode.After)))
                .Select(state => Line(goal.Name, state.Material, state.After, held))
                .OfType<MapReportBreakDto>())
                .Distinct(),
        ];
    }

    /// <summary>The lines as the text report writes them.</summary>
    public static string Text(IReadOnlyList<MapReportBreakDto> breaks)
    {
        var text = new StringBuilder();
        foreach (var line in breaks)
            text.Append(CultureInfo.InvariantCulture,
                $"  {line.Goal,-24} {(line.After is { } after ? $"after {after} " : "")}{line.Material}: "
                + $"{(line.Seconds is { } seconds ? seconds.ToString("0.##", CultureInfo.InvariantCulture) + " s" : "never")}, {line.Tool}\n");
        return text.ToString();
    }

    private static MapReportBreakDto? Line(string goal, string material, string? after, IReadOnlyList<KitItemIntent> held)
    {
        if (Blocks.FromMaterial(material) is not var (id, _)) return null;
        var (seconds, tool) = (Dig.Seconds(id), Hand);
        foreach (var item in held)
        {
            if (Dig.ToolOf(item.Material) is not { } shaped) continue;
            var efficiency = item.Enchantments
                .Where(one => Enchantments.IdOf(one.Name) == Enchantments.IdOf("efficiency"))
                .Select(one => Math.Max(1, one.Level)).FirstOrDefault();
            if (Dig.Seconds(id, shaped, efficiency) is not { } taken || taken >= seconds) continue;
            (seconds, tool) = (taken, efficiency > 0 ? $"{item.Material}, efficiency {efficiency}" : item.Material);
        }
        return new MapReportBreakDto(goal, material, after, seconds, tool);
    }
}
