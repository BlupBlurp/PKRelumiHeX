using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace PKHeX.Core;

/// <summary>
/// English Relumi strings and lookup tables generated from the ReLumi game assets.
/// </summary>
public static class RelumiStrings
{
    public const int MaxSpeciesID = PersonalTableRelumi.MaxSpecies;
    public const ushort MaxMoveID = 920;
    public const int MaxItemID = 2684;
    public const int MaxAbilityID = 319;
    public const int MaxBallID = 38;

    private static readonly string[] Items = Util.GetStringList("items_relumi", "en");
    private static readonly byte[] Pockets = Util.GetBinaryResource("relumi_item_pockets");
    private static readonly ushort[] Held = ReadHeldItems(Util.GetBinaryResource("relumi_held_items"));
    private static readonly byte[] MovePPData = Util.GetBinaryResource("relumi_move_pp");
    private static readonly string[] Balls = Util.GetStringList("RelumiBalls", "en");
    private static readonly string[] Forms = Util.GetStringList("RelumiForms", "en");
    private static readonly Dictionary<int, string> AbilityOverrides = ReadAbilityOverrides();

    public static ReadOnlySpan<string> ItemNames => Items;
    public static ReadOnlySpan<byte> ItemPockets => Pockets;
    public static ReadOnlySpan<ushort> HeldItems => Held;
    public static ReadOnlySpan<byte> MovePPTable => MovePPData;
    public static ReadOnlySpan<string> BallNames => Balls;
    public static ReadOnlySpan<string> FormNames => Forms;

    public static string GetItemName(int itemId) => (uint)itemId < (uint)Items.Length ? Items[itemId] : string.Empty;
    public static byte GetItemPocket(int itemId) => (uint)itemId < (uint)Pockets.Length ? Pockets[itemId] : (byte)0xFF;
    public static byte GetMovePP(ushort move) => move < (uint)MovePPData.Length ? MovePPData[move] : (byte)0;
    public static string GetBallName(int ball) => (uint)ball < (uint)Balls.Length ? Balls[ball] : string.Empty;

    // Relumi only overrides ability names that differ from upstream; other IDs use the caller's text.
    public static string GetAbilityName(int ability, string fallback) => AbilityOverrides.TryGetValue(ability, out var name) ? name : fallback;

    /// <summary>
    /// Gets the Relumi form name for a species/form pair, or empty if the form does not exist.
    /// </summary>
    public static string GetFormName(ushort species, byte form)
    {
        if (species is 0 or > PersonalTableRelumi.MaxSpecies)
            return string.Empty;
        var entry = PersonalTable.Relumi[species];
        if (!entry.IsFormWithinRange(form))
            return string.Empty;
        // Form entries are indexed from FormStatsIndex + form - 1; form 0 uses the species entry.
        var index = form == 0 ? species : PersonalTable.Relumi.GetFormIndex(species, form);
        return (uint)index < (uint)Forms.Length ? Forms[index] : string.Empty;
    }

    /// <summary>
    /// Gets all Relumi form names for a species, including form 0.
    /// </summary>
    public static string[] GetFormNames(ushort species)
    {
        if (species is 0 or > PersonalTableRelumi.MaxSpecies)
            return [];
        var count = PersonalTable.Relumi[species].FormCount;
        var result = new string[count];
        for (byte form = 0; form < count; form++)
            result[form] = GetFormName(species, form);
        return result;
    }

    private static ushort[] ReadHeldItems(byte[] data)
    {
        var result = new ushort[data.Length / sizeof(ushort)];
        for (int i = 0; i < result.Length; i++)
            result[i] = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i * sizeof(ushort)));
        return result;
    }

    private static Dictionary<int, string> ReadAbilityOverrides()
    {
        var result = new Dictionary<int, string>();
        foreach (var line in Util.GetStringList("RelumiAbilityOverrides", "en"))
        {
            var sep = line.IndexOf('|');
            if (sep <= 0)
                continue;
            result[int.Parse(line[..sep])] = line[(sep + 1)..];
        }
        return result;
    }
}
