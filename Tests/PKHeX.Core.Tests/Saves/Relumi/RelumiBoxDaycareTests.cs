using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.Saves.Relumi;

public class RelumiBoxDaycareTests
{

    private static SAVRelumi Load(string json)
    {
        SaveUtil.TryGetSaveFile(Encoding.UTF8.GetBytes(json), out var sav).Should().BeTrue();
        return sav.Should().BeOfType<SAVRelumi>().Subject;
    }

    private static string BuildFixture(string extraSave = "")
    {
        var sb = new StringBuilder();
        sb.Append("{\"playerWork\":{\"_saveData\":{\"version\":52,\"boxData\":{\"trayName\":[],\"teamName\":[],\"teamPos\":[],\"teamLock\":0,\"trayMax\":80,\"currentTray\":0,\"isOpened\":false,\"wallPaper\":[],\"statusPut\":0},\"boxTray\":[],\"playerData\":{\"mystatus\":{\"name\":\"Tester\",\"rom_code\":0},\"config\":{\"msg_lang_id\":2}}");
        if (extraSave.Length != 0)
            sb.Append(',').Append(extraSave);
        sb.Append("}},\"lumi\":{\"settings\":{\"expShareEnabled\":true}}}");
        return sb.ToString();
    }

    private static string BuildNoBoxDataFixture(string extraSave = "")
    {
        var sb = new StringBuilder();
        sb.Append("{\"playerWork\":{\"_saveData\":{\"version\":52,\"boxTray\":[],\"playerData\":{\"mystatus\":{\"name\":\"Tester\",\"rom_code\":0},\"config\":{\"msg_lang_id\":2}}");
        if (extraSave.Length != 0)
            sb.Append(',').Append(extraSave);
        sb.Append("}},\"lumi\":{\"settings\":{\"expShareEnabled\":true}}}");
        return sb.ToString();
    }

    [Fact]
    public void BoxNamesAndWallpapersDefaultAndEditBoxes0And79()
    {
        var sav = Load(BuildFixture());
        sav.GetBoxName(0).Should().Be("Box 1");
        sav.GetBoxName(79).Should().Be("Box 80");
        sav.GetBoxWallpaper(0).Should().Be(0);
        sav.GetBoxWallpaper(79).Should().Be(0);
        sav.BoxesUnlocked.Should().Be(80);
        sav.CurrentBox.Should().Be(0);

        sav.SetBoxWallpaper(79, 5);
        sav.SetBoxName(79, "Last");
        sav.SetBoxName(0, new string('A', 30));
        sav.SetBoxWallpaper(0, 31);
        sav.BoxesUnlocked = 42;
        sav.CurrentBox = 79;

        sav.GetBoxName(0).Should().Be(new string('A', BoxLayoutRelumi.BoxNameMaxLength));
        sav.GetBoxName(79).Should().Be("Last");
        sav.GetBoxWallpaper(79).Should().Be(5);
        sav.GetBoxWallpaper(0).Should().Be(31);

        var output = sav.Write();
        var root = (JsonObject)JsonNode.Parse(output.Span)!;
        var box = root["playerWork"]!["_saveData"]!["boxData"]!.AsObject();
        box["trayName"]!.AsArray().Count.Should().Be(80);
        box["wallPaper"]!.AsArray().Count.Should().Be(80);
        box["trayName"]![79]!["str"]!.GetValue<string>().Should().Be("Last");
        box["trayName"]![0]!["str"]!.GetValue<string>().Should().Be(new string('A', BoxLayoutRelumi.BoxNameMaxLength));
        box["wallPaper"]![79]!.GetValue<int>().Should().Be(6);
        box["wallPaper"]![0]!.GetValue<int>().Should().Be(32);
        box["trayMax"]!.GetValue<int>().Should().Be(42);
        box["currentTray"]!.GetValue<int>().Should().Be(79);

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.GetBoxName(79).Should().Be("Last");
        rel.GetBoxWallpaper(79).Should().Be(5);
        rel.CurrentBox.Should().Be(79);
        rel.BoxesUnlocked.Should().Be(42);
    }

