using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Export.Authors;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Reads a posted JSON document against the published schema of the route it was sent to.</summary>
internal sealed class BodyForm
{
    private readonly JsonObject _schemas;
    private readonly Dictionary<string, Form> _named = new(StringComparer.Ordinal);
    private readonly Lock _compiling = new();

    private readonly Dictionary<string, Form> _routes = new(StringComparer.Ordinal);

    private BodyForm(JsonObject schemas) => _schemas = schemas;

    /// <summary>The forms of the bodies a published API document declares.</summary>
    public static BodyForm Of(string openApiJson)
    {
        var document = JsonNode.Parse(openApiJson)!.AsObject();
        var forms = new BodyForm(document["components"]?["schemas"] as JsonObject ?? []);
        foreach (var (path, verbs) in document["paths"]!.AsObject())
            foreach (var (verb, operation) in verbs!.AsObject())
                if (operation is JsonObject op
                    && op["requestBody"]?["content"]?["application/json"]?["schema"] is JsonObject schema)
                    forms._routes[Key(verb, path)] = forms.Compile(schema);
        foreach (var (path, verbs) in document["paths"]!.AsObject())
            forms.TakeBack(path, verbs!.AsObject());
        return forms;
    }

    private void TakeBack(string path, JsonObject verbs)
    {
        if (_routes.TryGetValue(Key("put", path), out var written)
            && verbs["get"]?["responses"]?["200"]?["content"]?["application/json"]?["schema"] is JsonObject answered)
            Resolve(written).AlsoRead.UnionWith(Resolve(Compile(answered)).Fields.Keys);
    }

