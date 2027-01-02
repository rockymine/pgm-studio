using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Image;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Eye;

/// <summary>One armour stand ready to be met by rays, in map blocks: its boxes and the line over its head.</summary>
internal sealed record Figure(BlockMesh Body, Vec3 Feet, double Height, NameLine? Name, (Vec3 Low, Vec3 High) Bounds);

/// <summary>The words over a figure, drawn facing the eye.</summary>
/// <param name="At">The middle of the line.</param>
/// <param name="Sprite">The words on their shade, in a square.</param>
/// <param name="Wide">The line's width in blocks.</param>
/// <param name="High">Its height in blocks.</param>
/// <param name="Share">The part of the square the words take.</param>
internal sealed record NameLine(Vec3 At, BlockSprite Sprite, double Wide, double High, (double Across, double Down) Share);

/// <summary>Armour stands as turned boxes, sized as in Mojang's Bedrock pack, x to their left, y up, z to their front.</summary>
internal static class Figures
{
    private enum Part { Head, Body, LeftArm, RightArm, LeftLeg, RightLeg, Still }

    private static readonly Dictionary<Part, (Vec3 Pivot, string Key, Vec3 Unposed)> Joints = new()
    {
        [Part.Head] = (new(0, 24, 0), "Head", default),
        [Part.Body] = (new(0, 24, 0), "Body", default),
        [Part.LeftArm] = (new(5, 22, 0), "LeftArm", new(-10, 0, -10)),
        [Part.RightArm] = (new(-5, 22, 0), "RightArm", new(-15, 0, 10)),
        [Part.LeftLeg] = (new(1.9, 12, 0), "LeftLeg", new(-1, 0, -1)),
        [Part.RightLeg] = (new(-1.9, 12, 0), "RightLeg", new(1, 0, 1)),
        [Part.Still] = (default, "", default),
    };

    private sealed record Cube(Part Part, Vec3 From, Vec3 Size, int Left, int Top, bool Mirrored = false);

    private static readonly Cube[] Wood =
    [
        new(Part.Head, new(-1, 24, -1), new(2, 7, 2), 0, 0),
        new(Part.Body, new(-6, 21, -1.5), new(12, 3, 3), 0, 26),
        new(Part.Body, new(-3, 14, -1), new(2, 7, 2), 16, 0),
        new(Part.Body, new(1, 14, -1), new(2, 7, 2), 48, 16),
        new(Part.Body, new(-4, 12, -1), new(8, 2, 2), 0, 48),
        new(Part.LeftArm, new(5, 12, -1), new(2, 12, 2), 32, 16, Mirrored: true),
        new(Part.RightArm, new(-7, 12, -1), new(2, 12, 2), 24, 0),
        new(Part.LeftLeg, new(0.9, 1, -1), new(2, 11, 2), 40, 16, Mirrored: true),
        new(Part.RightLeg, new(-2.9, 1, -1), new(2, 11, 2), 8, 0),
    ];

    private static readonly Cube Helmet = new(Part.Head, new(-4, 24, -4), new(8, 8, 8), 0, 0);
    private static readonly Cube Hat = new(Part.Head, new(-4, 24, -4), new(8, 8, 8), 32, 0);

    private static readonly Cube[] Chestplate =
    [
        new(Part.Body, new(-4, 12, -2), new(8, 12, 4), 16, 16),
        new(Part.LeftArm, new(4, 12, -2), new(4, 12, 4), 40, 16, Mirrored: true),
        new(Part.RightArm, new(-8, 12, -2), new(4, 12, 4), 40, 16),
    ];

    private static readonly Cube[] Leggings =
    [
        new(Part.Body, new(-4, 12, -2), new(8, 12, 4), 16, 16),
        new(Part.LeftLeg, new(-0.1, 0, -2), new(4, 12, 4), 0, 16, Mirrored: true),
        new(Part.RightLeg, new(-3.9, 0, -2), new(4, 12, 4), 0, 16),
    ];

    private static readonly Cube[] Boots =
    [
        new(Part.LeftLeg, new(-0.1, 0, -2), new(4, 12, 4), 0, 16, Mirrored: true),
        new(Part.RightLeg, new(-3.9, 0, -2), new(4, 12, 4), 0, 16),
    ];

