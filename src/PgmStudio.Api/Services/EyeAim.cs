using System.Globalization;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Build.Render;
using PgmStudio.Render.Eye;

namespace PgmStudio.Api.Services;

/// <summary>Where <c>render/eye</c>'s words place an eye, for a picture and for a pick in it.</summary>
internal sealed record EyeAim(
    Column? Look, Column? From, (double X, double Y, double Z)? Eye,
    double? Y, double? Yaw, double? Pitch, double Fov, int Width, int Height, bool Flat,
    BlockCuboid? Box = null, BlockPlace? Block = null, bool Cut = false)
{
    private const double BoxFov = 50, StandingFov = 70;

    /// <summary>The query words, read through <paramref name="word"/>. Throws <see cref="ArgumentException"/>
    /// naming the word that is wrong.</summary>
    public static EyeAim Read(Func<string, string?> word)
    {
        BlockCuboid? box = BlockCuboid.TryParse(word("look"), out var framed) ? framed : null;
        var block = word("look")?.Split(',').Length == 3 ? Triple(word, "look") : null;
        var look = box is null && block is null ? Pair(word, "look") : null;
        var from = Pair(word, "from");
        if ((box is not null || block is not null) && (from is not null || word("eye") is { Length: > 0 }))
            throw new ArgumentException("the request states a box or a block as `look` together with `from` or `eye`");
        var eye = Triple(word, "eye");
        if (eye is not null && (look is not null || from is not null))
            throw new ArgumentException("the request states `eye` together with `look` or `from`");
        if (look is null && from is null && eye is null && box is null && block is null)
            throw new ArgumentException("the request states no `look`, `from` or `eye`");
        var cut = word("cut") is "1" or "true";
        if (cut && box is null && block is null)
            throw new ArgumentException("the request states `cut` without a box or a block as `look`");
        return new EyeAim(look, from, eye, Number(word, "y"), Number(word, "yaw") is { } yaw ? Heading.Wrap(yaw) : null, Number(word, "pitch"),
            Math.Clamp(Number(word, "fov") ?? (box is null && block is null ? StandingFov : BoxFov), 30, 110),
            Math.Clamp(Whole(word, "width") ?? 960, 160, 1920),
            Math.Clamp(Whole(word, "height") ?? 540, 90, 1080),
            word("flat") is "1" or "true", box,
            block is { } at ? (Column.AxisHolding(at.X), Column.AxisHolding(at.Y), Column.AxisHolding(at.Z)) : null,
            cut);
    }

    /// <summary>What names this picture among the ones drawn of one world.</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture,
        $"{Look}|{From}|{Eye}|{Y}|{Yaw}|{Pitch}|{Fov}|{Width}|{Height}|{Flat}|{Box}|{Block}|{Cut}");

    /// <summary>The box nothing outside of is drawn in, when the aim cuts to it.</summary>
    public BlockCuboid? Only => Cut ? Box : null;

    /// <summary>Why this aim can find no camera, for the 422 that says so.</summary>
    public string Empty => (Look, From) switch
    {
        ({ } seen, null) => $"no place within reach of ({seen.X}, {seen.Z}) sees it with nothing in the way",
        (null, { } stand) => $"column ({stand.X}, {stand.Z}) has no ground to stand on",
        _ => "the aim places no camera",
    };

    /// <summary>This aim with the piece that laid its block as the box; throws where no piece laid it.</summary>
    public EyeAim On(BuiltWorld built)
    {
        if (Block is not { } at) return this;
        var record = built.Provenance;
        return record.BlockAt(at.X, at.Y, at.Z) is { } laid && record.BoxOf(record.WholePieceOf(laid.Piece)) is { } whole
            ? this with { Box = whole }
            : throw new ArgumentException($"`look` names the block {at.X},{at.Y},{at.Z}, which no piece laid");
    }

    /// <summary>The camera this aim makes of <paramref name="scene"/>, and a line saying how it was aimed; null
    /// where no camera can be placed.</summary>
    public (EyeCamera Camera, string Aim)? Resolve(EyeScene scene)
    {
        if (Box is { } box)
            return (scene.Around(box, Yaw, Pitch, Fov, Width, Height),
                    $"framing the box {box.MinX},{box.MinY},{box.MinZ},{box.MaxX},{box.MaxY},{box.MaxZ}");
        if (Eye is { } exact)
            return (new EyeCamera(exact.X, exact.Y, exact.Z, Yaw ?? 0, Pitch ?? 10, Fov),
                    string.Create(CultureInfo.InvariantCulture, $"standing at {exact.X:0.##},{exact.Y:0.##},{exact.Z:0.##}"));
        if (Look is { } seen && From is { } stand)
            return (scene.Facing(stand.X, stand.Z, seen.X, seen.Z, Fov, Y, Pitch),
                    $"standing at {stand.X},{stand.Z} and facing {seen.X},{seen.Z}");
        if (Look is { } target)
            return scene.Frame(target.X, target.Z, fov: Fov) is { } framed
                ? (framed, $"placed to see {target.X},{target.Z}")
                : null;
        var column = From!.Value;
        if ((Y ?? scene.EyeAt(column.X, column.Z)) is not { } height) return null;
        var at = column.At(height);
        return (new EyeCamera(at.X, at.Y, at.Z, Yaw ?? 0, Pitch ?? 10, Fov), $"standing at {column.X},{column.Z}");
    }

    /// <summary>The query words that draw <paramref name="camera"/> again exactly, at this aim's size.</summary>
    public string Exact(EyeCamera camera) => string.Create(CultureInfo.InvariantCulture,
        $"eye={camera.X:0.####},{camera.Y:0.####},{camera.Z:0.####}&yaw={camera.Yaw:0.####}&pitch={camera.Pitch:0.####}"
        + $"&fov={camera.Fov:0.##}&width={Width}&height={Height}");

    private static Column? Pair(Func<string, string?> word, string name)
    {
        if (word(name) is not { Length: > 0 } asked) return null;
        var parts = asked.Split(',');
        if (parts.Length == 2
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var z))
            return ((int)Math.Floor(x), (int)Math.Floor(z));
        throw new ArgumentException($"`{name}` '{asked}' is not two numbers");
    }

    private static (double X, double Y, double Z)? Triple(Func<string, string?> word, string name)
    {
        if (word(name) is not { Length: > 0 } asked) return null;
        var parts = asked.Split(',');
        if (parts.Length == 3
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var z)
            && double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z))
            return (x, y, z);
        throw new ArgumentException($"`{name}` '{asked}' is not three numbers");
    }

    private static double? Number(Func<string, string?> word, string name) =>
        word(name) is { Length: > 0 } asked
            ? double.TryParse(asked, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
                ? value
                : throw new ArgumentException($"`{name}` '{asked}' is not a number")
            : null;

    private static int? Whole(Func<string, string?> word, string name) =>
        word(name) is { Length: > 0 } asked
            ? int.TryParse(asked, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw new ArgumentException($"`{name}` '{asked}' is not a whole number")
            : null;
}
