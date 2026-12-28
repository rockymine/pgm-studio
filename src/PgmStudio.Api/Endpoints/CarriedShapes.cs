using PgmStudio.Build.Place;
using System.Reflection;
using System.Text.Json.Serialization;
using Namotion.Reflection;
using NJsonSchema;
using NJsonSchema.Generation;
using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Contracts;
using PgmStudio.Geom;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Export.Authors;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;

namespace PgmStudio.Api.Endpoints;

/// <summary>Publishes a field as what its JSON holds, where its declared type says something else.</summary>
internal sealed class CarriedShapes : ISchemaProcessor
{
    internal static readonly IReadOnlyList<Carried> All =
    [
        .. CarriedFields.OfLayout,

        new(typeof(RoomHouse), nameof(RoomHouse.Style), CarriedForm.Whole, [typeof(HouseStyle)], Null: true),
        new(typeof(PieceHouseRequest), nameof(PieceHouseRequest.House), CarriedForm.Whole, [typeof(RoomHouse)]),
        new(typeof(RoomHouse), nameof(RoomHouse.Paint), CarriedForm.Items, [typeof(PaintRuleJson)], Null: true),
        new(typeof(HouseStyleSaveRequest), nameof(HouseStyleSaveRequest.Style), CarriedForm.Whole, [typeof(HouseStyle)]),
        new(typeof(PaintSaveRequest), nameof(PaintSaveRequest.Paint), CarriedForm.Items, [typeof(PaintRuleJson)]),
        new(typeof(HousePreviewRequest), nameof(HousePreviewRequest.Style), CarriedForm.Whole, [typeof(HouseStyle)], Null: true),
        new(typeof(HousePreviewRequest), nameof(HousePreviewRequest.Paint), CarriedForm.Items, [typeof(PaintRuleJson)], Null: true),

        new(typeof(RuleDto), nameof(RuleDto.Statement), CarriedForm.Items, [typeof(PlacementRuleJson)], Null: true),
        new(typeof(PlacementRefusalDto), nameof(PlacementRefusalDto.Lines), CarriedForm.Items, [typeof(PlacementRuleJson)]),

        // The documents an answer carries whole, whose types Contracts cannot name.
        new(typeof(MapSourceDto), nameof(MapSourceDto.Layout), CarriedForm.Whole, [typeof(SketchLayout)]),
        new(typeof(MapSourceDto), nameof(MapSourceDto.Intent), CarriedForm.Whole, [typeof(MapIntent)]),
        new(typeof(MapChangeDocumentsDto), nameof(MapChangeDocumentsDto.Refinement), CarriedForm.Whole, [typeof(Refinement)]),
        new(typeof(MapChangeDocumentsDto), nameof(MapChangeDocumentsDto.Layout), CarriedForm.Whole, [typeof(SketchLayout)]),
        new(typeof(MapChangeDocumentsDto), nameof(MapChangeDocumentsDto.Intent), CarriedForm.Whole, [typeof(MapIntent)]),

        // What a refinement states, each as the type it lands in the layout or the intent as — or a name for one.
        new(typeof(Refinement), nameof(Refinement.Materials), CarriedForm.Values, [typeof(TerrainMaterial), typeof(StatedName)]),
        new(typeof(Refinement), nameof(Refinement.Themes), CarriedForm.Values, [typeof(TerrainTheme), typeof(StatedName)]),
        new(typeof(Refinement), nameof(Refinement.Biome), CarriedForm.Whole, [typeof(BiomeField), typeof(StatedName)]),
        new(typeof(Refinement), nameof(Refinement.Dressing), CarriedForm.Whole, [typeof(DressingDoc)]),
        new(typeof(Refinement), nameof(Refinement.Loadouts), CarriedForm.Values,
            [typeof(List<ChestItem>), typeof(StatedName)]),
        new(typeof(Refinement), nameof(Refinement.AddShapes), CarriedForm.Items,
            [typeof(SketchShape), typeof(ShapeJoin)], CarriedJoin.AllOf),
        new(typeof(Refinement), nameof(Refinement.ShapePropsById), CarriedForm.Values, [typeof(SketchShape)]),
        new(typeof(Refinement), nameof(Refinement.ShapePropsByHeight), CarriedForm.Values, [typeof(SketchShape)]),
        new(typeof(Refinement), nameof(Refinement.Authors), CarriedForm.Items, [typeof(string), typeof(MapAuthorDto)]),
        new(typeof(StatedName), nameof(StatedName.Library), CarriedForm.Whole, [typeof(string), typeof(long)]),

        // What a converter reads in more than one shape: a person by name or by record.
        new(typeof(MetaIntent), nameof(MetaIntent.Authors), CarriedForm.Items, [typeof(string), typeof(AuthorIntent)]),
        new(typeof(MetaIntent), nameof(MetaIntent.Contributors), CarriedForm.Items, [typeof(string), typeof(AuthorIntent)]),

        new(typeof(MapMetadataRequest), nameof(MapMetadataRequest.Authors), CarriedForm.Items, [typeof(string), typeof(MapAuthorDto)], Null: true),
        new(typeof(HouseProp), nameof(HouseProp.StyleKey), CarriedForm.Whole, [typeof(string), typeof(HouseStyle)]),
        new(typeof(HouseProp), nameof(HouseProp.PaintKey), CarriedForm.Whole, [typeof(string), typeof(List<PaintRuleJson>)], Null: true),
        new(typeof(HouseProp), nameof(HouseProp.Wings), CarriedForm.Items, [typeof(AuthoredWing), typeof(List<double[]>)]),
        new(typeof(TreeProp), nameof(TreeProp.Height), CarriedForm.Whole, [typeof(PgmStudio.World.Height), typeof(double)], Null: true),

        // A region's numbers: each a number, or the infinity map.xml spells as a word.
        new(typeof(RegionExtentDto), nameof(RegionExtentDto.MinX), CarriedForm.Whole, [typeof(double), typeof(string)]),
        new(typeof(RegionExtentDto), nameof(RegionExtentDto.MinZ), CarriedForm.Whole, [typeof(double), typeof(string)]),
        new(typeof(RegionExtentDto), nameof(RegionExtentDto.MaxX), CarriedForm.Whole, [typeof(double), typeof(string)]),
        new(typeof(RegionExtentDto), nameof(RegionExtentDto.MaxZ), CarriedForm.Whole, [typeof(double), typeof(string)]),
        new(typeof(RegionNodeDto), nameof(RegionNodeDto.Coords), CarriedForm.Values, [typeof(double), typeof(string)]),
    ];

