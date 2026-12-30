using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.Saves.Relumi;

public class RelumiEventRecordTests
{
    private static SAVRelumi Load(string json)
    {
        SaveUtil.TryGetSaveFile(Encoding.UTF8.GetBytes(json), out var sav).Should().BeTrue();
        return sav.Should().BeOfType<SAVRelumi>().Subject;
    }

    private static string BuildFixture(string extraSave = "")
    {
        var sb = new StringBuilder();
        sb.Append("{\"playerWork\":{\"_saveData\":{\"version\":52,\"boxTray\":[],\"playerData\":{\"mystatus\":{\"name\":\"Tester\",\"rom_code\":0},\"config\":{\"msg_lang_id\":2}}");
        if (extraSave.Length != 0)
            sb.Append(',').Append(extraSave);
        sb.Append("}},\"lumi\":{\"settings\":{}}}");
        return sb.ToString();
    }

    private static string CreateRecordArray(int[] active)
    {
        var first = $"{{\"record\":[{string.Join(',', active)}]}}";
        var rest = string.Join(',', Enumerable.Range(1, 11).Select(_ => "{\"record\":[" + string.Join(',', new int[30]) + "]}"));
        return $"{{\"records\":[{first},{rest}]}}";
    }

    [Fact]
    public void MissingWorkArraysStayAbsentAndAreCreatedOnDemand()
    {
        var sav = Load(BuildFixture());
        sav.EventWork.CountFlag.Should().Be(15000);
        sav.EventWork.CountSystem.Should().Be(15000);
        sav.EventWork.CountWork.Should().Be(5000);
        sav.EventWorkCount.Should().Be(5000);
        sav.EventWork.GetFlag(0).Should().BeFalse();
        sav.EventWork.GetSystemFlag(0).Should().BeFalse();
        sav.EventWork.GetWork(0).Should().Be(0);

        sav.EventWork.SetFlag(0, false);
        sav.EventWork.SetSystemFlag(0, false);
        sav.EventWork.SetWork(0, 0);
        JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["boolValues"].Should().BeNull();
        JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["systemFlags"].Should().BeNull();
        JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["intValues"].Should().BeNull();

        sav.EventWork.SetFlag(14999, true);
        sav.EventWork.SetSystemFlag(133, true);
        sav.EventWork.SetWork(4999, -7);

        var output = sav.Write();
        var root = (JsonObject)JsonNode.Parse(output.Span)!;
        var save = root["playerWork"]!["_saveData"]!.AsObject();
        save["boolValues"]!.AsArray().Count.Should().Be(15000);
        save["boolValues"]![14999]!.GetValue<bool>().Should().BeTrue();
        save["boolValues"]![0]!.GetValue<bool>().Should().BeFalse();
        save["systemFlags"]!.AsArray().Count.Should().Be(15000);
        save["systemFlags"]![133]!.GetValue<bool>().Should().BeTrue();
        save["intValues"]!.AsArray().Count.Should().Be(5000);
        save["intValues"]![4999]!.GetValue<int>().Should().Be(-7);

        using (var doc = JsonDocument.Parse(output))
        {
            var dsave = doc.RootElement.GetProperty("playerWork").GetProperty("_saveData");
            dsave.GetProperty("boolValues")[14999].ValueKind.Should().Be(JsonValueKind.True);
            dsave.GetProperty("systemFlags")[133].ValueKind.Should().Be(JsonValueKind.True);
            dsave.GetProperty("intValues")[4999].ValueKind.Should().Be(JsonValueKind.Number);
        }

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.EventWork.GetFlag(14999).Should().BeTrue();
        rel.EventWork.GetSystemFlag(133).Should().BeTrue();
        rel.EventWork.GetWork(4999).Should().Be(-7);
        rel.EventWork.GetFlag(0).Should().BeFalse();
    }

    [Fact]
    public void ExistingWorkArraysKeepLengthsAndTypesWhenEdited()
    {
        var extra = "\"boolValues\":[false,true,false],\"systemFlags\":[true],\"intValues\":[5,6]";
        var sav = Load(BuildFixture(extra));
        sav.EventWork.GetFlag(1).Should().BeTrue();
        sav.EventWork.GetSystemFlag(0).Should().BeTrue();
        sav.EventWork.GetWork(1).Should().Be(6);

        sav.EventWork.SetFlag(1, false);
        sav.EventWork.SetFlag(2, true);
        sav.EventWork.SetFlag(3, true);
        sav.EventWork.SetSystemFlag(0, false);
        sav.EventWork.SetWork(0, 5);
        sav.EventWork.SetWork(1, -3);
        sav.EventWork.SetWork(2, 9);

        var output = sav.Write();
        var save = JsonNode.Parse(output.Span)!["playerWork"]!["_saveData"]!.AsObject();
        save["boolValues"]!.AsArray().Count.Should().Be(4);
        save["boolValues"]![0]!.GetValue<bool>().Should().BeFalse();
        save["boolValues"]![1]!.GetValue<bool>().Should().BeFalse();
        save["boolValues"]![2]!.GetValue<bool>().Should().BeTrue();
        save["boolValues"]![3]!.GetValue<bool>().Should().BeTrue();
        save["systemFlags"]!.AsArray().Count.Should().Be(1);
        save["systemFlags"]![0]!.GetValue<bool>().Should().BeFalse();
        save["intValues"]!.AsArray().Count.Should().Be(3);
        save["intValues"]![0]!.GetValue<int>().Should().Be(5);
        save["intValues"]![1]!.GetValue<int>().Should().Be(-3);
        save["intValues"]![2]!.GetValue<int>().Should().Be(9);
    }

