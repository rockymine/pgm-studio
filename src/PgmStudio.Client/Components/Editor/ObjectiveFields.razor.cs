using Microsoft.AspNetCore.Components;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Components;

/// <summary>What an objective states, each null where it states nothing and takes the default.</summary>
public sealed record ObjectiveFieldValues(
    string? Name = null, string? Color = null, string? Recipe = null, string? Materials = null, int? Height = null, int? At = null,
    int? Lava = null, int? LavaHeight = null, bool? OpenTop = null, int? Leak = null, string? Shape = null,
    int? Points = null, int? CaptureSeconds = null, string? CaptureMode = null, int? MarkerOver = null, int? MarkerAt = null);

/// <summary>One setting an author changed: its <see cref="PieceSettings"/> key, and the value, null where it goes
/// back to its default.</summary>
public readonly record struct ObjectiveFieldChange(string Key, object? Value);

public partial class ObjectiveFields
{
    /// <summary>What the objective is: <c>destroyable</c>, <c>core</c>, <c>wool</c> or <c>controlPoint</c>.</summary>
    [Parameter, EditorRequired] public string Kind { get; set; } = "";

    [Parameter, EditorRequired] public ObjectiveFieldValues Values { get; set; } = new();

    /// <summary>The objective vocabulary and the defaults an unset field falls back to.</summary>
    [Parameter, EditorRequired] public ObjectiveVocabularyDto Vocabulary { get; set; } = default!;

    [Parameter] public EventCallback<ObjectiveFieldChange> OnSet { get; set; }

    private Task Set(string key, object? value) => OnSet.InvokeAsync(new ObjectiveFieldChange(key, value));

    /// <summary>Store a number, or clear it when it equals the default it would fall back to anyway.</summary>
    private Task SetNumber(string key, int value, int fallback) => Set(key, value == fallback ? null : value);

    private Task SetText(string key, string? value, string fallback)
        => Set(key, string.IsNullOrWhiteSpace(value) || value.Trim() == fallback ? null : value.Trim());

    private Task SetOver(int value, int fallback) => Set(PieceSettings.Height, value == fallback ? null : new GoalHeightDto(Over: value));

    private Task SetAt(int course) => Set(PieceSettings.Height, new GoalHeightDto(At: course));

    private Task SetMarker(string? typed, bool atCourse) => Set(PieceSettings.MarkerHeight,
        int.TryParse(typed, out var blocks) ? (atCourse ? new GoalHeightDto(At: blocks) : new GoalHeightDto(Over: blocks)) : null);

    /// <summary>Parse a picked number, keeping the current value when the pick is unreadable.</summary>
    private static int Num(object? value, int fallback)
        => int.TryParse(value?.ToString(), out var parsed) ? parsed : fallback;

    // The effective value of each knob: what the author set, else what the generator will use.
    private string DestroyableRecipe => Values.Recipe ?? Vocabulary.Destroyable.Recipe;
    private string DestroyableMaterials => Values.Materials ?? "";
    private int DestroyableHeight => Values.Height ?? Vocabulary.Destroyable.Height.Over ?? 0;

    private string PointShape => Values.Shape ?? Vocabulary.ControlPoint.Shape;
    private int PointPoints => Values.Points ?? Vocabulary.ControlPoint.Points;
    private int PointSeconds => Values.CaptureSeconds ?? Vocabulary.ControlPoint.CaptureSeconds;
    private string PointMode => Values.CaptureMode ?? Vocabulary.ControlPoint.CaptureMode;

    private int CoreLava => Values.Lava ?? Vocabulary.Core.Lava;
    private int CoreLavaHeight => Values.LavaHeight ?? Vocabulary.Core.LavaHeight;
    private int CoreHeight => Values.Height ?? Vocabulary.Core.Height.Over ?? 0;
    private int CoreLeak => Values.Leak ?? Vocabulary.Core.Leak;
    private bool CoreOpenTop => Values.OpenTop ?? Vocabulary.Core.OpenTop;

    /// <summary>The obsidian the two stated numbers imply, so the author reads the structure they are building
    /// rather than the interior alone.</summary>
    private string CoreCasingReadout
    {
        get
        {
            var (size, height) = CoreCasing.Of(CoreLava, CoreLavaHeight, CoreOpenTop);
            return $"{size}×{size}×{height} of obsidian around {CoreLava}×{CoreLava}×{CoreLavaHeight} of lava.";
        }
    }

    private string CoreDigReadout => CoreDigDepth > 0
        ? $"Leaking it means breaking the casing and digging {CoreDigDepth} block{(CoreDigDepth == 1 ? "" : "s")} out of the ground below it."
        : "The lava leaks as soon as the casing is broken. No digging is needed.";

    private string? PadNote => PointShape == ControlPointShapes.Disc ? "Held inside a cylinder over the pad." : null;

    private string TakenNote => PointMode == CaptureModes.Touch
        ? "Taken the moment a player of another team steps on it."
        : "Held alone for the capture time.";

    /// <summary>What an unnamed monument or core is called: a core "Core", a monument after its team.</summary>
    private string? GoalNameNote => Kind == "core" ? null : "Left empty, it is named after its team.";

    private string? GoalNamePlaceholder => Kind == "core" ? "Core" : null;

    private int CoreDigDepth => CoreDig.Depth(CoreLeak, CoreHeight);

    /// <summary>The dye the wool states, or empty where it states none.</summary>
    private string WoolColor => Values.Color ?? "";

    private IReadOnlyList<SelectOption> WoolColorOptions
        => [.. Vocabulary.Wool.Colors.Select(dye => new SelectOption(dye.Name, dye.Label))];

    private IReadOnlyList<SelectOption> DestroyableRecipeOptions
        => [.. Vocabulary.Destroyable.Recipes.Append(DestroyableRecipe).Distinct().Select(name => new SelectOption(name, name))];

    private IReadOnlyList<SelectOption> DestroyableMaterialOptions
        => [new SelectOption("", "The recipe's own"),
            .. Vocabulary.Destroyable.MaterialChoices.Append(DestroyableMaterials).Where(material => material.Length > 0).Distinct()
                .Select(material => new SelectOption(material, material))];

    private IReadOnlyList<SelectOption> LavaOptions
        => [.. Vocabulary.Core.LavaRange.Select(size => new SelectOption(size.ToString(), $"{size} × {size}"))];

    private IReadOnlyList<SelectOption> LavaHeightOptions
        => [.. Vocabulary.Core.LavaHeightRange.Select(height => new SelectOption(height.ToString(), height.ToString()))];

    /// <summary>The swatch beside the picker: the stated dye's own colour, or the neutral the auto option stands
    /// for, since no one colour is what "auto" resolves to.</summary>
    private string WoolSwatch
        => Vocabulary.Wool.Colors.FirstOrDefault(dye => dye.Name == WoolColor)?.Hex ?? "var(--border)";
}
