using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.Saves.Relumi;

public class RelumiBagTests
{
    private const string BaseJson = "{\"playerWork\":{\"_saveData\":{\"version\":52,\"playerParty\":{\"members\":[],\"memberCount\":0},\"boxData\":{\"currentTray\":0},\"boxTray\":[],\"saveItemShortcut\":[1301,0,1303,431],\"saveUgItem\":[{\"Count\":2,\"VanishNew\":true,\"FavoriteFlag\":false}],\"playerData\":{\"mystatus\":{\"name\":\"Tester\",\"id\":123456,\"rom_code\":0,\"sex\":true},\"config\":{\"msg_lang_id\":2}}}},\"lumi\":{\"settings\":{\"expShareEnabled\":true}}}";

    private static JsonObject CreateEmptyEntry() => new()
    {
        ["Count"] = 0,
        ["VanishNew"] = false,
        ["FavoriteFlag"] = false,
        ["ShowWazaNameFlag"] = false,
        ["SortNumber"] = 0,
    };

    private static JsonObject CreateEntry(int count, bool vanishNew, bool favorite, bool showWaza, int sort) => new()
    {
        ["Count"] = count,
        ["VanishNew"] = vanishNew,
        ["FavoriteFlag"] = favorite,
        ["ShowWazaNameFlag"] = showWaza,
        ["SortNumber"] = sort,
    };