    [Fact]
    public void RelumiWallpapersCoverAllFortyBoxDesigns()
    {
        BoxLayoutRelumi.WallpaperCount.Should().Be(40);
        var sav = Load(BuildNoBoxDataFixture());
        sav.SetBoxWallpaper(79, 39);
        sav.GetBoxWallpaper(79).Should().Be(39);

        var wallpapers = JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["boxData"]!["wallPaper"]!.AsArray();
        wallpapers.Count.Should().Be(80);
        wallpapers[79]!.GetValue<int>().Should().Be(40);

        // New boxData defaults cycle through all 40 designs.
        var created = Load(BuildNoBoxDataFixture());
        created.SetBoxName(0, "Edited");
        var defaults = JsonNode.Parse(created.Write().Span)!["playerWork"]!["_saveData"]!["boxData"]!["wallPaper"]!.AsArray();
        defaults[0]!.GetValue<int>().Should().Be(1);
        defaults[39]!.GetValue<int>().Should().Be(40);
        defaults[40]!.GetValue<int>().Should().Be(1);
    }

    [Fact]
    public void MissingBoxDataCreatesOnEditAndStaysAbsentOtherwise()
    {
        var sav = Load(BuildNoBoxDataFixture());
        sav.GetBoxName(0).Should().Be("Box 1");
        sav.GetBoxWallpaper(0).Should().Be(0);
        sav.BoxesUnlocked.Should().Be(0);
        sav.CurrentBox.Should().Be(0);

        sav.CurrentBox = 0;
        sav.SetBoxWallpaper(0, 0);
        sav.SetBoxName(0, ReadOnlySpan<char>.Empty);
        JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["boxData"].Should().BeNull();

        sav.SetBoxName(79, "Last");
        var root = (JsonObject)JsonNode.Parse(sav.Write().Span)!;
        var box = root["playerWork"]!["_saveData"]!["boxData"]!.AsObject();
        box["trayName"]!.AsArray().Count.Should().Be(80);
        box["teamName"]!.AsArray().Count.Should().Be(6);
        box["teamPos"]!.AsArray().Count.Should().Be(36);
        box["wallPaper"]!.AsArray().Count.Should().Be(80);
        box["teamPos"]![0]!.GetValue<int>().Should().Be(65535);
        box["wallPaper"]![0]!.GetValue<int>().Should().Be(1);
        box["trayMax"]!.GetValue<int>().Should().Be(80);
        box["isOpened"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public void TeamSlotsLocksAndTeamNamesMapToJson()
    {
        var teamPos = new int[36];
        Array.Fill(teamPos, 65535);
        teamPos[0] = (2 << 8) | 5; // team 0, slot 0 -> box 2 slot 5
        teamPos[1] = (79 << 8) | 29; // team 0, slot 1 -> box 79 slot 29
        teamPos[6] = (1 << 8) | 2; // team 1, slot 0 -> box 1 slot 2
        var boxData = $"{{\"trayName\":[],\"teamName\":[],\"teamPos\":[{string.Join(',', teamPos)}],\"teamLock\":{(1 << 1)},\"trayMax\":80,\"currentTray\":0,\"isOpened\":false,\"wallPaper\":[],\"statusPut\":0}}";
        var json = $"{{\"playerWork\":{{\"_saveData\":{{\"version\":52,\"boxTray\":[],\"boxData\":{boxData},\"playerData\":{{\"mystatus\":{{\"name\":\"Tester\",\"rom_code\":0}},\"config\":{{\"msg_lang_id\":2}}}}}}}},\"lumi\":{{\"settings\":{{}}}}}}";
        var sav = Load(json);

        int indexTeam0 = (2 * 30) + 5;
        int indexLast = (79 * 30) + 29;
        int indexTeam1 = (1 * 30) + 2;
        sav.GetBoxSlotFlags(indexTeam0).Should().Be(StorageSlotSource.BattleTeam1);
        sav.GetBoxSlotFlags(indexLast).Should().Be(StorageSlotSource.BattleTeam1);
        sav.GetBoxSlotFlags(indexTeam1).Should().Be(StorageSlotSource.BattleTeam2 | StorageSlotSource.Locked);
        sav.GetBoxSlotFlags(0).Should().Be(StorageSlotSource.None);
        sav.BoxLayout.GetIsTeamLocked(1).Should().BeTrue();
        sav.BoxLayout.GetIsTeamLocked(0).Should().BeFalse();
        sav.IsBoxSlotLocked(1, 2).Should().BeTrue();
        sav.SwapBoxSlots(1, 2, 1, 3).Should().BeFalse();

        sav.BoxLayout.GetTeamName(0).Should().Be("Team 1");
        sav.BoxLayout.SetTeamName(1, new string('T', 20));
        sav.BoxLayout.SetTeamName(0, "Squad");

        // Swapping team-referenced box slots must move the pointer on export.
        sav.SwapBoxSlots(2, 5, 2, 6).Should().BeTrue();
        sav.GetBoxSlotFlags(indexTeam0).Should().Be(StorageSlotSource.None);
        sav.GetBoxSlotFlags((2 * 30) + 6).Should().Be(StorageSlotSource.BattleTeam1);

        var output = sav.Write();
        var root = (JsonObject)JsonNode.Parse(output.Span)!;
        var box = root["playerWork"]!["_saveData"]!["boxData"]!.AsObject();
        box["teamPos"]![0]!.GetValue<int>().Should().Be((2 << 8) | 6);
        box["teamPos"]![6]!.GetValue<int>().Should().Be((1 << 8) | 2);
        box["teamName"]![0]!["str"]!.GetValue<string>().Should().Be("Squad");
        box["teamName"]![1]!["str"]!.GetValue<string>().Should().Be(new string('T', BoxLayoutRelumi.TeamNameMaxLength));
        box["teamLock"]!.GetValue<int>().Should().Be(1 << 1);

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.GetBoxSlotFlags((2 * 30) + 6).Should().Be(StorageSlotSource.BattleTeam1);
        rel.GetBoxSlotFlags(indexTeam1).Should().Be(StorageSlotSource.BattleTeam2 | StorageSlotSource.Locked);
    }

    [Fact]
    public void CopyChangesTransfersTeamPointersAndBoxEdits()
    {
        var sav = Load(BuildFixture());
        var clone = (SAVRelumi)sav.Clone();
        clone.SetBoxName(3, "Cloned Box");
        clone.SetBoxWallpaper(3, 4);
        clone.CurrentBox = 3;
        sav.CopyChangesFrom(clone);

        sav.GetBoxName(3).Should().Be("Cloned Box");
        sav.GetBoxWallpaper(3).Should().Be(4);
        sav.CurrentBox.Should().Be(3);
        var output = sav.Write();
        var box = JsonNode.Parse(output.Span)!["playerWork"]!["_saveData"]!["boxData"]!;
        box["trayName"]![3]!["str"]!.GetValue<string>().Should().Be("Cloned Box");
        box["wallPaper"]![3]!.GetValue<int>().Should().Be(5);
        box["currentTray"]!.GetValue<int>().Should().Be(3);
    }

    [Fact]
    public void DaycareSlotsAndEggStateRoundTrip()
    {
        var sav = Load(BuildFixture());
        sav.DaycareSlotCount.Should().Be(2);
        sav.IsDaycareOccupied(0).Should().BeFalse();
        sav.IsDaycareOccupied(1).Should().BeFalse();
        sav.IsEggAvailable.Should().BeFalse();
        ((IDaycareRandomState<ulong>)sav).Seed.Should().Be(0);
        sav.Daycare.EggStepCount.Should().Be(0);

        // Default values must not create the missing block.
        sav.IsEggAvailable = false;
        ((IDaycareRandomState<ulong>)sav).Seed = 0;
        sav.SetDaycareOccupied(0, false);
        JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["azukariyaData"].Should().BeNull();

        var pk = new PB8R { Species = 906, CurrentLevel = 12, Move1 = 10 };
        pk.OriginalTrainerName = "Tester";
        pk.RefreshChecksum();
        pk.WriteEncryptedDataParty(sav.GetDaycareSlot(0).Span);
        sav.IsDaycareOccupied(0).Should().BeTrue();
        sav.IsDaycareOccupied(1).Should().BeFalse();

        sav.IsEggAvailable = true;
        ((IDaycareRandomState<ulong>)sav).Seed = 0x1122334455667788UL;
        sav.Daycare.EggStepCount = 1234;

        var output = sav.Write();
        var root = (JsonObject)JsonNode.Parse(output.Span)!;
        var daycare = root["playerWork"]!["_saveData"]!["azukariyaData"]!.AsObject();
        daycare["pokemonParam"]!.AsArray().Count.Should().Be(2);
        daycare["eggExist"]!.GetValue<bool>().Should().BeTrue();
        daycare["eggSeed"]!.GetValue<ulong>().Should().Be(0x1122334455667788UL);
        daycare["eggStepCount"]!.GetValue<int>().Should().Be(1234);
        var buffer = daycare["pokemonParam"]![0]!["buffer"]!.AsArray();
        buffer.Count.Should().Be(0x158);
        buffer.Select(n => n!.GetValue<byte>()).ToArray().Should().Equal(sav.GetDaycareSlot(0).ToArray());

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.IsDaycareOccupied(0).Should().BeTrue();
        rel.GetDecryptedPKM(rel.GetDaycareSlot(0).ToArray()).Species.Should().Be(906);
        rel.IsEggAvailable.Should().BeTrue();
        ((IDaycareRandomState<ulong>)rel).Seed.Should().Be(0x1122334455667788UL);
        rel.Daycare.EggStepCount.Should().Be(1234);

        // Clearing a daycare slot exports an empty buffer.
        rel.SetDaycareOccupied(0, false);
        rel.IsDaycareOccupied(0).Should().BeFalse();
        var cleared = JsonNode.Parse(rel.Write().Span)!["playerWork"]!["_saveData"]!["azukariyaData"]!["pokemonParam"]![0]!["buffer"]!.AsArray();
        cleared.Should().OnlyContain(n => n!.GetValue<byte>() == 0);
    }

    [Fact]
    public void DaycareStoredSlotWritesAndMissingBlockCreation()
    {
        var sav = Load(BuildNoBoxDataFixture());
        var pk = new PB8R { Species = 25, CurrentLevel = 8, Move1 = 84 };
        pk.OriginalTrainerName = "Tester";
        pk.RefreshChecksum();
        sav.SetSlotFormatStored(pk, sav.GetDaycareSlot(1).Span);
        sav.IsDaycareOccupied(1).Should().BeTrue();
        sav.GetDecryptedPKM(sav.GetDaycareSlot(1).ToArray()).Species.Should().Be(25);
        sav.IsEggAvailable = true;

        var output = sav.Write();
        var root = (JsonObject)JsonNode.Parse(output.Span)!;
        var daycare = root["playerWork"]!["_saveData"]!["azukariyaData"]!.AsObject();
        daycare["eggExist"]!.GetValue<bool>().Should().BeTrue();
        daycare["eggSeed"]!.GetValue<int>().Should().Be(0);
        using (var doc = JsonDocument.Parse(output))
            doc.RootElement.GetProperty("playerWork").GetProperty("_saveData").GetProperty("azukariyaData").GetProperty("eggSeed").ValueKind.Should().Be(JsonValueKind.Number);
        daycare["pokemonParam"]!.AsArray().Count.Should().Be(2);

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.IsDaycareOccupied(0).Should().BeFalse();
        rel.GetStoredSlot(rel.GetDaycareSlot(1).Span).Species.Should().Be(25);
    }

    [Fact]
    public void DaycareCloneAndCopyAreIsolated()
    {
        var sav = Load(BuildFixture());
        var clone = (SAVRelumi)sav.Clone();
        clone.IsEggAvailable = true;
        ((IDaycareRandomState<ulong>)clone).Seed = 99;
        sav.IsEggAvailable.Should().BeFalse();
        ((IDaycareRandomState<ulong>)sav).Seed.Should().Be(0);

        var pk = new PB8R { Species = 133, CurrentLevel = 5 };
        pk.RefreshChecksum();
        pk.WriteEncryptedDataParty(clone.GetDaycareSlot(0).Span);
        sav.CopyChangesFrom(clone);
        sav.IsDaycareOccupied(0).Should().BeTrue();
        sav.IsEggAvailable.Should().BeTrue();
        ((IDaycareRandomState<ulong>)sav).Seed.Should().Be(99);
    }

    [Fact]
    public void ReferenceSaveBoxesDaycareAndBattleTrainerValues()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;
        var bytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(bytes, out var sav, path).Should().BeTrue();
        var rel = sav.Should().BeOfType<SAVRelumi>().Subject;

        rel.BoxCount.Should().Be(80);
        rel.BoxesUnlocked.Should().Be(80);
        rel.CurrentBox.Should().Be(0);
        for (int box = 0; box < 80; box++)
        {
            rel.GetBoxName(box).Should().Be($"Box {box + 1}");
            rel.GetBoxWallpaper(box).Should().Be(box % 32);
        }
        for (int team = 0; team < 6; team++)
            rel.BoxLayout.GetTeamName(team).Should().Be($"Team {team + 1}");
        for (int i = 0; i < 36; i++)
            rel.BoxLayout.TeamSlots[i].Should().Be(-1);
        rel.GetBoxSlotFlags(0).Should().Be(StorageSlotSource.None);

        rel.DaycareSlotCount.Should().Be(2);
        rel.IsDaycareOccupied(0).Should().BeFalse();
        rel.IsDaycareOccupied(1).Should().BeFalse();
        rel.IsEggAvailable.Should().BeFalse();
        ((IDaycareRandomState<ulong>)rel).Seed.Should().Be(0);
        rel.Daycare.EggStepCount.Should().Be(0);

        rel.Records.GetRecord(0).Should().Be(0);
        rel.Records.GetRecord(2).Should().Be(1);
        rel.Records.GetRecord(4).Should().Be(1);
        rel.Records.GetRecord(5).Should().Be(28);
        rel.GetRecordMax(2).Should().Be(999999);

        rel.BattleTrainer.GetIsWin(0).Should().BeFalse();
        rel.BattleTrainer.GetIsWin(1).Should().BeTrue();
        rel.BattleTrainer.GetIsBattleSearcher(0).Should().BeFalse();
        rel.BattleTrainer.AnyDefeated.Should().BeTrue();
        rel.BattleTrainer.AnyUndefeated.Should().BeTrue();
    }

    [Fact]
    public void SwapBoxMovesNamesWallpapersAndProtectsTeamBoxes()
    {
        var sav = Load(BuildFixture());
        sav.SetBoxName(78, "Before 79");
        sav.SetBoxName(79, "Before 80");
        sav.SetBoxWallpaper(78, 2);
        sav.SetBoxWallpaper(79, 7);
        sav.SwapBox(78, 79).Should().BeTrue();
        sav.GetBoxName(78).Should().Be("Before 80");
        sav.GetBoxName(79).Should().Be("Before 79");
        sav.GetBoxWallpaper(78).Should().Be(7);
        sav.GetBoxWallpaper(79).Should().Be(2);

        var box = JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["boxData"]!;
        box["trayName"]![78]!["str"]!.GetValue<string>().Should().Be("Before 80");
        box["trayName"]![79]!["str"]!.GetValue<string>().Should().Be("Before 79");
        box["wallPaper"]![78]!.GetValue<int>().Should().Be(8);
        box["wallPaper"]![79]!.GetValue<int>().Should().Be(3);

        // A battle-team slot protects its whole box from being moved.
        var teamPos = new int[36];
        Array.Fill(teamPos, 65535);
        teamPos[0] = 0; // box 0, slot 0
        var withTeam = Load($"{{\"playerWork\":{{\"_saveData\":{{\"version\":52,\"boxTray\":[],\"boxData\":{{\"trayName\":[],\"teamName\":[],\"teamPos\":[{string.Join(',', teamPos)}],\"teamLock\":0,\"trayMax\":80,\"currentTray\":0,\"isOpened\":false,\"wallPaper\":[],\"statusPut\":0}},\"playerData\":{{\"mystatus\":{{\"name\":\"Tester\",\"rom_code\":0}},\"config\":{{\"msg_lang_id\":2}}}},\"unknown\":true}}}},\"lumi\":{{\"settings\":{{}}}}}}");
        withTeam.SetBoxName(0, "Team Box");
        withTeam.SetBoxName(1, "Other Box");
        withTeam.SwapBox(0, 1).Should().BeFalse();
        withTeam.GetBoxName(0).Should().Be("Team Box");
        withTeam.GetBoxName(1).Should().Be("Other Box");
    }

    [Fact]
    public void VanillaBDSPSubeditorInterfacesStayUnchanged()
    {
        var bdsp = new SAV8BS();
        bdsp.BoxCount.Should().Be(40);
        bdsp.BoxLayout.GetTeamName(0).Should().Be("Team 1");
        bdsp.GetBoxSlotFlags(0).Should().Be(StorageSlotSource.None);
        bdsp.FlagWork.CountWork.Should().Be(FlagWork8b.COUNT_WORK);
        bdsp.FlagWork.CountFlag.Should().Be(FlagWork8b.COUNT_FLAG);
        bdsp.FlagWork.CountSystem.Should().Be(FlagWork8b.COUNT_SYSTEM);
        IFlagWork8b work = bdsp.FlagWork;
        work.SetFlag(1, true);
        bdsp.FlagWork.GetFlag(1).Should().BeTrue();
        bdsp.EventWorkCount.Should().Be(FlagWork8b.COUNT_WORK);
        bdsp.RecordCount.Should().Be(Record8b.RecordCount);
        bdsp.GetRecordMax(2).Should().Be(999999);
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
