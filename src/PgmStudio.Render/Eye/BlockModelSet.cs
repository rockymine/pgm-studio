using System.IO.Compression;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Render.Eye;

/// <summary>One textured rectangle of a model, in block units.</summary>
/// <param name="Corners">Top left, top right, bottom right, bottom left.</param>
/// <param name="Uv">Where each corner falls on the texture, 0 to 1.</param>
/// <param name="Texture">The texture's name in the pack.</param>
/// <param name="Tinted">Whether the block's tint multiplies it.</param>
/// <param name="Shaded">Whether the side it faces darkens it.</param>
public sealed record ModelQuad(IReadOnlyList<Vec3> Corners, IReadOnlyList<(double U, double V)> Uv, string Texture,
                               bool Tinted, bool Shaded)
{
    /// <summary>The way the rectangle faces.</summary>
    public Vec3 Normal => (Corners[3] - Corners[0]).Cross(Corners[1] - Corners[0]).Normalized;
}

/// <summary>One side of an element: what it wears.</summary>
/// <param name="Uv">The texture cut in sixteenths, or null.</param>
/// <param name="Turns">Quarter turns of the texture, clockwise.</param>
public sealed record ModelFace(string Texture, double[]? Uv = null, int Turns = 0, bool Tinted = false);

/// <summary>A turn of an element about one axis through <paramref name="Origin"/>, in sixteenths.</summary>
public sealed record ModelRotation(Vec3 Origin, char Axis, double Angle, bool Rescale);

/// <summary>A box of a model in sixteenths of the cell, with the texture of each side that shows.</summary>
public sealed record ModelElement(Vec3 From, Vec3 To, IReadOnlyDictionary<string, ModelFace> Faces,
                                  ModelRotation? Rotation = null, bool Shaded = true)
{
    /// <summary>The names of the six sides.</summary>
    public static readonly string[] Sides = BlockStates.CellSides;

    /// <summary>The sides as rectangles, turned about the middle of the cell.</summary>
    /// <param name="tilt">Degrees about x, turned first.</param>
    /// <param name="turn">Degrees about the vertical.</param>
    /// <param name="locked">Whether the texture stays put.</param>
    public IEnumerable<ModelQuad> Quads(int tilt = 0, int turn = 0, bool locked = false)
    {
        foreach (var (side, face) in Faces)
        {
            var corners = Corners(side).Select(corner => Place(corner, tilt, turn)).ToArray();
            var uv = locked
                ? Projected(corners)
                : Turned(Cut(face.Uv ?? Default(side)), face.Turns);
            yield return new ModelQuad([.. corners.Select(corner => corner * (1.0 / 16))], uv, face.Texture,
                face.Tinted, Shaded);
        }
    }

    private Vec3[] Corners(string side)
    {
        var (x1, y1, z1) = From;
        var (x2, y2, z2) = To;
        return side switch
        {
            "north" => [new(x2, y2, z1), new(x1, y2, z1), new(x1, y1, z1), new(x2, y1, z1)],
            "south" => [new(x1, y2, z2), new(x2, y2, z2), new(x2, y1, z2), new(x1, y1, z2)],
            "west" => [new(x1, y2, z1), new(x1, y2, z2), new(x1, y1, z2), new(x1, y1, z1)],
            "east" => [new(x2, y2, z2), new(x2, y2, z1), new(x2, y1, z1), new(x2, y1, z2)],
            "up" => [new(x1, y2, z1), new(x2, y2, z1), new(x2, y2, z2), new(x1, y2, z2)],
            _ => [new(x1, y1, z2), new(x2, y1, z2), new(x2, y1, z1), new(x1, y1, z1)],
        };
    }

    private Vec3 Place(Vec3 point, int tilt, int turn)
    {
        if (Rotation is { } own)
            point = own.Origin + (point - own.Origin).Rotated(own.Axis, own.Angle, own.Rescale);
        var middle = new Vec3(8, 8, 8);
        return middle + (point - middle).Rotated('x', -tilt).Rotated('y', -turn);
    }

    private double[] Default(string side)
    {
        var (west, low, north) = From;
        var (east, high, south) = To;
        return side switch
        {
            "down" => [west, 16 - south, east, 16 - north],
            "up" => [west, north, east, south],
            "north" => [16 - east, 16 - high, 16 - west, 16 - low],
            "south" => [west, 16 - high, east, 16 - low],
            "west" => [north, 16 - high, south, 16 - low],
            _ => [16 - south, 16 - high, 16 - north, 16 - low],
        };
    }

    private static (double, double)[] Cut(double[] cut) =>
        [(cut[0] / 16, cut[1] / 16), (cut[2] / 16, cut[1] / 16), (cut[2] / 16, cut[3] / 16), (cut[0] / 16, cut[3] / 16)];

    private static (double, double)[] Turned((double, double)[] uv, int turns) =>
        [.. Enumerable.Range(0, 4).Select(corner => uv[(corner - turns + 4) % 4])];

    private static (double, double)[] Projected(Vec3[] corners)
    {
        var (faceX, faceY, faceZ) = (corners[3] - corners[0]).Cross(corners[1] - corners[0]);
        var (wide, tall, deep) = (Math.Abs(faceX), Math.Abs(faceY), Math.Abs(faceZ));
        return [.. corners.Select(corner =>
        {
            var (across, up, along) = corner * (1.0 / 16);
            return tall >= wide && tall >= deep ? faceY > 0 ? (across, along) : (across, 1 - along)
                : deep >= wide ? faceZ > 0 ? (across, 1 - up) : (1 - across, 1 - up)
                : faceX > 0 ? (1 - along, 1 - up) : (along, 1 - up);
        })];
    }
}

