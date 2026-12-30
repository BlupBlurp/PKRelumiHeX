using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed seal sticker counts for Relumi saves (<c>saveSeal</c>).
/// </summary>
public sealed class SealListRelumi(SAVRelumi sav) : ISealList8b
{
    public const int SealSaveSize = SealList8b.SealSaveSize;
    private const int EntrySize = 12;

    private SAVRelumi SAV { get; } = sav;
    private JsonArray? Seals => SAV.SaveData["saveSeal"] as JsonArray;

    private static JsonObject CreateEntry() => new()
    {
        ["IsGet"] = false,
        ["Count"] = 0,
        ["TotalCount"] = 0,
    };

    private JsonArray EnsureSeals()
    {
        if (Seals is JsonArray array)
        {
            while (array.Count < SealSaveSize)
                array.Add(CreateEntry());
            return array;
        }
        array = new JsonArray();
        for (int i = 0; i < SealSaveSize; i++)
            array.Add(CreateEntry());
        SAV.SaveData["saveSeal"] = array;
        return array;
    }

    // Convert the JSON entries into the 12-byte binary layout used by SealSticker8b.
    private static byte[] BuildBuffer(JsonArray? items)
    {
        var data = new byte[SealSaveSize * EntrySize];
        if (items is null)
            return data;
        int count = Math.Min(items.Count, SealSaveSize);
        for (int i = 0; i < count; i++)
        {
            if (items[i] is not JsonObject entry)
                continue;
            var span = data.AsSpan(i * EntrySize, EntrySize);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(span, SAVRelumi.ReadBool(entry["IsGet"], false) ? 1u : 0u);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span[4..], SAVRelumi.ReadInt(entry["Count"], 0));
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span[8..], SAVRelumi.ReadInt(entry["TotalCount"], 0));
        }
        return data;
    }

    /// <summary>
    /// Reads all 200 seal sticker entries; missing entries read as empty.
    /// </summary>
    public IReadOnlyList<SealSticker8b> ReadItems()
    {
        var data = BuildBuffer(Seals);
        var result = new SealSticker8b[SealSaveSize];
        for (int i = 0; i < result.Length; i++)
            result[i] = new SealSticker8b(data, i);
        return result;
    }

    /// <summary>
    /// Writes only changed seal sticker entries back to <c>saveSeal</c>.
    /// </summary>
    public void WriteItems(IReadOnlyList<SealSticker8b> items)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(items.Count, SealSaveSize);
        var old = BuildBuffer(Seals);
        var updated = new byte[old.Length];
        old.CopyTo(updated, 0);
        foreach (var item in items)
            item.Write(updated);
        if (updated.AsSpan().SequenceEqual(old))
            return;

        var array = EnsureSeals();
        for (int i = 0; i < SealSaveSize; i++)
        {
            int offset = i * EntrySize;
            if (updated.AsSpan(offset, EntrySize).SequenceEqual(old.AsSpan(offset, EntrySize)))
                continue;

            var item = new SealSticker8b(updated, i);
            if (array[i] is not JsonObject entry)
            {
                entry = CreateEntry();
                array[i] = entry;
            }
            RelumiJson.SetBool(SAV, entry, () => entry, "IsGet", item.IsGet);
            RelumiJson.SetInt(SAV, entry, () => entry, "Count", item.Count);
            RelumiJson.SetInt(SAV, entry, () => entry, "TotalCount", item.TotalCount);
        }
    }
}

/// <summary>
/// JSON-backed ball capsule metadata for Relumi saves (<c>ballDecoData</c>, <c>ballDecoExtraData</c>).
/// </summary>
public sealed class BallDecoRelumi(SAVRelumi sav)
{
    public const int CapsuleCountMax = SealBallDecoData8b.COUNT_CAPSULE;
    public const int AttachCount = 99;
    public const int AffixSealCount = 20;

    private SAVRelumi SAV { get; } = sav;
    private JsonObject? Data => SAV.SaveData["ballDecoData"] as JsonObject;
    private JsonObject? Extra => SAV.SaveData["ballDecoExtraData"] as JsonObject;

    private static JsonObject CreateAffixSeal() => new()
    {
        ["SealId"] = 0,
        ["PositionX"] = 0,
        ["PositionY"] = 0,
        ["PositionZ"] = 0,
    };

    private static JsonObject CreateCapsule()
    {
        var seals = new JsonArray();
        for (int i = 0; i < AffixSealCount; i++)
            seals.Add(CreateAffixSeal());
        return new JsonObject
        {
            ["AttachPokemonId"] = 0,
            ["AttachPersonalRnd"] = 0,
            ["Is3DEditMode"] = false,
            ["IsAppliedTemplate"] = false,
            ["AffixSealCount"] = 0,
            ["AffixSealDatas"] = seals,
        };
    }

    private static JsonObject CreateData()
    {
        var capsules = new JsonArray();
        for (int i = 0; i < CapsuleCountMax; i++)
            capsules.Add(CreateCapsule());
        return new JsonObject
        {
            ["CapsuleCount"] = 0,
            ["CapsuleDatas"] = capsules,
        };
    }

    private JsonObject EnsureData()
    {
        if (Data is JsonObject data)
            return data;
        data = CreateData();
        SAV.SaveData["ballDecoData"] = data;
        return data;
    }

    private static JsonArray CreateAttachArray()
    {
        var array = new JsonArray();
        for (int i = 0; i < AttachCount; i++)
            array.Add(JsonValue.Create(-1));
        return array;
    }

    private static JsonObject CreateExtra() => new()
    {
        ["AttachCapsuleTrays"] = CreateAttachArray(),
        ["AttachCapsulePositions"] = CreateAttachArray(),
    };

    private JsonObject EnsureExtra()
    {
        if (Extra is JsonObject extra)
            return extra;
        extra = CreateExtra();
        SAV.SaveData["ballDecoExtraData"] = extra;
        return extra;
    }

    public int CapsuleCount
    {
        get => Math.Clamp(SAVRelumi.ReadInt(Data?["CapsuleCount"], 0), 0, CapsuleCountMax);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "CapsuleCount", Math.Clamp(value, 0, CapsuleCountMax));
    }

    private int GetAttach(string key, int index)
    {
        if ((uint)index >= AttachCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (Extra?[key] is not JsonArray array || index >= array.Count)
            return -1;
        return SAVRelumi.ReadInt(array[index], -1);
    }

    private void SetAttach(string key, int index, int value)
    {
        if ((uint)index >= AttachCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        var array = Extra?[key] as JsonArray;
        if (array is not null && index < array.Count && SAVRelumi.ReadInt(array[index], -1) == value)
            return;
        if (Extra is null && value == -1)
            return;
        if (array is null && value == -1)
            return;

        var extra = EnsureExtra();
        array = RelumiJson.EnsureArray(extra, key, CreateAttachArray);
        // Pad with default entries instead of shrinking or reordering existing headers.
        while (array.Count <= index)
            array.Add(JsonValue.Create(-1));
        array[index] = JsonValue.Create(value);
        SAV.State.Edited = true;
    }

    public int GetAttachCapsuleTray(int index) => GetAttach("AttachCapsuleTrays", index);
    public void SetAttachCapsuleTray(int index, int value) => SetAttach("AttachCapsuleTrays", index, value);
    public int GetAttachCapsulePosition(int index) => GetAttach("AttachCapsulePositions", index);
    public void SetAttachCapsulePosition(int index, int value) => SetAttach("AttachCapsulePositions", index, value);
}