    private static readonly Dictionary<Type, IReadOnlyList<string>> AlsoRead = new()
    {
        [typeof(VoronoiBands)] = TerrainThemeJson.FieldsBeforeBands,
        [typeof(PlacedProp)] = DressingJson.FieldsOfOnePlacement,
        [typeof(TreeProp)] = DressingJson.InlineRecipe(PieceKinds.Tree),
        [typeof(BoulderProp)] = [.. DressingJson.InlineRecipe(PieceKinds.Boulder), .. DressingJson.FieldsBeforeRock],
        [typeof(HouseProp)] = DressingJson.FieldsBeforeWings,
        [typeof(RecipeProp)] = DressingJson.InlineRecipe(StatedRecipes.Kind),
    };

    /// <summary>The types a converter writes as something other than their members, and what it writes.</summary>
    private static readonly Dictionary<Type, Func<JsonSchema>> Written = new()
    {
        [typeof(ColumnRect)] = () => new JsonSchema
        {
            Type = JsonObjectType.Array,
            Item = new JsonSchema { Type = JsonObjectType.Integer },
            MinItems = 4,
            MaxItems = 4,
            Description = "A rectangle of cells as `[x, z, w, h]`: its min-corner cell, then how many cells it spans "
                          + "along x and along z.",
        },
        [typeof(BedDip)] = () => new JsonSchema
        {
            Type = JsonObjectType.Array,
            Item = new JsonSchema { Type = JsonObjectType.Number },
            MinItems = 2,
            MaxItems = 2,
            Description = "A lean as `[east, south]`: blocks of lift per block east and per block south.",
        },
        [typeof(Height)] = () =>
        {
            var height = new JsonSchema
            {
                Type = JsonObjectType.Object,
                MinProperties = 1,
                MaxProperties = 1,
                AllowAdditionalProperties = false,
                Description = "How high a piece stands: `{\"over\": n}` blocks over the ground, `{\"each\": n}` over the ground of each of its columns, or `{\"at\": y}` at an absolute course. A goal takes `over` or `at`.",
            };
            height.Properties[HeightJson.Over] = new JsonSchemaProperty { Type = JsonObjectType.Integer, Description = "Blocks over the ground." };
            height.Properties[HeightJson.Each] = new JsonSchemaProperty { Type = JsonObjectType.Integer, Description = "Blocks over the ground of each column." };
            height.Properties[HeightJson.At] = new JsonSchemaProperty { Type = JsonObjectType.Integer, Description = "An absolute course." };
            return height;
        },
    };

