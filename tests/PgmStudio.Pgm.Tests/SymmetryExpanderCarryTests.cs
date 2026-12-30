using PgmStudio.World;
using System.Collections;
using System.Reflection;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>
/// What orbit-fill must <b>not</b> lose.
///
/// <para><see cref="SymmetryExpander.Expand"/> rebuilt the intent by naming its fields, so every slice added
/// to <see cref="MapIntent"/> after it was written was silently deleted: a map with a confirmed symmetry
/// exported with no destroyables, no cores, no island teams and none of the plan's stamped structures, and
/// nothing reported it. The first test below is written against the <em>type</em> rather than against a list
/// of field names, so the next slice cannot be dropped the same way — a property nobody taught the expander
/// about fails here instead of vanishing from someone's map.</para>
/// </summary>
public sealed class SymmetryExpanderCarryTests
{
    private static List<TeamDef> TwoTeams() =>
    [
        new() { Id = "red-team", Color = "red", Name = "Red" },
        new() { Id = "blue-team", Color = "blue", Name = "Blue" },
    ];

    /// <summary>The cells a goal anchored at <paramref name="anchor"/> stamps.</summary>
    private static ColumnRect Footprint(Pt anchor, int width, int depth)
    {
        var (x, z) = ObjectiveFootprint.AnchorCell(anchor);
        return ObjectiveFootprint.Centred(x, z, width, depth);
    }

    /// <summary>The image of a run of cells under the fixture's rot_180 about the origin.</summary>
    private static ColumnRect CellImage(ColumnRect cells) => new Fold(FoldMode.Rot180).Image(cells, 1);

    private static BlockCuboid CellImage(BlockCuboid box) => CellImage(box.Footprint).Box(box.MinY, box.LastY);

