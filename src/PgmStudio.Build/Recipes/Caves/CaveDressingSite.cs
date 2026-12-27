using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Caves;

/// <summary>What a carve opened, run by run.</summary>
public static class CaveDressingSite
{
    /// <summary>What a carve opened, run by run, with what stands under and over each, or nothing where it opened nothing.</summary>
    public static SiteReading? Read(BuildSite site, Piece piece)
    {
        if (site.Log.Steps.LastOrDefault(step => step.Piece == piece.Parent) is not { } carved) return null;
        var frame = piece.Placement.Frame;
        CaveRun Run(Column at, int floor, int top)
        {
            var (under, over) = (Cover.Below(site.World, at.X, floor, at.Z), Cover.Above(site.World, at.X, top - 1, at.Z, within: 1).Until);
            var stands = under is { Count: 0, Until: { } on } && !on.Is(BlockGroups.Named(BlockGroups.Water)!) && on.Id is not (Blocks.Bedrock or Blocks.Ladder);
            return new CaveRun(frame.ToLocal(at), floor, top, stands, over is { } roof && !roof.Is(BlockGroups.Named(BlockGroups.Water)!), under.Count);
        }
        var runs = carved.Columns.SelectMany(at => carved.CoursesAt(at).Runs().Select(run => Run(at, run.Floor, run.TopCourse + 1))).ToList();
        return new(new CaveDressingSettings(((CaveDressing)piece.Settings!).Seed, runs,
            (x, z) => frame.ToMap((x, z)) is var at ? site.Map.Fold.Canonical(at.X, at.Z) : default));
    }
}
