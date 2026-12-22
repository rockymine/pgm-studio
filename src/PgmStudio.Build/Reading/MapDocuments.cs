using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The stored documents of a map, any of which it may lack.</summary>
/// <param name="Intent">The game settings, or null where the map has none.</param>
/// <param name="LayoutJson">The sketch layout as stored, or null where the map has none.</param>
/// <param name="PlacesJson">The places document as stored, or null where the map has none.</param>
public sealed record MapDocuments(MapIntent? Intent, string? LayoutJson, string? PlacesJson = null);
