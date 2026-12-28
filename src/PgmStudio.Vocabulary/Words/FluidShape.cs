namespace PgmStudio.Vocabulary;

/// <summary>What a body of water or lava is drawn as.</summary>
public enum FluidShape
{
    /// <summary>A stroked line: a canal, a river, a moat.</summary>
    Channel,
    /// <summary>A filled ring: a harbour, a lake. A rectangle is four points.</summary>
    Pool,
    /// <summary>A ring the fluid rises in to a stated level and cuts nothing in: every cell inside it whose
    /// ground stands lower than the line fills, and every other is left as it stands, so the ground draws the
    /// shore and the ring only bounds it. A hollow the sketch already dug, flooded.</summary>
    Basin,
}