    // Minecraft's held item layer: shoulder to hand, and a small figure's shift and tip of it.
    private static readonly Vec3 HandOffset = new(-1, 7, 1), SmallHandShift = new(0, 10, 0);

    private const double SmallHandTilt = 20;

    private static readonly Vec3 Middle = new(0.5, 0.5, 0.5);

    // Minecraft's usual pose of a block item, for one with no model file of its own.
    private static readonly ItemModel HeldBlockModel = new(null, new(10, -45, 170), new(0, 1.5, -2.75), new(0.375, 0.375, 0.375));

    private const double OuterArmour = 1, InnerArmour = 0.5, HatGrown = 0.5;

    private const double Sixteenth = 16.0 / 64;

    private const int LeatherBrown = 0xA06540;

    /// <summary>The picture hashes of the heads a figure wears and holds.</summary>
    public static IEnumerable<string> Heads(NbtCompound figure) =>
        Worn(figure).Select(item => TileReads.OwnerSkin(item.Get<NbtCompound>("tag")?.Get<NbtCompound>("SkullOwner"))).OfType<string>();

    private static IEnumerable<NbtCompound> Worn(NbtCompound figure) => figure.Get<NbtList>("Equipment")?.OfType<NbtCompound>() ?? [];

    /// <summary>Every armour stand among <paramref name="entities"/>.</summary>
    public static IReadOnlyList<Figure> Of(IEnumerable<NbtCompound> entities, BlockTextureSet textures, BlockSprites sprites) =>
        [.. entities.Where(entity => entity.Get<NbtString>("id")?.Value == "ArmorStand").Select(entity => One(entity, textures, sprites))];

    private static Figure One(NbtCompound entity, BlockTextureSet textures, BlockSprites sprites)
    {
        var position = entity.Get<NbtList>("Pos")!;
        var feet = new Vec3(position.Get<NbtDouble>(0).Value, position.Get<NbtDouble>(1).Value, position.Get<NbtDouble>(2).Value);
        var yaw = entity.Get<NbtList>("Rotation")?.Get<NbtFloat>(0).Value ?? 0;
        var small = entity.Get<NbtByte>("Small")?.Value is > 0;
        var equipment = Worn(entity).ToList();
        var build = new Build(entity.Get<NbtCompound>("Pose"), feet, yaw, small, textures, sprites);

        if (entity.Get<NbtByte>("Invisible")?.Value is not > 0)
            foreach (var cube in Wood) build.Box(cube, "armorstand/wood", 0);
        if (equipment.Count == 5)
        {
            build.Held(equipment[0]);
            build.Armour(equipment[1], Boots, 1, OuterArmour);
            build.Armour(equipment[2], Leggings, 2, InnerArmour);
            build.Armour(equipment[3], Chestplate, 1, OuterArmour);
            build.OnHead(equipment[4]);
        }
        return build.Figure(entity.Get<NbtString>("CustomName")?.Value);
    }

    private sealed class Build(NbtCompound? pose, Vec3 feet, double yaw, bool small, BlockTextureSet textures, BlockSprites sprites)
    {
        private readonly List<ModelQuad> _quads = [];
        private readonly Dictionary<string, BlockSprite> _sprites = [];

        public Figure Figure(string? name)
        {
            var height = small ? 0.9875 : 1.975;
            var points = _quads.SelectMany(quad => quad.Corners).Append(feet).Append(feet + new Vec3(0, height, 0)).ToList();
            var bounds = (new Vec3(points.Min(p => p.X), points.Min(p => p.Y), points.Min(p => p.Z)),
                          new Vec3(points.Max(p => p.X), points.Max(p => p.Y), points.Max(p => p.Z)));
            var body = BlockMesh.Of(_quads, quad => _sprites[quad.Texture]);
            var line = name is { Length: > 0 } ? NameText.Of(name, textures) : null;
            if (line is { } words) line = words with { At = feet + new Vec3(0, height + 0.5, 0) };
            return new Figure(body, feet, height, line, bounds);
        }

