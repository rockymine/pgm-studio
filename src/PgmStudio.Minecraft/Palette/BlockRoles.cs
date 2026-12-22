namespace PgmStudio.Minecraft.Palette;

/// <summary>What a block is doing in a world, as against what it is made of.</summary>
public enum BlockRole
{
    /// <summary>Nothing.</summary>
    Air,
    /// <summary>Water or lava, still or flowing.</summary>
    Liquid,
    /// <summary>The wood and leaves of something standing over the ground.</summary>
    Tree,
    /// <summary>What grows on the ground: flowers, grass, crops, the things with roots.</summary>
    Flora,
    /// <summary>What an author stands on the ground: a fence, a torch, a rail, a head, a carpet.</summary>
    Decoration,
    /// <summary>Everything else — a block that ground or a build is made of. Which of the two it is belongs to
    /// the ground vocabulary and to each pass's own material list, not here.</summary>
    Material,
}

/// <summary>
/// One classification of every block by its role, shared by every pass that has to tell the ground from what is
/// standing on it.
///
/// <para>It exists because a pass carrying its own "what must I step past" list writes it as a negative and
/// local to that one pass, and lists written that way agree wherever a map has tested them and diverge
/// wherever none has. The divergences are not theoretical: the wooden fences read as a build material to one
/// pass and as nothing to four others, the rails land in five lists, two, or four depending on which rail, and
/// fifteen blocks — mob heads, anvils, daylight
/// sensors, spawners, banners, flower pots, cactus — fall into no list at all and are read as terrain by
/// every pass that met them.</para>
///
/// <para>The fix is to state what a block <em>is</em> once, positively, and let each pass compose the roles it
/// needs. A surface scan steps past <see cref="StandsOnGround"/>; a height profile wants that plus air and
/// liquid; a roof finder wants that plus the glass it must see through. None of them owns the answer.</para>
///
/// <para><b>Roles are about placement, not about shape or material.</b> A carpet is decoration though it is
/// dyed wool, because an author lays it on finished ground; a snow layer is decoration for the same reason,
/// even on a map made of snow. A log is a tree rather than a build material because that is what it is doing
/// nine times in ten, and the one pass that treats a log as a post says so itself. Full-cube furniture — a
/// furnace, a crafting table, a bookshelf, a jukebox — stays <see cref="BlockRole.Material"/>: it is built into
/// a wall as often as it is stood on a floor, and the ground vocabulary already names full cubes.</para>
/// </summary>
public static class BlockRoles
{
    /// <summary>Water and lava, still and flowing.</summary>
    private static readonly HashSet<int> Liquids = [8, 9, 10, 11];

    /// <summary>Logs and leaves, in both of their id pairs — the two families, not a third list of the same
    /// four ids (<see cref="BlockFamilies"/>).</summary>
    private static readonly HashSet<int> Trees = [.. BlockFamilies.Logs, .. BlockFamilies.Leaves];

    /// <summary>What grows. A huge mushroom's cap and stem are not here: they are full cubes an author builds
    /// with, and the ground vocabulary already names the stem as pale stone.</summary>
    private static readonly HashSet<int> Growing =
    [
        6,      // sapling
        31,     // tall grass, fern, dead shrub
        32,     // dead bush
        37,     // dandelion
        38,     // poppy, orchid, allium, tulips, daisy
        39,     // brown mushroom
        40,     // red mushroom
        59,     // wheat
        81,     // cactus
        83,     // sugar cane
        104,    // pumpkin stem
        105,    // melon stem
        106,    // vines
        111,    // lily pad
        115,    // nether wart
        127,    // cocoa
        141,    // carrots
        142,    // potatoes
        175,    // double plant — sunflower, lilac, tall grass, large fern, rose bush, peony
    ];

