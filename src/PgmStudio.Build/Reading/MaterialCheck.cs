using System.Text.Json;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Lay;

namespace PgmStudio.Build.Reading;

/// <summary>Checks the house styles a layout binds or places and the terrain themes it registers.</summary>
public static class MaterialCheck
{
    public static Findings Check(string layoutJson, LayoutReading reading = LayoutReading.Ground)
    {
        // A layout the room-style shape does not parse against is not this gate's business — the blob is
        // authoring-source JSON of arbitrary shape, and only a well-formed roomStyles snapshot is checked, the
        // same leniency RoomStyleScope already gives export.
        RoomShells styles;
        try { styles = RoomStyleScope.StylesOf(layoutJson); }
        catch (JsonException) { return Findings.None; }

        var findings = new List<Finding>();
        findings.AddRange(UnreadableRooms(layoutJson));
        if (styles.Wool is { } wool)
            findings.AddRange(HouseStyleValidation.Check(wool).Under("roomStyles.wool"));
        if (styles.Spawn is { } spawn)
            findings.AddRange(HouseStyleValidation.Check(spawn).Under("roomStyles.spawn"));
        findings.AddRange(Buildings(layoutJson));
        findings.AddRange(Loadouts(layoutJson));
        // And what neither can answer about itself: a shell too tall to stand under the map's build ceiling,
        // which is a fact about the pair of numbers rather than about the style's own materials.
        findings.AddRange(RoomStyleScope.Check(styles.Wool, "roomStyles.wool"));
        findings.AddRange(RoomStyleScope.Check(styles.Spawn, "roomStyles.spawn"));
        findings.AddRange(Themes(layoutJson));
        if (Unreadable(SketchLayout.Parse(layoutJson)?.Biome, "biome", json => TerrainThemeJson.DeserializeBiome(json)) is { } biome)
            findings.Add(biome);
        findings.AddRange(Materials(layoutJson));
        if (reading == LayoutReading.Ground) findings.AddRange(TerrainThemeScope.Check(layoutJson));
        return findings;
    }

    /// <summary>A bound room style holding a part the record cannot — a null where it has none, or a part
    /// written without its courses — refused by its path (<c>RQ1</c>), because the export's reader falls back to the bedrock box on a snapshot it
    /// cannot read and would stamp a building the author did not describe.</summary>
    private static Findings UnreadableRooms(string layoutJson)
    {
        var bound = SketchLayout.Parse(layoutJson)?.RoomStyles;
        var findings = new List<Finding>();
        foreach (var (kind, snapshot) in new[] { ("wool", bound?.Wool), ("spawn", bound?.Spawn) })
        {
            if (snapshot is not { ValueKind: JsonValueKind.Object } style) continue;
            var node = System.Text.Json.Nodes.JsonNode.Parse(style.GetRawText());
            HouseStyleJson.Upgrade(node);
            if (HouseStyleJson.Unreadable(node, $"roomStyles.{kind}") is { } unreadable)
                findings.Add(new Finding(RequestRules.Unreadable, $"`{unreadable.Field}` {unreadable.Detail}",
                    Field: unreadable.Field, Suggestions: HouseStyleJson.NoneEdit(DocumentNames.Layout, unreadable) is { } none ? [none] : null));
        }
        return findings;
    }

    private static Findings Themes(string layoutJson)
    {
        var findings = new List<Finding>();
        foreach (var (id, stated) in SketchLayout.Parse(layoutJson)?.Themes ?? [])
            if (Unreadable(stated, $"themes.{id}", json => TerrainThemeJson.Deserialize(json)) is { } fault) findings.Add(fault);
        foreach (var (id, theme) in TerrainThemeScope.ThemesOf(layoutJson))
            findings.AddRange(TerrainThemeValidation.Check(theme).Under($"themes.{id}"));
        return findings;
    }

