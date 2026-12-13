namespace PgmStudio.Pgm.Authoring;

using Dict = Dictionary<string, object?>;

/// <summary>
/// North-level declarative generator (docs/pgm/new-map-authoring.md): projects a whole
/// <see cref="MapIntent"/> into the PGM document by applying each slice in order. The single entry
/// point the intent endpoint calls; slices stay in their own focused generators.
/// <para>Symmetry is applied <b>by default</b> first (<see cref="SymmetryExpander"/>): when the intent
/// carries a <see cref="SymmetryIntent"/>, the authored orbit unit is rotated/reflected onto the other
/// teams so the slices project a complete, symmetric map. No symmetry → the intent passes through as-is.</para>
/// </summary>
public static class IntentGenerator
{
    public static void Apply(Dict doc, MapIntent intent)
    {
        intent = SymmetryExpander.Expand(intent);   // orbit-fill the authored unit across all teams (§4)
        MetaGenerator.Apply(doc, intent);
        TeamsGenerator.Apply(doc, intent);
        WoolGenerator.Apply(doc, intent);
        // Before the two goals it acts on, so a reader of the document meets the ladder and then what climbs
        // it — and because the objective generators write the opt-in that makes it do anything.
        ModesGenerator.Apply(doc, intent);
        DestroyableGenerator.Apply(doc, intent);
        CoreGenerator.Apply(doc, intent);
        // After the two a mode acts on, and outside the ladder: a capture point and a flag are held rather than
        // broken, so nothing about them softens with time. The <score> both pay into comes after both.
        ControlPointGenerator.Apply(doc, intent);
        FlagGenerator.Apply(doc, intent);
        ScoreGenerator.Apply(doc, intent);
        // The time limit, respawn, lives, rage and kill height: map-wide, so they fan nowhere and read nothing an
        // objective decides.
        MatchGenerator.Apply(doc, intent);
        // After the objectives and before the zoning, because a keeper is placed from the spawns rather than
        // from anything an objective decides, and it stamps nothing for a later pass to resolve.
        ShopGenerator.Apply(doc, intent);
        // After the wool rooms, whose own spawners share the document's one <spawners> list: this slice
        // replaces only the entries naming a region of its own, so the order decides nothing but reading.
        SpawnerGenerator.Apply(doc, intent);
        // Water lanes before build: a lane is geometry the build slice must not see, and emitting it first
        // keeps the region ordering stable regardless of how many lanes a plan carries.
        WaterLaneGenerator.Apply(doc, intent);
        // Zones before build: PGM stops at the first rule that decides, and a zone's "no placing" has to decide
        // inside a build region too.
        ZoneGenerator.Apply(doc, intent);
        // Build last: its broad not-build-area place rule ALLOWs editing any solid block, and PGM stops
        // at the first apply rule that decides — so it must come *after* the spawn/wool-room protections
        // (which sit outside the build area) or it short-circuits them. Matches docs/pgm/template.xml ordering.
        BuildGenerator.Apply(doc, intent);
    }
}
