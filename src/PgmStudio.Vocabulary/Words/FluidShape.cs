namespace PgmStudio.Vocabulary;

/// <summary>What a body of water or lava is drawn as, which is what its own points mean. A <see cref="Channel"/>
/// strokes them as a centerline and takes its width from a radius; a <see cref="Pool"/> closes them into a
/// ring and fills it. The bowl is the same law either way — deepest away from the shore, one block at it —
/// and only the distance it is measured along differs, which is the argument for one piece rather than two. A
/// <see cref="Basin"/> cuts no bowl at all: the ground it floods is the bed.</summary>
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
