using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed misc save blocks for Relumi saves: typed system/encounter blocks plus a generic JSON block editor.
/// </summary>
public sealed class MiscRelumi(SAVRelumi sav)
{
    private SAVRelumi SAV { get; } = sav;

    public SystemDataRelumi System { get; } = new(sav);
    public EncounterRelumi Encounter { get; } = new(sav);

    // Blocks backed by the synthetic slot buffer or read-only metadata; edit these through their own editors.
    private static readonly string[] ProtectedKeys = ["version", "playerParty", "boxTray", "azukariyaData"];

    /// <summary>
    /// Gets the raw JSON text of a <c>_saveData</c> block for the generic block view.
    /// </summary>
    public string GetBlockJson(string key)
    {
        if (SAV.SaveData[key] is { } node)
            return node.ToJsonString();
        return string.Empty;
    }

    /// <summary>
    /// Replaces one <c>_saveData</c> block from edited JSON text; untouched blocks and the lumi tree stay as read.
    /// </summary>
    public bool TrySetBlockJson(string key, string json, out string error)
    {
        error = string.Empty;
        if (Array.IndexOf(ProtectedKeys, key) >= 0)
        {
            error = $"The '{key}' block is read-only or edited by its own editor.";
            return false;
        }
        if (!SAV.SaveData.ContainsKey(key))
        {
            error = $"The '{key}' block does not exist in this save.";
            return false;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (JsonException ex)
        {
            error = $"Invalid JSON: {ex.Message}";
            return false;
        }
        if (node is null)
        {
            error = "The JSON value cannot be null.";
            return false;
        }
        if (JsonNode.DeepEquals(SAV.SaveData[key], node))
            return true;

        SAV.SaveData[key] = node;
        SAV.State.Edited = true;
        return true;
    }
}

/// <summary>
/// JSON-backed system timestamps for Relumi saves (<c>systemData</c>).
/// </summary>
public sealed class SystemDataRelumi(SAVRelumi sav)
{
    private SAVRelumi SAV { get; } = sav;
    private JsonObject? Data => SAV.SaveData["systemData"] as JsonObject;

    private static JsonObject CreateTime() => new() { ["saveCount"] = 0, ["timestmp"] = 0 };

    private static JsonObject CreateData()
    {
        var snapshot = new JsonArray();
        for (int i = 0; i < 208; i++)
            snapshot.Add(JsonValue.Create(0));
        return new JsonObject
        {
            ["StartTime"] = CreateTime(),
            ["SaveTime"] = CreateTime(),
            ["PenaltyTime"] = CreateTime(),
            ["DailyEventLastTime"] = CreateTime(),
            ["nxSnapshot"] = snapshot,
            ["fd_bgmEvnet"] = 0,
            ["reserved_long0"] = 0,
            ["reserved_long1"] = 0,
            ["reserved_long2"] = 0,
            ["reserved_long3"] = 0,
            ["reserved_long4"] = 0,
            ["reserved_long5"] = 0,
        };
    }

    private JsonObject EnsureData()
    {
        if (Data is JsonObject data)
            return data;
        data = CreateData();
        SAV.SaveData["systemData"] = data;
        return data;
    }

    private JsonObject? GetTime(string key) => Data?[key] as JsonObject;

    private JsonObject EnsureTime(string key)
    {
        var data = EnsureData();
        if (data[key] is JsonObject time)
            return time;
        time = CreateTime();
        data[key] = time;
        return time;
    }

    private uint GetCount(string key) => SAVRelumi.ReadUInt32(GetTime(key)?["saveCount"], 0);
    private void SetCount(string key, uint value) => RelumiJson.SetUInt32(SAV, GetTime(key), () => EnsureTime(key), "saveCount", value);

    private long GetTicks(string key) => SAVRelumi.ReadInt64(GetTime(key)?["timestmp"], 0);
    private void SetTicks(string key, long value) => RelumiJson.SetInt64(SAV, GetTime(key), () => EnsureTime(key), "timestmp", value);

