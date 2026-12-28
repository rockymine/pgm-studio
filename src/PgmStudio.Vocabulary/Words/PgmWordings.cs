namespace PgmStudio.Vocabulary;

/// <summary>The patterns of the texts PGM reads in its own form.</summary>
public static class PgmWordings
{
    /// <summary>The pattern of a PGM duration.</summary>
    public const string Duration =
        @"^([+-]?[oO]{2}|[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?|(?=[+-]?[0-9])([+-]?[0-9]+[dD])?([+-]?[0-9]+[hH])?([+-]?[0-9]+[mM])?([+-]?[0-9]+(\.[0-9]+)?[sS])?)$";

    /// <summary>A material by its name, optionally with a data value: <c>gold block</c>, <c>stone:3</c>.</summary>
    public const string Material = @"^(minecraft:)?[A-Za-z0-9_ ]+(:-?[0-9]+)?$";
}