    /// <summary>What is placed rather than grown, and is not what the ground is made of.</summary>
    private static readonly HashSet<int> Placed =
    [
        23, 158,                    // dispenser, dropper
        26,                         // bed
        27, 28, 66, 157,            // rails: powered, detector, plain, activator
        29, 33, 34, 36,             // pistons and their heads
        30,                         // cobweb
        50, 75, 76,                 // torch, redstone torch unlit and lit
        51,                         // fire
        52,                         // mob spawner
        54, 130, 146,               // chest, ender chest, trapped chest
        55,                         // redstone wire
        63, 68,                     // sign, wall sign
        64, 71, 193, 194, 195, 196, 197,   // doors: oak, iron, spruce, birch, jungle, acacia, dark oak
        65,                         // ladder
        69,                         // lever
        70, 72, 147, 148,           // pressure plates: stone, wood, gold, iron
        77, 143,                    // buttons: stone, wood
        78,                         // snow layer
        85, 113, 188, 189, 190, 191, 192,  // fences: oak, nether brick, spruce, birch, jungle, dark oak, acacia
        92,                         // cake
        93, 94,                     // repeater, unpowered and powered
        96, 167,                    // trapdoors: wood, iron
        101,                        // iron bars
        107, 183, 184, 185, 186, 187,      // fence gates: oak, spruce, birch, jungle, dark oak, acacia
        116,                        // enchantment table
        117,                        // brewing stand
        118,                        // cauldron
        119, 120,                   // end portal and its frame
        122,                        // dragon egg
        131, 132,                   // tripwire hook, tripwire
        137,                        // command block
        138,                        // beacon
        139,                        // cobblestone wall
        140,                        // flower pot
        144,                        // mob head
        145,                        // anvil
        149, 150,                   // comparator, unpowered and powered
        151, 178,                   // daylight sensor and its inverted form
        154,                        // hopper
        171,                        // carpet
        176, 177,                   // banner, wall banner
    ];

    /// <summary>The placed blocks a player's body passes through: what lies flat on the ground or hangs on a
    /// face, as opposed to what stands up out of it. A fence, a wall, iron bars, a chest, an anvil and a
    /// cauldron are all decoration and all stop a player, so none is here.</summary>
    private static readonly HashSet<int> Underfoot =
    [
        27, 28, 66, 157,            // rails: powered, detector, plain, activator
        30,                         // cobweb
        50, 75, 76,                 // torch, redstone torch unlit and lit
        55,                         // redstone wire
        63, 68,                     // sign, wall sign
        69,                         // lever
        70, 72, 147, 148,           // pressure plates: stone, wood, gold, iron
        77, 143,                    // buttons: stone, wood
        78,                         // snow layer
        131, 132,                   // tripwire hook, tripwire
        140,                        // flower pot
        171,                        // carpet
        176, 177,                   // banner, wall banner
    ];

    /// <summary>What a player climbs: a ladder and a vine. Both are walked through, and a column of them is a
    /// way up as well as a way past.</summary>
    public static readonly IReadOnlySet<int> Climbable = new HashSet<int> { 65 /* ladder */, 106 /* vine */ };

    /// <summary>What a player opens on foot: every door and every fence gate. An iron door is in it, since
    /// the plate or button beside one is part of the doorway. A trapdoor is not: a closed one is as often a
    /// floor as a hatch.</summary>
    public static readonly IReadOnlySet<int> Openable = new HashSet<int>
    {
        64, 71, 193, 194, 195, 196, 197,    // doors: oak, iron, spruce, birch, jungle, acacia, dark oak
        107, 183, 184, 185, 186, 187,       // fence gates: oak, spruce, birch, jungle, dark oak, acacia
    };

    /// <summary>Whether a player's body passes through this block on foot — the one answer every walk reads,
    /// for the ground under a player and the headroom over them alike. It is neither
    /// <see cref="StandsOnGround"/> nor air: a fence and a flower both stand on the ground and only one of
    /// them is in the way. Walked through: everything that grows except a cactus, which has a hitbox and
    /// hurts; the placed blocks that lie flat or hang on a face; what is climbed (<see cref="Climbable"/>);
    /// and what is opened (<see cref="Openable"/>). A cobweb is in it because a web course on an approach wall
    /// is a crossing a player makes with the shears the kit carries, not a seal.</summary>
    public static bool WalkedThrough(int blockId) =>
        (Growing.Contains(blockId) && blockId != 81) || Underfoot.Contains(blockId)
        || Climbable.Contains(blockId) || Openable.Contains(blockId);

    /// <summary>Whether this block stands in a player's way: anything but air that the body does not pass
    /// through on foot (<see cref="WalkedThrough"/>). A liquid stands in the way, since a body in it swims
    /// rather than stands, so water over the ground is no headroom and water beside a way is no room on it.</summary>
    public static bool InTheWay(int blockId) => blockId != 0 && !WalkedThrough(blockId);

    /// <summary>The materials that do not fill their cube: the three families that are thinner than their
    /// block, composed rather than relisted (<see cref="BlockFamilies"/>). Only the single slabs are in it —
    /// a double slab is a whole block and keeps its own id, which is why <see cref="BlockFamilies.DoubleSlabs"/>
    /// is not one of the three.</summary>
    private static readonly HashSet<int> PartialMaterials =
        [.. BlockFamilies.SingleSlabs, .. BlockFamilies.Stairs, .. BlockFamilies.Panes];

