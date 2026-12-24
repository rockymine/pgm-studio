using System.Globalization;

namespace PgmStudio.Vocabulary;

/// <summary>A piece as a reader names it, <c>kind:unit#image</c>, where the kind and the image may be left out.</summary>
/// <param name="Kind">The kind, or null where left out.</param>
/// <param name="Unit">The author's id, or any other name of a subject.</param>
/// <param name="Image">Which image of the piece, or null where left out.</param>
public readonly record struct PieceWord(string? Kind, string Unit, int? Image)
{
    /// <summary>The piece <paramref name="word"/> names.</summary>
    public static PieceWord Of(string word)
    {
        var colon = word.IndexOf(':');
        var kind = colon > 0 && Array.IndexOf(PieceKinds.All, word[..colon]) >= 0 ? word[..colon] : null;
        var rest = kind is null ? word : word[(colon + 1)..];
        var hash = rest.LastIndexOf('#');
        return hash > 0 && int.TryParse(rest[(hash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var image)
            ? new(kind, rest[..hash], image) : new(kind, rest, null);
    }

    /// <summary>Whether both may name one piece: the units agree, and so does whatever else both state.</summary>
    public bool Meets(PieceWord other) => Unit == other.Unit
        && (Kind is null || other.Kind is null || Kind == other.Kind) && (Image is null || other.Image is null || Image == other.Image);
}
