using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed event work and flag arrays for Relumi saves (<c>intValues</c>, <c>boolValues</c>, <c>systemFlags</c>).
/// </summary>
public sealed class EventWorkRelumi(SAVRelumi sav) : IFlagWork8b
{
    public const int WorkCount = 5000;
    public const int FlagCount = 15000;
    public const int SystemFlagCount = 15000;

    private SAVRelumi SAV { get; } = sav;
    public int CountWork => WorkCount;
    public int CountFlag => FlagCount;
    public int CountSystem => SystemFlagCount;

    private static void ValidateIndex(int index, int count)
    {
        if ((uint)index >= count)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Expected a number below {count}.");
    }

    private static bool ReadFlagNode(JsonNode? node)
    {
        if (node is not JsonValue value)
            return false;
        if (value.TryGetValue<JsonElement>(out var element))
        {
            return element.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Number => element.TryGetInt32(out var integer) && integer != 0,
                _ => false,
            };
        }
        if (value.TryGetValue<bool>(out var direct))
            return direct;
        return value.TryGetValue<int>(out var number) && number != 0;
    }

    private static JsonArray CreateArray(int count, bool boolean)
    {
        var array = new JsonArray();
        for (int i = 0; i < count; i++)
            array.Add(boolean ? JsonValue.Create(false) : JsonValue.Create(0));
        return array;
    }

    private static void GrowArray(JsonArray array, int index, bool boolean)
    {
        while (array.Count <= index)
            array.Add(boolean ? JsonValue.Create(false) : JsonValue.Create(0));
    }

    private bool GetFlagCore(string key, int index, int count)
    {
        ValidateIndex(index, count);
        if (SAV.SaveData[key] is not JsonArray array || index >= array.Count)
            return false;
        return ReadFlagNode(array[index]);
    }

    // Write bool flags as JSON booleans, creating canonical arrays only when a non-default value is set.
    private void SetFlagCore(string key, int index, int count, bool value)
    {
        ValidateIndex(index, count);
        var save = SAV.SaveData;
        var array = save[key] as JsonArray;
        if (array is null)
        {
            if (!value)
                return;
            array = CreateArray(count, true);
            save[key] = array;
        }
        else if (index >= array.Count)
        {
            if (!value)
                return;
            GrowArray(array, index, true);
        }
        if (ReadFlagNode(array[index]) == value)
            return;
        array[index] = JsonValue.Create(value);
        SAV.State.Edited = true;
    }

    public bool GetFlag(int index) => GetFlagCore("boolValues", index, FlagCount);
    public void SetFlag(int index, bool value = true) => SetFlagCore("boolValues", index, FlagCount, value);
    public bool GetSystemFlag(int index) => GetFlagCore("systemFlags", index, SystemFlagCount);
    public void SetSystemFlag(int index, bool value = true) => SetFlagCore("systemFlags", index, SystemFlagCount, value);

    public int GetWork(int index)
    {
        ValidateIndex(index, WorkCount);
        if (SAV.SaveData["intValues"] is not JsonArray array || index >= array.Count)
            return 0;
        return SAVRelumi.ReadInt(array[index], 0);
    }

    public void SetWork(int index, int value = 0)
    {
        ValidateIndex(index, WorkCount);
        var save = SAV.SaveData;
        var array = save["intValues"] as JsonArray;
        if (array is null)
        {
            if (value == 0)
                return;
            array = CreateArray(WorkCount, false);
            save["intValues"] = array;
        }
        else if (index >= array.Count)
        {
            if (value == 0)
                return;
            GrowArray(array, index, false);
        }
        if (SAVRelumi.TryReadInt(array[index], out var current) && current == value)
            return;
        array[index] = JsonValue.Create(value);
        SAV.State.Edited = true;
    }
}
