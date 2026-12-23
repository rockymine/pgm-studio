namespace PgmStudio.Measures;

/// <summary>The free courses over or under a cell.</summary>
/// <param name="Count">How many courses are free.</param>
/// <param name="Until">The block that ends them, or null at the world's end.</param>
public readonly record struct FreeCourses(int Count, BlockRead? Until);
