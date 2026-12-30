using System;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed box layout and battle team data for Relumi saves (<c>boxData</c>).
/// </summary>
public sealed class BoxLayoutRelumi : IBoxDetailName, IBoxDetailWallpaper
{
    public const int BoxCount = 80;
    public const int TeamCount = 6;
    public const int TeamSlotCount = 6;
    public const int BoxNameMaxLength = 17;
    public const int TeamNameMaxLength = 11;
    public const int WallpaperCount = 40; // 32 BDSP designs plus 8 Relumi box designs.
    private const int TeamPosNone = 0xFFFF;

    private readonly SAVRelumi SAV;

    /// <summary>Flat box slot indexes referenced by each of the six battle teams.</summary>
    public readonly int[] TeamSlots = new int[TeamCount * TeamSlotCount];
    private readonly int[] initialTeamSlots = new int[TeamCount * TeamSlotCount];

    public BoxLayoutRelumi(SAVRelumi sav)
    {
        SAV = sav;
        Reload();
    }

    private JsonObject? BoxData => SAV.SaveData["boxData"] as JsonObject;

    // Re-read battle team slots and their baseline so exports only write changed pointers.
    public void Reload()
    {
        var array = BoxData?["teamPos"] as JsonArray;
        for (int i = 0; i < TeamSlots.Length; i++)
        {
            int raw = array is not null && i < array.Count ? SAVRelumi.ReadInt(array[i], TeamPosNone) : TeamPosNone;
            TeamSlots[i] = DecodeTeamPos(raw);
            initialTeamSlots[i] = TeamSlots[i];
        }
    }

    private int DecodeTeamPos(int raw)
    {
        if (raw < 0 || raw >= 0x8000)
            return -1;
        int box = raw >> 8;
        int slot = raw & 0xFF;
        if (box >= BoxCount || slot >= SAV.BoxSlotCount)
            return -1;
        return (box * SAV.BoxSlotCount) + slot;
    }

    // Write the current team slot indexes back to boxData.teamPos when a move or swap changed them.
    public void SaveBattleTeams()
    {
        bool changed = false;
        for (int i = 0; i < TeamSlots.Length; i++)
        {
            if (TeamSlots[i] != initialTeamSlots[i])
            {
                changed = true;
                break;
            }
        }
        if (!changed)
            return;

        var box = EnsureBoxData();
        if (box["teamPos"] is not JsonArray array)
        {
            array = CreateTeamPosArray();
            box["teamPos"] = array;
        }
        while (array.Count < TeamSlots.Length)
            array.Add(JsonValue.Create(TeamPosNone));

        for (int i = 0; i < TeamSlots.Length; i++)
        {
            int raw = EncodeTeamPos(TeamSlots[i]);
            if (SAVRelumi.ReadInt(array[i], TeamPosNone) != raw)
                array[i] = JsonValue.Create(raw);
            initialTeamSlots[i] = TeamSlots[i];
        }
        SAV.State.Edited = true;
    }

    private int EncodeTeamPos(int index)
    {
        if (index < 0)
            return TeamPosNone;
        int box = index / SAV.BoxSlotCount;
        int slot = index % SAV.BoxSlotCount;
        if (box >= BoxCount)
            return TeamPosNone;
        return (box << 8) | slot;
    }

    private static JsonObject CreateStringEntry(string value = "") => new() { ["str"] = value };

    private static JsonArray CreateStringArray(int count)
    {
        var array = new JsonArray();
        for (int i = 0; i < count; i++)
            array.Add(CreateStringEntry());
        return array;
    }

    private static JsonArray CreateWallpaperArray()
    {
        var array = new JsonArray();
        for (int i = 0; i < BoxCount; i++)
            array.Add(JsonValue.Create((i % WallpaperCount) + 1));
        return array;
    }

    private static JsonArray CreateTeamPosArray()
    {
        var array = new JsonArray();
        for (int i = 0; i < TeamCount * TeamSlotCount; i++)
            array.Add(JsonValue.Create(TeamPosNone));
        return array;
    }

    // Create the full boxData block only when an edit needs it; untouched saves keep missing blocks absent.
    private JsonObject EnsureBoxData()
    {
        if (SAV.SaveData["boxData"] is JsonObject box)
            return box;
        box = new JsonObject
        {
            ["trayName"] = CreateStringArray(BoxCount),
            ["teamName"] = CreateStringArray(TeamCount),
            ["teamPos"] = CreateTeamPosArray(),
            ["teamLock"] = 0,
            ["trayMax"] = BoxCount,
            ["currentTray"] = 0,
            ["isOpened"] = false,
            ["wallPaper"] = CreateWallpaperArray(),
            ["statusPut"] = 0,
        };
        SAV.SaveData["boxData"] = box;
        return box;
    }

    private static JsonArray EnsureStringArray(JsonObject box, string key, int count)
    {
        if (box[key] is JsonArray array)
        {
            while (array.Count < count)
                array.Add(CreateStringEntry());
            return array;
        }
        array = CreateStringArray(count);
        box[key] = array;
        return array;
    }

    private static JsonArray EnsureWallpaperArray(JsonObject box)
    {
        if (box["wallPaper"] is JsonArray array)
        {
            while (array.Count < BoxCount)
                array.Add(JsonValue.Create((array.Count % WallpaperCount) + 1));
            return array;
        }
        array = CreateWallpaperArray();
        box["wallPaper"] = array;
        return array;
    }

