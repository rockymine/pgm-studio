using System.Text.Json;
using PgmStudio.Build.Paint;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Reads the materials a house style states as paint rules on the parts of the house.</summary>
public static class HousePaint
{
    private sealed record Coat(IReadOnlyList<string> Parts, int? From, int? To, string? Only, TerrainMaterial Material);

    /// <summary>The rules that lay the materials of <paramref name="style"/> on its house of oak, in order.</summary>
    public static IReadOnlyList<PaintRuleJson> Of(HouseStyle style)
    {
        List<Coat> coats = [.. Ground(style), .. Storeys(style), .. Roof(style), .. Fittings(style)];
        return [.. Joined(coats.Where(coat => coat.Material is not SolidMaterial { Id: Blocks.Air })).Index().Select(entry => Rule(entry.Item, entry.Index + 1))];
    }

    private static IEnumerable<Coat> Ground(HouseStyle style)
    {
        var (foundation, plate) = (style.Foundation, style.Foundation.Plate);
        for (var step = foundation.Depth - 1; step >= 0; step--) yield return On(StampParts.Foundation, -step, Course(plate, step));
        if (foundation.Footing is { } footing) yield return new Coat([StampParts.Footing], null, null, null, footing);
        foreach (var zone in Floor(foundation.Surface, foundation.Deck, 0)) yield return zone;
    }

    private static IEnumerable<Coat> Floor(FloorSurface surface, TerrainMaterial deck, int course)
    {
        yield return On(StampParts.Floor, course, surface.Field ?? deck);
        if (surface.Border is { } border) yield return On(StampParts.Border, course, border);
        if (surface.Inlay is { } inlay) yield return On(StampParts.Inlay, course, inlay);
    }

    private static IEnumerable<Coat> Storeys(HouseStyle style)
    {
        var storeys = style.ResolvedStoreys;
        foreach (var (level, storey) in storeys.Index())
        {
            var (floor, courses) = (style.StoreyFloors[level], storey.Courses(level == storeys.Count - 1));
            if (level > 0)
                foreach (var zone in Floor(storey.Surface ?? FloorSurface.Plain, storey.Deck!, floor)) yield return zone;
            for (var course = 1; course <= courses; course++)
                yield return storey.IsHead(course) ? On(StampParts.Head, floor + course, storey.Head!)
                    : On(StampParts.Wall, floor + course, Course(storey.Wall!, course - 1));
            if (storey.Post is { } post) yield return new Coat([StampParts.Post], floor + 1, floor + courses, null, post);
            if (storey.Bays is { } bays && (bays.Post ?? storey.Post) is { } bay) yield return new Coat([StampParts.Bay], floor + 1, floor + courses, null, bay);
            if (storey.Windows is { Form: not WindowForm.None } windows)
                yield return new Coat([StampParts.Window], floor + 1, floor + courses, null, Whole(windows.Block, windows.Data));
        }
    }

    private static IEnumerable<Coat> Roof(HouseStyle style)
    {
        var (roof, porch, top) = (style.Roof, style.Porch, style.ResolvedStoreys[^1].Wall!);
        string[] slopes = porch is null ? [StampParts.Roof] : [StampParts.Roof, StampParts.Canopy];
        string[] edges = porch is null ? [StampParts.Verge] : [StampParts.Verge, StampParts.CanopyVerge];
        yield return new Coat(slopes, null, null, null, roof.Body);
        if (roof.InStairs) yield return new Coat([.. slopes, .. edges], null, null, BlockGroups.Stairs, Whole(roof.Stair, 0));
        if (roof.InHalves) yield return new Coat([.. slopes, .. edges], null, null, BlockGroups.Slabs, Whole(roof.Slab, roof.SlabData));
        yield return new Coat(porch?.Canopy is null ? edges : [StampParts.Verge], null, null, null, roof.Verge);
        if (porch?.Canopy is { } canopy) yield return new Coat([StampParts.Canopy, StampParts.CanopyVerge], null, null, null, canopy);
        yield return new Coat([StampParts.Gable], null, null, null, roof.Gable ?? Course(top, top.Extent - 1));
        if (roof.GableWindows is { Form: not WindowForm.None } windows)
            yield return new Coat([StampParts.GableWindow], null, null, null, Whole(windows.Block, windows.Data));
    }

    private static IEnumerable<Coat> Fittings(HouseStyle style)
    {
        var (ground, head) = (style.ResolvedStoreys[0], style.Doorway.Head);
        if (style.Porch is { } porch)
        {
            yield return new Coat([StampParts.PorchPost], null, null, null, ground.Post ?? Course(ground.Wall!, ground.Wall!.Extent - 1));
            if (porch.RailBlock > 0) yield return new Coat([StampParts.Rail], null, null, null, new SolidMaterial(porch.RailBlock));
        }
        if (style.Beams.Any) yield return new Coat([StampParts.Beam], null, null, null, new SolidMaterial(style.Beams.Block, style.Beams.Data & 3));
        if (DoorMaterials.Of(style.Doorway.Door) is { Opens: true } door)
            yield return new Coat([StampParts.Door], null, null, null, new SolidMaterial(Blocks.IdOf(door.Block)));
        if (head.Form == DoorHeadForm.None) yield break;
        yield return new Coat([StampParts.Door], null, null, BlockGroups.Stairs, Whole(head.Block, 0));
        yield return new Coat([StampParts.Door], null, null, Blocks.Is(head.FillBlock, head.FillData, BlockTag.Slab) ? BlockGroups.Slabs : BlockGroups.Planks, Whole(head.FillBlock, head.FillData));
    }

    private static Coat On(string part, int course, TerrainMaterial material) => new([part], course, course, null, material);

    private static TerrainMaterial Course(RoomPart part, int step)
    {
        var (material, into) = part.At(step);
        while (material is BandedMaterial { Axis: BandAxis.Depth, Stack: { } stack } layers)
            material = stack.At(into).Material ?? layers.Beyond ?? new SolidMaterial(Blocks.Air);
        return material;
    }

    private static SolidMaterial Whole(int id, int data) => Blocks.WholeOf(id, data) is var (whole, kind) ? new(whole, kind) : new(id, data);

    private static List<Coat> Joined(IEnumerable<Coat> coats)
    {
        var joined = new List<Coat>();
        foreach (var coat in coats)
        {
            var under = joined.FindLastIndex(before => before.Only == coat.Only && before.Parts.SequenceEqual(coat.Parts));
            if (under >= 0 && joined[under] is { To: { } to } before && to + 1 == coat.From && before.Material.Equals(coat.Material)) joined[under] = before with { To = coat.To };
            else joined.Add(coat);
        }
        return joined;
    }

    private static PaintRuleJson Rule(Coat coat, int number)
    {
        List<MaskJson> masks = [new() { Kind = MaskKinds.Blocks, Parts = [.. coat.Parts] }];
        if (coat.From is not null) masks.Add(new MaskJson { Kind = MaskKinds.Height, From = coat.From, To = coat.To });
        if (coat.Only is { } group) masks.Add(new MaskJson { Kind = MaskKinds.Blocks, Groups = [group] });
        return new PaintRuleJson
        {
            Id = $"{coat.Parts[0]} {number}", Masks = masks, Material = JsonSerializer.SerializeToElement(coat.Material, TerrainThemeJson.Options),
        };
    }
}
