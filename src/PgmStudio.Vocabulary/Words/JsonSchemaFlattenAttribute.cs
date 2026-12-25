namespace PgmStudio.Vocabulary;

/// <summary>Publishes a type with its base's fields among its own; the schema generator finds it by this name.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class JsonSchemaFlattenAttribute : Attribute;
