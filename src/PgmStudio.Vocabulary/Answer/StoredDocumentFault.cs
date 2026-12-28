namespace PgmStudio.Vocabulary;

/// <summary>A document the studio stored holds a <c>null</c> where a list has an entry.</summary>
public sealed class StoredDocumentFault(string document, IReadOnlyList<string> places)
    : Exception($"the stored {document} holds no entry at {string.Join(", ", places)}")
{
    /// <summary>What the document is, in words.</summary>
    public string Document { get; } = document;
}
