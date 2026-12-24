namespace PgmStudio.Measures;

/// <summary>What the build log is asked for the cause where a measure breaks its limit.</summary>
public enum LogQuestion
{
    /// <summary>Who laid the blocks, or took them from the piece measured.</summary>
    Owner,

    /// <summary>Who gave the blocks their material, else who laid them.</summary>
    Painter,

    /// <summary>Who took away what stood beside, over or under the blocks, else who laid them.</summary>
    Digger,

    /// <summary>Nothing: the place of the two ends is the cause.</summary>
    Position,

    /// <summary>Nothing: the size of the region measured is the cause.</summary>
    Size,

    /// <summary>Nothing: no piece answers for it.</summary>
    None,
}
