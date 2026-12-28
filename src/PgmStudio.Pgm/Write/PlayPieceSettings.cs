using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Intent;

namespace PgmStudio.Pgm.Authoring;

/// <summary>What a setting becomes: text, a whole number, a flag or a height; none of them is the default.</summary>
public readonly record struct PieceValue(string? Text = null, int? Number = null, bool? Flag = null, Height? Height = null)
{
    /// <summary>Whether the value states nothing.</summary>
    public bool IsDefault => Text is null && Number is null && Flag is null && Height is null;
}

/// <summary>Sets one of a play piece's settings by its id, on every image of its unit where they share it.</summary>
public static class PlayPieceSettings
{
    /// <summary>Sets the setting <paramref name="key"/> of the piece <paramref name="id"/>.</summary>
    public static PieceEdit Apply(
        MapIntent intent, string id, string key, PieceValue value, bool alone = false)
    {
        PieceValue? stated = value.IsDefault ? null : value;
        if (StampSwitches.All.Contains(key)) return Switched(intent, id, key, stated, alone, intent.Symmetry ?? Fold.None);

        if (intent.Spawns.Any(spawn => spawn.Id == id))
        {
            if (key != PieceSettings.Facing) return NotOf(key, "a spawn");
            if (stated?.Number is not { } quarters) return Unreadable(key, "a number of quarter turns");
            return PlayPieceMove.Face(intent, id, quarters, alone);
        }

        if ((intent.Wools ?? []).FindIndex(wool => wool.Id == id) is var woolAt and >= 0)
        {
            if (key == PieceSettings.MarkerHeight)
            {
                if (!MarkerAt(stated, out var marker)) return Unreadable(key, HeightTakes);
                return (intent with { Wools = Unit(intent.Wools!, woolAt, wool => wool.Stamp, alone, wool => wool with { MarkerHeight = marker }) }, Findings.None);
            }
            if (key != PieceSettings.Color) return NotOf(key, "a wool");
            var color = Text(stated);
            if (color.Length > 0 && !WoolColors.IsColor(color)) return Unreadable(key, "a wool colour");
            var wools = new List<WoolIntent>(intent.Wools!) { [woolAt] = intent.Wools![woolAt] with { Color = color } };
            return (intent with { Wools = wools }, Findings.None);
        }

        if ((intent.Destroyables ?? []).FindIndex(goal => goal.Id == id) is var goalAt and >= 0)
        {
            var goals = intent.Destroyables!;
            if (key == PieceSettings.Name)
                return (intent with { Destroyables = Named(goals, goalAt, goals[goalAt] with { Name = Text(stated) }) },
                        Findings.None);
            if (key == PieceSettings.MarkerHeight)
            {
                if (!MarkerAt(stated, out var marker)) return Unreadable(key, HeightTakes);
                return (intent with { Destroyables = Unit(goals, goalAt, goal => goal.Stamp, alone, goal => goal with { MarkerHeight = marker }) }, Findings.None);
            }
            Func<DestroyableIntent, DestroyableIntent>? set = key switch
            {
                PieceSettings.Style when stated is null => goal => goal with { Style = DestroyableStyles.Slug(ObjectiveDefaults.Style) },
                PieceSettings.Style when DestroyableStyles.TryParse(Text(stated), out var style) =>
                    goal => goal with { Style = DestroyableStyles.Slug(style) },
                PieceSettings.Materials when stated is null => goal => goal with { Materials = ObjectiveDefaults.Materials },
                PieceSettings.Materials when DestroyableMaterials.All.Contains(Text(stated)) =>
                    goal => goal with { Materials = Text(stated) },
                PieceSettings.Height when Raised(stated, ObjectiveDefaults.DestroyableOver) is { } height =>
                    goal => goal with { Height = height, Box = null },
                _ => null,
            };
            if (set is null)
                return key is PieceSettings.Style or PieceSettings.Materials or PieceSettings.Height
                    ? Unreadable(key, key == PieceSettings.Height ? HeightTakes : "one the vocabulary names")
                    : NotOf(key, "a monument");
            return (intent with { Destroyables = Unit(goals, goalAt, goal => goal.Stamp, alone, set) }, Findings.None);
        }

        if ((intent.Cores ?? []).FindIndex(core => core.Id == id) is var coreAt and >= 0)
        {
            var cores = intent.Cores!;
            if (key == PieceSettings.Name)
                return (intent with { Cores = Named(cores, coreAt, cores[coreAt] with { Name = Text(stated) }) }, Findings.None);
            if (key == PieceSettings.MarkerHeight)
            {
                if (!MarkerAt(stated, out var marker)) return Unreadable(key, HeightTakes);
                return (intent with { Cores = Unit(cores, coreAt, core => core.Stamp, alone, core => core with { MarkerHeight = marker }) }, Findings.None);
            }
            Func<CoreIntent, CoreIntent>? set = key switch
            {
                PieceSettings.Lava when Ranged(stated, ObjectiveDefaults.CoreLava, ObjectiveDefaults.MinCoreLava,
                    ObjectiveDefaults.MaxCoreLava) is { } lava => core => core with { Lava = lava, Box = null },
                PieceSettings.LavaHeight when Ranged(stated, ObjectiveDefaults.CoreLavaHeight, ObjectiveDefaults.MinCoreLavaHeight,
                    ObjectiveDefaults.MaxCoreLavaHeight) is { } height => core => core with { LavaHeight = height, Box = null },
                PieceSettings.OpenTop when stated is null || stated.Value.Flag is not null =>
                    core => core with { OpenTop = stated?.Flag is true, Box = null },
                PieceSettings.Height when Raised(stated, ObjectiveDefaults.CoreOver) is { } height =>
                    core => core with { Height = height, Box = null },
                PieceSettings.Leak when Blocks(stated, ObjectiveDefaults.CoreLeak) is { } leak => core => core with { Leak = leak },
                _ => null,
            };
            if (set is null)
                return key is PieceSettings.Lava or PieceSettings.LavaHeight or PieceSettings.OpenTop
                           or PieceSettings.Height or PieceSettings.Leak
                    ? Unreadable(key, key == PieceSettings.OpenTop ? "true or false"
                        : key == PieceSettings.Height ? HeightTakes : "a number in its range")
                    : NotOf(key, "a core");
            return (intent with { Cores = Unit(cores, coreAt, core => core.Stamp, alone, set) }, Findings.None);
        }

        if ((intent.ControlPoints ?? []).FindIndex(point => point.Id == id) is var pointAt and >= 0)
        {
            var points = intent.ControlPoints!;
            if (key == PieceSettings.Name)
                return (intent with { ControlPoints = Named(points, pointAt, points[pointAt] with { Name = Text(stated) }) },
                        Findings.None);
            if (key == PieceSettings.MarkerHeight)
            {
                if (!MarkerAt(stated, out var marker)) return Unreadable(key, HeightTakes);
                return (intent with { ControlPoints = Unit(points, pointAt, point => point.Stamp, alone, point => point with { MarkerHeight = marker }) }, Findings.None);
            }
            Func<ControlPointIntent, ControlPointIntent>? set = key switch
            {
                PieceSettings.Shape when stated is null => point => point with { Shape = ControlPointShapes.Square },
                PieceSettings.Shape when ControlPointShapes.All.Contains(Text(stated)) =>
                    point => point with { Shape = Text(stated) },
                PieceSettings.Points when Ranged(stated, (int)ObjectiveDefaults.ControlPointPoints, 1, ObjectiveDefaults.MaxControlPointPoints) is { } paid =>
                    point => point with { Points = paid },
                PieceSettings.CaptureTime when stated is null => point => point with { CaptureTime = ObjectiveDefaults.ControlPointCaptureTime },
                PieceSettings.CaptureTime when Ranged(stated, 0, 1, ObjectiveDefaults.MaxCaptureSeconds) is { } seconds =>
                    point => point with { CaptureTime = $"{seconds}s" },
                PieceSettings.CaptureMode when stated is null => point => point with { CaptureMode = CaptureModes.Hold },
                PieceSettings.CaptureMode when CaptureModes.All.Contains(Text(stated)) =>
                    point => point with { CaptureMode = Text(stated) },
                _ => null,
            };
            if (set is null)
                return key switch
                {
                    PieceSettings.Shape => Unreadable(key, "'square' or 'disc'"),
                    PieceSettings.Points => Unreadable(key, $"a whole number of points from 1 to {ObjectiveDefaults.MaxControlPointPoints}"),
                    PieceSettings.CaptureTime => Unreadable(key, $"a whole number of seconds from 1 to {ObjectiveDefaults.MaxCaptureSeconds}"),
                    PieceSettings.CaptureMode => Unreadable(key, "'hold' or 'touch'"),
                    _ => NotOf(key, "a control point"),
                };
            return (intent with { ControlPoints = Unit(points, pointAt, point => point.Stamp, alone, set) }, Findings.None);
        }

        if (PlayPieces.Of(intent).Any(piece => piece.Id == id)) return NotOf(key, "this kind of piece");
        return (null, Findings.Of(new Finding(RequestRules.NoSuchSubject,
            $"the map has no play piece with the id '{id}'", Field: "id", Subjects: [id])));
    }

