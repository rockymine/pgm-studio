using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What a layout states and no operation of it reads.</summary>
public static class UnreadFields
{
    /// <summary>The numbers the modifiers of a layout state that their operations do not read.</summary>
    public static Findings OfModifiers(string layoutJson) =>
        SketchLayout.Stated(layoutJson) is { } layout ? FieldCheck.Of(ModifierFields.Rows, layout) : Findings.None;
}
