using System.Globalization;
using fNbt;
using PgmStudio.Build.Recipes.Signs;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The entity of an armour stand as 1.8 keeps it, in the frame its recipe states it in.</summary>
public static class StandEntities
{
    /// <summary>The limbs a pose names, as a document spells them and as the game does.</summary>
    public static readonly IReadOnlyList<(string Stated, string Game)> Limbs =
    [
        ("head", "Head"), ("body", "Body"), ("leftArm", "LeftArm"), ("rightArm", "RightArm"), ("leftLeg", "LeftLeg"),
        ("rightLeg", "RightLeg"),
    ];

    private const int EverySlotLocked = 2039583;

    private const string TeamName = "{team}";

    /// <summary>The entity of <paramref name="stand"/>: weightless, unbreakable, its slots locked, without a base plate.</summary>
    public static NbtCompound Of(ArmourStand stand)
    {
        var (x, y, z) = (stand.At[0], stand.At[1], stand.At[2]);
        var entity = new NbtCompound
        {
            new NbtString("id", "ArmorStand"),
            new NbtList("Pos", new NbtTag[] { new NbtDouble(x), new NbtDouble(y), new NbtDouble(z) }),
            new NbtList("Motion", new NbtTag[] { new NbtDouble(0), new NbtDouble(0), new NbtDouble(0) }),
            new NbtList("Rotation", new NbtTag[] { new NbtFloat((float)Heading.FullTurn(stand.Turn)), new NbtFloat(0) }),
            new NbtByte("NoGravity", 1),
            new NbtByte("Invulnerable", 1),
            new NbtInt("DisabledSlots", EverySlotLocked),
            new NbtByte("ShowArms", 1),
            new NbtByte("NoBasePlate", 1),
            new NbtByte("Small", (byte)(stand.Small ? 1 : 0)),
            new NbtByte("Invisible", (byte)(stand.Invisible ? 1 : 0)),
            new NbtList("Equipment", new[] { stand.Hand, stand.Feet, stand.Legs, stand.Chest, stand.Head }
                .Select(item => (NbtTag)(item is null ? new NbtCompound() : BlockTiles.Stack(item)))),
        };
        if (stand.Name is { } name)
        {
            entity.Add(new NbtString("CustomName", Named(name)));
            entity.Add(new NbtByte("CustomNameVisible", 1));
        }
        if (stand.Pose is { } pose)
        {
            var posed = new NbtCompound("Pose");
            foreach (var (stated, game) in Limbs)
                if (pose.TryGetValue(stated, out var angles))
                    posed.Add(new NbtList(game, angles.Select(angle => (NbtTag)new NbtFloat((float)angle))));
            entity.Add(posed);
        }
        return entity;
    }

    private static string Named(SignLine line)
    {
        var colour = line.Color is null ? "" : line.Color == BlockTiles.Team ? TeamName : Code(line.Color);
        return $"{colour}{(line.Bold ? "\u00a7l" : "")}{(line.Italic ? "\u00a7o" : "")}{line.Text}";
    }

    private static string Code(string colour) =>
        $"\u00a7{Array.IndexOf(ChatColorWords.All, colour.Replace(' ', '_')).ToString("x", CultureInfo.InvariantCulture)}";

    /// <summary>The figure as <paramref name="frame"/> sets it down: its place and look turned, its pose kept.</summary>
    public static NbtCompound At(NbtCompound figure, Frame frame, Func<Column, int> floor)
    {
        var moved = (NbtCompound)figure.Clone();
        var position = moved.Get<NbtList>("Pos")!;
        var (x, height, z) = (position.Get<NbtDouble>(0), position.Get<NbtDouble>(1), position.Get<NbtDouble>(2));
        var under = new Column((int)Math.Floor(x.Value), (int)Math.Floor(z.Value));
        (x.Value, z.Value) = frame.ToMap(x.Value, z.Value);
        height.Value += floor(frame.ToMap(under));
        var yaw = moved.Get<NbtList>("Rotation")!.Get<NbtFloat>(0);
        yaw.Value = (float)Heading.Turned(yaw.Value, frame.Turn);
        return moved;
    }

    /// <summary>The column a figure stands in.</summary>
    public static Column ColumnOf(NbtCompound figure)
    {
        var position = figure.Get<NbtList>("Pos")!;
        return new((int)Math.Floor(position.Get<NbtDouble>(0).Value), (int)Math.Floor(position.Get<NbtDouble>(2).Value));
    }

    /// <summary>The column a figure stands in and the three courses from its feet up.</summary>
    public static (Column Column, CourseSet Courses) Standing(NbtCompound figure)
    {
        var feet = Math.Clamp((int)Math.Floor(figure.Get<NbtList>("Pos")!.Get<NbtDouble>(1).Value), 0, VoxelWorld.MaxHeight - 3);
        return (ColumnOf(figure), CourseSet.Span(feet, feet + 2));
    }

    /// <summary>The courses a visible figure fills, at its column, or null for an invisible one.</summary>
    public static (Column Column, int Feet, int Head)? Shows(NbtCompound figure)
    {
        if (figure.Get<NbtByte>("Invisible")!.Value != 0) return null;
        var feet = (int)Math.Floor(figure.Get<NbtList>("Pos")!.Get<NbtDouble>(1).Value);
        return (ColumnOf(figure), feet, figure.Get<NbtByte>("Small")!.Value == 0 ? feet + 1 : feet);
    }

    /// <summary>Whether a figure still says <see cref="BlockTiles.Team"/> for a colour.</summary>
    public static bool SaysTeam(NbtCompound figure) =>
        figure.Get<NbtString>("CustomName")?.Value.Contains(TeamName) == true || Worn(figure).Any(BlockTiles.SaysTeamDye);

    /// <summary>Colours what says <see cref="BlockTiles.Team"/> by the wool at <paramref name="damage"/>, white where it is -1.</summary>
    public static void Colour(NbtCompound figure, int damage)
    {
        var dye = damage < 0 ? "white" : WoolColors.AtDamage(damage)!;
        if (figure.Get<NbtString>("CustomName") is { } name)
            name.Value = name.Value.Replace(TeamName, damage < 0 ? "" : Code(SignRecipe.ChatColor(dye)));
        foreach (var item in Worn(figure)) BlockTiles.Dye(item, dye);
    }

    private static IEnumerable<NbtCompound> Worn(NbtCompound figure) => figure.Get<NbtList>("Equipment")?.Cast<NbtCompound>() ?? [];
}