/// <summary>
/// The block models of one texture pack: which shape, sides and turned boxes each state takes, read from the
/// pack's own state and model files.
/// </summary>
public sealed class BlockModelSet
{
    /// <summary>Where a jar keeps its state files.</summary>
    public const string StateFolder = "assets/minecraft/blockstates/";

    /// <summary>Where a jar keeps its block models.</summary>
    public const string ModelFolder = "assets/minecraft/models/block/";

    private readonly Dictionary<string, string> _states;
    private readonly Dictionary<string, string> _models;
    private readonly Dictionary<string, IReadOnlyDictionary<string, Variant>> _variants = [];
    private readonly Dictionary<string, Model> _parsed = [];
    private readonly Lock _reading = new();

    private sealed record Variant(string Model, int X, int Y, bool Locked);

    private sealed record Model(Dictionary<string, string> Textures, IReadOnlyList<ModelElement>? Elements);

    private BlockModelSet(Dictionary<string, string> states, Dictionary<string, string> models) =>
        (_states, _models) = (states, models);

    /// <summary>A set of no models.</summary>
    public static BlockModelSet None => new([], []);

    /// <summary>A set read from state files and models by name, such as a test writes.</summary>
    public static BlockModelSet Of(IReadOnlyDictionary<string, string> states,
                                   IReadOnlyDictionary<string, string> models) =>
        new(new Dictionary<string, string>(states), new Dictionary<string, string>(models));

