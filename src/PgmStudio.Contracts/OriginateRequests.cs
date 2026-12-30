using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>Originates a blank sketch, a map at the sketch stage; an empty body takes the defaults.</summary>
/// <param name="Name">What the map is called; absent means <c>Untitled sketch</c>.</param>
/// <param name="Slug">Made unique; absent means 16 random lowercase letters and digits.</param>
/// <param name="Width">East to west extent in blocks; absent means 120.</param>
/// <param name="Depth">North to south extent in blocks; absent means 80.</param>
/// <param name="Mode">The symmetry, or <c>none</c>; absent or unknown means <c>rot_180</c>.</param>
/// <param name="CenterX">The east to west centre; absent means 0.</param>
/// <param name="CenterZ">The north to south centre; absent means 0.</param>
public sealed record SketchOriginateRequest(
    string? Name = null,
    string? Slug = null,
    double? Width = null,
    double? Depth = null,
    [property: WordSet(typeof(SymmetryModes))] string? Mode = null,
    double? CenterX = null,
    double? CenterZ = null);

/// <summary>Originate a map from a world archive the studio fetches.</summary>
/// <param name="Url">An <c>https</c> address on an allowed host.</param>
/// <param name="Slug">The new map's slug, else the archive's name.</param>
public sealed record ImportUrlRequest(string Url, string? Slug = null);

/// <summary>Import a fetched world over the world a map has.</summary>
/// <param name="Url">An <c>https</c> address on an allowed host.</param>
public sealed record ReimportUrlRequest(string Url);

/// <summary>Originate a map from a world under the studio's imports root.</summary>
/// <param name="Folder">The world's folder name, one path segment.</param>
/// <param name="Slug">The new map's slug, else the folder's name.</param>
public sealed record ImportFolderRequest(string Folder, string? Slug = null);