    /// <summary>An intent with every slice populated — the fixture the carry test measures against.</summary>
    private static MapIntent Full() => new()
    {
        Teams = TwoTeams(),
        MaxPlayers = 8,
        Symmetry = new Fold(FoldMode.Rot180),
        Meta = new MetaIntent { Name = "Carry" },
        Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 10, Height = new Height.Absolute(12) }],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(60) },
        Build = new BuildIntent
        {
            MaxHeight = 40, Areas = [new Rectangle(0, 0, 10, 10)], Holes = [new Rectangle(4, 4, 6, 6)],
            Mode = BuildModes.Only, Materials = ["leaves"],
        },
        WaterLanes = new WaterLaneIntent { Rects = [new Rectangle(20, 20, 24, 30)] },
        Wools = [new WoolIntent { Owner = "red-team", Color = "lime", Spawn = WoolSpawnIntent.At(new Pt(5, 12, 5)) }],
        Destroyables = [new DestroyableIntent
        {
            Owner = "red-team", Name = "Red Monument", Style = "cube-4", Materials = "emerald block",
            Anchor = new Pt(30, 12, 30), Height = new Height.Area(4), Box = BlockCuboid.FromLast(29, 16, 29, 32, 19, 32),
        }],
        Cores = [new CoreIntent
        {
            Owner = "red-team", Anchor = new Pt(40, 12, 40), Lava = 3, LavaHeight = 3,
            OpenTop = true, Height = new Height.Area(6), Leak = 9, Box = BlockCuboid.FromLast(37, 18, 37, 43, 21, 43),
        }],
        Flags = [new FlagIntent { Name = "Flag", Posts = [new FlagPostIntent { Name = "Side", X = 0.5, Z = 30.5, Height = new Height.Absolute(12) }] }],
        ScoreBoxes = [new ScoreBoxIntent { Team = "red-team", Box = BlockCuboid.FromLast(28, 10, -2, 32, 13, 2) }],
        Zones = [new ZoneIntent { Id = "lobby", Area = [new Rectangle(-4, -4, 4, 4)], Harm = false }],
        ControlPoints = [new ControlPointIntent
        {
            Name = "Side", Anchor = new Pt(0, 12, 30), Size = 7,
        }],
        Shops = [new ShopIntent
        {
            Id = "item-shop", Name = "Items", Keeper = new ShopkeeperIntent { Name = "Items", Mob = "Villager" },
            Categories = [new ShopCategoryIntent
            {
                Id = "blocks", Material = "hard clay",
                Items = [new ShopItemIntent { Material = "wood", Amount = 32, Payments = [new ShopPaymentIntent(1, "gold nugget")] }],
            }],
        }],
        Spawners = [new SpawnerIntent
        {
            Id = "mid", X = 0, Z = 0, Height = new Height.Absolute(12), Drops = [new SpawnerDrop("emerald")],
        }],
        ScoreLimit = 750,
        KillPoints = 1,
        TimeLimit = new TimeLimitIntent { Duration = "10m", Result = TimeResults.Score },
        Respawn = new RespawnIntent { Delay = "3s", Auto = true },
        Lives = 2,
        Rage = true,
        KillHeight = 40,
        FallDamage = false,
        Starts = [new StartIntent { X = 12, Z = 12, Height = new Height.Absolute(12) }],
        Modes = [new ModeIntent("15m", "gold block")],
        LongMatch = LongMatchEndings.EfficiencyVariables,
        IslandTeams = new Dictionary<string, string> { ["1"] = "red-team" },
        IronCubes = [new IronCube(4, 4, true)],
        RedstoneLines = [new RedstoneLine(0, 2, 4, 2)],
        Walls = [new WallStructure([[0, 6], [4, 6]], 12)],
        Chests = [new ChestMarker(6, 6, 90)],
    };

    /// <summary>Whether a property value carries anything at all — null, or an empty collection, is a loss.</summary>
    private static bool IsPopulated(object? value) => value switch
    {
        null => false,
        ICollection collection => collection.Count > 0,
        _ => true,
    };

    [Test]
    public async Task No_slice_of_the_intent_survives_the_expansion_empty()
    {
        var expanded = SymmetryExpander.Expand(Full());

        var lost = typeof(MapIntent).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => !IsPopulated(property.GetValue(expanded)))
            .Select(property => property.Name)
            .ToList();

        await Assert.That(lost).IsEmpty();
    }

    [Test]
    public async Task No_property_of_the_orbited_build_intent_is_lost()
    {
        // The same trap on a smaller stage: OrbitBuild returns `b with { … }`, so a property it does not
        // name keeps its value. A rebuild that named MaxHeight, Areas and Holes instead would leave every
        // later property at its default on every symmetric map, which IsPopulated reports as lost.
        var expanded = SymmetryExpander.Expand(Full());

        var lost = typeof(BuildIntent).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => !IsPopulated(property.GetValue(expanded.Build)))
            .Select(property => property.Name)
            .ToList();

        await Assert.That(lost).IsEmpty();
    }

    [Test]
    public async Task A_core_authored_once_is_fair_for_both_teams()
    {
        // The map's whole premise: an author states one goal and the orbit gives the other team the same one.
        // A pair whose casings differ is not a symmetric map, so every knob rides across unchanged.
        var expanded = SymmetryExpander.Expand(Full());
        var cores = expanded.Cores!;

        await Assert.That(cores.Count).IsEqualTo(2);
        await Assert.That(cores.Select(core => core.Owner)).IsEquivalentTo(new[] { "red-team", "blue-team" });

        var mirrored = cores.Single(core => core.Owner == "blue-team");
        await Assert.That(mirrored.Lava).IsEqualTo(3);
        await Assert.That(mirrored.LavaHeight).IsEqualTo(3);
        // and the casing those carry: 3 lava walled both sides, open, so its floor is the only obsidian
        // course over the interior.
        await Assert.That((mirrored.Size, mirrored.CasingHeight, mirrored.Shell)).IsEqualTo((5, 4, 1));
        await Assert.That(mirrored.OpenTop).IsTrue();
        await Assert.That(mirrored.Height.OverGround).IsEqualTo(6);
        await Assert.That(mirrored.Leak).IsEqualTo(9);
        await Assert.That(mirrored.DigDepth).IsEqualTo(4);

        // rot_180 about the origin turns the casing's cells: what the copy stamps and what it is scoped by are
        // the cell images of the authored ones.
        var authored = Full().Cores![0];
        await Assert.That(Footprint(mirrored.Anchor, mirrored.Size, mirrored.Size))
            .IsEqualTo(CellImage(Footprint(authored.Anchor, authored.Size, authored.Size)));
        await Assert.That(mirrored.Box).IsEqualTo(CellImage(authored.Box!.Value));
    }

    [Test]
    public async Task A_destroyable_authored_once_is_fair_for_both_teams()
    {
        var expanded = SymmetryExpander.Expand(Full());
        var destroyables = expanded.Destroyables!;

        await Assert.That(destroyables.Count).IsEqualTo(2);
        var mirrored = destroyables.Single(d => d.Owner == "blue-team");
        await Assert.That(mirrored.Style).IsEqualTo("cube-4");
        await Assert.That(mirrored.Materials).IsEqualTo("emerald block");
        await Assert.That(mirrored.Height.OverGround).IsEqualTo(4);
        var authored = Full().Destroyables![0];
        var (width, _, depth) = ObjectiveFootprint.Destroyable(DestroyableStyle.Cube4);
        await Assert.That(Footprint(mirrored.Anchor, width, depth)).IsEqualTo(CellImage(Footprint(authored.Anchor, width, depth)));
        await Assert.That(mirrored.Box).IsEqualTo(CellImage(authored.Box!.Value));
        // PGM rejects a nameless destroyable, and one name across both reads as one goal.
        await Assert.That(mirrored.Name).IsEqualTo("Blue Monument");
    }

    [Test]
    public async Task A_zone_stated_for_both_teams_is_not_doubled()
    {
        ZoneIntent Zone(string id, string team, Rectangle area) => new() { Id = id, Team = team, Area = [area] };
        var intent = new MapIntent
        {
            Symmetry = new Fold(FoldMode.Rot180),
            Teams = [new TeamDef { Id = "red", Name = "Red" }, new TeamDef { Id = "blue", Name = "Blue" }],
            Zones = [Zone("red-base", "red", new Rectangle(10, 10, 20, 20)), Zone("blue-base", "blue", new Rectangle(-20, -20, -10, -10))],
        };

        await Assert.That(SymmetryExpander.Expand(intent).Zones!.Select(zone => zone.Id))
            .IsEquivalentTo(new[] { "red-base", "blue-base" });
    }

    [Test]
    [Arguments(0.0, 0.0, 1)]
    [Arguments(0.0, 24.0, 1)]
    [Arguments(24.0, 0.0, 2)]
    public async Task A_control_point_on_the_mirror_line_stays_one(double x, double z, int points)
    {
        var intent = new MapIntent
        {
            Symmetry = new Fold(FoldMode.MirrorX),
            Teams = [new TeamDef { Id = "red", Name = "Red" }, new TeamDef { Id = "blue", Name = "Blue" }],
            ControlPoints = [new ControlPointIntent { Id = "hill", Anchor = new Pt(x, 64, z) }],
        };

        await Assert.That(SymmetryExpander.Expand(intent).ControlPoints!.Count).IsEqualTo(points);
    }

    [Test]
    public async Task An_authored_partner_is_never_overwritten()
    {
        // Author overrides win: a map whose second core was corrected by hand keeps the correction.
        var intent = Full();
        var mine = intent.Cores![0] with { Owner = "blue-team", Lava = 2, Anchor = new Pt(-1, 12, -1) };
        var expanded = SymmetryExpander.Expand(intent with { Cores = [.. intent.Cores, mine] });

        await Assert.That(expanded.Cores!.Count).IsEqualTo(2);
        await Assert.That(expanded.Cores.Single(core => core.Owner == "blue-team").Lava).IsEqualTo(2);
    }

    [Test]
    public async Task Both_objectives_reach_the_generated_document()
    {
        // The end the loss was measured at: a symmetric map with one authored core and one authored
        // destroyable exported neither, because the expander deleted them before any generator ran.
        var doc = new Dict();
        IntentGenerator.Apply(doc, Full());

        await Assert.That(((List<object?>)doc["cores"]!).Count).IsEqualTo(2);
        await Assert.That(((List<object?>)doc["destroyables"]!).Count).IsEqualTo(2);
    }

    /// <summary>An image is its authored room turned, not a copy of it: the footprint, the iron and the doors
    /// of a spawn and the footprint and entries of a wool land where the room's own image stands.</summary>
    [Test]
    public async Task An_image_carries_its_room_turned_rather_than_copied()
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.Rot180),
            Spawns =
            [
                new SpawnIntent
                {
                    Team = "red-team", X = 5, Z = 6, Height = new Height.Absolute(12), Protection = [new Rectangle(0, 0, 10, 12)],
                    House = RoomHouse.Over(new Rectangle(2, 3, 8, 9)), Iron = [IronCube.Around(1, 1)], Doors = [new StatedDoor("east"), new StatedDoor("north")],
                },
            ],
            Wools =
            [
                new WoolIntent
                {
                    Owner = "red-team", Protection = [new Rectangle(20, 0, 30, 10)], Spawn = WoolSpawnIntent.At(new Pt(25, 12, 5)),
                    House = RoomHouse.Over(new Rectangle(21, 1, 29, 9)), Doors = [StatedDoor.At(Side.East, 30, 4)],
                },
            ],
        };

        var expanded = SymmetryExpander.Expand(intent);
        var spawn = expanded.Spawns.Single(entry => entry.Team == "blue-team");
        var wool = expanded.Wools!.Single(entry => entry.Owner == "blue-team");

        await Assert.That(spawn.House?.Room).IsEqualTo(new Rectangle(-8, -9, -2, -3));
        await Assert.That(spawn.Iron.Single()).IsEqualTo(new Pt(-1, 12, -1));
        await Assert.That(spawn.Doors.Select(door => door.Edge)).IsEquivalentTo(new[] { "west", "south" });
        await Assert.That(wool.House?.Room).IsEqualTo(new Rectangle(-29, -9, -21, -1));
        await Assert.That(wool.Doors.Single()).IsEqualTo(StatedDoor.At(Side.West, -30, -4));
    }

    [Test]
    public async Task A_grounded_block_carries_its_floor_and_a_diagonal_image_turns_its_size()
    {
        var block = new DestroyableIntent
        {
            Owner = "red-team", Name = "Red Seal", Style = "block", Materials = "end stone", Seal = true,
            Height = new Height.Absolute(5), Size = new BlockSize(10, 11, 6), Anchor = new Pt(20, 5, -4),
        };
        var rotated = SymmetryExpander.Expand(Full() with { Destroyables = [block] }).Destroyables!.Single(goal => goal.Owner == "blue-team");
        var diagonal = SymmetryExpander.Expand(Full() with
        {
            Symmetry = new Fold(FoldMode.MirrorD1),
            Destroyables = [block],
        }).Destroyables!.Single(goal => goal.Owner == "blue-team");

        await Assert.That(rotated.Size).IsEqualTo(new BlockSize(10, 11, 6));
        await Assert.That(rotated.Anchor.Y).IsEqualTo(5);
        await Assert.That(rotated.Height is Height.Absolute && rotated.Seal).IsTrue();
        await Assert.That(diagonal.Size).IsEqualTo(new BlockSize(6, 11, 10));
    }
}