    /// <summary>The state and model files of a client jar.</summary>
    public static BlockModelSet FromJar(ZipArchive archive)
    {
        var states = new Dictionary<string, string>(StringComparer.Ordinal);
        var models = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.EndsWith(".json", StringComparison.Ordinal)) continue;
            var into = entry.FullName.StartsWith(StateFolder, StringComparison.Ordinal) ? states
                : entry.FullName.StartsWith(ModelFolder, StringComparison.Ordinal) ? models : null;
            if (into is null) continue;
            var folder = ReferenceEquals(into, states) ? StateFolder : ModelFolder;
            using var reader = new StreamReader(entry.Open());
            into[entry.FullName[folder.Length..^5]] = reader.ReadToEnd();
        }
        return new BlockModelSet(states, models);
    }

    /// <summary>The rectangles of a state, or null where the pack holds none for it.</summary>
    public IReadOnlyList<ModelQuad>? Find(GameState state)
    {
        lock (_reading)
        {
            if (!VariantsOf(state.Name).TryGetValue(state.Key, out var variant)) return null;
            var model = ModelOf(variant.Model);
            if (model?.Elements is not { } elements) return null;
            var quads = new List<ModelQuad>();
            foreach (var element in elements)
                foreach (var quad in element.Quads(variant.X, variant.Y, variant.Locked))
                    if (Texture(model.Textures, quad.Texture) is { } named)
                        quads.Add(quad with { Texture = named });
            return quads;
        }
    }

    private IReadOnlyDictionary<string, Variant> VariantsOf(string name)
    {
        if (_variants.TryGetValue(name, out var known)) return known;
        var read = new Dictionary<string, Variant>(StringComparer.Ordinal);
        if (_states.TryGetValue(name, out var json))
        {
            using var document = JsonDocument.Parse(json);
            foreach (var entry in document.RootElement.GetProperty("variants").EnumerateObject())
            {
                var value = entry.Value.ValueKind == JsonValueKind.Array ? entry.Value[0] : entry.Value;
                var key = entry.Name == "normal" ? "normal" : GameState.KeyOf(entry.Name.Split(',')
                    .Select(part => part.Split('=', 2))
                    .ToDictionary(part => part[0], part => part.Length > 1 ? part[1] : ""));
                read[key] = new Variant(value.GetProperty("model").GetString()!,
                    value.TryGetProperty("x", out var x) ? x.GetInt32() : 0,
                    value.TryGetProperty("y", out var y) ? y.GetInt32() : 0,
                    value.TryGetProperty("uvlock", out var locked) && locked.GetBoolean());
            }
        }
        return _variants[name] = read;
    }

    private Model? ModelOf(string name)
    {
        if (_parsed.TryGetValue(name, out var known)) return known;
        if (!_models.TryGetValue(name, out var json)) return null;
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var parent = root.TryGetProperty("parent", out var named) && named.GetString() is { } path
            ? ModelOf(path.StartsWith("block/", StringComparison.Ordinal) ? path[6..] : path)
            : null;
        var textures = parent is null ? [] : new Dictionary<string, string>(parent.Textures);
        if (root.TryGetProperty("textures", out var stated))
            foreach (var texture in stated.EnumerateObject()) textures[texture.Name] = texture.Value.GetString()!;

        var elements = root.TryGetProperty("elements", out var boxes)
            ? boxes.EnumerateArray().Select(ElementOf).ToList()
            : parent?.Elements;
        return _parsed[name] = new Model(textures, elements);
    }

    private static ModelElement ElementOf(JsonElement box)
    {
        var faces = new Dictionary<string, ModelFace>(StringComparer.Ordinal);
        foreach (var face in box.GetProperty("faces").EnumerateObject())
            faces[face.Name] = new ModelFace(face.Value.GetProperty("texture").GetString()!,
                face.Value.TryGetProperty("uv", out var uv) ? [.. uv.EnumerateArray().Select(part => part.GetDouble())] : null,
                face.Value.TryGetProperty("rotation", out var turned) ? turned.GetInt32() / 90 : 0,
                face.Value.TryGetProperty("tintindex", out _));

        ModelRotation? rotation = null;
        if (box.TryGetProperty("rotation", out var about))
            rotation = new ModelRotation(PointOf(about.GetProperty("origin")), about.GetProperty("axis").GetString()![0],
                about.GetProperty("angle").GetDouble(),
                about.TryGetProperty("rescale", out var rescale) && rescale.GetBoolean());

        return new ModelElement(PointOf(box.GetProperty("from")), PointOf(box.GetProperty("to")), faces, rotation,
            !box.TryGetProperty("shade", out var shade) || shade.GetBoolean());
    }

    private static Vec3 PointOf(JsonElement point) =>
        new(point[0].GetDouble(), point[1].GetDouble(), point[2].GetDouble());

    private static string? Texture(Dictionary<string, string> textures, string stated)
    {
        for (var hops = 0; stated.StartsWith('#') && hops < 8; hops++)
        {
            if (!textures.TryGetValue(stated[1..], out var next)) return null;
            stated = next;
        }
        if (stated.StartsWith('#')) return null;
        return stated.StartsWith("blocks/", StringComparison.Ordinal) ? stated[7..] : stated;
    }
}
