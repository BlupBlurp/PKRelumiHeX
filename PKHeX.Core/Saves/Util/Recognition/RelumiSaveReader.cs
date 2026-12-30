using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// Detects and reads Relumi JSON save files (BDSP-based JSON saves with a <c>lumi</c> block).
/// </summary>
public sealed class RelumiSaveReader : ISaveReader
{
    // Relumi JSON saves are a few MB; cap at the generic 16 MiB limit used for file loading.
    private const int MaxSize = 0x100_0000;

    public bool IsRecognized(long dataLength) => dataLength is > 16 and <= MaxSize;

    public bool TryRead(Memory<byte> data, [NotNullWhen(true)] out SaveFile? result, string? path = null)
    {
        result = null;
        if (!TryParseRoot(data.Span, out var root))
            return false;

        var sav = new SAVRelumi(root);
        if (!string.IsNullOrEmpty(path))
            sav.Metadata.SetExtraInfo(path);
        result = sav;
        return true;
    }

    private static bool TryParseRoot(ReadOnlySpan<byte> data, [NotNullWhen(true)] out JsonObject? root)
    {
        root = null;
        // Reject non-object files cheaply before invoking the JSON parser.
        int start = 0;
        while (start < data.Length && data[start] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
            start++;
        if (start == data.Length || data[start] != (byte)'{')
            return false;

        try
        {
            var node = JsonNode.Parse(data[start..]);
            if (node is not JsonObject obj)
                return false;
            if (!IsRelumiStructure(obj))
                return false;
            root = obj;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    // Require the Relumi container plus real save contents so unrelated JSON files are not claimed.
    private static bool IsRelumiStructure(JsonObject root)
    {
        if (root["playerWork"] is not JsonObject playerWork)
            return false;
        if (playerWork["_saveData"] is not JsonObject saveData)
            return false;
        if (root["lumi"] is not JsonObject lumi)
            return false;
        bool hasStorage = saveData["playerParty"] is JsonObject || saveData["boxTray"] is JsonArray;
        bool hasDexForms = lumi["dexForms"] is JsonArray;
        return hasStorage || hasDexForms;
    }
}