    private static PieceEdit Switched(
        MapIntent intent, string id, string word, PieceValue? stated, bool alone, Fold symmetry)
    {
        if (stated is { Flag: null }) return Unreadable(word, "true or false");
        var on = stated?.Flag ?? true;
        string[]? Set(string[]? off) => Switch(off, word, on);
        var kind = PlayPieces.Of(intent).FirstOrDefault(piece => piece.Id == id).Kind;
        if (kind is null)
            return (null, Findings.Of(new Finding(RequestRules.NoSuchSubject,
                $"the map has no play piece with the id '{id}'", Field: "id", Subjects: [id])));
        if (!StampSwitches.Of(kind).Contains(word)) return NotOf(word, $"a {kind}");

        switch (kind)
        {
            case PieceKinds.WoolRoom:
                var wools = intent.Wools!;
                return (intent with { Wools = Unit(wools, wools.FindIndex(wool => wool.Id == id), wool => wool.Stamp, alone,
                    wool => wool with { StampsOff = Set(wool.StampsOff) }) }, Findings.None);
            case PieceKinds.Destroyable:
                var goals = intent.Destroyables!;
                return (intent with { Destroyables = Unit(goals, goals.FindIndex(goal => goal.Id == id), goal => goal.Stamp, alone,
                    goal => goal with { StampsOff = Set(goal.StampsOff) }) }, Findings.None);
            case PieceKinds.Core:
                var cores = intent.Cores!;
                return (intent with { Cores = Unit(cores, cores.FindIndex(core => core.Id == id), core => core.Stamp, alone,
                    core => core with { StampsOff = Set(core.StampsOff) }) }, Findings.None);
            case PieceKinds.ControlPoint:
                var points = intent.ControlPoints!;
                return (intent with { ControlPoints = Unit(points, points.FindIndex(point => point.Id == id), point => point.Stamp, alone,
                    point => point with { StampsOff = Set(point.StampsOff) }) }, Findings.None);
            case PieceKinds.Wall:
                var walls = intent.Structures!.Walls;
                return (intent with { Structures = intent.Structures with { Walls = Unit(walls, walls.FindIndex(wall => wall.Id == id),
                    wall => wall.Stamp, alone, wall => wall with { StampsOff = Set(wall.StampsOff) }) } }, Findings.None);
            default:
                var build = intent.Build!;
                return (intent with { Build = build with { Areas = PlayPieceMove.AreaImages(build.Areas,
                    build.Areas.FindIndex(area => area.Id == id), symmetry, alone,
                    (area, _) => area with { StampsOff = Set(area.StampsOff) }) } }, Findings.None);
        }
    }

