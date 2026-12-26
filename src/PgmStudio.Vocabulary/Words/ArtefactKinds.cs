namespace PgmStudio.Vocabulary;

/// <summary>The kinds of small-scale artefact the <c>artefacts</c> read finds in a built ground, in the order the read lists them.</summary>
public static class ArtefactKinds
{
    /// <summary>A column lower than all four neighbours: a player running over it is stuck.</summary>
    public const string Hole = "hole";

    /// <summary>A column higher than all eight neighbours.</summary>
    public const string LoneBlock = "lone-block";

    /// <summary>A column higher than three of its four neighbours: the tip of a spur.</summary>
    public const string SpurTip = "spur-tip";

    /// <summary>A column lower than three of its four neighbours: a notch one block into an edge.</summary>
    public const string Indent = "indent";

    /// <summary>A line one block wide standing up.</summary>
    public const string Ridge = "ridge";

    /// <summary>A groove one block wide.</summary>
    public const string Trench = "trench";

    /// <summary>A raised arm one or two blocks wide.</summary>
    public const string Finger = "finger";

    /// <summary>A sunk arm one or two blocks wide.</summary>
    public const string Gully = "gully";

    /// <summary>A terrace edge that keeps one line, along an axis or a diagonal, for eight blocks or more.</summary>
    public const string StraightEdge = "straight-edge";

    /// <summary>Three or more treads of one length, two blocks or longer, rising a block at a time.</summary>
    public const string EvenStairs = "even-stairs";

    /// <summary>A step no walk takes where ground two build steps laid meets.</summary>
    public const string UnevenSeam = "uneven-seam";

    /// <summary>A drop of three or more blocks the ground on both sides does not lead into.</summary>
    public const string Lip = "lip";

    /// <summary>The rim of a large flat with ground five or more blocks above or below it.</summary>
    public const string FlatJoin = "flat-join";

    /// <summary>Every kind, in the order the read lists them.</summary>
    public static readonly string[] All =
        [Hole, LoneBlock, SpurTip, Indent, Ridge, Trench, Finger, Gully, StraightEdge, EvenStairs, UnevenSeam, Lip, FlatJoin];
}
