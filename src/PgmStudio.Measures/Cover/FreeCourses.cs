namespace PgmStudio.Measures;

/// <summary>The free blocks from a cell on: courses over or under it, or blocks beside it.</summary>
/// <param name="Count">How many blocks are free.</param>
/// <param name="Until">The block that ends them, or null where none does.</param>
public readonly record struct FreeCourses(int Count, BlockRead? Until);
