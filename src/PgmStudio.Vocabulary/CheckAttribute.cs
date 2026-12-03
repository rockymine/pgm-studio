namespace PgmStudio.Vocabulary;

/// <summary>Where a check reads from: what has to exist before it can be asked. A check attaches at the station
/// whose input it reads, and the runner (<c>Checks.Run</c>) asks every check of a station at once.</summary>
public enum CheckStation
{
    /// <summary>The stored documents, before anything is built: the layout and the intent.</summary>
    Document,
    /// <summary>The ground after a step of its making, before anything stands on it.</summary>
    Ground,
    /// <summary>The built world with its record and claims: the blocks, which stage wrote which courses, who
    /// claimed each column, and the intent the build resolved.</summary>
    World,
    /// <summary>The composed <c>map.xml</c> document.</summary>
    Xml,
    /// <summary>The walk over the built world: who reaches what, at which cost.</summary>
    Walk,
}

/// <summary>Marks a static method as a check of <see cref="Station"/>: one parameter, the station's input (or a
/// type it is), answering the <see cref="Finding"/>s it raises. Found by the runner the way the rule catalogue
/// finds rule ids, so a check written once is asked everywhere its station is run, with nothing to wire.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CheckAttribute(CheckStation station) : Attribute
{
    public CheckStation Station { get; } = station;
}