        private Vec3 Angles(Part part)
        {
            var (_, key, unposed) = Joints[part];
            return pose?.Get<NbtList>(key) is { Count: 3 } stated
                ? new Vec3(stated.Get<NbtFloat>(0).Value, stated.Get<NbtFloat>(1).Value, stated.Get<NbtFloat>(2).Value) : unposed;
        }

        private Vec3 Placed(Part part, Vec3 point)
        {
            var pivot = Joints[part].Pivot;
            var angles = Angles(part);
            var posed = part == Part.Still ? point
                : pivot + (point - pivot).Rotated('x', angles.X).Rotated('y', -angles.Y).Rotated('z', -angles.Z);
            if (small)
                posed = part == Part.Head ? new Vec3(0, 12, 0) + (posed - new Vec3(0, 24, 0)) * 0.75 : posed * 0.5;
            return InMap(posed);
        }

        private Vec3 InMap(Vec3 posed) => feet + (posed * (1.0 / 16)).Rotated('y', -yaw);

        // Minecraft's model space has x as here, y down from 24 and z to the back.
        private Vec3 InHand(Vec3 fromShoulder)
        {
            var pivot = Joints[Part.RightArm].Pivot;
            var angles = Angles(Part.RightArm);
            var point = new Vec3(pivot.X, 24 - pivot.Y, -pivot.Z)
                + (HandOffset + fromShoulder).Rotated('x', angles.X).Rotated('y', angles.Y).Rotated('z', angles.Z);
            if (small) point = SmallHandShift + (point * 0.5).Rotated('x', SmallHandTilt);
            return InMap(new Vec3(point.X, 24 - point.Y, -point.Z));
        }

        private void Add(Part part, IEnumerable<ModelQuad> pixels, string texture) => _quads.AddRange(pixels.Select(quad =>
            quad with { Corners = [.. quad.Corners.Select(corner => Placed(part, corner * 16))], Texture = texture }));

        public bool Box(Cube cube, string picture, double grown, int? tint = null)
        {
            var texture = $"{picture}/{tint}";
            if (!_sprites.ContainsKey(texture))
            {
                if (Square(picture, tint) is not { } made) return false;
                _sprites[texture] = made;
            }
            var (wide, tall, deep) = cube.Size;
            double left = cube.Left, top = cube.Top;
            var cuts = new Dictionary<string, double[]>
            {
                ["west"] = [left, top + deep, left + deep, top + deep + tall],
                ["south"] = [left + deep, top + deep, left + deep + wide, top + deep + tall],
                ["east"] = [left + deep + wide, top + deep, left + 2 * deep + wide, top + deep + tall],
                ["north"] = [left + 2 * deep + wide, top + deep, left + 2 * deep + 2 * wide, top + deep + tall],
                ["up"] = [left + deep, top, left + deep + wide, top + deep],
                ["down"] = [left + deep + wide, top, left + deep + 2 * wide, top + deep],
            };
            if (cube.Mirrored)
                (cuts["west"], cuts["east"]) = (cuts["east"], cuts["west"]);
            var faces = cuts.ToDictionary(cut => cut.Key, cut =>
            {
                var (from, upper, to, lower) = (cut.Value[0], cut.Value[1], cut.Value[2], cut.Value[3]);
                if (cube.Mirrored) (from, to) = (to, from);
                return new ModelFace(texture, [from * Sixteenth, upper * Sixteenth, to * Sixteenth, lower * Sixteenth]);
            });
            var grow = new Vec3(grown, grown, grown);
            Add(cube.Part, new ModelElement(cube.From - grow, cube.From + cube.Size + grow, faces).Quads(), texture);
            return true;
        }

        private BlockSprite? Square(string picture, int? tint)
        {
            var image = picture.StartsWith("skin/", StringComparison.Ordinal)
                ? textures.Skins.TryGetValue(picture[5..], out var skin) ? skin : textures.Pictures.GetValueOrDefault("steve")
                : textures.Pictures.GetValueOrDefault(picture);
            return image is { Width: > 0 } found ? EntitySprites.Square(found, tint, sprites) : null;
        }

