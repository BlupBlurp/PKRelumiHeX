using System;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed daycare metadata for Relumi saves (<c>azukariyaData</c>); slot buffers live in <see cref="SAVRelumi"/>.
/// </summary>
public sealed class DaycareRelumi(SAVRelumi sav)
{
    public const int SlotCount = 2;
    private SAVRelumi SAV { get; } = sav;
    private JsonObject? Data => SAV.SaveData["azukariyaData"] as JsonObject;

    // Create the full daycare block only when an edit needs it, matching the game's expected shape.
    private JsonObject EnsureData()
    {
        if (SAV.SaveData["azukariyaData"] is JsonObject data)
            return data;
        var slots = new JsonArray();
        for (int i = 0; i < SlotCount; i++)
            slots.Add(new JsonObject { ["buffer"] = SAVRelumi.CreateBuffer(new byte[PokeCrypto.SIZE_8PARTY]) });
        data = new JsonObject
        {
            ["pokemonParam"] = slots,
            ["eggExist"] = false,
            ["eggSeed"] = 0,
            ["eggStepCount"] = 0,
        };
        SAV.SaveData["azukariyaData"] = data;
        return data;
    }

    public bool IsEggAvailable
    {
        get => SAVRelumi.ReadBool(Data?["eggExist"], false);
        set
        {
            if (IsEggAvailable == value)
                return;
            if (Data is null && !value)
                return;
            EnsureData()["eggExist"] = value;
            SAV.State.Edited = true;
        }
    }

    public ulong Seed
    {
        get => SAVRelumi.ReadUInt64(Data?["eggSeed"], 0);
        set
        {
            if (Seed == value)
                return;
            if (Data is null && value == 0)
                return;
            EnsureData()["eggSeed"] = JsonValue.Create(value);
            SAV.State.Edited = true;
        }
    }

    public int EggStepCount
    {
        get => SAVRelumi.ReadInt(Data?["eggStepCount"], 0);
        set
        {
            if (EggStepCount == value)
                return;
            if (Data is null && value == 0)
                return;
            EnsureData()["eggStepCount"] = value;
            SAV.State.Edited = true;
        }
    }

    // Write one edited slot buffer back into azukariyaData.pokemonParam, growing missing structure as needed.
    internal void FlushSlot(int index, ReadOnlySpan<byte> buffer)
    {
        var data = EnsureData();
        if (data["pokemonParam"] is not JsonArray slots)
        {
            slots = new JsonArray();
            for (int i = 0; i < SlotCount; i++)
                slots.Add(new JsonObject { ["buffer"] = SAVRelumi.CreateBuffer(new byte[PokeCrypto.SIZE_8PARTY]) });
            data["pokemonParam"] = slots;
        }
        while (slots.Count < SlotCount)
            slots.Add(new JsonObject { ["buffer"] = SAVRelumi.CreateBuffer(new byte[PokeCrypto.SIZE_8PARTY]) });
        if (slots[index] is not JsonObject entry)
        {
            entry = new JsonObject();
            slots[index] = entry;
        }
        entry["buffer"] = SAVRelumi.CreateBuffer(buffer);
    }
}