    public uint CountStart { get => GetCount("StartTime"); set => SetCount("StartTime", value); }
    public long TicksStart { get => GetTicks("StartTime"); set => SetTicks("StartTime", value); }
    public uint CountLatest { get => GetCount("SaveTime"); set => SetCount("SaveTime", value); }
    public long TicksLatest { get => GetTicks("SaveTime"); set => SetTicks("SaveTime", value); }
    public uint CountPenalty { get => GetCount("PenaltyTime"); set => SetCount("PenaltyTime", value); }
    public long TicksPenalty { get => GetTicks("PenaltyTime"); set => SetTicks("PenaltyTime", value); }
    public uint CountDaily { get => GetCount("DailyEventLastTime"); set => SetCount("DailyEventLastTime", value); }
    public long TicksDaily { get => GetTicks("DailyEventLastTime"); set => SetTicks("DailyEventLastTime", value); }

    public uint FdBgmEvent
    {
        get => SAVRelumi.ReadUInt32(Data?["fd_bgmEvnet"], 0);
        set => RelumiJson.SetUInt32(SAV, Data, EnsureData, "fd_bgmEvnet", value);
    }
}

/// <summary>
/// JSON-backed encounter state for Relumi saves (<c>enc_sv_data</c>), including the two roamer records.
/// </summary>
public sealed class EncounterRelumi(SAVRelumi sav)
{
    public const int HoneyTreeCount = 21;
    public const int SwayGrassCount = 3;
    public const int MovePokeCount = 2;
    private const int RoamerMespritSpecies = 481;
    private const int RoamerCresseliaSpecies = 488;

    private SAVRelumi SAV { get; } = sav;
    private JsonObject? Data => SAV.SaveData["enc_sv_data"] as JsonObject;

    public readonly record struct HoneyTreeInfo(bool Spreaded, int Minutes, int TblMonsNo, int RareLv, int SwayLv);
    public readonly record struct SwayGrassInfo(int MonsNo, int Chain);
    public readonly record struct MovePokeInfo(int ZoneIDIndex, int RndSeed, int MonsNo, int Hp, int Lv, int Sick, int EncountStatus);

    private static JsonObject CreateHoneyTree() => new()
    {
        ["Spreaded"] = false,
        ["Minutes"] = 0,
        ["TblMonsNo"] = 0,
        ["RareLv"] = 0,
        ["SwayLv"] = 0,
    };

    private static JsonObject CreateSwayGrass() => new() { ["MonsNo"] = 0, ["Chain"] = 0 };

    private static JsonObject CreateMovePoke(int species) => new()
    {
        ["ZoneIDIndex"] = 0,
        ["RndSeed"] = 0,
        ["MonsNo"] = species,
        ["Hp"] = 0,
        ["Lv"] = 0,
        ["Sick"] = 0,
        ["EncountStatus"] = 0,
    };

    private static JsonObject CreateData()
    {
        var honey = new JsonArray();
        for (int i = 0; i < HoneyTreeCount; i++)
            honey.Add(CreateHoneyTree());
        var sway = new JsonArray();
        for (int i = 0; i < SwayGrassCount; i++)
            sway.Add(CreateSwayGrass());
        return new JsonObject
        {
            ["encountWalkCount"] = 0,
            ["SafariRandSeed"] = 0,
            ["GenerateRandSeed"] = 0,
            ["HillBackData"] = new JsonObject { ["TalkFlg"] = false, ["EncTblIdx1"] = 0, ["EncTblIdx2"] = 1 },
            ["HoneyTree"] = new JsonObject
            {
                ["LastUpdateMinutes"] = 0,
                ["TreeNo"] = 0,
                ["HoneyData"] = honey,
            },
            ["SwayGrassHist"] = new JsonObject { ["SwayGrassRec"] = sway },
            ["PlayerZoneHist"] = new JsonObject { ["BeforeZone"] = 0, ["OldZone"] = 0 },
            ["MovePokeData"] = new JsonArray { CreateMovePoke(RoamerMespritSpecies), CreateMovePoke(RoamerCresseliaSpecies) },
            ["GenerateValid"] = false,
            ["SprayCount"] = 0,
            ["SprayType"] = 0,
            ["BtlSearcherCharge"] = 100,
            ["PokeToreCharge"] = 50,
            ["VidroType"] = 0,
        };
    }

