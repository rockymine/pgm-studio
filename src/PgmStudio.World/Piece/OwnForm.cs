namespace PgmStudio.World;

/// <summary>Settings of a piece laid from a map's own recipe or from the standard one.</summary>
public interface IOwnForm
{
    /// <summary>Whether a recipe of the map's own takes the standard piece's place.</summary>
    bool OwnForm { get; }
}
