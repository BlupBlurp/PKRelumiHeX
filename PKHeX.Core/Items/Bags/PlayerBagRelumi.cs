using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using static PKHeX.Core.InventoryType;

namespace PKHeX.Core;

/// <summary>
/// Player bag for Relumi saves, backed by the <c>saveItem</c> JSON array.
/// </summary>
public sealed class PlayerBagRelumi : PlayerBag
{
    private const int SaveItemCount = 10000;
    private readonly SAVRelumi SAV;

    public override IReadOnlyList<InventoryPouchRelumi> Pouches { get; }
    public override ItemStorageRelumi Info => ItemStorageRelumi.Instance;

    public PlayerBagRelumi(SAVRelumi sav)
    {
        SAV = sav;
        Pouches = GetPouches(sav);
    }

    // Direct saveItem JSON quantity access used by event unlocks, separate from the pouch editor rows.
    public int GetItemQuantity(ushort itemIndex)
    {
        if (SAV.SaveData["saveItem"] is not JsonArray items || itemIndex >= items.Count || items[itemIndex] is not JsonObject entry)
            return 0;
        return SAVRelumi.ReadInt(entry["Count"], 0);
    }

    public void SetItemQuantity(ushort itemIndex, int quantity)
    {
        if (quantity == 0 && GetItemQuantity(itemIndex) == 0)
            return;
        var items = SAV.SaveData["saveItem"] as JsonArray;
        if (items is null)
        {
            if (quantity == 0)
                return;
            items = new JsonArray();
            for (int i = 0; i < SaveItemCount; i++)
                items.Add(CreateEmptyEntry());
            SAV.SaveData["saveItem"] = items;
        }
        while (items.Count <= itemIndex)
            items.Add(CreateEmptyEntry());
        if (items[itemIndex] is not JsonObject entry)
        {
            entry = CreateEmptyEntry();
            items[itemIndex] = entry;
        }

        if (SAVRelumi.ReadInt(entry["Count"], 0) != quantity)
            entry["Count"] = JsonValue.Create(quantity);
        // Give newly obtained items the next sort number in their pouch, matching MyItem8b.
        if (quantity != 0 && SAVRelumi.ReadInt(entry["SortNumber"], 0) == 0)
            entry["SortNumber"] = JsonValue.Create(GetNextSortNumber(items, itemIndex));
        SAV.State.Edited = true;
    }

    private static JsonObject CreateEmptyEntry() => new()
    {
        ["Count"] = 0,
        ["VanishNew"] = false,
        ["FavoriteFlag"] = false,
        ["ShowWazaNameFlag"] = false,
        ["SortNumber"] = 0,
    };

    private static int GetNextSortNumber(JsonArray items, ushort itemIndex)
    {
        var type = ItemStorageRelumi.GetInventoryPouch(itemIndex);
        if (type == InventoryType.None)
            return 1;
        int max = 0;
        foreach (var id in ItemStorageRelumi.Instance.GetItems(type))
        {
            if (id == 0 || id >= items.Count || items[id] is not JsonObject entry)
                continue;
            max = Math.Max(max, SAVRelumi.ReadInt(entry["SortNumber"], 0));
        }
        return Math.Min(max + 1, ushort.MaxValue);
    }

    private static InventoryPouchRelumi[] GetPouches(SAVRelumi sav) =>
    [
        MakePouch(sav, Items),
        MakePouch(sav, KeyItems),
        MakePouch(sav, TMHMs),
        MakePouch(sav, Medicine),
        MakePouch(sav, Berries),
        MakePouch(sav, Balls),
        MakePouch(sav, BattleItems),
        MakePouch(sav, Treasure),
    ];

    private static InventoryPouchRelumi MakePouch(SAVRelumi sav, InventoryType type)
    {
        var info = ItemStorageRelumi.Instance;
        return new InventoryPouchRelumi(sav, type, info, info.GetMax(type));
    }

    public override void CopyTo(SaveFile sav) => CopyTo((SAVRelumi)sav);

    public void CopyTo(SAVRelumi sav)
    {
        foreach (var pouch in Pouches)
            pouch.Save();
    }
}