    /// <summary>The switched-off list <paramref name="off"/> with <paramref name="word"/> switched on or off; null
    /// where nothing is left off.</summary>
    public static string[]? Switch(string[]? off, string word, bool on)
    {
        var next = (off ?? []).Where(stamp => stamp != word).Concat(on ? [] : [word]).ToArray();
        return next.Length == 0 ? null : next;
    }

    private static List<T> Unit<T>(List<T> pieces, int at, Func<T, PieceId> stampOf, bool alone, Func<T, T> change)
    {
        var unit = stampOf(pieces[at]);
        return [.. pieces.Select((piece, index) => index == at
            || !alone && !string.IsNullOrEmpty(unit.Kind) && stampOf(piece).Identity == unit.Identity
            ? change(piece) : piece)];
    }

    private static List<T> Named<T>(List<T> pieces, int at, T named) => new(pieces) { [at] = named };

    private static string Text(PieceValue? value) => value?.Text?.Trim() ?? "";

    private static int? Blocks(PieceValue? value, int fallback) => Ranged(value, fallback, 0, ObjectiveDefaults.MaxGoalHeight);

    private static readonly string HeightTakes =
        $"a height, over 0 to {ObjectiveDefaults.MaxGoalHeight} or at 0 to {CourseSet.Height - 1}";

    private static Height? Raised(PieceValue? value, int fallback) => value is null ? new Height.Area(fallback)
        : value.Value.Height switch
        {
            Height.Area area when area.Difference >= 0 && area.Difference <= ObjectiveDefaults.MaxGoalHeight => area,
            Height.Absolute absolute when absolute.Y is >= 0 and < CourseSet.Height => absolute,
            _ => null,
        };

    private static bool MarkerAt(PieceValue? value, out Height? height)
    {
        height = value is null ? null : Raised(value, 0);
        return value is null || height is not null;
    }

    private static int? Ranged(PieceValue? value, int fallback, int min, int max) =>
        value is null ? fallback
        : value.Value.Number is { } stated && stated >= min && stated <= max ? stated
        : null;

    private static PieceEdit NotOf(string key, string what) =>
        (null, Findings.Of(new Finding(RequestRules.Unreadable,
            $"'{key}' is not a setting of {what}", Field: "key")));

    private static PieceEdit Unreadable(string key, string takes) =>
        (null, Findings.Of(new Finding(RequestRules.Unreadable,
            $"the value of '{key}' is not {takes}", Field: "value")));
}
