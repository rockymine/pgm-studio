using PgmStudio.Geom;
using PgmStudio.Build.Composition;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>BZ6: the build region between the fronts keeps its distance from every wool's room, in every symmetry
/// copy. Reads the front-to-front build cells against each room, as the sketch's board check measures them.</summary>
public sealed class BandWoolClearance : ILayoutTerm
{
    public string Id => "band-wool-clearance";
    public string RuleId => LayoutRules.MidZoneNearWool;
    public TermKind Kind => TermKind.Hard;

    public TermScore Measure(EvalContext ctx) => TermScores.Raised(this, ctx);
}