    private static string GetStringValue(JsonArray? array, int index)
    {
        if (array is null || index >= array.Count || array[index] is not JsonObject entry)
            return string.Empty;
        return SAVRelumi.ReadString(entry["str"]);
    }

    private static string Clamp(string value, int maxLength)
        => value.Length > maxLength ? value[..maxLength] : value;

    public string GetBoxName(int box)
    {
        if ((uint)box >= BoxCount)
            return BoxDetailNameExtensions.GetDefaultBoxName(box);
        var stored = GetStringValue(BoxData?["trayName"] as JsonArray, box);
        return stored.Length == 0 ? BoxDetailNameExtensions.GetDefaultBoxName(box) : stored;
    }

    public void SetBoxName(int box, ReadOnlySpan<char> value)
    {
        if ((uint)box >= BoxCount)
            return;
        var text = Clamp(value.ToString(), BoxNameMaxLength);
        var boxData = BoxData;
        var stored = GetStringValue(boxData?["trayName"] as JsonArray, box);
        if (stored == text)
            return;
        if (boxData is null && text.Length == 0)
            return;

        boxData ??= EnsureBoxData();
        var array = EnsureStringArray(boxData, "trayName", BoxCount);
        if (array[box] is JsonObject entry)
            entry["str"] = text;
        else
            array[box] = CreateStringEntry(text);
        SAV.State.Edited = true;
    }

    public string GetTeamName(int team)
    {
        if ((uint)team >= TeamCount)
            return string.Empty;
        var stored = GetStringValue(BoxData?["teamName"] as JsonArray, team);
        return stored.Length == 0 ? $"Team {team + 1}" : stored;
    }

    public void SetTeamName(int team, ReadOnlySpan<char> value)
    {
        if ((uint)team >= TeamCount)
            return;
        var text = Clamp(value.ToString(), TeamNameMaxLength);
        var boxData = BoxData;
        var stored = GetStringValue(boxData?["teamName"] as JsonArray, team);
        if (stored == text)
            return;
        if (boxData is null && text.Length == 0)
            return;

        boxData ??= EnsureBoxData();
        var array = EnsureStringArray(boxData, "teamName", TeamCount);
        if (array[team] is JsonObject entry)
            entry["str"] = text;
        else
            array[team] = CreateStringEntry(text);
        SAV.State.Edited = true;
    }

    public int GetBoxWallpaper(int box)
    {
        if ((uint)box >= BoxCount)
            return 0;
        if (BoxData?["wallPaper"] is not JsonArray array || box >= array.Count)
            return 0;
        return SAVRelumi.ReadInt(array[box], 1) - 1;
    }

    public void SetBoxWallpaper(int box, int value)
    {
        if ((uint)box >= BoxCount)
            return;
        if (value < 0)
            value = 0;
        if (value > byte.MaxValue)
            value = byte.MaxValue;
        int raw = value + 1;

        var existing = BoxData?["wallPaper"] as JsonArray;
        if (existing is not null && box < existing.Count)
        {
            if (SAVRelumi.ReadInt(existing[box], 1) == raw)
                return;
        }
        else if (value == 0)
        {
            return;
        }

        var boxData = EnsureBoxData();
        var array = EnsureWallpaperArray(boxData);
        array[box] = JsonValue.Create(raw);
        SAV.State.Edited = true;
    }

    public int BoxesUnlocked
    {
        get => SAVRelumi.ReadInt(BoxData?["trayMax"], 0);
        set
        {
            value = Math.Clamp(value, 0, BoxCount);
            if (SAVRelumi.ReadInt(BoxData?["trayMax"], 0) == value)
                return;
            EnsureBoxData()["trayMax"] = value;
            SAV.State.Edited = true;
        }
    }

    public int CurrentBox
    {
        get => SAVRelumi.ReadInt(BoxData?["currentTray"], 0);
        set
        {
            if (SAVRelumi.ReadInt(BoxData?["currentTray"], 0) == value)
                return;
            if (BoxData is null && value == 0)
                return;
            EnsureBoxData()["currentTray"] = value;
            SAV.State.Edited = true;
        }
    }

    public int TeamLock
    {
        get => SAVRelumi.ReadInt(BoxData?["teamLock"], 0);
        set
        {
            if (SAVRelumi.ReadInt(BoxData?["teamLock"], 0) == value)
                return;
            if (BoxData is null && value == 0)
                return;
            EnsureBoxData()["teamLock"] = value;
            SAV.State.Edited = true;
        }
    }

    public bool GetIsTeamLocked(int team)
        => team is >= 0 and < TeamCount && (TeamLock & (1 << team)) != 0;

    // Mark battle team slots like vanilla BDSP, adding the locked flag when the team is locked.
    public StorageSlotSource GetSlotFlags(int index)
    {
        int team = Array.IndexOf(TeamSlots, index);
        if (team < 0)
            return StorageSlotSource.None;
        team /= TeamSlotCount;
        var result = (StorageSlotSource)((int)StorageSlotSource.BattleTeam1 << team);
        if (GetIsTeamLocked(team))
            result |= StorageSlotSource.Locked;
        return result;
    }
}
