namespace PgmStudio.Pgm.Authoring;

using PgmStudio.Geom;
using Dict = Dictionary<string, object?>;
using PgmStudio.Intent;

/// <summary>Projects a whole <see cref="MapIntent"/> into the PGM document, fanning its symmetry first and then each slice in order.</summary>
public static class IntentGenerator
{
    public static void Apply(Dict doc, MapIntent intent, Standing? standing = null)
    {
        intent = SymmetryExpander.Expand(intent);   // orbit-fill the authored unit across all teams (§4)
        standing ??= Standing.Stated(intent);
        MetaGenerator.Apply(doc, intent);
        TeamsGenerator.Apply(doc, intent, standing);
        WoolGenerator.Apply(doc, intent, standing);
        // Before the two goals it acts on, so a reader of the document meets the ladder and then what climbs
        // it — and because the objective generators write the opt-in that makes it do anything.
        ModesGenerator.Apply(doc, intent);
        DestroyableGenerator.Apply(doc, intent, standing);
        CoreGenerator.Apply(doc, intent, standing);
        // After the two a mode acts on, and outside the ladder: a capture point and a flag are held rather than
        // broken, so nothing about them softens with time. The <score> both pay into comes after both.
        ControlPointGenerator.Apply(doc, intent, standing);
        FlagGenerator.Apply(doc, intent, standing);
        ScoreGenerator.Apply(doc, intent, standing);
        // The time limit, respawn, lives, rage and kill height: map-wide, so they fan nowhere and read nothing an
        // objective decides.
        MatchGenerator.Apply(doc, intent, standing);
        // After the objectives and before the zoning, because a keeper is placed from the spawns rather than
        // from anything an objective decides, and it stamps nothing for a later pass to resolve.
        ShopGenerator.Apply(doc, intent, standing);
        // After the wool rooms, whose own spawners share the document's one <spawners> list: this slice
        // replaces only the entries naming a region of its own, so the order decides nothing but reading.
        SpawnerGenerator.Apply(doc, intent, standing);
        // Water lanes before build: a lane is geometry the build slice must not see, and emitting it first
        // keeps the region ordering stable regardless of how many lanes a plan carries.
        WaterLaneGenerator.Apply(doc, intent);
        // Zones before build: PGM stops at the first rule that decides, and a zone's "no placing" has to decide
        // inside a build region too.
        ZoneGenerator.Apply(doc, intent);
        GoalGuardGenerator.Apply(doc, intent, standing);
        // Build last: its broad not-build-area place rule ALLOWs editing any solid block, and PGM stops
        // at the first apply rule that decides — so it must come *after* the spawn/wool-room protections
        // (which sit outside the build area) or it short-circuits them. Matches docs/pgm/template.xml ordering.
        BuildGenerator.Apply(doc, intent, standing);
    }
}