    /// <summary>The key of a route: the verb and the path without its parameters' constraints.</summary>
    public static string Key(string verb, string path) =>
        $"{verb.ToUpperInvariant()} {System.Text.RegularExpressions.Regex.Replace(path.Trim('/'), @"\{\*?([^}:?=]+)[^}]*\}", "{$1}").ToLowerInvariant()}";

    /// <summary>Whether the route declares a JSON body.</summary>
    public bool Declares(string key) => _routes.ContainsKey(key);

    /// <summary>Every place where <paramref name="body"/> differs from the route's form; a patch may take a field away.</summary>
    public IReadOnlyList<Finding> Faults(string key, JsonElement body, bool patch)
    {
        var found = new List<Finding>();
        if (_routes.TryGetValue(key, out var form)) Walk(form, body, "", patch, Holder.Body, found);
        return found;
    }

    private enum Kind { Any, Object, Array, Text, Integer, Number, Flag, Union, Forms }

    private sealed class Form
    {
        public Kind Kind = Kind.Any;
        public bool Nullable;
        /// <summary>The named form this one stands for, which may still be compiling when it is pointed at.</summary>
        public Form? Alias;
        public Form? Items;
        public Form? Values;
        public Dictionary<string, (string Name, Form Form)> Fields = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>The names a reader takes that the form does not list.</summary>
        public HashSet<string> AlsoRead = new(StringComparer.OrdinalIgnoreCase);
        public List<JsonElement>? Words;
        public List<Form>? Branches;
        public string? Discriminator;
        public Dictionary<string, Form>? Mapping;
        public bool Abstract;
        public bool AnyCase;
        public System.Text.RegularExpressions.Regex? Pattern;
        /// <summary>Whether a name of the library or of the statement may stand for any value under it.</summary>
        public bool Names;
        /// <summary>Whether the form is a name itself, which a value without one does not take.</summary>
        public bool Name;
    }

    private Form Named(string name)
    {
        if (_named.TryGetValue(name, out var form)) return form;
        _named[name] = form = new Form { Names = name == nameof(Refinement), Name = name == nameof(StatedName) };
        Fill(form, _schemas[name]!.AsObject());
        return form;
    }

    private Form Compile(JsonObject schema)
    {
        var form = new Form();
        Fill(form, schema);
        return form;
    }

    private void Fill(Form form, JsonObject schema)
    {
        form.Nullable = Flag(schema, "nullable") || Flag(schema, "x-nullable");
        if (schema["$ref"] is { } reference)
        {
            form.Alias = Named(reference.GetValue<string>().Split('/')[^1]);
            return;
        }
        var single = schema["oneOf"] as JsonArray ?? (schema.ContainsKey("properties") ? null : schema["allOf"] as JsonArray);
        if (single is { Count: 1 } && schema["type"] is null && single[0] is JsonObject only)
        {
            form.Alias = Compile(only);
            return;
        }
        if ((schema["anyOf"] ?? schema["oneOf"]) is JsonArray branches)
        {
            form.Kind = Kind.Union;
            form.Branches = [.. branches.Select(branch => Compile(branch!.AsObject()))];
            return;
        }

        if (schema["enum"] is JsonArray words)
            form.Words = [.. words.Where(word => word is not null).Select(word => JsonSerializer.SerializeToElement(word))];

        form.AnyCase = Flag(schema, AnyCaseKey);
        foreach (var name in schema[AlsoReadKey] as JsonArray ?? []) form.AlsoRead.Add(name!.GetValue<string>());
        if (schema["pattern"] is { } pattern) form.Pattern = new(pattern.GetValue<string>());
        var type = schema["type"]?.GetValue<string>();
        var shaped = schema["properties"] is JsonObject || schema["allOf"] is JsonArray;
        form.Kind = type switch
        {
            "object" => Kind.Object,
            "array" => Kind.Array,
            "string" => Kind.Text,
            "integer" => Kind.Integer,
            "number" => Kind.Number,
            "boolean" => Kind.Flag,
            _ => shaped ? Kind.Object : Kind.Any,
        };
        if (schema["items"] is JsonObject items) form.Items = Compile(items);
        if (schema["additionalProperties"] is JsonObject values) form.Values = Compile(values);

        foreach (var part in (schema["allOf"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var inherited = part["$ref"] is { } parent
                ? _schemas[parent.GetValue<string>().Split('/')[^1]]!.AsObject()
                : part;
            var held = Resolve(Compile(WithoutDiscriminator(inherited)));
            foreach (var (name, field) in held.Fields) form.Fields[name] = field;
            form.Values ??= held.Values;
            form.AlsoRead.UnionWith(held.AlsoRead);
        }
        foreach (var (name, field) in schema["properties"] as JsonObject ?? [])
            form.Fields[name] = (name, Compile(field!.AsObject()));

        if (schema["discriminator"] is not JsonObject discriminator) return;
        form.Kind = Kind.Forms;
        form.Discriminator = discriminator["propertyName"]!.GetValue<string>();
        form.Abstract = Flag(schema, "x-abstract");
        form.Mapping = new Dictionary<string, Form>(StringComparer.Ordinal);
        foreach (var (word, target) in discriminator["mapping"]!.AsObject())
            form.Mapping[word] = Named(target!.GetValue<string>().Split('/')[^1]);
    }

    private static JsonObject WithoutDiscriminator(JsonObject schema)
    {
        if (!schema.ContainsKey("discriminator")) return schema;
        var copy = (JsonObject)schema.DeepClone();
        copy.Remove("discriminator");
        return copy;
    }

    /// <summary>The schema extension of a field whose words are read in any case.</summary>
    public const string AnyCaseKey = "x-anyCase";

    /// <summary>The schema extension naming the fields a reader takes in an older way of stating the type.</summary>
    public const string AlsoReadKey = "x-alsoRead";

    private static bool Flag(JsonObject schema, string name) => schema[name]?.GetValueKind() == JsonValueKind.True;

    private enum Holder { Body, Field, Entry }

    private static Form Resolve(Form form, ref bool nullable)
    {
        while (form.Alias is { } alias)
        {
            nullable |= form.Nullable;
            form = alias;
        }
        nullable |= form.Nullable;
        return form;
    }

    private static Form Resolve(Form form)
    {
        var nullable = false;
        return Resolve(form, ref nullable);
    }

    private void Walk(Form stated, JsonElement value, string path, bool patch, Holder holder, List<Finding> found, bool names = false, string? tag = null)
    {
        var nullable = false;
        var form = Resolve(stated, ref nullable);
        names |= form.Names;
        var named = value.ValueKind == JsonValueKind.Object
            && value.EnumerateObject().Any(property => property.Name is StatedName.UseKey or StatedName.LibraryKey);
        if (names && named)
        {
            if (!Matches(form, value)) return;
            patch = true;
        }
        if (value.ValueKind == JsonValueKind.Null)
        {
            if (holder == Holder.Body && path.Length == 0) return;
            if (nullable || holder == Holder.Field && (patch || form.Kind == Kind.Any)) return;
            found.Add(Fault(path, holder == Holder.Entry
                ? $"{Said(path)} is null; an entry is never empty"
                : $"{Said(path)} is null; it takes {Takes(form)}"));
            return;
        }

        if (form.Kind == Kind.Forms)
        {
            WalkForms(form, value, path, patch, found, names);
            return;
        }

        if (!Matches(form, value))
        {
            found.Add(Fault(path, $"{Said(path)} is {KindSaid(value)}; it takes {Takes(form)}"));
            return;
        }

        if (form.Kind == Kind.Union)
        {
            List<Finding>? fewest = null;
            foreach (var branch in form.Branches!.Where(branch => Matches(branch, value) && (named || !Resolve(branch).Name)))
            {
                var tried = new List<Finding>();
                Walk(branch, value, path, patch, holder, tried, names, tag);
                if (tried.Count == 0) return;
                if (fewest is null || tried.Count < fewest.Count) fewest = tried;
            }
            found.AddRange(fewest ?? []);
            return;
        }

        if (form.Words is { } words && !(value.ValueKind == JsonValueKind.String && value.GetString()!.Length == 0)
            && !words.Any(word => Same(word, value, form.AnyCase)))
        {
            found.Add(Fault(path, $"{Said(path)} is {value.GetRawText()}; it takes {OneOf(words.Select(Word))}"));
            return;
        }

        if (form.Pattern is { } wording && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            && !wording.IsMatch(text))
        {
            found.Add(Fault(path, $"{Said(path)} is {value.GetRawText()}; it takes a text matching {wording}"));
            return;
        }

        if (value.ValueKind == JsonValueKind.Array && form.Items is { } items)
        {
            var index = 0;
            foreach (var entry in value.EnumerateArray())
                Walk(items, entry, $"{path}[{index++}]", patch, Holder.Entry, found, names);
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                var under = path.Length == 0 ? property.Name : $"{path}.{property.Name}";
                if (form.Fields.TryGetValue(property.Name, out var field))
                    Walk(field.Form, property.Value, under, patch, Holder.Field, found, names);
                else if (form.Values is { } values)
                    Walk(values, property.Value, under, patch, Holder.Entry, found, names);
                else if (form.Fields.Count > 0 && !form.AlsoRead.Contains(property.Name) && !(names && named && IsNameKey(property.Name))
                    && !string.Equals(property.Name, tag, StringComparison.OrdinalIgnoreCase))
                    found.Add(Fault(under, $"{Said(under)} is not a field; {Said(path)} takes {OneOf(form.Fields.Values.Select(known => known.Name))}"));
            }
        }
    }

    private void WalkForms(Form form, JsonElement value, string path, bool patch, List<Finding> found, bool names)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            found.Add(Fault(path, $"{Said(path)} is {KindSaid(value)}; it takes an object"));
            return;
        }
        var name = form.Discriminator!;
        var at = path.Length == 0 ? name : $"{path}.{name}";
        var stated = value.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
        if (stated.ValueKind == JsonValueKind.String && form.Mapping!.TryGetValue(stated.GetString()!, out var leaf))
        {
            Walk(leaf, value, path, patch, Holder.Body, found, names, name);
            return;
        }
        if (stated.ValueKind == JsonValueKind.Undefined)
        {
            if (patch) Walk(AnyLeaf(form), value, path, patch, Holder.Body, found, names);
            else if (form.Abstract) found.Add(Fault(at, $"{Said(at)} is not stated; it takes {OneOf(form.Mapping!.Keys)}"));
            else Walk(new Form { Kind = Kind.Object, Fields = form.Fields, Values = form.Values }, value, path, patch, Holder.Body, found, names);
            return;
        }
        found.Add(Fault(at, $"{Said(at)} is {stated.GetRawText()}; it takes {OneOf(form.Mapping!.Keys)}"));
    }

    private static bool IsNameKey(string name) =>
        name is StatedName.UseKey or StatedName.LibraryKey or StatedName.RowKey or StatedName.HashKey;

    private static Form AnyLeaf(Form form)
    {
        var merged = new Form { Kind = Kind.Object, Fields = new(form.Fields, StringComparer.OrdinalIgnoreCase) };
        foreach (var group in form.Mapping!.Values.SelectMany(leaf => Resolve(leaf).Fields).GroupBy(field => field.Key, StringComparer.OrdinalIgnoreCase))
        {
            var forms = group.Select(field => field.Value.Form).Distinct().ToList();
            merged.Fields[group.Key] = (group.First().Value.Name,
                forms.Count == 1 ? forms[0] : new Form { Kind = Kind.Union, Branches = forms });
        }
        return merged;
    }

    private static bool Matches(Form stated, JsonElement value)
    {
        var form = Resolve(stated);
        return form.Kind switch
        {
            Kind.Object or Kind.Forms => value.ValueKind == JsonValueKind.Object,
            Kind.Array => value.ValueKind == JsonValueKind.Array,
            Kind.Text => value.ValueKind == JsonValueKind.String,
            Kind.Number => value.ValueKind == JsonValueKind.Number,
            Kind.Integer => value.ValueKind == JsonValueKind.Number && value.GetDouble() == Math.Floor(value.GetDouble()),
            Kind.Flag => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            Kind.Union => form.Branches!.Any(branch => Matches(branch, value)),
            _ => true,
        };
    }

    private static bool Same(JsonElement word, JsonElement value, bool anyCase) => (word.ValueKind, value.ValueKind) switch
    {
        (JsonValueKind.Number, JsonValueKind.Number) => word.GetDouble() == value.GetDouble(),
        (JsonValueKind.String, JsonValueKind.String) => string.Equals(word.GetString(), value.GetString(),
            anyCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal),
        _ => word.ValueKind == value.ValueKind && word.GetRawText() == value.GetRawText(),
    };

    private static Finding Fault(string path, string message) =>
        new(RequestRules.Unreadable, message, Severity.Refusal, Field: path.Length == 0 ? null : path);

    private static string Said(string path) => path.Length == 0 ? "the body" : $"`{path}`";

    private static string Word(JsonElement word) => word.ValueKind == JsonValueKind.String ? word.GetString()! : word.GetRawText();

    private static string OneOf(IEnumerable<string> words)
    {
        var all = words.ToList();
        return all.Count < 2 ? string.Join("", all) : $"{string.Join(", ", all[..^1])} or {all[^1]}";
    }

    private static string Takes(Form stated) => Resolve(stated) is var form ? Told(form) : "";

    private static string Told(Form form) => form.Kind switch
    {
        _ when form.Words is { } words => OneOf(words.Select(Word)),
        Kind.Object or Kind.Forms => "an object",
        Kind.Array => "a list",
        Kind.Text => "a text",
        Kind.Integer => "a whole number",
        Kind.Number => "a number",
        Kind.Flag => "true or false",
        Kind.Union => OneOf(form.Branches!.Select(Takes).Distinct()),
        _ => "a value",
    };

    private static string KindSaid(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => "an object",
        JsonValueKind.Array => "a list",
        JsonValueKind.String => "a text",
        JsonValueKind.Number => "a number",
        _ => "true or false",
    };
}
