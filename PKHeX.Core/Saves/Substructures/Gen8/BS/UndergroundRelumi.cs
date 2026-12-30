using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed underground data for Relumi saves (<c>saveUgItem</c>, <c>ugSaveData</c>, <c>ugCountRecord</c>).
/// </summary>
public sealed class UndergroundRelumi(SAVRelumi sav) : IUndergroundItems8b
{
    public const int ItemSaveSize = UndergroundItemList8b.ItemSaveSize; // 999 editable item slots
    public const int ItemArrayCount = 5000;
    public const int DigPointCount = 10;
    public const int EncounterCount = 15;
    public const int FriendCount = 100;
    public const int TrainerCount = 100;
    public const int StatueCount = 30;

    private SAVRelumi SAV { get; } = sav;
    private JsonArray? UgItems => SAV.SaveData["saveUgItem"] as JsonArray;
    private JsonObject? UgData => SAV.SaveData["ugSaveData"] as JsonObject;
    private JsonObject? CountData => SAV.SaveData["ugCountRecord"] as JsonObject;

    #region saveUgItem

    private static JsonObject CreateItemEntry() => new()
    {
        ["Count"] = 0,
        ["VanishNew"] = false,
        ["FavoriteFlag"] = false,
    };

    private JsonArray EnsureItems()
    {
        if (UgItems is JsonArray array)
        {
            // Grow only with default entries when an edit reaches beyond the existing array.
            while (array.Count < ItemArrayCount)
                array.Add(CreateItemEntry());
            return array;
        }
        array = new JsonArray();
        for (int i = 0; i < ItemArrayCount; i++)
            array.Add(CreateItemEntry());
        SAV.SaveData["saveUgItem"] = array;
        return array;
    }

    // Convert the JSON entries into the 12-byte binary layout used by UndergroundItem8b.
    private static byte[] BuildItemBuffer(JsonArray? items)
    {
        var data = new byte[ItemSaveSize * UndergroundItem8b.SIZE];
        if (items is null)
            return data;
        int count = Math.Min(items.Count, ItemSaveSize);
        for (int i = 0; i < count; i++)
        {
            if (items[i] is not JsonObject entry)
                continue;
            var span = data.AsSpan(i * UndergroundItem8b.SIZE, UndergroundItem8b.SIZE);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(span, SAVRelumi.ReadInt(entry["Count"], 0));
            // JSON VanishNew is the inverse of the binary hide-new flag.
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(span[4..], SAVRelumi.ReadBool(entry["VanishNew"], false) ? 0u : 1u);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(span[8..], SAVRelumi.ReadBool(entry["FavoriteFlag"], false) ? 1u : 0u);
        }
        return data;
    }

    /// <summary>
    /// Reads the 999 editable underground item entries; slots beyond the JSON array read as empty.
    /// </summary>
    public IReadOnlyList<UndergroundItem8b> ReadItems()
    {
        var data = BuildItemBuffer(UgItems);
        var result = new UndergroundItem8b[ItemSaveSize];
        for (int i = 0; i < result.Length; i++)
            result[i] = new UndergroundItem8b(data, i);
        return result;
    }

    /// <summary>
    /// Writes only changed underground item entries back to <c>saveUgItem</c>, preserving entries 999 and above.
    /// </summary>
    public void WriteItems(IReadOnlyList<UndergroundItem8b> items)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(items.Count, ItemSaveSize);
        var old = BuildItemBuffer(UgItems);
        var updated = new byte[old.Length];
        old.CopyTo(updated, 0);
        foreach (var item in items)
            item.Write(updated);
        if (updated.AsSpan().SequenceEqual(old))
            return;

