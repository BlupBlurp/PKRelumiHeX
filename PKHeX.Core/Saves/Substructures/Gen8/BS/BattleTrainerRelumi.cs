using System;
using System.Linq;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed defeated trainer status for Relumi saves (<c>tr_battleData</c>).
/// </summary>
public sealed class BattleTrainerRelumi(SAVRelumi sav)
{
    public const int TrainerCount = 10000;

    private SAVRelumi SAV { get; } = sav;
    private JsonArray? BattleData => SAV.SaveData["tr_battleData"] as JsonArray;

    public bool AnyDefeated => Enumerable.Range(0, TrainerCount).Any(GetIsWin);
    public bool AnyUndefeated => Enumerable.Range(0, TrainerCount).Any(i => !GetIsWin(i));

    public void DefeatAll()
    {
        for (int i = 0; i < TrainerCount; i++)
        {
            SetIsWin(i, true);
            SetIsBattleSearcher(i, false);
        }
    }

    public void RebattleAll()
    {
        for (int i = 0; i < TrainerCount; i++)
        {
            SetIsWin(i, false);
            SetIsBattleSearcher(i, true);
        }
    }

    private static void Validate(int trainer)
    {
        if ((uint)trainer >= TrainerCount)
            throw new ArgumentOutOfRangeException(nameof(trainer), trainer, $"Expected a number below {TrainerCount}.");
    }

    private static JsonObject CreateEntry(bool win, bool searcher) => new()
    {
        ["IsWin"] = win,
        ["IsBattleSearcher"] = searcher,
    };

    // Create the canonical 10000-entry array only when a non-default trainer state is written.
    private JsonArray EnsureArray(int index)
    {
        var save = SAV.SaveData;
        var array = save["tr_battleData"] as JsonArray;
        if (array is null)
        {
            array = new JsonArray();
            for (int i = 0; i < TrainerCount; i++)
                array.Add(CreateEntry(false, false));
            save["tr_battleData"] = array;
        }
        while (array.Count <= index)
            array.Add(CreateEntry(false, false));
        return array;
    }

    private bool GetField(int trainer, string key)
    {
        Validate(trainer);
        var array = BattleData;
        if (array is null || trainer >= array.Count || array[trainer] is not JsonObject entry)
            return false;
        return SAVRelumi.ReadBool(entry[key], false);
    }

    private void SetField(int trainer, string key, bool value)
    {
        Validate(trainer);
        var array = BattleData;
        if (array is not null && trainer < array.Count && array[trainer] is JsonObject existing && SAVRelumi.ReadBool(existing[key], false) == value)
            return;
        if (array is null && !value)
            return;
        if (array is not null && trainer >= array.Count && !value)
            return;

        array = EnsureArray(trainer);
        if (array[trainer] is JsonObject entry)
            entry[key] = value;
        else
            array[trainer] = CreateEntry(key == "IsWin" && value, key == "IsBattleSearcher" && value);
        SAV.State.Edited = true;
    }

    public bool GetIsWin(int trainer) => GetField(trainer, "IsWin");
    public bool GetIsBattleSearcher(int trainer) => GetField(trainer, "IsBattleSearcher");
    public void SetIsWin(int trainer, bool value) => SetField(trainer, "IsWin", value);
    public void SetIsBattleSearcher(int trainer, bool value) => SetField(trainer, "IsBattleSearcher", value);
}