    public void Process(SchemaProcessorContext context)
    {
        // The processors also see every schema that only points at a type already generated; the fields are
        // on the one it points at.
        if (context.Schema.HasReference) return;
        if (context.ContextualType.Type == typeof(PieceId))
            foreach (var name in (string[])["kind", "unit"])
                if (context.Schema.Properties.TryGetValue(name, out var unset)) unset.IsNullableRaw = true;
        if (AlsoRead.TryGetValue(context.ContextualType.Type, out var older))
            (context.Schema.ExtensionData ??= new Dictionary<string, object?>())[BodyForm.AlsoReadKey] = older;
        if (Written.TryGetValue(context.ContextualType.Type, out var written))
        {
            var shape = written();
            context.Schema.Properties.Clear();
            context.Schema.RequiredProperties.Clear();
            context.Schema.Type = shape.Type;
            context.Schema.Item = shape.Item;
            context.Schema.MinItems = shape.MinItems;
            context.Schema.MaxItems = shape.MaxItems;
            context.Schema.MinProperties = shape.MinProperties;
            context.Schema.MaxProperties = shape.MaxProperties;
            context.Schema.AllowAdditionalProperties = shape.AllowAdditionalProperties;
            foreach (var (name, field) in shape.Properties) context.Schema.Properties[name] = field;
            context.Schema.Description = shape.Description;
            return;
        }
        foreach (var carried in All)
        {
            if (carried.Declaring != context.ContextualType.Type) continue;
            var property = carried.Declaring.GetProperty(carried.Property)
                           ?? throw new InvalidOperationException(
                               $"{carried.Declaring.Name} declares no {carried.Property}");
            if (!context.Schema.ActualProperties.TryGetValue(SchemaFields.OnTheWire(property), out var field))
                throw new InvalidOperationException(
                    $"{carried.Declaring.Name}.{carried.Property} is not in the published schema");

            var held = Held(carried, context);
            switch (carried.Form)
            {
                case CarriedForm.Values:
                    field.Type = JsonObjectType.Object;
                    field.AdditionalPropertiesSchema = held;
                    break;
                case CarriedForm.Items:
                    field.Type = JsonObjectType.Array;
                    field.Item = held;
                    break;
                default:
                    field.Type = JsonObjectType.None;
                    field.Item = null;
                    field.OneOf.Clear();
                    field.OneOf.Add(held);
                    if (carried.Null) field.IsNullableRaw = true;
                    break;
            }
        }
    }

    /// <summary>One value of the field: its one type, or its types combined.</summary>
    private static JsonSchema Held(Carried carried, SchemaProcessorContext context)
    {
        var shapes = carried.Shapes
            .Select(shape => context.Generator.GenerateWithReferenceAndNullability<JsonSchema>(
                shape.ToContextualType(), isNullable: false, context.Resolver))
            .ToList();
        if (shapes.Count == 1) return shapes[0];

        var combined = new JsonSchema();
        foreach (var shape in shapes)
            (carried.Join == CarriedJoin.AllOf ? combined.AllOf : combined.AnyOf).Add(shape);
        return combined;
    }
}

/// <summary>What the published schema calls a field.</summary>
internal static class SchemaFields
{
    /// <summary>The name the field crosses under, which is the key the schema holds it by: what the property
    /// states, or the serializer's camelCase.</summary>
    public static string OnTheWire(PropertyInfo property) =>
        property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name
        ?? (property.Name.Length == 0
            ? property.Name
            : char.ToLowerInvariant(property.Name[0]) + property.Name[1..]);
}