    private JsonObject EnsureData()
    {
        if (Data is JsonObject data)
            return data;
        data = CreateData();
        SAV.SaveData["enc_sv_data"] = data;
        return data;
    }

    private JsonObject? HillBack => Data?["HillBackData"] as JsonObject;
    private JsonObject EnsureHillBack() => RelumiJson.EnsureObject(EnsureData(), "HillBackData");

    private JsonObject? HoneyTree => Data?["HoneyTree"] as JsonObject;
    private JsonObject EnsureHoneyTree() => RelumiJson.EnsureObject(EnsureData(), "HoneyTree");

    private JsonObject? SwayGrass => Data?["SwayGrassHist"] as JsonObject;
    private JsonObject EnsureSwayGrass() => RelumiJson.EnsureObject(EnsureData(), "SwayGrassHist");

    private JsonObject? PlayerZoneHist => Data?["PlayerZoneHist"] as JsonObject;
    private JsonObject EnsurePlayerZoneHist() => RelumiJson.EnsureObject(EnsureData(), "PlayerZoneHist");

    private JsonArray? HoneyData => HoneyTree?["HoneyData"] as JsonArray;
    private JsonArray? SwayRec => SwayGrass?["SwayGrassRec"] as JsonArray;
    private JsonArray? MovePoke => Data?["MovePokeData"] as JsonArray;

    public int EncounterWalkCount
    {
        get => SAVRelumi.ReadInt(Data?["encountWalkCount"], 0);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "encountWalkCount", value);
    }

