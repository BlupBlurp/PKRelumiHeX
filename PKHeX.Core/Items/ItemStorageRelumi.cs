using System;
using System.Collections.Generic;

namespace PKHeX.Core;

/// <summary>
/// Item storage and pouch mapping for Relumi saves, built from the Relumi item pocket table.
/// </summary>
public sealed class ItemStorageRelumi : IItemStorage
{
    private static readonly InventoryType[] Types =
    [
        InventoryType.Items, InventoryType.KeyItems, InventoryType.TMHMs, InventoryType.Medicine,
        InventoryType.Berries, InventoryType.Balls, InventoryType.BattleItems, InventoryType.Treasure,
    ];

    public static readonly ItemStorageRelumi Instance = new();

    private readonly Dictionary<InventoryType, ushort[]> pockets = BuildPockets();

    private ItemStorageRelumi() { }

    // Relumi stores the pouch index in ItemTable.fld_pocket; map it to the PKHeX inventory types.
    public static InventoryType GetInventoryType(byte pocket) => pocket switch
    {
        0 => InventoryType.Medicine,
        1 => InventoryType.Balls,
        2 => InventoryType.BattleItems,
        3 => InventoryType.Berries,
        4 => InventoryType.Items,
        5 => InventoryType.TMHMs,
        6 => InventoryType.Treasure,
        8 => InventoryType.KeyItems,
        _ => InventoryType.None,
    };

    /// <summary>
    /// Gets the Relumi pouch for an item ID, or <see cref="InventoryType.None"/> if it has none.
    /// </summary>
    public static InventoryType GetInventoryPouch(ushort itemIndex)
    {
        if (itemIndex == 0 || itemIndex > RelumiStrings.MaxItemID)
            return InventoryType.None;
        return GetInventoryType(RelumiStrings.GetItemPocket(itemIndex));
    }

    // Split all item IDs into their pouches once; item 0 is the empty slot and is not stored.
    private static Dictionary<InventoryType, ushort[]> BuildPockets()
    {
        var lists = new Dictionary<InventoryType, List<ushort>>();
        foreach (var type in Types)
            lists[type] = [];

        var table = RelumiStrings.ItemPockets;
        for (int item = 1; item < table.Length; item++)
        {
            var type = GetInventoryType(table[item]);
            if (type != InventoryType.None)
                lists[type].Add((ushort)item);
        }

        var result = new Dictionary<InventoryType, ushort[]>();
        foreach (var type in Types)
            result[type] = [.. lists[type]];
        return result;
    }

    public ReadOnlySpan<ushort> GetItems(InventoryType type)
        => pockets.TryGetValue(type, out var items) ? items : [];

    public int GetMax(InventoryType type) => type switch
    {
        InventoryType.Items => 999,
        InventoryType.KeyItems => 1,
        InventoryType.TMHMs => 999,
        InventoryType.Medicine => 999,
        InventoryType.Berries => 999,
        InventoryType.Balls => 999,
        InventoryType.BattleItems => 999,
        InventoryType.Treasure => 999,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public bool IsLegal(InventoryType type, int itemIndex, int itemCount)
    {
        if (type is InventoryType.KeyItems)
            return true;

        return itemCount != 0 && (uint)itemIndex <= RelumiStrings.MaxItemID;
    }
}