    /// <summary>The placed blocks that do fill their cube after all. Most decoration is thinner than its block —
    /// a fence, a torch, a carpet — but a dropper is a solid box with a face on it, and a pass asking about
    /// shape has to be told the difference from a pass asking about placement.</summary>
    private static readonly HashSet<int> FullDecorations = [23, 29, 33, 52, 137, 138, 158];

    /// <summary>Whether the block fills its cube. This is <b>shape, not role</b>: the two are separate questions
    /// and a block answers them independently — a dropper is decoration and a full cube, a stone slab is a
    /// material and is not. It is what the ground vocabulary means by naming only full blocks, and what a pass
    /// means when it reports a partial block on the surface as something standing on the ground rather than as
    /// the ground.
    ///
    /// <para>Leaves and logs fill their cube, so a tree is full; nothing that grows does, since even a cactus
    /// stands a sixteenth short on every side.</para></summary>
    public static bool IsFullCube(int blockId) => Of(blockId) switch
    {
        BlockRole.Air or BlockRole.Liquid or BlockRole.Flora => false,
        BlockRole.Tree => true,
        BlockRole.Decoration => FullDecorations.Contains(blockId),
        _ => !PartialMaterials.Contains(blockId),
    };

    /// <summary>The role a block plays.</summary>
    public static BlockRole Of(int blockId) =>
        blockId == 0 ? BlockRole.Air
        : Liquids.Contains(blockId) ? BlockRole.Liquid
        : Trees.Contains(blockId) ? BlockRole.Tree
        : Growing.Contains(blockId) ? BlockRole.Flora
        : Placed.Contains(blockId) ? BlockRole.Decoration
        : BlockRole.Material;

    public static bool IsLiquid(int blockId) => Liquids.Contains(blockId);
    public static bool IsTree(int blockId) => Trees.Contains(blockId);

    public static bool IsFlora(int blockId) => Growing.Contains(blockId);
    public static bool IsDecoration(int blockId) => Placed.Contains(blockId);

    /// <summary>Whether a tree roots in the block: grass or one of the three dirts.</summary>
    public static bool RootsATree(int blockId) => blockId is Blocks.Grass or Blocks.Dirt;

    /// <summary>Whether the block stands on the ground rather than being it — a tree, something grown, or
    /// something placed. The composite five of the seven old lists were reaching for; air and liquid are asked
    /// separately, because a pass that steps past a fern does not always step past water.</summary>
    public static bool StandsOnGround(int blockId) =>
        Trees.Contains(blockId) || Growing.Contains(blockId) || Placed.Contains(blockId);

    /// <summary>Whether a pass reading the <em>shape of a build</em> may look through the block: everything
    /// standing on the ground except a log. A log is the exception because it is structural as often as it is
    /// scenery — the corner posts of a house are logs, and a roof finder that looks through them loses the
    /// measure that tells a framed house from a shed. A pass reading the ground itself wants
    /// <see cref="StandsOnGround"/> instead, where a trunk is part of the tree it belongs to.</summary>
    public static bool SeenThrough(int blockId) =>
        BlockFamilies.IsLeaf(blockId) || Growing.Contains(blockId) || Placed.Contains(blockId);

    /// <summary>The placed blocks that hide what is behind them although they do not fill their cube: a closed
    /// door or trapdoor fills the opening it sits in.</summary>
    private static readonly HashSet<int> Shutters = [64, 71, 193, 194, 195, 196, 197, 96, 167];

    /// <summary>Whether a player's eye stops at this block: the one answer a sight line reads. A player sees
    /// through air and water, glass and panes of every colour, iron bars and a cobweb, everything that grows on
    /// the ground, and every placed block that does not fill its cube except a closed door or trapdoor. Leaves,
    /// logs, lava and every full block stop the eye.</summary>
    public static bool StopsSight(int blockId) => !(
        blockId == 0 || blockId == Blocks.Water || blockId == Blocks.StationaryWater
        || blockId == Blocks.Glass || blockId == Blocks.StainedGlass || BlockFamilies.Panes.Contains(blockId)
        || Growing.Contains(blockId)
        || (Placed.Contains(blockId) && !FullDecorations.Contains(blockId) && !Shutters.Contains(blockId)));