    private static Findings Materials(string layoutJson)
    {
        var layout = SketchLayout.Parse(layoutJson);
        if (layout is null) return Findings.None;
        var findings = new List<Finding>();
        foreach (var layer in SketchLayout.Stack(layout))
            foreach (var shape in layer.Shapes)
            {
                var path = $"layers.{layer.Id}.shapes.{shape.Id}.material";
                if (Unreadable(shape.Material, path) is { } fault) findings.Add(fault);
                else if (TerrainThemeScope.MaterialOf(shape) is { } material)
                    findings.AddRange(TerrainThemeValidation
                        .Check(TerrainTheme.OfMaterial(material, TerrainTheme.Default)).Under(path));
            }
        for (var at = 0; at < (layout.Paint?.Count ?? 0); at++)
            if (Unreadable(layout.Paint![at].Material, $"paint[{at}].material") is { } fault) findings.Add(fault);
        for (var at = 0; at < (layout.Modifiers?.Count ?? 0); at++)
            if (Unreadable(layout.Modifiers![at].BedMaterial, $"modifiers[{at}].bed_material") is { } fault)
                findings.Add(fault);
        return findings;
    }

    /// <summary>A material stated where the store keeps it that the painter cannot read — a <c>null</c> for a
    /// number, a kind no material has — refused by its path (<c>RQ1</c>). Every later read of the board would
    /// drop it or trip on it, so the store is where it is said.</summary>
    private static Finding? Unreadable(JsonElement? material, string path)
    {
        return material is { ValueKind: JsonValueKind.Object } ? Unreadable(material, path, json => TerrainThemeJson.DeserializeMaterial(json)) : null;
    }

    private static Finding? Unreadable(JsonElement? stated, string path, Action<string> read)
    {
        if (stated is not { } json) return null;
        try
        {
            read(json.GetRawText());
            return null;
        }
        catch (JsonException fault) { return JsonFaults.Said(RequestRules.Unreadable, fault, path); }
    }

    private static Findings Loadouts(string layoutJson)
    {
        try { Build.ChestLoadouts.OfSketch(layoutJson); return Findings.None; }
        catch (DressingParseException fault) { return new List<Finding> { fault.Finding }; }
    }

    /// <summary>Every placed building's own shell, and the roof each wing states for itself, each finding under
    /// the prop that carries it.
    ///
    /// <para>A dressing document that will not parse is answered here rather than left to the export.
    /// The gate cannot judge a style it cannot read, but "this will not parse" is itself the finding, and it
    /// is the one an author can act on: the export reads the same document while it is building the world, so
    /// a fault carried that far arrives after the ground is laid and with no field named. A
    /// <see cref="DressingParseException"/> already states itself as <c>DR-DOC</c>; a binder fault carries the
    /// JSON path it gave up at, which is the field to fix.</para></summary>
    private static Findings Buildings(string layoutJson)
    {
        IReadOnlyList<PlacedProp> props;
        try { props = DressingScope.PropsOf(layoutJson); }
        catch (DressingParseException fault) { return new List<Finding> { fault.Finding }; }
        catch (JsonException fault)
        {
            return new List<Finding> { JsonFaults.Said(DressingRules.UnreadableField, fault, "dressing") };
        }

        var findings = new List<Finding>();
        var at = 0;
        foreach (var prop in props)
        {
            if (prop is HouseProp house)
            {
                var subject = house.Id.Length > 0 ? house.Id : $"props[{at}]";
                findings.AddRange(HouseStyleValidation.Check(house.Style)
                    .Under($"dressing.props[{at}].style")
                    .Select(finding => finding with { Subjects = [subject] }));
                for (var wing = 0; wing < house.Wings.Count; wing++)
                    if (house.Wings[wing]?.Spec.Form is { } form)
                        findings.AddRange(HouseStyleValidation.CheckRoofForm(form, $"dressing.props[{at}].wings[{wing}].spec.form")
                            .Select(finding => finding with { Subjects = [subject] }));
            }
            at++;
        }
        return findings;
    }
}
