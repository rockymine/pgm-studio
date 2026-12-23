namespace PgmStudio.Vocabulary;

/// <summary>The fields of a document's object, where a field that states nothing is left out.</summary>
public static class StatedFields
{
    /// <summary>Writes a field, or takes it out where the value is null.</summary>
    public static void SetOrRemove<TValue>(this IDictionary<string, TValue?> fields, string field, TValue? value) where TValue : class
    {
        if (value is null) fields.Remove(field);
        else fields[field] = value;
    }
}