    /// <summary>Blocks a world does not put on its own surface — the material signature of something built.
    /// Deliberately excludes stone, cobblestone, andesite, gravel, sand and clay: all of those generate
    /// naturally in the open, so including them would classify every outcrop and river bank as architecture.
    ///
    /// <para>Material rather than height is what separates a building from the ground, because elevation
    /// alone cannot: a hut and the boulder beside it are both flat-topped lumps standing over their
    /// surroundings, and a long hall on level ground has no elevation signature at all.</para></summary>
    private static readonly HashSet<int> BuiltSurfaces =
    [
        5, 20, 24, 35, 43, 44, 45, 47, 53, 54, 57, 58, 61, 62, 64, 65, 67, 71, 80, 82, 84, 87, 89, 91, 95,
        96, 98, 101, 102, 108, 109, 112, 114, 116, 117, 118, 120, 125, 126, 128, 133, 134, 135, 136, 138,
        145, 146, 152, 155, 158, 159, 160, 163, 164, 165, 168, 169, 170, 171, 172, 173, 179, 180, 181, 182,
        188, 189, 190, 191, 192, 193, 194, 195, 196, 197, 198, 199, 201, 202, 206, 208, 214, 215, 216,
    ];

    public static bool IsBuilt(int blockId) => BuiltSurfaces.Contains(blockId);

    /// <summary>The blocks whose whole meaning is "this is the top": grass, podzol and mycelium are a skin
    /// over soil, and farmland is soil that has been worked. Each is exactly one course thick in the world —
    /// what lies under one is dirt — so a block from this set written more than one course deep is ground
    /// made of its own surface.</summary>
    public static readonly IReadOnlySet<int> Surfacing = new HashSet<int> { 2, 60, 110, 208 };

    /// <summary>Whether the block surfaces ground rather than being ground. Podzol is a data variant of dirt
    /// (<c>3:2</c>) and is answered by <see cref="IsSurfacing(int, int)"/>, since membership by id alone
    /// cannot tell it from the dirt under it.</summary>
    public static bool IsSurfacing(int blockId) => Surfacing.Contains(blockId);

    /// <summary>The same question of a block and its variant, which is what podzol needs.</summary>
    public static bool IsSurfacing(int blockId, int blockData) =>
        IsSurfacing(blockId) || (blockId == 3 && BlockVariants.Normalize(3, blockData) == 2);

    /// <summary>The blocks PGM recolours — <c>ColorUtils.COLOR_AFFECTED</c>, which is what a control point's
    /// display regions are filtered through and therefore the whole of what a pad may be built from: wool,
    /// carpet, stained clay, stained glass and its pane, and a banner. (Ink sack is in PGM's set and is an
    /// item rather than a block, so no pad is ever made of it.)
    ///
    /// <para><b>Hardened clay is not in it and stained clay is</b>, which is the trap: the two look alike, PGM
    /// maps one to the other when it <em>dyes an item</em> and never when it asks whether a block is
    /// colour-affected, so a pad laid in hardened clay parses, exports, loads and then never changes colour —
    /// and colour is the map's only signal that the point was captured.</para></summary>
    public static readonly IReadOnlySet<int> ColorAffected = new HashSet<int>
    {
        Blocks.Wool, 171 /* carpet */, Blocks.StainedClay, Blocks.StainedGlass, Blocks.StainedGlassPane,
        176 /* standing banner */, 177 /* wall banner */,
    };

    /// <summary>Whether PGM will recolour this block — the one question a control point's pad and marker have
    /// to answer yes to.</summary>
    public static bool IsColorAffected(int blockId) => ColorAffected.Contains(blockId);

    /// <summary>The blocks whose data nibble is a <b>dye colour</b> — the sixteen-shade families a team's own
    /// colour is written into. What makes them a set is that their id says what the block is and their data
    /// says only whose it is, so two boards' halves painted in one of these differ by design wherever the
    /// teams do.</summary>
    private static readonly HashSet<int> Dyed = [35, 95, 159, 160, 171];

    /// <summary>Whether the block's data carries a team's colour rather than a fact about the material — a
    /// wool, a stained clay, a stained glass or pane, a carpet. A read comparing two halves of a map compares
    /// these by id and stops there, since each side is meant to be its own colour.</summary>
    public static bool IsTeamColoured(int blockId) => Dyed.Contains(blockId);

    /// <summary>Whether the block is the terrain itself: not air, not something standing on the ground, not
    /// something built, not a liquid, and not a log — so a pass reading the natural surface steps past a
    /// building's own courses and the water over them to reach the ground underneath.</summary>
    public static bool IsNaturalGround(int blockId) =>
        blockId != 0 && !SeenThrough(blockId) && !IsBuilt(blockId) && !IsLiquid(blockId) && !BlockFamilies.IsLog(blockId);
}