    private static byte[] CreateSaveBytes(int? saveItemLength = null)
    {
        var root = (JsonObject)JsonNode.Parse(BaseJson)!;
        if (saveItemLength is { } length)
        {
            var entries = new JsonArray();
            for (int i = 0; i < length; i++)
                entries.Add(CreateEmptyEntry());
            ((JsonObject)root["playerWork"]!["_saveData"]!)["saveItem"] = entries;
        }
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    private static SAVRelumi Load(byte[] data)
    {
        SaveUtil.TryGetSaveFile(data, out var sav).Should().BeTrue();
        return sav.Should().BeOfType<SAVRelumi>().Subject;
    }

    private static InventoryItem8b FindItem(InventoryPouch pouch, int index)
        => pouch.Items.OfType<InventoryItem8b>().Single(i => i.Index == index);

    private static void SetEntry(SAVRelumi sav, int itemId, JsonObject entry)
    {
        var saveItems = sav.SaveData["saveItem"]!.AsArray();
        saveItems[itemId] = entry;
    }

    [Fact]
    public void PocketMappingMatchesRelumiData()
    {
        ItemStorageRelumi.GetInventoryType(0).Should().Be(InventoryType.Medicine);
        ItemStorageRelumi.GetInventoryType(1).Should().Be(InventoryType.Balls);
        ItemStorageRelumi.GetInventoryType(2).Should().Be(InventoryType.BattleItems);
        ItemStorageRelumi.GetInventoryType(3).Should().Be(InventoryType.Berries);
        ItemStorageRelumi.GetInventoryType(4).Should().Be(InventoryType.Items);
        ItemStorageRelumi.GetInventoryType(5).Should().Be(InventoryType.TMHMs);
        ItemStorageRelumi.GetInventoryType(6).Should().Be(InventoryType.Treasure);
        ItemStorageRelumi.GetInventoryType(8).Should().Be(InventoryType.KeyItems);
        ItemStorageRelumi.GetInventoryType(7).Should().Be(InventoryType.None);
        ItemStorageRelumi.GetInventoryType(9).Should().Be(InventoryType.None);

        ItemStorageRelumi.GetInventoryPouch(0).Should().Be(InventoryType.None);
        ItemStorageRelumi.GetInventoryPouch(4).Should().Be(InventoryType.Balls);
        ItemStorageRelumi.GetInventoryPouch(17).Should().Be(InventoryType.Medicine);
        ItemStorageRelumi.GetInventoryPouch(1862).Should().Be(InventoryType.Medicine);
        ItemStorageRelumi.GetInventoryPouch(330).Should().Be(InventoryType.TMHMs);
        ItemStorageRelumi.GetInventoryPouch(232).Should().Be(InventoryType.Items);
        ItemStorageRelumi.GetInventoryPouch(1880).Should().Be(InventoryType.Items);
        ItemStorageRelumi.GetInventoryPouch(431).Should().Be(InventoryType.KeyItems);
        ItemStorageRelumi.GetInventoryPouch(2684).Should().Be(InventoryType.KeyItems);

        var info = ItemStorageRelumi.Instance;
        info.GetItems(InventoryType.KeyItems).ToArray().Should().NotContain((ushort)0);
        info.GetItems(InventoryType.KeyItems).ToArray().Should().Contain((ushort)1822);
        info.GetItems(InventoryType.KeyItems).ToArray().Should().Contain((ushort)2684);
        info.GetItems(InventoryType.Medicine).ToArray().Should().Contain((ushort)1862);
        info.GetItems(InventoryType.Items).ToArray().Should().Contain((ushort)1880);
        info.GetItems(InventoryType.Treasure).ToArray().Should().Contain((ushort)1842);

        InventoryType[] types =
        [
            InventoryType.Items, InventoryType.KeyItems, InventoryType.TMHMs, InventoryType.Medicine,
            InventoryType.Berries, InventoryType.Balls, InventoryType.BattleItems, InventoryType.Treasure,
        ];
        types.Sum(t => info.GetItems(t).Length).Should().Be(RelumiStrings.MaxItemID);
        info.GetMax(InventoryType.KeyItems).Should().Be(1);
        info.GetMax(InventoryType.Items).Should().Be(999);
        info.IsLegal(InventoryType.KeyItems, 2684, 1).Should().BeTrue();
        info.IsLegal(InventoryType.Medicine, 17, 1).Should().BeTrue();
        info.IsLegal(InventoryType.Medicine, 17, 0).Should().BeFalse();
    }

    [Fact]
    public void EmptyBagUsesRelumiPouches()
    {
        var sav = Load(CreateSaveBytes());
        var bag = sav.Inventory.Should().BeOfType<PlayerBagRelumi>().Subject;
        bag.Pouches.Should().HaveCount(8);
        bag.Pouches.Select(p => p.Type).Should().Equal(
            InventoryType.Items, InventoryType.KeyItems, InventoryType.TMHMs, InventoryType.Medicine,
            InventoryType.Berries, InventoryType.Balls, InventoryType.BattleItems, InventoryType.Treasure);
        bag.Info.Should().BeSameAs(ItemStorageRelumi.Instance);
        bag.Pouches.SelectMany(p => p.Items).Should().OnlyContain(i => i.Index == 0 && i.Count == 0);
    }

    [Fact]
    public void ReferenceSaveBagLoadsAndRoundTripsWithoutChanges()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;
        var originalBytes = File.ReadAllBytes(path);
        var original = (JsonObject)JsonNode.Parse(originalBytes)!;
        var sav = Load(originalBytes);
        var bag = sav.Inventory.Should().BeOfType<PlayerBagRelumi>().Subject;

        var used = bag.Pouches.SelectMany(p => p.Items.Where(i => i.Index != 0)).ToList();
        used.Should().HaveCount(17);

        var ball = FindItem(bag.GetPouch(InventoryType.Balls), 4);
        ball.Count.Should().Be(28);
        ball.IsNew.Should().BeFalse();
        ball.SortOrder.Should().Be(1);

        var potion = FindItem(bag.GetPouch(InventoryType.Medicine), 17);
        potion.Count.Should().Be(4);
        FindItem(bag.GetPouch(InventoryType.Medicine), 1293).Count.Should().Be(99);

        var zeroCount = FindItem(bag.GetPouch(InventoryType.Items), 251);
        zeroCount.Count.Should().Be(0);
        zeroCount.SortOrder.Should().Be(2);

        FindItem(bag.GetPouch(InventoryType.KeyItems), 1822).Count.Should().Be(1);
        FindItem(bag.GetPouch(InventoryType.KeyItems), 459).Count.Should().Be(0);

        bag.CopyTo(sav);
        var output = sav.Write();
        JsonNode.DeepEquals(original, JsonNode.Parse(output.Span)).Should().BeTrue();
        File.ReadAllBytes(path).Should().Equal(originalBytes);
    }