        var array = EnsureItems();
        for (int i = 0; i < ItemSaveSize; i++)
        {
            int offset = i * UndergroundItem8b.SIZE;
            if (updated.AsSpan(offset, UndergroundItem8b.SIZE).SequenceEqual(old.AsSpan(offset, UndergroundItem8b.SIZE)))
                continue;

            var item = new UndergroundItem8b(updated, i);
            if (array[i] is not JsonObject entry)
            {
                entry = CreateItemEntry();
                array[i] = entry;
            }
            RelumiJson.SetInt(SAV, entry, () => entry, "Count", item.Count);
            RelumiJson.SetBool(SAV, entry, () => entry, "VanishNew", !item.HideNewFlag);
            RelumiJson.SetBool(SAV, entry, () => entry, "FavoriteFlag", item.IsFavoriteFlag);
        }
    }

    #endregion

    #region ugSaveData

    private static JsonObject CreateLocation() => new()
    {
        ["zoneID"] = 0,
        ["posX"] = 0f,
        ["posY"] = 0f,
        ["posZ"] = 0f,
        ["dir"] = 0,
    };

    private static JsonObject CreateStatue() => new()
    {
        ["statueId"] = 0,
        ["pedestalId"] = 0,
        ["posX"] = 0,
        ["posY"] = 0,
        ["dir"] = 0,
    };

    private static JsonObject CreateUgData()
    {
        var digPoints = new JsonArray();
        var encountered = new JsonArray();
        var positions = new JsonArray();
        for (int i = 0; i < EncounterCount; i++)
        {
            encountered.Add(new JsonObject { ["buffer"] = new JsonArray() });
            positions.Add(new JsonObject { ["x"] = 0f, ["y"] = 0f, ["z"] = 0f });
        }

        var statues = new JsonArray();
        for (int i = 0; i < StatueCount; i++)
            statues.Add(CreateStatue());

        var talked = new JsonArray();
        for (int i = 0; i < TrainerCount; i++)
            talked.Add(JsonValue.Create(0));

        return new JsonObject
        {
            ["ReturnZoneID"] = 0,
            ["ReturnGridPosX"] = 0,
            ["ReturnPosY"] = 0,
            ["ReturnGridPosZ"] = 0,
            ["ReturnZenmetsu_Ground"] = CreateLocation(),
            ["DigPoints"] = digPoints,
            ["EncountPokes"] = encountered,
            ["EncountPokePositions"] = positions,
            ["ReturnUgZoneID"] = 0,
            ["ugRecord"] = new JsonObject
            {
                ["talkPlayerDataID"] = 0,
                ["talkPlayerCount"] = 0,
                ["myBase"] = new JsonObject
                {
                    ["zoneID"] = 0,
                    ["posX"] = 0,
                    ["posY"] = 0,
                    ["direction"] = 0,
                    ["expansionStatus"] = 0,
                    ["goodCount"] = 0,
                    ["ugStoneStatue"] = statues,
                    ["isEnable"] = false,
                },
            },
            ["FriendPlayerList"] = new JsonArray(),
            ["OtherPlayerList"] = new JsonArray(),
            ["TalkedNPCsID"] = talked,
        };
    }

    private JsonObject EnsureUgData()
    {
        if (UgData is JsonObject data)
            return data;
        data = CreateUgData();
        SAV.SaveData["ugSaveData"] = data;
        return data;
    }

    private JsonObject? Ground => UgData?["ReturnZenmetsu_Ground"] as JsonObject;

    private JsonObject EnsureGround()
    {
        var ug = EnsureUgData();
        if (ug["ReturnZenmetsu_Ground"] is JsonObject ground)
            return ground;
        ground = CreateLocation();
        ug["ReturnZenmetsu_Ground"] = ground;
        return ground;
    }

    private JsonObject? UgRecord => UgData?["ugRecord"] as JsonObject;

    private JsonObject EnsureUgRecord()
    {
        var ug = EnsureUgData();
        if (ug["ugRecord"] is JsonObject record)
            return record;
        record = new JsonObject { ["talkPlayerDataID"] = 0, ["talkPlayerCount"] = 0, ["myBase"] = new JsonObject() };
        ug["ugRecord"] = record;
        return record;
    }

    private JsonArray? TalkedNpcs => UgData?["TalkedNPCsID"] as JsonArray;

    /// <summary>Count of non-zero talked NPC entries (Spiritomb progress, max 32).</summary>
    public int TalkedNPC
    {
        get
        {
            var array = TalkedNpcs;
            if (array is null)
                return 0;
            int count = 0;
            int max = Math.Min(array.Count, TrainerCount);
            for (int i = 0; i < max; i++)
            {
                if (SAVRelumi.ReadInt(array[i], 0) != 0)
                    count++;
            }
            return count;
        }
    }

    /// <summary>Gets a talked NPC marker byte.</summary>
    public byte GetNPCSeen(int index)
    {
        if ((uint)index >= TrainerCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        var array = TalkedNpcs;
        if (array is null || index >= array.Count)
            return 0;
        return (byte)Math.Clamp(SAVRelumi.ReadInt(array[index], 0), 0, byte.MaxValue);
    }

    /// <summary>Sets a talked NPC marker byte, growing the canonical array only for a non-zero value.</summary>
    public void SetNPCSeen(int index, byte value)
    {
        if ((uint)index >= TrainerCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (GetNPCSeen(index) == value)
            return;
        if (UgData is null && value == 0)
            return;

        var ug = EnsureUgData();
        if (ug["TalkedNPCsID"] is not JsonArray array)
        {
            array = new JsonArray();
            for (int i = 0; i < TrainerCount; i++)
                array.Add(JsonValue.Create(0));
            ug["TalkedNPCsID"] = array;
        }
        else if (index >= array.Count)
        {
            if (value == 0)
                return;
            while (array.Count <= index)
                array.Add(JsonValue.Create(0));
        }
        array[index] = JsonValue.Create((int)value);
        SAV.State.Edited = true;
    }

    public int ReturnZoneID
    {
        get => SAVRelumi.ReadInt(UgData?["ReturnZoneID"], 0);
        set => RelumiJson.SetInt(SAV, UgData, EnsureUgData, "ReturnZoneID", value);
    }

    public int ReturnGridPositionX
    {
        get => SAVRelumi.ReadInt(UgData?["ReturnGridPosX"], 0);
        set => RelumiJson.SetInt(SAV, UgData, EnsureUgData, "ReturnGridPosX", value);
    }

    public int ReturnGridPositionY
    {
        get => SAVRelumi.ReadInt(UgData?["ReturnPosY"], 0);
        set => RelumiJson.SetInt(SAV, UgData, EnsureUgData, "ReturnPosY", value);
    }

    public int ReturnGridPositionZ
    {
        get => SAVRelumi.ReadInt(UgData?["ReturnGridPosZ"], 0);
        set => RelumiJson.SetInt(SAV, UgData, EnsureUgData, "ReturnGridPosZ", value);
    }

    public int ReturnUgZoneID
    {
        get => SAVRelumi.ReadInt(UgData?["ReturnUgZoneID"], 0);
        set => RelumiJson.SetInt(SAV, UgData, EnsureUgData, "ReturnUgZoneID", value);
    }

    public int ZenmetsuZoneID
    {
        get => SAVRelumi.ReadInt(Ground?["zoneID"], 0);
        set => RelumiJson.SetInt(SAV, Ground, EnsureGround, "zoneID", value);
    }

    public float ZenmetsuPositionX
    {
        get => SAVRelumi.ReadSingle(Ground?["posX"], 0);
        set => RelumiJson.SetSingle(SAV, Ground, EnsureGround, "posX", value);
    }

    public float ZenmetsuPositionY
    {
        get => SAVRelumi.ReadSingle(Ground?["posY"], 0);
        set => RelumiJson.SetSingle(SAV, Ground, EnsureGround, "posY", value);
    }

    public float ZenmetsuPositionZ
    {
        get => SAVRelumi.ReadSingle(Ground?["posZ"], 0);
        set => RelumiJson.SetSingle(SAV, Ground, EnsureGround, "posZ", value);
    }

    public int ZenmetsuDirection
    {
        get => SAVRelumi.ReadInt(Ground?["dir"], 0);
        set => RelumiJson.SetInt(SAV, Ground, EnsureGround, "dir", value);
    }

    public uint TalkPlayerDataID
    {
        get => SAVRelumi.ReadUInt32(UgRecord?["talkPlayerDataID"], 0);
        set => RelumiJson.SetUInt32(SAV, UgRecord, EnsureUgRecord, "talkPlayerDataID", value);
    }

    public uint TalkPlayerCount
    {
        get => SAVRelumi.ReadUInt32(UgRecord?["talkPlayerCount"], 0);
        set => RelumiJson.SetUInt32(SAV, UgRecord, EnsureUgRecord, "talkPlayerCount", value);
    }

    #endregion

    #region ugCountRecord

    private static JsonObject CreateCountRecord() => new()
    {
        ["DigFossilPlayCount"] = 0,
        ["NumStatueBroadcastOnTV"] = 0,
        ["NumTimesSecretBaseBroadcastOnTVWereLiked"] = 0,
        ["SomeoneSecretBaseLikeCount"] = 0,
        ["NumSuccessfulLightStoneSearches"] = 0,
        ["reserved_long01"] = 0,
        ["reserved_long02"] = 0,
    };

    private JsonObject EnsureCountData()
    {
        if (CountData is JsonObject data)
            return data;
        data = CreateCountRecord();
        SAV.SaveData["ugCountRecord"] = data;
        return data;
    }

    public int DigFossilPlayCount
    {
        get => SAVRelumi.ReadInt(CountData?["DigFossilPlayCount"], 0);
        set => RelumiJson.SetInt(SAV, CountData, EnsureCountData, "DigFossilPlayCount", value);
    }

    public int NumStatueBroadcastOnTV
    {
        get => SAVRelumi.ReadInt(CountData?["NumStatueBroadcastOnTV"], 0);
        set => RelumiJson.SetInt(SAV, CountData, EnsureCountData, "NumStatueBroadcastOnTV", value);
    }

    public int NumTimesSecretBaseBroadcastOnTVWereLiked
    {
        get => SAVRelumi.ReadInt(CountData?["NumTimesSecretBaseBroadcastOnTVWereLiked"], 0);
        set => RelumiJson.SetInt(SAV, CountData, EnsureCountData, "NumTimesSecretBaseBroadcastOnTVWereLiked", value);
    }

    public int SomeoneSecretBaseLikeCount
    {
        get => SAVRelumi.ReadInt(CountData?["SomeoneSecretBaseLikeCount"], 0);
        set => RelumiJson.SetInt(SAV, CountData, EnsureCountData, "SomeoneSecretBaseLikeCount", value);
    }

    public int NumSuccessfulLightStoneSearches
    {
        get => SAVRelumi.ReadInt(CountData?["NumSuccessfulLightStoneSearches"], 0);
        set => RelumiJson.SetInt(SAV, CountData, EnsureCountData, "NumSuccessfulLightStoneSearches", value);
    }

    public long Reserved1
    {
        get => SAVRelumi.ReadInt64(CountData?["reserved_long01"], 0);
        set => RelumiJson.SetInt64(SAV, CountData, EnsureCountData, "reserved_long01", value);
    }

    public long Reserved2
    {
        get => SAVRelumi.ReadInt64(CountData?["reserved_long02"], 0);
        set => RelumiJson.SetInt64(SAV, CountData, EnsureCountData, "reserved_long02", value);
    }

    #endregion
}
