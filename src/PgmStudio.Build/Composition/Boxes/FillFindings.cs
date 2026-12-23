using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>The findings of a box that stays empty.</summary>
public static class FillFindings
{
    /// <summary>The field of a finding on the width of a box.</summary>
    public const string Width = "w";

    /// <summary>The field of a finding on the depth of a box.</summary>
    public const string Depth = "h";

    /// <summary>A finding for each side of <paramref name="box"/> shorter than <paramref name="least"/>, the least size of <paramref name="form"/> seen from <paramref name="mouth"/>.</summary>
    public static Findings TooSmall(CompoundForm form, ColumnRect box, BoxSize least, Side mouth)
    {
        var needed = least.Rect(mouth);
        return new(new[] { Short(form, Width, "wide", box.Width, needed.Width), Short(form, Depth, "deep", box.Depth, needed.Depth) }.OfType<Finding>());
    }

    /// <summary>That a box of <paramref name="role"/> does not take <paramref name="form"/>.</summary>
    public static Findings NotOffered(CompoundForm form, string role) => Findings.Of(new Finding(FillRules.FormNotOffered,
        $"A {role} does not take the form {form.Word()}; it takes {string.Join(", ", FillMenu.For(role).Select(offered => offered.Word()))}.", Field: "family"));

    /// <summary>That a form is not built, as <paramref name="why"/> says.</summary>
    public static Findings NotBuilt(string why) => Findings.Of(new Finding(FillRules.FormNotBuilt, why));

    private static Finding? Short(CompoundForm form, string field, string word, int cells, int least) => cells >= least ? null
        : new Finding(FillRules.BoxTooSmall, $"The box is {cells} cells {word}; the form {form.Word()} needs at least {least}.", Field: field, Measured: new Measurement(cells, least));
}
