using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using PgmStudio.Vocabulary;

namespace PgmStudio.Data.Schema;

/// <summary>Refuses to hand out a stored JSON document with an empty entry.</summary>
internal static class Stored
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Texts = new();

    /// <summary>The bytes of a document, or a <see cref="StoredDocumentFault"/>.</summary>
    public static byte[] Document(byte[] data, string what) =>
        EmptyEntries.In(data) is { Count: > 0 } places ? throw new StoredDocumentFault(what, places) : data;

    /// <summary>A row whose every stored text that is a JSON document has no empty entry.</summary>
    public static async Task<T?> Row<T>(Task<T?> read, string what) where T : class
    {
        return await read is { } row ? Checked(row, what) : null;
    }

    /// <summary>A row read, checked as <see cref="Row{T}"/> checks one.</summary>
    public static T Checked<T>(T row, string what) where T : class
    {
        foreach (var text in Texts.GetOrAdd(typeof(T), static type =>
                     [.. type.GetProperties().Where(property => property.PropertyType == typeof(string))]))
            if (text.GetValue(row) is string { Length: > 0 } value && value[0] is '[' or '{')
                Document(Encoding.UTF8.GetBytes(value), what);
        return row;
    }
}