    [Fact]
    public void EditAddAndRemoveItemsUpdatesJsonAndReloads()
    {
        var sav = Load(CreateSaveBytes(460));
        var originalUntouched = CreateEntry(1, false, true, true, 2);
        SetEntry(sav, 385, originalUntouched);
        var originalShortcut = sav.SaveData["saveItemShortcut"]!.DeepClone();
        var originalUgItems = sav.SaveData["saveUgItem"]!.DeepClone();

        SetEntry(sav, 17, CreateEntry(4, true, false, true, 1));
        SetEntry(sav, 232, CreateEntry(1, true, false, false, 1));

        var bag = sav.Inventory.Should().BeOfType<PlayerBagRelumi>().Subject;
        var medicine = bag.GetPouch(InventoryType.Medicine);
        var potion = FindItem(medicine, 17);
        potion.Count = 7;
        potion.IsFavorite = true;

        var items = bag.GetPouch(InventoryType.Items);
        var removed = FindItem(items, 232);
        removed.Index = 0;
        removed.Count = 0;

        var keyItems = bag.GetPouch(InventoryType.KeyItems);
        // Add items across several pockets, including IDs above 1822 and the max item 2684.
        medicine.GiveItem(bag, 1862, 3).Should().Be(3);
        items.GiveItem(bag, 1880, 5).Should().Be(5);
        keyItems.GiveItem(bag, 2684, 1).Should().Be(1);

        bag.CopyTo(sav);
        sav.State.Edited.Should().BeTrue();
        var output = sav.Write();
        var root = JsonNode.Parse(output.Span)!;
        var saveItems = root["playerWork"]!["_saveData"]!["saveItem"]!.AsArray();
        saveItems.Count.Should().Be(10000);

        var edited = saveItems[17]!.AsObject();
        edited["Count"]!.GetValue<int>().Should().Be(7);
        edited["VanishNew"]!.GetValue<bool>().Should().BeTrue();
        edited["FavoriteFlag"]!.GetValue<bool>().Should().BeTrue();
        edited["ShowWazaNameFlag"]!.GetValue<bool>().Should().BeTrue();
        edited["SortNumber"]!.GetValue<int>().Should().Be(1);
        edited["VanishNew"]!.GetValueKind().Should().Be(JsonValueKind.True);
        edited["Count"]!.GetValueKind().Should().Be(JsonValueKind.Number);

        var addedMedicine = saveItems[1862]!.AsObject();
        addedMedicine["Count"]!.GetValue<int>().Should().Be(3);
        addedMedicine["VanishNew"]!.GetValue<bool>().Should().BeFalse();
        addedMedicine["FavoriteFlag"]!.GetValue<bool>().Should().BeFalse();
        addedMedicine["ShowWazaNameFlag"]!.GetValue<bool>().Should().BeFalse();
        addedMedicine["SortNumber"]!.GetValue<int>().Should().Be(2);

        var addedItems = saveItems[1880]!.AsObject();
        addedItems["Count"]!.GetValue<int>().Should().Be(5);
        addedItems["SortNumber"]!.GetValue<int>().Should().Be(2);

        var addedMax = saveItems[2684]!.AsObject();
        addedMax["Count"]!.GetValue<int>().Should().Be(1);
        addedMax["VanishNew"]!.GetValue<bool>().Should().BeFalse();
        addedMax["FavoriteFlag"]!.GetValue<bool>().Should().BeFalse();
        addedMax["ShowWazaNameFlag"]!.GetValue<bool>().Should().BeFalse();
        addedMax["SortNumber"]!.GetValue<int>().Should().Be(1);

        var cleared = saveItems[232]!.AsObject();
        cleared["Count"]!.GetValue<int>().Should().Be(0);
        cleared["VanishNew"]!.GetValue<bool>().Should().BeFalse();
        cleared["FavoriteFlag"]!.GetValue<bool>().Should().BeFalse();
        cleared["ShowWazaNameFlag"]!.GetValue<bool>().Should().BeFalse();
        cleared["SortNumber"]!.GetValue<int>().Should().Be(0);

        JsonNode.DeepEquals(saveItems[385], originalUntouched).Should().BeTrue();
        JsonNode.DeepEquals(root["playerWork"]!["_saveData"]!["saveItemShortcut"], originalShortcut).Should().BeTrue();
        JsonNode.DeepEquals(root["playerWork"]!["_saveData"]!["saveUgItem"], originalUgItems).Should().BeTrue();

        var reloaded = Load(output.ToArray());
        var reloadedBag = reloaded.Inventory.Should().BeOfType<PlayerBagRelumi>().Subject;
        var reloadedPotion = FindItem(reloadedBag.GetPouch(InventoryType.Medicine), 17);
        reloadedPotion.Count.Should().Be(7);
        reloadedPotion.IsFavorite.Should().BeTrue();
        reloadedPotion.IsNew.Should().BeFalse();
        reloadedPotion.SortOrder.Should().Be(1);
        FindItem(reloadedBag.GetPouch(InventoryType.Medicine), 1862).Count.Should().Be(3);
        FindItem(reloadedBag.GetPouch(InventoryType.Items), 1880).Count.Should().Be(5);
        FindItem(reloadedBag.GetPouch(InventoryType.KeyItems), 2684).Count.Should().Be(1);
        reloadedBag.GetPouch(InventoryType.Items).Items.Should().NotContain(i => i.Index == 232);
        FindItem(reloadedBag.GetPouch(InventoryType.TMHMs), 385).IsFavorite.Should().BeTrue();
    }

