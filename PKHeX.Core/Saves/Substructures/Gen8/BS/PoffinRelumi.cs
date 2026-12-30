using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed poffin storage for Relumi saves (<c>poffinSaveData</c>).
/// </summary>
public sealed class PoffinRelumi(SAVRelumi sav) : IPoffinList8b
{
    public const int PoffinCount = PoffinSaveData8b.COUNT_POFFIN;
    private const int FlavorCount = 5;

    private SAVRelumi SAV { get; } = sav;
    private JsonObject? Data => SAV.SaveData["poffinSaveData"] as JsonObject;
    private JsonArray? Poffins => Data?["Poffins"] as JsonArray;

    private static JsonObject CreatePoffinEntry() => new()
    {
        ["MstID"] = 255,
        ["Level"] = 0,
        ["Taste"] = 0,
        ["IsNew"] = false,
        ["Flavor"] = new JsonArray(),
    };

    private JsonObject EnsureData()
    {
        if (Data is JsonObject data)
            return data;
        var poffins = new JsonArray();
        for (int i = 0; i < PoffinCount; i++)
            poffins.Add(CreatePoffinEntry());
        data = new JsonObject
        {
            ["Poffins"] = poffins,
            ["CookingCount"] = 0,
        };
        SAV.SaveData["poffinSaveData"] = data;
        return data;
    }

    // Rebuild the 16-byte Poffin8b layout from a JSON entry; empty slots use MstID 255 (null poffin).
    private static byte[] BuildPoffinBuffer(JsonObject? entry)
    {
        var raw = new byte[Poffin8b.SIZE];
        if (entry is null)
        {
            raw[0] = 255;
            return raw;
        }

        raw[0] = (byte)Math.Clamp(SAVRelumi.ReadInt(entry["MstID"], 255), 0, byte.MaxValue);
        raw[1] = (byte)Math.Clamp(SAVRelumi.ReadInt(entry["Level"], 0), 0, byte.MaxValue);
        raw[2] = (byte)Math.Clamp(SAVRelumi.ReadInt(entry["Taste"], 0), 0, byte.MaxValue);
        if (SAVRelumi.ReadBool(entry["IsNew"], false))
            raw[4] = 1;
        if (entry["Flavor"] is JsonArray flavors)
        {
            int count = Math.Min(flavors.Count, FlavorCount);
            for (int i = 0; i < count; i++)
                raw[8 + i] = (byte)Math.Clamp(SAVRelumi.ReadInt(flavors[i], 0), 0, byte.MaxValue);
        }
        return raw;
    }

    /// <summary>
    /// Reads all 100 poffins; missing entries read as null poffins (MstID 255).
    /// </summary>
    public Poffin8b[] GetPoffins()
    {
        var array = Poffins;
        var result = new Poffin8b[PoffinCount];
        for (int i = 0; i < result.Length; i++)
        {
            var entry = array is not null && i < array.Count ? array[i] as JsonObject : null;
            result[i] = new Poffin8b(BuildPoffinBuffer(entry));
        }
        return result;
    }

    /// <summary>
    /// Writes only changed poffin entries back to <c>poffinSaveData</c>, keeping the original slot order.
    /// </summary>
    public void SetPoffins(IReadOnlyCollection<Poffin8b> value)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(value.Count, PoffinCount);
        var items = new Poffin8b[PoffinCount];
        int index = 0;
        foreach (var poffin in value)
            items[index++] = poffin;

        var oldBuffers = new byte[PoffinCount][];
        var newBuffers = new byte[PoffinCount][];
        var array = Poffins;
        bool changed = false;
        for (int i = 0; i < PoffinCount; i++)
        {
            var entry = array is not null && i < array.Count ? array[i] as JsonObject : null;
            var oldBuffer = BuildPoffinBuffer(entry);
            var newBuffer = new byte[Poffin8b.SIZE];
            items[i].CopyTo(newBuffer);
            oldBuffers[i] = oldBuffer;
            newBuffers[i] = newBuffer;
            if (!newBuffer.AsSpan().SequenceEqual(oldBuffer))
                changed = true;
        }
        if (!changed)
            return;

        var data = EnsureData();
        array = RelumiJson.EnsureArray(data, "Poffins", () =>
        {
            var created = new JsonArray();
            for (int i = 0; i < PoffinCount; i++)
                created.Add(CreatePoffinEntry());
            return created;
        });
        while (array.Count < PoffinCount)
            array.Add(CreatePoffinEntry());

        for (int i = 0; i < PoffinCount; i++)
        {
            if (newBuffers[i].AsSpan().SequenceEqual(oldBuffers[i]))
                continue;
            if (array[i] is not JsonObject entry)
            {
                entry = CreatePoffinEntry();
                array[i] = entry;
            }
            WritePoffin(entry, newBuffers[i]);
        }
    }

    private void WritePoffin(JsonObject entry, byte[] raw)
    {
        RelumiJson.SetInt(SAV, entry, () => entry, "MstID", raw[0], 255);
        RelumiJson.SetInt(SAV, entry, () => entry, "Level", raw[1]);
        RelumiJson.SetInt(SAV, entry, () => entry, "Taste", raw[2]);
        RelumiJson.SetBool(SAV, entry, () => entry, "IsNew", raw[4] == 1);

        // Keep the empty Flavor array for null poffins; store the 5 flavor bytes once any flavor is set.
        bool hasFlavor = raw.AsSpan(8, FlavorCount).IndexOfAnyExcept((byte)0) >= 0;
        var flavors = entry["Flavor"] as JsonArray;
        if (!hasFlavor && (flavors is null || flavors.Count == 0))
            return;
        if (flavors is null)
        {
            flavors = new JsonArray();
            entry["Flavor"] = flavors;
        }
        while (flavors.Count < FlavorCount)
            flavors.Add(JsonValue.Create(0));
        for (int i = 0; i < FlavorCount; i++)
        {
            int value = raw[8 + i];
            if (SAVRelumi.TryReadInt(flavors[i], out var current) && current == value)
                continue;
            flavors[i] = JsonValue.Create(value);
            SAV.State.Edited = true;
        }
    }

    public int CookingCount
    {
        get => SAVRelumi.ReadInt(Data?["CookingCount"], 0);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "CookingCount", value);
    }
}
