namespace PgmStudio.Contracts;

/// <summary>A write happened: an empty object, with any `warnings`.</summary>
public sealed record AppliedDto;

/// <summary>One placement of a map's dressing was written, and this is the id it is addressed by from now
/// on — the one the body stated where it stated a free one, and a minted <c>{kind}-{n}</c> otherwise. A
/// caller that let the studio name the prop needs it back to edit or remove that prop.</summary>
/// <param name="Id">What every later route names this placement by.</param>
public sealed record PropWrittenDto(string Id);

/// <summary>One addressable part of a sketch — a theme, a relief — was written, and this is the id it is
/// registered under. The id is the caller's own where the route takes one in its path, and is answered back
/// so a client that batched several writes can tell which landed.</summary>
/// <param name="Id">What every later route names this part by.</param>
public sealed record PartWrittenDto(string Id);

/// <summary>Which registered theme covers every cell no shape's own scope claims.</summary>
/// <param name="Theme">The registry id of the map default, or null to clear it and paint unthemed stone.</param>
public sealed record MapThemeRequest(string? Theme);

/// <summary>A row was made, and this is the id every later route names it by.</summary>
/// <param name="Id">The row number the library lists it under and every later route names it by.</param>
public sealed record CreatedDto(long Id);

/// <summary>A map was originated, and this is the slug every later route names it by.</summary>
/// <param name="Slug">What every later route names the map by.</param>
public sealed record OriginatedDto(string Slug);

/// <summary>Whether a still-pristine draft was dropped. False is the ordinary answer — a draft with any real
/// work in it is left alone, and so is a slug no map is stored under.</summary>
/// <param name="Discarded">Whether the draft was dropped.</param>
public sealed record DiscardedDto(bool Discarded);

/// <summary>The sketch is rasterized and the map has moved to Configure, with the page that continues it.</summary>
/// <param name="Slug">The map the sketch became.</param>
/// <param name="ConfigureUrl">The page that continues it, ready to navigate to.</param>
public sealed record SketchFinishedDto(string Slug, string ConfigureUrl);

/// <summary>What a bend drew: the shape it redrew, how many vertices the outline now carries, and how many
/// of the points it cut had no room on the side asked for and stayed on the edge they were cut from.</summary>
/// <param name="Id">The shape that was redrawn.</param>
/// <param name="Vertices">How many vertices the drawn outline carries, against the ones the plan gave it.</param>
/// <param name="Held">Inserted points with no room on the side asked for, which come out as straight as the
/// plan drew them. Nought is the coast that was asked for; anything else rides back as <c>SK21</c> too.</param>
public sealed record BentDto(string Id, int Vertices, int Held);

/// <summary>What a per-vertex edit left: the shape, the point it addressed, and how long the outline now is.
/// The index is the address the next edit takes, which is why an insert answers where the new point
/// landed.</summary>
/// <param name="Id">The shape whose outline was edited.</param>
/// <param name="Index">The vertex the edit addressed — for an insert, where the new point landed.</param>
/// <param name="Vertices">How many vertices the outline carries after the edit.</param>
public sealed record OutlineDto(string Id, int Index, int Vertices);
