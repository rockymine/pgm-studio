using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using System.Buffers;
using System.Text;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Build;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export;

/// <summary>
/// <see cref="WorldBuilder.Build"/>, built once per distinct pair of documents and shared by every caller that
/// asks for the same world — a render, a walk, the columns and the export of one board are one build.
/// <para>The key is the layout, the intent as it serializes, the stage and the places. Every <c>[JsonIgnore]</c> on the intent's types
/// is derived from the fields beside it, so the serialized form carries everything the build reads.</para>
/// <para><b>A shared world is read, never written.</b> A caller that stamps onto a world builds its own with
/// <see cref="WorldBuilder.Build"/>.</para>
/// </summary>
public static class BuiltWorlds
{
    /// <summary>The board being read and the few it was compared against.</summary>
    private static readonly Remembered<BuiltWorld> Worlds = new(capacity: 4);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The world the documents build, kept for whoever asks for it next.</summary>
    /// <param name="layoutJson">The sketch layout.</param>
    /// <param name="intent">The game settings.</param>
    /// <param name="stage">The stage it is built to, or null; an unknown one throws.</param>
    /// <param name="placesJson">The map's places document, or null.</param>
    /// <param name="pastRefusals">Whether the build goes on past a refusal.</param>
    public static BuiltWorld Of(string layoutJson, MapIntent intent, string? stage = null, string? placesJson = null, bool pastRefusals = false)
    {
        var key = new ArrayBufferWriter<byte>(layoutJson.Length + 2048);
        Compact(layoutJson, key);
        key.Write<byte>([0]);
        key.Write(JsonSerializer.SerializeToUtf8Bytes(intent, Json));
        key.Write<byte>([0]);
        if (stage is not null) key.Write(Encoding.UTF8.GetBytes(stage));
        key.Write<byte>([0]);
        if (placesJson is not null) Compact(placesJson, key);
        key.Write<byte>([0, (byte)(pastRefusals ? 1 : 0)]);
        return Worlds.Of(key.WrittenSpan, () => stage is null
            ? WorldBuilder.BuildOn(PieceReader.Read(layoutJson, intent, placesJson) is var map && pastRefusals
                ? map with { Options = map.Options with { PastRefusals = true } } : map)
            : StagedWorld.BuildAt(layoutJson, intent, stage, placesJson));
    }

    /// <summary>The layout with its insignificant whitespace taken out, so the stored document and the same
    /// document posted back pretty-printed are one world. Property order, repeated names and every number's
    /// own spelling are kept; text that is not JSON is keyed as it stands.</summary>
    private static void Compact(string layoutJson, IBufferWriter<byte> into)
    {
        try
        {
            using var document = JsonDocument.Parse(layoutJson);
            using var writer = new Utf8JsonWriter(into);
            document.WriteTo(writer);
        }
        catch (JsonException)
        {
            into.Write(Encoding.UTF8.GetBytes(layoutJson));
        }
    }
}
