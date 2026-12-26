using System.Text.Json;

namespace PgmStudio.Contracts;

/// <summary>One worked example the studio carries.</summary>
/// <param name="Name">What it is named, once over all groups.</param>
/// <param name="Group">The building block or area it belongs to.</param>
/// <param name="Summary">What it shows.</param>
/// <param name="Route">The verb and route that take it, or null.</param>
/// <param name="Shape">The schema it follows, or null.</param>
/// <param name="Body">The JSON.</param>
public sealed record ExampleDto(string Name, string Group, string Summary, string? Route, string? Shape, JsonElement Body);