    [Fact]
    public void MissingSaveItemBlockIsPreservedUntilBagIsEdited()
    {
        var sav = Load(CreateSaveBytes());
        var bag = sav.Inventory.Should().BeOfType<PlayerBagRelumi>().Subject;
        bag.CopyTo(sav);
        var untouched = JsonNode.Parse(sav.Write().Span)!;
        ((JsonObject)untouched["playerWork"]!["_saveData"]!).ContainsKey("saveItem").Should().BeFalse();

        var keyItems = bag.GetPouch(InventoryType.KeyItems);
        keyItems.GiveItem(bag, 2684, 1).Should().Be(1);
        bag.CopyTo(sav);
        var output = sav.Write();
        var saveItems = JsonNode.Parse(output.Span)!["playerWork"]!["_saveData"]!["saveItem"]!.AsArray();
        saveItems.Count.Should().Be(10000);
        var entry = saveItems[2684]!.AsObject();
        entry["Count"]!.GetValue<int>().Should().Be(1);
        entry["VanishNew"]!.GetValue<bool>().Should().BeFalse();
        entry["SortNumber"]!.GetValue<int>().Should().Be(1);

        var reloaded = Load(output.ToArray());
        FindItem(reloaded.Inventory.GetPouch(InventoryType.KeyItems), 2684).Count.Should().Be(1);
    }

    [Fact]
    public void ZeroCountItemKeepsSortNumberAndFieldTypes()
    {
        var sav = Load(CreateSaveBytes(460));
        SetEntry(sav, 385, CreateEntry(1, false, true, true, 4));
        var bag = sav.Inventory.Should().BeOfType<PlayerBagRelumi>().Subject;
        var tm = FindItem(bag.GetPouch(InventoryType.TMHMs), 385);
        tm.Count = 0;
        bag.CopyTo(sav);

        var entry = JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["saveItem"]![385]!.AsObject();
        entry["Count"]!.GetValue<int>().Should().Be(0);
        entry["VanishNew"]!.GetValue<bool>().Should().BeFalse();
        entry["FavoriteFlag"]!.GetValue<bool>().Should().BeTrue();
        entry["ShowWazaNameFlag"]!.GetValue<bool>().Should().BeTrue();
        entry["SortNumber"]!.GetValue<int>().Should().Be(4);
    }

    [Fact]
    public void VanillaBdspBagIsUnchanged()
    {
        var sav = new SAV8BS();
        sav.Inventory.Should().BeOfType<PlayerBag8b>();
        sav.Inventory.Pouches.Should().HaveCount(8);
        sav.MaxItemID.Should().Be(1822);
        ItemStorage8BDSP.Instance.GetItems(InventoryType.KeyItems).ToArray().Should().NotContain((ushort)2684);
        ItemStorage8BDSP.Instance.GetMax(InventoryType.KeyItems).Should().Be(1);
    }

    private static string? FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