    [Fact]
    public void WorkIndicesOutOfRangeThrow()
    {
        var sav = Load(BuildFixture());
        Action flagGet = () => sav.EventWork.GetFlag(15000);
        Action flagSet = () => sav.EventWork.SetFlag(-1, true);
        Action systemGet = () => sav.EventWork.GetSystemFlag(15000);
        Action workGet = () => sav.EventWork.GetWork(5000);
        Action workSet = () => sav.EventWork.SetWork(5000, 1);
        flagGet.Should().Throw<ArgumentOutOfRangeException>();
        flagSet.Should().Throw<ArgumentOutOfRangeException>();
        systemGet.Should().Throw<ArgumentOutOfRangeException>();
        workGet.Should().Throw<ArgumentOutOfRangeException>();
        workSet.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SaveFileWorkArrayFacadeMatchesBlock()
    {
        var sav = Load(BuildFixture("\"intValues\":[0,42]"));
        sav.GetWork(1).Should().Be(42);
        sav.SetWork(1, 7);
        sav.EventWork.GetWork(1).Should().Be(7);
        sav.EventWorkCount.Should().Be(5000);
    }

    [Fact]
    public void RecordsReadWriteClampAndPreserveOtherBlocks()
    {
        var active = new int[30];
        active[2] = 1;
        active[4] = 1;
        active[5] = 28;
        var sav = Load(BuildFixture($"\"record\":{CreateRecordArray(active)}"));
        sav.RecordCount.Should().Be(30);
        sav.Records.GetRecord(2).Should().Be(1);
        sav.Records.GetRecord(4).Should().Be(1);
        sav.Records.GetRecord(5).Should().Be(28);
        sav.GetRecordMax(2).Should().Be(999999);

        sav.SetRecord(2, 123);
        sav.Records.AddRecord(2, 2);
        sav.Records.SetRecord(4, 2_000_000);
        sav.Records.AddRecord(5, 1);

        var output = sav.Write();
        var root = (JsonObject)JsonNode.Parse(output.Span)!;
        var record = root["playerWork"]!["_saveData"]!["record"]!["records"]!.AsArray();
        record.Count.Should().Be(12);
        record[0]!["record"]![2]!.GetValue<int>().Should().Be(125);
        record[0]!["record"]![4]!.GetValue<int>().Should().Be(999999);
        record[0]!["record"]![5]!.GetValue<int>().Should().Be(29);
        record[1]!["record"]!.AsArray().Should().OnlyContain(n => n!.GetValue<int>() == 0);

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.GetRecord(2).Should().Be(125);
        rel.GetRecord(4).Should().Be(999999);
        rel.GetRecord(5).Should().Be(29);
        rel.GetRecordOffset(29).Should().Be(29 * 4);
    }

    [Fact]
    public void RecordBlockIsCreatedOnlyWhenWritten()
    {
        var sav = Load(BuildFixture());
        sav.SetRecord(2, 0);
        sav.Records.AddRecord(4, 0);
        JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["record"].Should().BeNull();

        sav.SetRecord(2, 1);
        var output = sav.Write();
        var records = JsonNode.Parse(output.Span)!["playerWork"]!["_saveData"]!["record"]!["records"]!.AsArray();
        records.Count.Should().Be(12);
        records[0]!["record"]!.AsArray().Count.Should().Be(30);
        records[0]!["record"]![2]!.GetValue<int>().Should().Be(1);
    }

    [Fact]
    public void SlotWritesIncrementCaptureAndEggRecords()
    {
        var active = new int[30];
        var sav = Load(BuildFixture($"\"record\":{CreateRecordArray(active)}"));
        var pk = new PB8R { Species = 906, CurrentLevel = 10, Move1 = 10 };
        pk.OriginalTrainerName = "Tester";
        pk.RefreshChecksum();
        sav.SetBoxSlotAtIndex(pk, 0, 0);
        sav.Records.GetRecord(2).Should().Be(1);
        sav.Records.GetRecord(4).Should().Be(0);

        var egg = new PB8R { Species = 133, IsEgg = true, CurrentLevel = 1 };
        egg.OriginalTrainerName = "Tester";
        egg.RefreshChecksum();
        sav.SetBoxSlotAtIndex(egg, 0, 1);
        sav.Records.GetRecord(2).Should().Be(1);
        sav.Records.GetRecord(4).Should().Be(1);
    }

    [Fact]
    public void MissingRecordBlockCreatedBySlotWrite()
    {
        var sav = Load(BuildFixture());
        var pk = new PB8R { Species = 1000, CurrentLevel = 40, Move1 = 10 };
        pk.OriginalTrainerName = "Tester";
        pk.RefreshChecksum();
        sav.SetBoxSlotAtIndex(pk, 0, 0);
        sav.Records.GetRecord(2).Should().Be(1);
        var records = JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["record"]!["records"]!.AsArray();
        records.Count.Should().Be(12);
        records[0]!["record"]!.AsArray().Count.Should().Be(30);
    }

    [Fact]
    public void BattleTrainerStatusReadsWritesAndPreservesMissingBlock()
    {
        var sav = Load(BuildFixture());
        sav.BattleTrainer.AnyDefeated.Should().BeFalse();
        sav.BattleTrainer.AnyUndefeated.Should().BeTrue();
        sav.BattleTrainer.SetIsWin(0, false);
        sav.BattleTrainer.SetIsBattleSearcher(0, false);
        JsonNode.Parse(sav.Write().Span)!["playerWork"]!["_saveData"]!["tr_battleData"].Should().BeNull();

        sav.BattleTrainer.SetIsWin(5, true);
        sav.BattleTrainer.SetIsBattleSearcher(6, true);
        sav.BattleTrainer.GetIsWin(5).Should().BeTrue();
        sav.BattleTrainer.GetIsWin(0).Should().BeFalse();
        sav.BattleTrainer.GetIsBattleSearcher(6).Should().BeTrue();
        sav.BattleTrainer.AnyDefeated.Should().BeTrue();

        var output = sav.Write();
        var data = JsonNode.Parse(output.Span)!["playerWork"]!["_saveData"]!["tr_battleData"]!.AsArray();
        data.Count.Should().Be(10000);
        data[5]!["IsWin"]!.GetValue<bool>().Should().BeTrue();
        data[6]!["IsBattleSearcher"]!.GetValue<bool>().Should().BeTrue();
        data[0]!["IsWin"]!.GetValue<bool>().Should().BeFalse();

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.BattleTrainer.GetIsWin(5).Should().BeTrue();
        rel.BattleTrainer.GetIsBattleSearcher(6).Should().BeTrue();
    }

    [Fact]
    public void BattleTrainerDefeatAndRebattleAllUpdateAllEntries()
    {
        var sav = Load(BuildFixture());
        sav.BattleTrainer.DefeatAll();
        sav.BattleTrainer.AnyDefeated.Should().BeTrue();
        sav.BattleTrainer.AnyUndefeated.Should().BeFalse();
        sav.BattleTrainer.GetIsWin(9999).Should().BeTrue();
        sav.BattleTrainer.GetIsBattleSearcher(9999).Should().BeFalse();

        sav.BattleTrainer.RebattleAll();
        sav.BattleTrainer.AnyDefeated.Should().BeFalse();
        sav.BattleTrainer.AnyUndefeated.Should().BeTrue();
        sav.BattleTrainer.GetIsWin(0).Should().BeFalse();
        sav.BattleTrainer.GetIsBattleSearcher(0).Should().BeTrue();
        sav.BattleTrainer.GetIsBattleSearcher(9999).Should().BeTrue();

        Action bad = () => sav.BattleTrainer.GetIsWin(10000);
        bad.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ReferenceSaveWorkAndRecordValuesMatchJson()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;
        var bytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(bytes, out var sav, path).Should().BeTrue();
        var rel = sav.Should().BeOfType<SAVRelumi>().Subject;
        var original = (JsonObject)JsonNode.Parse(bytes)!;
        var save = original["playerWork"]!["_saveData"]!.AsObject();

        var bools = save["boolValues"]!.AsArray();
        var system = save["systemFlags"]!.AsArray();
        var ints = save["intValues"]!.AsArray();
        bools.Count.Should().Be(15000);
        system.Count.Should().Be(15000);
        ints.Count.Should().Be(5000);
        for (int i = 0; i < bools.Count; i++)
            rel.EventWork.GetFlag(i).Should().Be(bools[i]!.GetValue<bool>());
        for (int i = 0; i < system.Count; i++)
            rel.EventWork.GetSystemFlag(i).Should().Be(system[i]!.GetValue<bool>());
        for (int i = 0; i < ints.Count; i++)
            rel.EventWork.GetWork(i).Should().Be(ints[i]!.GetValue<int>());
        rel.EventWork.GetWork(48).Should().Be(2);

        rel.Records.GetRecord(2).Should().Be(1);
        rel.Records.GetRecord(4).Should().Be(1);
        rel.Records.GetRecord(5).Should().Be(28);
        rel.BattleTrainer.GetIsWin(1).Should().BeTrue();
        rel.BattleTrainer.GetIsWin(0).Should().BeFalse();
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