        public void Armour(NbtCompound item, Cube[] cubes, int layer, double grown)
        {
            if (Name(item) is not { } name || name.LastIndexOf('_') is not (> 0 and var at)) return;
            var material = name[..at] switch { "golden" => "gold", "chainmail" => "chainmail", var other => other };
            var picture = $"armor/{material}_layer_{layer}";
            var dye = material == "leather" ? item.Get<NbtCompound>("tag")?.Get<NbtCompound>("display")?.Get<NbtInt>("color")?.Value ?? LeatherBrown : (int?)null;
            foreach (var cube in cubes)
            {
                if (!Box(cube, picture, grown, dye)) return;
                if (dye is not null) Box(cube, $"{picture}_overlay", grown + 0.01);
            }
        }

        public void OnHead(NbtCompound item)
        {
            if (Name(item) is not { } name) return;
            if (name == "skull")
            {
                var hash = TileReads.OwnerSkin(item.Get<NbtCompound>("tag")?.Get<NbtCompound>("SkullOwner"));
                var picture = $"skin/{hash}";
                Box(Helmet with { From = new(-4, 24.75, -4) }, picture, 0.75);
                Box(Hat with { From = new(-4, 24.75, -4) }, picture, 0.75 + HatGrown);
            }
            else if (name.EndsWith("_helmet", StringComparison.Ordinal)) Armour(item, [Helmet], 1, OuterArmour);
            else if (GameItems.BlockId(name) is { } id) Block(Part.Head, id, Damage(item), new Vec3(0, 28, 0), 10);
        }

        public void Held(NbtCompound item)
        {
            if (Name(item) is not { } name) return;
            var model = textures.Items.GetValueOrDefault(name);
            if (GameItems.BlockId(name) is { } id) HeldBlock(id, Damage(item), model is { InHand: true } ? model : HeldBlockModel);
            else if (model is { Texture: { } flat } && textures.Pictures.GetValueOrDefault($"items/{flat}") is { Width: > 0 } image)
                Flat(EntitySprites.Square(image, null, sprites), model);
        }

        private static Vec3 Turned(ItemModel model, Vec3 fromMiddle) => fromMiddle.Scaled(model.Scale)
            .Rotated('z', model.Rotation.Z).Rotated('x', model.Rotation.X).Rotated('y', model.Rotation.Y);

        private void HeldBlock(int id, int data, ItemModel model) =>
            Cubes(id, data, corner => InItem(model, corner - Middle));

        // Minecraft doubles every held item once before its model's steps, so the shift counts twice.
        private Vec3 InItem(ItemModel model, Vec3 fromMiddle) => InHand(model.Translation * 2 + Turned(model, fromMiddle) * 16);

        private void Block(Part part, int id, int data, Vec3 middle, double edge) =>
            Cubes(id, data, corner => Placed(part, middle + (corner - Middle) * edge));

        private void Cubes(int id, int data, Func<Vec3, Vec3> place)
        {
            if (sprites.Quads(id, data) is not { } quads) return;
            foreach (var quad in quads)
            {
                if (sprites.Get(quad.Texture, quad.Tinted ? BlockSprites.Tint(id, data, 1, 0, 0) : 0xFFFFFF) is not { } sprite) continue;
                var texture = $"block/{id}:{data}/{quad.Texture}";
                _sprites[texture] = sprite;
                _quads.Add(quad with { Corners = [.. quad.Corners.Select(place)], Texture = texture });
            }
        }

        private void Flat(BlockSprite sprite, ItemModel model)
        {
            const string texture = "item";
            _sprites[texture] = sprite;
            (double, double)[] uv = [(0, 0), (1, 0), (1, 1), (0, 1)];
            var corners = uv.Select(cut => InItem(model, new Vec3(cut.Item1 - 0.5, 0.5 - cut.Item2, 0))).ToArray();
            foreach (var (points, cut) in new[] { (corners, uv), ([corners[1], corners[0], corners[3], corners[2]], [uv[1], uv[0], uv[3], uv[2]]) })
                _quads.Add(new ModelQuad(points, cut, texture, false, false));
        }

        private static string? Name(NbtCompound item) => item.Get<NbtString>("id") is { } id ? GameItems.Bare(id.Value) : null;

        private static int Damage(NbtCompound item) => item.Get<NbtShort>("Damage")?.Value ?? 0;
    }
}
