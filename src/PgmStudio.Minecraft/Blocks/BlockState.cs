namespace PgmStudio.Minecraft.Palette;

/// <summary>A block and its data value, with no place in the world.</summary>
/// <param name="Id">The block's id.</param>
/// <param name="Data">Its data: which variant it is and which way it is turned.</param>
public readonly record struct BlockState(int Id, int Data = 0)
{
    /// <summary>No block.</summary>
    public static BlockState Air { get; } = new(Blocks.Air);

    /// <summary>Whether this is no block.</summary>
    public bool IsAir => Id == Blocks.Air;

    public static implicit operator BlockState((int Id, int Data) block) => new(block.Id, block.Data);

    public static implicit operator BlockState(int id) => new(id);
}