    public int SafariRandSeed
    {
        get => SAVRelumi.ReadInt(Data?["SafariRandSeed"], 0);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "SafariRandSeed", value);
    }

    public int GenerateRandSeed
    {
        get => SAVRelumi.ReadInt(Data?["GenerateRandSeed"], 0);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "GenerateRandSeed", value);
    }

    public bool HillTalkFlag
    {
        get => SAVRelumi.ReadBool(HillBack?["TalkFlg"], false);
        set => RelumiJson.SetBool(SAV, HillBack, EnsureHillBack, "TalkFlg", value);
    }

    public int HillEncTblIdx1
    {
        get => SAVRelumi.ReadInt(HillBack?["EncTblIdx1"], 0);
        set => RelumiJson.SetInt(SAV, HillBack, EnsureHillBack, "EncTblIdx1", value);
    }

    public int HillEncTblIdx2
    {
        get => SAVRelumi.ReadInt(HillBack?["EncTblIdx2"], 1);
        set => RelumiJson.SetInt(SAV, HillBack, EnsureHillBack, "EncTblIdx2", value, 1);
    }

    public long HoneyLastUpdateMinutes
    {
        get => SAVRelumi.ReadInt64(HoneyTree?["LastUpdateMinutes"], 0);
        set => RelumiJson.SetInt64(SAV, HoneyTree, EnsureHoneyTree, "LastUpdateMinutes", value);
    }

    public int HoneyTreeNo
    {
        get => SAVRelumi.ReadInt(HoneyTree?["TreeNo"], 0);
        set => RelumiJson.SetInt(SAV, HoneyTree, EnsureHoneyTree, "TreeNo", value);
    }

    public HoneyTreeInfo GetHoneyTree(int index)
    {
        Validate(index, HoneyTreeCount);
        var array = HoneyData;
        if (array is null || index >= array.Count || array[index] is not JsonObject entry)
            return new HoneyTreeInfo(false, 0, 0, 0, 0);
        return new HoneyTreeInfo(
            SAVRelumi.ReadBool(entry["Spreaded"], false),
            SAVRelumi.ReadInt(entry["Minutes"], 0),
            SAVRelumi.ReadInt(entry["TblMonsNo"], 0),
            SAVRelumi.ReadInt(entry["RareLv"], 0),
            SAVRelumi.ReadInt(entry["SwayLv"], 0));
    }

    public void SetHoneyTree(int index, HoneyTreeInfo value)
    {
        Validate(index, HoneyTreeCount);
        var current = GetHoneyTree(index);
        if (current == value)
            return;
        if (Data is null && value == default)
            return;

        var tree = EnsureHoneyTree();
        var array = RelumiJson.EnsureArray(tree, "HoneyData", () =>
        {
            var created = new JsonArray();
            for (int i = 0; i < HoneyTreeCount; i++)
                created.Add(CreateHoneyTree());
            return created;
        });
        while (array.Count <= index)
            array.Add(CreateHoneyTree());
        if (array[index] is not JsonObject entry)
        {
            entry = CreateHoneyTree();
            array[index] = entry;
        }
        RelumiJson.SetBool(SAV, entry, () => entry, "Spreaded", value.Spreaded);
        RelumiJson.SetInt(SAV, entry, () => entry, "Minutes", value.Minutes);
        RelumiJson.SetInt(SAV, entry, () => entry, "TblMonsNo", value.TblMonsNo);
        RelumiJson.SetInt(SAV, entry, () => entry, "RareLv", value.RareLv);
        RelumiJson.SetInt(SAV, entry, () => entry, "SwayLv", value.SwayLv);
    }

    public SwayGrassInfo GetSwayGrass(int index)
    {
        Validate(index, SwayGrassCount);
        var array = SwayRec;
        if (array is null || index >= array.Count || array[index] is not JsonObject entry)
            return new SwayGrassInfo(0, 0);
        return new SwayGrassInfo(SAVRelumi.ReadInt(entry["MonsNo"], 0), SAVRelumi.ReadInt(entry["Chain"], 0));
    }

    public void SetSwayGrass(int index, SwayGrassInfo value)
    {
        Validate(index, SwayGrassCount);
        if (GetSwayGrass(index) == value)
            return;
        if (Data is null && value == default)
            return;

        var sway = EnsureSwayGrass();
        var array = RelumiJson.EnsureArray(sway, "SwayGrassRec", () =>
        {
            var created = new JsonArray();
            for (int i = 0; i < SwayGrassCount; i++)
                created.Add(CreateSwayGrass());
            return created;
        });
        while (array.Count <= index)
            array.Add(CreateSwayGrass());
        if (array[index] is not JsonObject entry)
        {
            entry = CreateSwayGrass();
            array[index] = entry;
        }
        RelumiJson.SetInt(SAV, entry, () => entry, "MonsNo", value.MonsNo);
        RelumiJson.SetInt(SAV, entry, () => entry, "Chain", value.Chain);
    }

    public int BeforeZone
    {
        get => SAVRelumi.ReadInt(PlayerZoneHist?["BeforeZone"], 0);
        set => RelumiJson.SetInt(SAV, PlayerZoneHist, EnsurePlayerZoneHist, "BeforeZone", value);
    }

    public int OldZone
    {
        get => SAVRelumi.ReadInt(PlayerZoneHist?["OldZone"], 0);
        set => RelumiJson.SetInt(SAV, PlayerZoneHist, EnsurePlayerZoneHist, "OldZone", value);
    }

    private MovePokeInfo GetMovePokeDefault(int index)
        => new(0, 0, index == 0 ? RoamerMespritSpecies : RoamerCresseliaSpecies, 0, 0, 0, 0);

    public MovePokeInfo GetMovePokeData(int index)
    {
        Validate(index, MovePokeCount);
        var array = MovePoke;
        if (array is null || index >= array.Count || array[index] is not JsonObject entry)
            return GetMovePokeDefault(index);
        return new MovePokeInfo(
            SAVRelumi.ReadInt(entry["ZoneIDIndex"], 0),
            SAVRelumi.ReadInt(entry["RndSeed"], 0),
            SAVRelumi.ReadInt(entry["MonsNo"], 0),
            SAVRelumi.ReadInt(entry["Hp"], 0),
            SAVRelumi.ReadInt(entry["Lv"], 0),
            SAVRelumi.ReadInt(entry["Sick"], 0),
            SAVRelumi.ReadInt(entry["EncountStatus"], 0));
    }

    public void SetMovePokeData(int index, MovePokeInfo value)
    {
        Validate(index, MovePokeCount);
        if (GetMovePokeData(index) == value)
            return;
        if (Data is null && value == GetMovePokeDefault(index))
            return;

        var data = EnsureData();
        var array = RelumiJson.EnsureArray(data, "MovePokeData", () => new JsonArray
        {
            CreateMovePoke(RoamerMespritSpecies),
            CreateMovePoke(RoamerCresseliaSpecies),
        });
        while (array.Count < MovePokeCount)
            array.Add(CreateMovePoke(array.Count == 0 ? RoamerMespritSpecies : RoamerCresseliaSpecies));
        if (array[index] is not JsonObject entry)
        {
            entry = CreateMovePoke(value.MonsNo);
            array[index] = entry;
        }
        RelumiJson.SetInt(SAV, entry, () => entry, "ZoneIDIndex", value.ZoneIDIndex);
        RelumiJson.SetInt(SAV, entry, () => entry, "RndSeed", value.RndSeed);
        RelumiJson.SetInt(SAV, entry, () => entry, "MonsNo", value.MonsNo);
        RelumiJson.SetInt(SAV, entry, () => entry, "Hp", value.Hp);
        RelumiJson.SetInt(SAV, entry, () => entry, "Lv", value.Lv);
        RelumiJson.SetInt(SAV, entry, () => entry, "Sick", value.Sick);
        RelumiJson.SetInt(SAV, entry, () => entry, "EncountStatus", value.EncountStatus);
    }

    // Roamer status: 0 inactive, 1 roaming, 2 KOed, 3 captured.
    public int Roamer1Encount
    {
        get => GetMovePokeData(0).EncountStatus;
        set => SetMovePokeData(0, GetMovePokeData(0) with { EncountStatus = value });
    }

    public int Roamer2Encount
    {
        get => GetMovePokeData(1).EncountStatus;
        set => SetMovePokeData(1, GetMovePokeData(1) with { EncountStatus = value });
    }

    public bool GenerateValid
    {
        get => SAVRelumi.ReadBool(Data?["GenerateValid"], false);
        set => RelumiJson.SetBool(SAV, Data, EnsureData, "GenerateValid", value);
    }

    public int SprayCount
    {
        get => SAVRelumi.ReadInt(Data?["SprayCount"], 0);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "SprayCount", value);
    }

    public int SprayType
    {
        get => SAVRelumi.ReadInt(Data?["SprayType"], 0);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "SprayType", value);
    }

    public int VsSeekerCharge
    {
        get => SAVRelumi.ReadInt(Data?["BtlSearcherCharge"], 100);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "BtlSearcherCharge", value, 100);
    }

    public int PokeRadarCharge
    {
        get => SAVRelumi.ReadInt(Data?["PokeToreCharge"], 50);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "PokeToreCharge", value, 50);
    }

    public int FluteType
    {
        get => SAVRelumi.ReadInt(Data?["VidroType"], 0);
        set => RelumiJson.SetInt(SAV, Data, EnsureData, "VidroType", value);
    }

    private static void Validate(int index, int count)
    {
        if ((uint)index >= count)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Expected a number below {count}.");
    }
}
