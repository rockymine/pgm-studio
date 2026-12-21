using PgmStudio.Domain;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Boards;

/// <summary>
/// The board rule ids the sketch's board checks cite for the ground's own structure: a wool no route reaches, an
/// approach wall against the ground or a wool room, and ground meeting at a single point.
/// </summary>
public static class BoardRules
{
    /// <summary>A wool has no route from a capturing team's spawn.</summary>
    /// <remarks>Either add a shape to <c>shapes</c> with a shared edge with the ground on each side, or add a build
    /// region to <c>build.areas</c> or <c>zones</c> that touches both.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Board, RuleConcern.Objective, RuleConcern.Spawn)]
    public const string WoolUnreachable = "PL9";

    /// <summary>Ground runs past either end of an approach wall by 1 block or more.</summary>
    /// <remarks>Either shrink the <c>rect</c> of the shape in <c>shapes</c> that runs past the wall until it ends
    /// where the wall ends, or delete the wall from <c>structures.walls</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Structure)]
    public const string WallAtJunction = "PL17";

    /// <summary>An approach wall touches a wool room.</summary>
    /// <remarks>Either move the wall in <c>structures.walls</c> to between 10 and 20 blocks in front of the wool
    /// room's entrance, or delete the wall from <c>structures.walls</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Structure, RuleConcern.Objective)]
    public const string WallOnWoolRoom = "PL13";

    /// <summary>Two parts of the ground touch at a single point and share no edge.</summary>
    /// <remarks>Either add a shape to <c>shapes</c> that shares an edge with each of the two, or move one of the
    /// two shapes until it no longer touches the other.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board)]
    public const string CornerContact = "PC-C";
}
