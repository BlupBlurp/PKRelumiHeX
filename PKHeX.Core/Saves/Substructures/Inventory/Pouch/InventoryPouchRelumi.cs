using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// Inventory pouch backed by the Relumi <c>saveItem</c> JSON array.
/// </summary>
public sealed class InventoryPouchRelumi : InventoryPouch
{
    private const int SaveItemCount = 10000;

    private readonly SAVRelumi SAV;
    // Item IDs read from JSON, so removals only clear entries that belonged to this pouch.
    private readonly HashSet<ushort> loaded = [];

    public InventoryPouchRelumi(SAVRelumi sav, InventoryType type, IItemStorage info, int maxCount)
        : base(type, info, maxCount, 0)
    {
        SAV = sav;
        Load();
    }

    private InventoryItem8b[] _items = [];
    public override InventoryItem8b[] Items => _items;

    public override InventoryItem8b GetEmpty(int itemID = 0, int count = 0) => new() { Index = itemID, Count = count, IsNew = count != 0 };

    // Relumi pouch data lives in JSON, so byte-span load/save hooks just refresh/persist the JSON view.
    public override void GetPouch(ReadOnlySpan<byte> data) => Load();
    public override void SetPouch(Span<byte> data) => Save();

    private void Load()
    {
        loaded.Clear();
        var legal = Info.GetItems(Type);
        var items = new InventoryItem8b[legal.Length];

        var saveItems = SAV.SaveData["saveItem"] as JsonArray;
        int ctr = 0;
        if (saveItems is not null)
        {
            foreach (var itemID in legal)
            {
                if (itemID == 0 || itemID >= saveItems.Count || saveItems[itemID] is not JsonObject entry)
                    continue;
                var item = ReadItem(itemID, entry);
                // Empty default entries are skipped, matching the vanilla BDSP pouch behavior.
                if (!item.IsValidSaveSortNumberCount && item.Count == 0)
                    continue;
                items[ctr++] = item;
                loaded.Add(itemID);
            }
        }

        while (ctr != items.Length)
            items[ctr++] = new InventoryItem8b();
        _items = items;
        SortBy<InventoryItem8b, ushort>(z => !z.IsValidSaveSortNumberCount ? (ushort)0xFFFF : z.SortOrder);
    }

    // JSON stores VanishNew inverted compared to PKHeX's "is new" flag; ShowWazaNameFlag is not shown in the editor.
    private static InventoryItem8b ReadItem(ushort itemId, JsonObject entry) => new()
    {
        Index = itemId,
        Count = SAVRelumi.ReadInt(entry["Count"], 0),
        IsNew = !SAVRelumi.ReadBool(entry["VanishNew"], false),
        IsFavorite = SAVRelumi.ReadBool(entry["FavoriteFlag"], false),
        SortOrder = (ushort)Math.Clamp(SAVRelumi.ReadInt(entry["SortNumber"], 0), 0, ushort.MaxValue),
    };

    /// <summary>
    /// Writes the pouch items back to the save's <c>saveItem</c> JSON array.
    /// </summary>
    public void Save()
    {
        var data = SAV.SaveData;
        var saveItems = data["saveItem"] as JsonArray;
        if (saveItems is null)
        {
            // Do not add the block unless the pouch actually contains items to store.
            if (!Items.Any(i => i.Index > 0))
                return;
            saveItems = new JsonArray();
            data["saveItem"] = saveItems;
        }

        var legal = Info.GetItems(Type);
        var kept = new HashSet<ushort>();
        bool changed = false;
        foreach (var item in Items)
        {
            if (item.Index <= 0)
                continue;
            var itemId = (ushort)item.Index;
            if (!legal.Contains(itemId) || !kept.Add(itemId))
                continue;
            changed |= WriteItem(saveItems, itemId, item);
        }

        // Clear entries that were loaded into this pouch but are no longer present after the edit.
        foreach (var itemId in loaded)
        {
            if (!kept.Contains(itemId))
                changed |= ClearItem(saveItems, itemId);
        }

        if (changed)
            SAV.State.Edited = true;
    }

    private bool WriteItem(JsonArray saveItems, ushort itemId, InventoryItem8b item)
    {
        var entry = GetOrCreateEntry(saveItems, itemId);
        bool changed = false;
        changed |= SetInt(entry, "Count", item.Count);
        changed |= SetBool(entry, "VanishNew", !item.IsNew);
        changed |= SetBool(entry, "FavoriteFlag", item.IsFavorite);

        // Keep existing sort numbers on untouched items; give new items the next number in this pouch.
        if (SAVRelumi.ReadInt(entry["SortNumber"], 0) == 0)
            changed |= SetInt(entry, "SortNumber", GetNextSortNumber(saveItems));
        return changed;
    }

    private static bool ClearItem(JsonArray saveItems, ushort itemId)
    {
        if (itemId >= saveItems.Count || saveItems[itemId] is not JsonObject entry)
            return false;

        bool changed = false;
        changed |= SetInt(entry, "Count", 0);
        changed |= SetBool(entry, "VanishNew", false);
        changed |= SetBool(entry, "FavoriteFlag", false);
        changed |= SetBool(entry, "ShowWazaNameFlag", false);
        changed |= SetInt(entry, "SortNumber", 0);
        return changed;
    }

    // The game expects a fixed 10000-entry saveItem array; grow with default entries as needed.
    private static JsonObject GetOrCreateEntry(JsonArray saveItems, ushort itemId)
    {
        if (saveItems.Count <= itemId)
        {
            int target = Math.Max(SaveItemCount, itemId + 1);
            while (saveItems.Count < target)
                saveItems.Add(CreateEmptyEntry());
        }

        if (saveItems[itemId] is JsonObject entry)
            return entry;

        entry = CreateEmptyEntry();
        saveItems[itemId] = entry;
        return entry;
    }

    private static JsonObject CreateEmptyEntry() => new()
    {
        ["Count"] = 0,
        ["VanishNew"] = false,
        ["FavoriteFlag"] = false,
        ["ShowWazaNameFlag"] = false,
        ["SortNumber"] = 0,
    };

    private int GetNextSortNumber(JsonArray saveItems)
    {
        int max = 0;
        foreach (var itemId in Info.GetItems(Type))
        {
            if (itemId == 0 || itemId >= saveItems.Count || saveItems[itemId] is not JsonObject entry)
                continue;
            max = Math.Max(max, SAVRelumi.ReadInt(entry["SortNumber"], 0));
        }
        return Math.Min(max + 1, ushort.MaxValue);
    }

    private static bool SetInt(JsonObject entry, string key, int value)
    {
        if (entry[key] is JsonValue existing && IsKind(existing, JsonValueKind.Number) && SAVRelumi.ReadInt(existing, int.MinValue) == value)
            return false;
        entry[key] = JsonValue.Create(value);
        return true;
    }

    private static bool SetBool(JsonObject entry, string key, bool value)
    {
        if (entry[key] is JsonValue existing && IsKind(existing, JsonValueKind.True, JsonValueKind.False) && SAVRelumi.ReadBool(existing, !value) == value)
            return false;
        entry[key] = JsonValue.Create(value);
        return true;
    }

    private static bool IsKind(JsonValue value, params JsonValueKind[] kinds)
    {
        if (value.TryGetValue<JsonElement>(out var element))
            return kinds.Contains(element.ValueKind);
        if (kinds.Contains(JsonValueKind.Number) && value.TryGetValue<int>(out _))
            return true;
        return kinds.Contains(JsonValueKind.True) && value.TryGetValue<bool>(out _);
    }
}
