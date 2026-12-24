using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>One piece on a board as the build reads it: an id, a kind, and the layers carrying its columns.</summary>
/// <param name="Id">The id its layers, record and stages carry.</param>
/// <param name="Kind">What it is, a <see cref="PieceKinds"/> word.</param>
/// <param name="Layers">The layer ids its column runs carry.</param>
public sealed record DrawnPiece(string Id, string Kind, IReadOnlyList<string> Layers);
