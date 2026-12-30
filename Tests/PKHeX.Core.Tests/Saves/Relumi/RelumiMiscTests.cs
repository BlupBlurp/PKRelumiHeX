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

public class RelumiMiscTests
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

    private static JsonObject GetSaveData(byte[] output)
        => (JsonObject)JsonNode.Parse(output)!["playerWork"]!["_saveData"]!;

    private static readonly string[] W9Blocks =
    [
        "saveUgItem", "ugSaveData", "ugCountRecord", "saveSeal", "ballDecoData", "ballDecoExtraData",
        "poffinSaveData", "systemData", "enc_sv_data",
    ];

    [Fact]
    public void MissingBlocksStayAbsentOnNoOpWrites()
    {
        var sav = Load(BuildFixture());

        // Default getters and no-op writes must not materialize any W9 block.
        sav.Underground.ReadItems().Should().HaveCount(999);
        sav.Underground.WriteItems(sav.Underground.ReadItems());
        sav.Underground.ReturnZoneID = 0;
        sav.Underground.ReturnGridPositionX = 0;
        sav.Underground.ReturnGridPositionY = 0;
        sav.Underground.ReturnGridPositionZ = 0;
        sav.Underground.ReturnUgZoneID = 0;
        sav.Underground.ZenmetsuZoneID = 0;
        sav.Underground.ZenmetsuPositionX = 0;
        sav.Underground.ZenmetsuPositionY = 0;
        sav.Underground.ZenmetsuPositionZ = 0;
        sav.Underground.ZenmetsuDirection = 0;
        sav.Underground.TalkPlayerDataID = 0;
        sav.Underground.TalkPlayerCount = 0;
        sav.Underground.SetNPCSeen(0, 0);
        sav.Underground.TalkedNPC.Should().Be(0);
        sav.Underground.DigFossilPlayCount = 0;
        sav.Underground.NumStatueBroadcastOnTV = 0;
        sav.Underground.NumTimesSecretBaseBroadcastOnTVWereLiked = 0;
        sav.Underground.SomeoneSecretBaseLikeCount = 0;
        sav.Underground.NumSuccessfulLightStoneSearches = 0;
        sav.Underground.Reserved1 = 0;
        sav.Underground.Reserved2 = 0;

        sav.SealList.ReadItems().Should().HaveCount(200);
        sav.SealList.WriteItems(sav.SealList.ReadItems());
        sav.BallDeco.CapsuleCount = 0;
        sav.BallDeco.SetAttachCapsuleTray(0, -1);
        sav.BallDeco.SetAttachCapsulePosition(0, -1);

        sav.Poffins.GetPoffins().Should().HaveCount(100);
        sav.Poffins.GetPoffins().Should().OnlyContain(p => p.IsNull);
        sav.Poffins.SetPoffins(sav.Poffins.GetPoffins());
        sav.Poffins.CookingCount = 0;

        sav.Misc.System.CountStart = 0;
        sav.Misc.System.TicksStart = 0;
        sav.Misc.System.CountLatest = 0;
        sav.Misc.System.TicksLatest = 0;
        sav.Misc.System.CountPenalty = 0;
        sav.Misc.System.TicksPenalty = 0;
        sav.Misc.System.CountDaily = 0;
        sav.Misc.System.TicksDaily = 0;
        sav.Misc.System.FdBgmEvent = 0;

        var enc = sav.Misc.Encounter;
        enc.EncounterWalkCount = 0;
        enc.SafariRandSeed = 0;
        enc.GenerateRandSeed = 0;
        enc.HillTalkFlag = false;
        enc.HillEncTblIdx1 = 0;
        enc.HillEncTblIdx2 = 1;
        enc.HoneyLastUpdateMinutes = 0;
        enc.HoneyTreeNo = 0;
        enc.SetHoneyTree(0, default);
        enc.SetSwayGrass(0, default);
        enc.BeforeZone = 0;
        enc.OldZone = 0;
        enc.SetMovePokeData(0, enc.GetMovePokeData(0));
        enc.SetMovePokeData(1, enc.GetMovePokeData(1));
        enc.GenerateValid = false;
        enc.SprayCount = 0;
        enc.SprayType = 0;
        enc.VsSeekerCharge = 100;
        enc.PokeRadarCharge = 50;
        enc.FluteType = 0;

        enc.GetMovePokeData(0).MonsNo.Should().Be(481);
        enc.GetMovePokeData(1).MonsNo.Should().Be(488);
        enc.GetHoneyTree(0).Should().Be(default(EncounterRelumi.HoneyTreeInfo));

        var output = sav.Write();
        var save = GetSaveData(output.ToArray());
        foreach (var key in W9Blocks)
            save[key].Should().BeNull($"{key} must stay absent until edited");
        save["unionSaveData"].Should().BeNull();
        save["reBuffNameData"].Should().BeNull();
        save["version"]!.GetValue<int>().Should().Be(52);
    }

    [Fact]
    public void UndergroundBlocksCreateCanonicalJsonOnEdit()
    {
        var sav = Load(BuildFixture());
        var items = sav.Underground.ReadItems();
        items[0].Count = 9;
        items[0].HideNewFlag = false; // JSON VanishNew = !HideNewFlag
        items[0].IsFavoriteFlag = true;
        sav.Underground.WriteItems(items);
        sav.Underground.ReturnZoneID = 12;
        sav.Underground.ReturnGridPositionX = -3;
        sav.Underground.ReturnGridPositionY = 4;
        sav.Underground.ReturnGridPositionZ = 5;
        sav.Underground.ReturnUgZoneID = 6;
        sav.Underground.ZenmetsuZoneID = 7;
        sav.Underground.ZenmetsuPositionX = 1.5f;
        sav.Underground.ZenmetsuPositionY = -2.25f;
        sav.Underground.ZenmetsuPositionZ = 3.75f;
        sav.Underground.ZenmetsuDirection = 2;
        sav.Underground.TalkPlayerDataID = 4000000000u;
        sav.Underground.TalkPlayerCount = 8;
        sav.Underground.SetNPCSeen(5, 2);
        sav.Underground.DigFossilPlayCount = 4;
        sav.Underground.Reserved1 = 99;

        var output = sav.Write();
        var save = GetSaveData(output.ToArray());

        var ugItems = save["saveUgItem"]!.AsArray();
        ugItems.Count.Should().Be(5000);
        ugItems[0]!["Count"]!.GetValue<int>().Should().Be(9);
        ugItems[0]!["VanishNew"]!.GetValue<bool>().Should().BeTrue();
        ugItems[0]!["FavoriteFlag"]!.GetValue<bool>().Should().BeTrue();
        ugItems[1]!["Count"]!.GetValue<int>().Should().Be(0);
        ugItems[4999]!["FavoriteFlag"]!.GetValue<bool>().Should().BeFalse();

        var ug = save["ugSaveData"]!.AsObject();
        ug["ReturnZoneID"]!.GetValue<int>().Should().Be(12);
        ug["ReturnGridPosX"]!.GetValue<int>().Should().Be(-3);
        ug["ReturnPosY"]!.GetValue<int>().Should().Be(4);
        ug["ReturnGridPosZ"]!.GetValue<int>().Should().Be(5);
        ug["ReturnUgZoneID"]!.GetValue<int>().Should().Be(6);
        var ground = ug["ReturnZenmetsu_Ground"]!.AsObject();
        ground["zoneID"]!.GetValue<int>().Should().Be(7);
        ground["posX"]!.GetValue<float>().Should().Be(1.5f);
        ground["posY"]!.GetValue<float>().Should().Be(-2.25f);
        ground["posZ"]!.GetValue<float>().Should().Be(3.75f);
        ground["dir"]!.GetValue<int>().Should().Be(2);
        ug["DigPoints"]!.AsArray().Should().BeEmpty();
        ug["EncountPokes"]!.AsArray().Count.Should().Be(15);
        ug["EncountPokes"]![0]!["buffer"]!.AsArray().Should().BeEmpty();
        ug["EncountPokePositions"]!.AsArray().Count.Should().Be(15);
        ug["EncountPokePositions"]![0]!["x"]!.GetValue<float>().Should().Be(0);
        var record = ug["ugRecord"]!.AsObject();
        record["talkPlayerDataID"]!.GetValue<uint>().Should().Be(4000000000u);
        record["talkPlayerCount"]!.GetValue<uint>().Should().Be(8);
        record["myBase"]!["ugStoneStatue"]!.AsArray().Count.Should().Be(30);
        var talked = ug["TalkedNPCsID"]!.AsArray();
        talked.Count.Should().Be(100);
        talked[5]!.GetValue<int>().Should().Be(2);

        var counts = save["ugCountRecord"]!.AsObject();
        counts.Count.Should().Be(7);
        counts["DigFossilPlayCount"]!.GetValue<int>().Should().Be(4);
        counts["reserved_long01"]!.GetValue<long>().Should().Be(99);
        counts["reserved_long02"]!.GetValue<long>().Should().Be(0);

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.Underground.ReturnZoneID.Should().Be(12);
        rel.Underground.ZenmetsuPositionX.Should().Be(1.5f);
        rel.Underground.TalkPlayerDataID.Should().Be(4000000000u);
        rel.Underground.TalkedNPC.Should().Be(1);
        rel.Underground.DigFossilPlayCount.Should().Be(4);
        rel.Underground.Reserved1.Should().Be(99);
        var reread = rel.Underground.ReadItems();
        reread[0].Count.Should().Be(9);
        reread[0].HideNewFlag.Should().BeFalse();
        reread[0].IsFavoriteFlag.Should().BeTrue();
    }

    [Fact]
    public void SealBallDecoAndPoffinBlocksCreateCanonicalJsonOnEdit()
    {
        var sav = Load(BuildFixture());
        var seals = sav.SealList.ReadItems();
        seals[3].IsGet = true;
        seals[3].Count = 2;
        seals[3].TotalCount = 5;
        sav.SealList.WriteItems(seals);
        sav.BallDeco.CapsuleCount = 5;
        sav.BallDeco.SetAttachCapsuleTray(4, 2);
        sav.BallDeco.SetAttachCapsulePosition(4, 7);

        var poffins = sav.Poffins.GetPoffins();
        poffins[1].MstID = 5;
        poffins[1].Level = 10;
        poffins[1].Taste = 3;
        poffins[1].IsNew = true;
        poffins[1].FlavorSpicy = 1;
        poffins[1].FlavorDry = 2;
        sav.Poffins.SetPoffins(poffins);
        sav.Poffins.CookingCount = 3;

        var output = sav.Write();
        var save = GetSaveData(output.ToArray());

        var sealData = save["saveSeal"]!.AsArray();
        sealData.Count.Should().Be(200);
        sealData[3]!["IsGet"]!.GetValue<bool>().Should().BeTrue();
        sealData[3]!["Count"]!.GetValue<int>().Should().Be(2);
        sealData[3]!["TotalCount"]!.GetValue<int>().Should().Be(5);
        sealData[0]!["IsGet"]!.GetValue<bool>().Should().BeFalse();

        var deco = save["ballDecoData"]!.AsObject();
        deco["CapsuleCount"]!.GetValue<int>().Should().Be(5);
        var capsules = deco["CapsuleDatas"]!.AsArray();
        capsules.Count.Should().Be(99);
        capsules[0]!["AffixSealCount"]!.GetValue<int>().Should().Be(0);
        capsules[0]!["AffixSealDatas"]!.AsArray().Count.Should().Be(20);
        capsules[0]!["AffixSealDatas"]![0]!["SealId"]!.GetValue<int>().Should().Be(0);

        var extra = save["ballDecoExtraData"]!.AsObject();
        extra["AttachCapsuleTrays"]!.AsArray().Count.Should().Be(99);
        extra["AttachCapsuleTrays"]![4]!.GetValue<int>().Should().Be(2);
        extra["AttachCapsuleTrays"]![0]!.GetValue<int>().Should().Be(-1);
        extra["AttachCapsulePositions"]![4]!.GetValue<int>().Should().Be(7);
        extra["AttachCapsulePositions"]![98]!.GetValue<int>().Should().Be(-1);

        var poffinData = save["poffinSaveData"]!.AsObject();
        poffinData["CookingCount"]!.GetValue<int>().Should().Be(3);
        var poffinArray = poffinData["Poffins"]!.AsArray();
        poffinArray.Count.Should().Be(100);
        poffinArray[0]!["MstID"]!.GetValue<int>().Should().Be(255);
        poffinArray[0]!["Flavor"]!.AsArray().Should().BeEmpty();
        poffinArray[1]!["MstID"]!.GetValue<int>().Should().Be(5);
        poffinArray[1]!["Level"]!.GetValue<int>().Should().Be(10);
        poffinArray[1]!["Taste"]!.GetValue<int>().Should().Be(3);
        poffinArray[1]!["IsNew"]!.GetValue<bool>().Should().BeTrue();
        poffinArray[1]!["Flavor"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1, 2, 0, 0, 0);

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.BallDeco.CapsuleCount.Should().Be(5);
        rel.BallDeco.GetAttachCapsuleTray(4).Should().Be(2);
        rel.BallDeco.GetAttachCapsulePosition(4).Should().Be(7);
        rel.Poffins.CookingCount.Should().Be(3);
        var rereadSeals = rel.SealList.ReadItems();
        rereadSeals[3].IsGet.Should().BeTrue();
        rereadSeals[3].Count.Should().Be(2);
        rereadSeals[3].TotalCount.Should().Be(5);
        var rereadPoffins = rel.Poffins.GetPoffins();
        rereadPoffins[1].MstID.Should().Be(5);
        rereadPoffins[1].IsNew.Should().BeTrue();
        rereadPoffins[1].FlavorSour.Should().Be(0);
    }

    [Fact]
    public void SystemAndEncounterBlocksCreateCanonicalJsonOnEdit()
    {
        var sav = Load(BuildFixture());
        var system = sav.Misc.System;
        system.CountStart = 1;
        system.TicksStart = 134409603809448804;
        system.CountLatest = 2;
        system.TicksLatest = 134409662756453245;
        system.CountPenalty = 3;
        system.TicksPenalty = -5;
        system.CountDaily = 4;
        system.TicksDaily = 6;
        system.FdBgmEvent = 1852763625;

        var enc = sav.Misc.Encounter;
        enc.EncounterWalkCount = 10;
        enc.HillTalkFlag = true;
        enc.HillEncTblIdx2 = 3;
        enc.HoneyLastUpdateMinutes = 29941544;
        enc.SetHoneyTree(2, new EncounterRelumi.HoneyTreeInfo(true, 60, 25, 1, 2));
        enc.SetSwayGrass(1, new EncounterRelumi.SwayGrassInfo(25, 4));
        enc.BeforeZone = 353;
        enc.SetMovePokeData(1, enc.GetMovePokeData(1) with { EncountStatus = 1, Hp = 20 });
        enc.GenerateValid = true;
        enc.VsSeekerCharge = 42;

        var output = sav.Write();
        var save = GetSaveData(output.ToArray());

        var sys = save["systemData"]!.AsObject();
        sys["StartTime"]!.AsObject().Count.Should().Be(2);
        sys["StartTime"]!["saveCount"]!.GetValue<int>().Should().Be(1);
        sys["StartTime"]!["timestmp"]!.GetValue<long>().Should().Be(134409603809448804);
        sys["PenaltyTime"]!["timestmp"]!.GetValue<long>().Should().Be(-5);
        sys["DailyEventLastTime"]!["saveCount"]!.GetValue<int>().Should().Be(4);
        sys["nxSnapshot"]!.AsArray().Count.Should().Be(208);
        sys["fd_bgmEvnet"]!.GetValue<long>().Should().Be(1852763625);
        for (int i = 0; i < 6; i++)
            sys[$"reserved_long{i}"]!.GetValue<long>().Should().Be(0);

        var e = save["enc_sv_data"]!.AsObject();
        e["encountWalkCount"]!.GetValue<int>().Should().Be(10);
        e["HillBackData"]!["TalkFlg"]!.GetValue<bool>().Should().BeTrue();
        e["HillBackData"]!["EncTblIdx2"]!.GetValue<int>().Should().Be(3);
        e["HoneyTree"]!["LastUpdateMinutes"]!.GetValue<long>().Should().Be(29941544);
        var honey = e["HoneyTree"]!["HoneyData"]!.AsArray();
        honey.Count.Should().Be(21);
        honey[2]!["Spreaded"]!.GetValue<bool>().Should().BeTrue();
        honey[2]!["Minutes"]!.GetValue<int>().Should().Be(60);
        honey[2]!["TblMonsNo"]!.GetValue<int>().Should().Be(25);
        honey[2]!["RareLv"]!.GetValue<int>().Should().Be(1);
        honey[2]!["SwayLv"]!.GetValue<int>().Should().Be(2);
        var sway = e["SwayGrassHist"]!["SwayGrassRec"]!.AsArray();
        sway.Count.Should().Be(3);
        sway[1]!["MonsNo"]!.GetValue<int>().Should().Be(25);
        sway[1]!["Chain"]!.GetValue<int>().Should().Be(4);
        e["PlayerZoneHist"]!["BeforeZone"]!.GetValue<int>().Should().Be(353);
        var moves = e["MovePokeData"]!.AsArray();
        moves.Count.Should().Be(2);
        moves[0]!["MonsNo"]!.GetValue<int>().Should().Be(481);
        moves[1]!["MonsNo"]!.GetValue<int>().Should().Be(488);
        moves[1]!["Hp"]!.GetValue<int>().Should().Be(20);
        moves[1]!["EncountStatus"]!.GetValue<int>().Should().Be(1);
        e["BtlSearcherCharge"]!.GetValue<int>().Should().Be(42);
        e["PokeToreCharge"]!.GetValue<int>().Should().Be(50);
        e["GenerateValid"]!.GetValue<bool>().Should().BeTrue();

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.Misc.System.TicksStart.Should().Be(134409603809448804);
        rel.Misc.System.TicksPenalty.Should().Be(-5);
        rel.Misc.System.FdBgmEvent.Should().Be(1852763625);
        rel.Misc.Encounter.EncounterWalkCount.Should().Be(10);
        rel.Misc.Encounter.HillEncTblIdx2.Should().Be(3);
        rel.Misc.Encounter.GetHoneyTree(2).Should().Be(new EncounterRelumi.HoneyTreeInfo(true, 60, 25, 1, 2));
        rel.Misc.Encounter.GetSwayGrass(1).Should().Be(new EncounterRelumi.SwayGrassInfo(25, 4));
        rel.Misc.Encounter.Roamer2Encount.Should().Be(1);
        rel.Misc.Encounter.Roamer1Encount.Should().Be(0);
        rel.Misc.Encounter.VsSeekerCharge.Should().Be(42);
        rel.Misc.Encounter.PokeRadarCharge.Should().Be(50);
    }

    [Fact]
    public void OneScalarEditPerBlockKeepsUnrelatedBlocksUnchanged()
    {
        var cases = new (string Key, Action<SAVRelumi> Edit)[]
        {
            ("saveUgItem", s =>
            {
                var items = s.Underground.ReadItems();
                items[0].Count = 1;
                s.Underground.WriteItems(items);
            }),
            ("ugSaveData", s => s.Underground.ReturnZoneID = 5),
            ("ugCountRecord", s => s.Underground.DigFossilPlayCount = 4),
            ("saveSeal", s =>
            {
                var seals = s.SealList.ReadItems();
                seals[1].Count = 3;
                s.SealList.WriteItems(seals);
            }),
            ("ballDecoData", s => s.BallDeco.CapsuleCount = 3),
            ("ballDecoExtraData", s => s.BallDeco.SetAttachCapsulePosition(2, 1)),
            ("poffinSaveData", s => s.Poffins.CookingCount = 2),
            ("systemData", s => s.Misc.System.CountStart = 1),
            ("enc_sv_data", s => s.Misc.Encounter.EncounterWalkCount = 1),
        };

        foreach (var (key, edit) in cases)
        {
            var sav = Load(BuildFixture("\"unknownKey\":{\"nested\":[1,2,3]},\"unionSaveData\":{\"foo\":true}"));
            var before = GetSaveData(sav.Write().ToArray());
            edit(sav);
            var after = GetSaveData(sav.Write().ToArray());

            after[key].Should().NotBeNull($"{key} must be created by its edit");
            var beforeKeys = before.Select(kv => kv.Key).ToHashSet();
            var afterKeys = after.Select(kv => kv.Key).ToHashSet();
            beforeKeys.Should().BeSubsetOf(afterKeys);
            afterKeys.Count.Should().Be(beforeKeys.Count + 1, $"only {key} may be added");
            foreach (var kv in before)
            {
                if (kv.Key == key)
                    continue;
                JsonNode.DeepEquals(kv.Value, after[kv.Key]).Should().BeTrue($"block {kv.Key} must stay unchanged after editing {key}");
            }
            after["version"]!.GetValue<int>().Should().Be(52);
            after["unionSaveData"]!.ToJsonString().Should().Be("{\"foo\":true}");
        }
    }

    [Fact]
    public void GenericBlockEditorReplacesJsonAndRejectsProtectedOrInvalidInput()
    {
        var extra = "\"ugCountRecord\":{\"DigFossilPlayCount\":1,\"reserved_long01\":0,\"reserved_long02\":0,\"custom\":\"keep\"}," +
                    "\"mysteryGiftSaveData\":{\"receiveFlag\":[0,1],\"unknownNested\":{\"a\":true}}," +
                    "\"unionSaveData\":{\"foo\":1},\"reBuffNameData\":{\"bar\":2}";
        var sav = Load(BuildFixture(extra));

        var json = sav.Misc.GetBlockJson("ugCountRecord");
        json.Should().NotBeEmpty();
        JsonNode.Parse(json)!["custom"]!.GetValue<string>().Should().Be("keep");
        sav.Misc.GetBlockJson("missingBlock").Should().BeEmpty();

        sav.Misc.TrySetBlockJson("ugCountRecord", "{\"DigFossilPlayCount\":5,\"reserved_long01\":0,\"reserved_long02\":0,\"custom\":\"keep\",\"newKey\":[1,2]}", out var error).Should().BeTrue(error);
        sav.Underground.DigFossilPlayCount.Should().Be(5);
        sav.Misc.GetBlockJson("ugCountRecord").Should().Contain("newKey");

        foreach (var protectedKey in new[] { "version", "playerParty", "boxTray", "azukariyaData" })
        {
            sav.Misc.TrySetBlockJson(protectedKey, "{}", out error).Should().BeFalse();
            error.Should().Contain(protectedKey);
        }

        sav.Misc.TrySetBlockJson("missingBlock", "{}", out error).Should().BeFalse();
        error.Should().Contain("does not exist");
        sav.Misc.TrySetBlockJson("ugCountRecord", "{not json", out error).Should().BeFalse();
        error.Should().Contain("Invalid JSON");
        sav.Misc.TrySetBlockJson("ugCountRecord", "null", out error).Should().BeFalse();
        error.Should().Contain("null");

        // Invalid replacements never modify the tree.
        sav.SaveData["systemData"].Should().BeNull();
        sav.Underground.DigFossilPlayCount.Should().Be(5);
        sav.Misc.GetBlockJson("ugCountRecord").Should().Contain("keep");

        var output = sav.Write();
        var save = GetSaveData(output.ToArray());
        save["version"]!.GetValue<int>().Should().Be(52);
        save["ugCountRecord"]!["DigFossilPlayCount"]!.GetValue<int>().Should().Be(5);
        save["ugCountRecord"]!["custom"]!.GetValue<string>().Should().Be("keep");
        save["ugCountRecord"]!["newKey"]!.ToJsonString().Should().Be("[1,2]");
        save["mysteryGiftSaveData"]!["receiveFlag"]!.ToJsonString().Should().Be("[0,1]");
        save["mysteryGiftSaveData"]!["unknownNested"]!.ToJsonString().Should().Be("{\"a\":true}");
        save["unionSaveData"]!.ToJsonString().Should().Be("{\"foo\":1}");
        save["reBuffNameData"]!.ToJsonString().Should().Be("{\"bar\":2}");

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.Underground.DigFossilPlayCount.Should().Be(5);
        rel.Misc.GetBlockJson("reBuffNameData").Should().Be("{\"bar\":2}");
    }

    [Fact]
    public void PlayerBagQuantityHelperCreatesAndUpdatesSaveItem()
    {
        var sav = Load(BuildFixture());
        var bag = sav.Inventory;
        bag.GetItemQuantity(452).Should().Be(0);
        bag.SetItemQuantity(452, 0);
        sav.SaveData["saveItem"].Should().BeNull();

        bag.SetItemQuantity(452, 1);
        bag.GetItemQuantity(452).Should().Be(1);
        var items = sav.SaveData["saveItem"]!.AsArray();
        items.Count.Should().Be(10000);
        var entry = items[452]!.AsObject();
        entry["Count"]!.GetValue<int>().Should().Be(1);
        entry["VanishNew"]!.GetValue<bool>().Should().BeFalse();
        entry["FavoriteFlag"]!.GetValue<bool>().Should().BeFalse();
        entry["ShowWazaNameFlag"]!.GetValue<bool>().Should().BeFalse();
        entry["SortNumber"]!.GetValue<int>().Should().BeGreaterThan(0);

        // Editing an existing count keeps the item's other flags.
        entry["FavoriteFlag"] = true;
        var sort = entry["SortNumber"]!.GetValue<int>();
        bag.SetItemQuantity(452, 5);
        bag.GetItemQuantity(452).Should().Be(5);
        entry["FavoriteFlag"]!.GetValue<bool>().Should().BeTrue();
        entry["SortNumber"]!.GetValue<int>().Should().Be(sort);

        bag.SetItemQuantity(452, 0);
        bag.GetItemQuantity(452).Should().Be(0);

        var other = sav.Inventory;
        other.GetItemQuantity(454).Should().Be(0);
        other.SetItemQuantity(454, 2);
        other.GetItemQuantity(454).Should().Be(2);
    }

    [Fact]
    public void EventUnlockerRelumiUnlocksEventsAndPersists()
    {
        var sav = Load(BuildFixture());
        var unlocker = new EventUnlockerRelumi(sav);

        unlocker.UnlockReadySpiritomb.Should().BeTrue();
        unlocker.UnlockSpiritomb();
        sav.Underground.TalkedNPC.Should().Be(32);
        unlocker.UnlockReadySpiritomb.Should().BeFalse();

        unlocker.UnlockReadyShaymin.Should().BeTrue();
        unlocker.UnlockShaymin();
        unlocker.UnlockReadyShaymin.Should().BeFalse();
        sav.Zukan.HasNationalDex.Should().BeTrue();
        sav.EventWork.GetSystemFlag(5).Should().BeTrue();
        sav.EventWork.GetWork(276).Should().Be(1);
        sav.EventWork.GetFlag(545).Should().BeFalse();
        sav.Inventory.GetItemQuantity(452).Should().Be(1);

        unlocker.UnlockDarkrai();
        unlocker.UnlockReadyDarkrai.Should().BeFalse();
        sav.EventWork.GetWork(275).Should().Be(1);
        sav.Inventory.GetItemQuantity(454).Should().Be(1);

        unlocker.UnlockArceus();
        unlocker.UnlockReadyArceus.Should().BeFalse();
        sav.EventWork.GetSystemFlag(5).Should().BeTrue();
        sav.EventWork.GetFlag(1508).Should().BeTrue();
        sav.EventWork.GetFlag(244).Should().BeFalse();
        sav.EventWork.GetWork(188).Should().Be(0);
        sav.Inventory.GetItemQuantity(455).Should().Be(1);

        unlocker.UnlockBoxLegend();
        unlocker.UnlockReadyBoxLegend.Should().BeFalse();
        sav.EventWork.GetFlag(308).Should().BeFalse();
        sav.EventWork.GetWork(84).Should().Be(5);

        // Roamer helpers map to MovePokeData EncountStatus.
        sav.Misc.Encounter.Roamer1Encount = 1;
        unlocker.UnlockReadyRoamerMesprit.Should().BeFalse();
        unlocker.ResetReadyRoamerMesprit.Should().BeTrue();
        unlocker.RespawnRoamer();
        sav.Misc.Encounter.Roamer1Encount.Should().Be(0);
        sav.Misc.Encounter.Roamer2Encount.Should().Be(0);

        unlocker.UnlockZones();
        sav.EventWork.GetSystemFlag(134).Should().BeTrue();
        sav.EventWork.GetSystemFlag(757).Should().BeTrue();
        sav.EventWork.GetWork(278).Should().Be(1);
        sav.EventWork.GetWork(292).Should().Be(1);

        unlocker.UnlockFashion();
        sav.EventWork.GetFlag(1246).Should().BeTrue();
        sav.EventWork.GetFlag(1257).Should().BeTrue();

        var output = sav.Write();
        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.Underground.TalkedNPC.Should().Be(32);
        rel.Zukan.HasNationalDex.Should().BeTrue();
        rel.Inventory.GetItemQuantity(452).Should().Be(1);
        rel.Inventory.GetItemQuantity(454).Should().Be(1);
        rel.Inventory.GetItemQuantity(455).Should().Be(1);
        rel.EventWork.GetSystemFlag(757).Should().BeTrue();
        rel.EventWork.GetFlag(1257).Should().BeTrue();
        rel.SaveData["version"]!.GetValue<int>().Should().Be(52);
    }

    [Fact]
    public void FullBoxSyntheticSaveStaysBelowTooBigLimit()
    {
        var boxTray = new JsonArray();
        for (int box = 0; box < 80; box++)
        {
            var slots = new JsonArray();
            for (int slot = 0; slot < 30; slot++)
            {
                var buffer = new JsonArray();
                int seed = (box * 30 + slot) * 344;
                for (int i = 0; i < 344; i++)
                    buffer.Add(JsonValue.Create((byte)((seed + i * 73) & 0xFF)));
                slots.Add(new JsonObject { ["buffer"] = buffer });
            }
            boxTray.Add(new JsonObject { ["pokemonParam"] = slots });
        }

        var save = new JsonObject
        {
            ["version"] = 52,
            ["boxTray"] = boxTray,
            ["playerData"] = new JsonObject
            {
                ["mystatus"] = new JsonObject { ["name"] = "Tester", ["rom_code"] = 0 },
                ["config"] = new JsonObject { ["msg_lang_id"] = 2 },
            },
        };
        var root = new JsonObject
        {
            ["playerWork"] = new JsonObject { ["_saveData"] = save },
            ["lumi"] = new JsonObject { ["settings"] = new JsonObject() },
        };
        byte[] input = Encoding.UTF8.GetBytes(root.ToJsonString());
        input.Length.Should().BeGreaterThan(2_500_000);
        FileUtil.IsFileTooBig(input.Length).Should().BeFalse();

        SaveUtil.TryGetSaveFile(input, out var loaded).Should().BeTrue();
        var rel = loaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.BoxCount.Should().Be(80);
        var output = rel.Write().ToArray();
        output.Length.Should().BeGreaterThan(2_500_000);
        FileUtil.IsFileTooBig(output.Length).Should().BeFalse();
        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        reloaded.Should().BeOfType<SAVRelumi>();
    }

    [Fact]
    public void VanillaBDSPBlocksRemainUnchanged()
    {
        var bdsp = new SAV8BS();
        IUndergroundItems8b ug = bdsp.Underground;
        ug.ReadItems().Should().HaveCount(UndergroundItemList8b.ItemSaveSize);

        ISealList8b seals = bdsp.SealList;
        seals.ReadItems().Should().HaveCount(SealList8b.SealSaveSize);

        IPoffinList8b poffins = bdsp.Poffins;
        poffins.GetPoffins().Should().HaveCount(PoffinSaveData8b.COUNT_POFFIN);
        poffins.CookingCount.Should().Be(0);
        bdsp.UgSaveData.TalkedNPC.Should().Be(0);
        bdsp.SealDeco.CapsuleCount.Should().Be(0);

        // Vanilla writes still go through the original binary blocks.
        var items = ug.ReadItems();
        items[0].Count = 7;
        ug.WriteItems(items);
        bdsp.Underground.ReadItems()[0].Count.Should().Be(7);
        seals.WriteItems(seals.ReadItems());
        var changed = seals.ReadItems();
        changed[1].IsGet = true;
        seals.WriteItems(changed);
        bdsp.SealList.ReadItems()[1].IsGet.Should().BeTrue();
    }

    [Fact]
    public void ReferenceSaveMiscValuesMatchJsonAndRoundTrip()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;
        var bytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(bytes, out var sav, path).Should().BeTrue();
        var rel = sav.Should().BeOfType<SAVRelumi>().Subject;
        var original = (JsonObject)JsonNode.Parse(bytes)!;
        var save = original["playerWork"]!["_saveData"]!.AsObject();
        save.Count.Should().Be(52);
        save["unionSaveData"].Should().BeNull();
        save["reBuffNameData"].Should().BeNull();

        rel.Underground.TalkedNPC.Should().Be(0);
        rel.Underground.ReadItems().Should().OnlyContain(i => i.Count == 0);
        rel.Underground.DigFossilPlayCount.Should().Be(0);
        rel.SealList.ReadItems()[0].IsGet.Should().BeFalse();
        rel.BallDeco.CapsuleCount.Should().Be(12);
        rel.BallDeco.GetAttachCapsuleTray(0).Should().Be(-1);
        rel.BallDeco.GetAttachCapsulePosition(98).Should().Be(-1);
        rel.Poffins.GetPoffins()[0].MstID.Should().Be(255);
        rel.Poffins.CookingCount.Should().Be(0);

        var system = rel.Misc.System;
        system.CountStart.Should().Be(1);
        system.TicksStart.Should().Be(134409603809448804);
        system.CountLatest.Should().Be(35);
        system.TicksLatest.Should().Be(134409662756453245);
        system.CountPenalty.Should().Be(0);
        system.TicksPenalty.Should().Be(0);
        system.CountDaily.Should().Be(1);
        system.TicksDaily.Should().Be(134409603809448804);
        system.FdBgmEvent.Should().Be(1852763625);

        var enc = rel.Misc.Encounter;
        enc.EncounterWalkCount.Should().Be(10);
        enc.SafariRandSeed.Should().Be(0);
        enc.GenerateRandSeed.Should().Be(0);
        enc.HillTalkFlag.Should().BeFalse();
        enc.HillEncTblIdx1.Should().Be(0);
        enc.HillEncTblIdx2.Should().Be(1);
        enc.HoneyLastUpdateMinutes.Should().Be(29941544);
        enc.HoneyTreeNo.Should().Be(0);
        enc.GetHoneyTree(0).Should().Be(default(EncounterRelumi.HoneyTreeInfo));
        enc.GetSwayGrass(0).Should().Be(default(EncounterRelumi.SwayGrassInfo));
        enc.BeforeZone.Should().Be(353);
        enc.OldZone.Should().Be(353);
        enc.GetMovePokeData(0).MonsNo.Should().Be(481);
        enc.GetMovePokeData(1).MonsNo.Should().Be(488);
        enc.GenerateValid.Should().BeFalse();
        enc.SprayCount.Should().Be(0);
        enc.SprayType.Should().Be(0);
        enc.VsSeekerCharge.Should().Be(100);
        enc.PokeRadarCharge.Should().Be(50);
        enc.FluteType.Should().Be(0);

        // Export without edits must be semantically identical to the original JSON.
        var output = rel.Write().ToArray();
        output[0].Should().NotBe((byte)'\xEF');
        output[^1].Should().NotBe((byte)'\n');
        var roundTripped = (JsonObject)JsonNode.Parse(output)!;
        JsonNode.DeepEquals(original, roundTripped).Should().BeTrue();
        original.ToJsonString().Should().Be(roundTripped.ToJsonString());
    }

    [Fact]
    public void ReferenceSaveSingleScalarEditsChangeOnlyExpectedPaths()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;
        var bytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(bytes, out var sav, path).Should().BeTrue();
        var rel = sav.Should().BeOfType<SAVRelumi>().Subject;

        var ugItems = rel.Underground.ReadItems();
        ugItems[0].Count = 9;
        ugItems[0].HideNewFlag = false;
        ugItems[0].IsFavoriteFlag = true;
        rel.Underground.WriteItems(ugItems);

        rel.Underground.ReturnZoneID = 77;
        rel.Underground.DigFossilPlayCount = 6;

        var seals = rel.SealList.ReadItems();
        seals[2].IsGet = true;
        seals[2].Count = 1;
        seals[2].TotalCount = 3;
        rel.SealList.WriteItems(seals);

        rel.BallDeco.CapsuleCount = 15;
        rel.BallDeco.SetAttachCapsuleTray(3, 4);

        var poffins = rel.Poffins.GetPoffins();
        poffins[1].MstID = 3;
        poffins[1].Level = 20;
        rel.Poffins.SetPoffins(poffins);
        rel.Poffins.CookingCount = 2;

        rel.Misc.System.CountLatest = 36;
        rel.Misc.System.TicksLatest = 134409662756453246;
        rel.Misc.Encounter.EncounterWalkCount = 11;

        var output = rel.Write().ToArray();
        var actual = (JsonObject)JsonNode.Parse(output)!;

        // Build the expected tree by applying the same edits to a copy of the reference JSON.
        var expected = (JsonObject)JsonNode.Parse(bytes)!;
        var es = expected["playerWork"]!["_saveData"]!.AsObject();
        es["saveUgItem"]![0]!["Count"] = 9;
        es["saveUgItem"]![0]!["VanishNew"] = true;
        es["saveUgItem"]![0]!["FavoriteFlag"] = true;
        es["ugSaveData"]!["ReturnZoneID"] = 77;
        es["ugCountRecord"]!["DigFossilPlayCount"] = 6;
        es["saveSeal"]![2]!["IsGet"] = true;
        es["saveSeal"]![2]!["Count"] = 1;
        es["saveSeal"]![2]!["TotalCount"] = 3;
        es["ballDecoData"]!["CapsuleCount"] = 15;
        es["ballDecoExtraData"]!["AttachCapsuleTrays"]![3] = 4;
        es["poffinSaveData"]!["Poffins"]![1]!["MstID"] = 3;
        es["poffinSaveData"]!["Poffins"]![1]!["Level"] = 20;
        es["poffinSaveData"]!["CookingCount"] = 2;
        es["systemData"]!["SaveTime"]!["saveCount"] = 36;
        es["systemData"]!["SaveTime"]!["timestmp"] = 134409662756453246L;
        es["enc_sv_data"]!["encountWalkCount"] = 11;

        JsonNode.DeepEquals(expected, actual).Should().BeTrue();
        expected.ToJsonString().Should().Be(actual.ToJsonString());

        // Protected blocks and lumi data are unchanged.
        var asave = actual["playerWork"]!["_saveData"]!;
        var osave = ((JsonObject)JsonNode.Parse(bytes)!)["playerWork"]!["_saveData"]!;
        foreach (var key in new[] { "version", "playerParty", "boxTray", "azukariyaData", "playerData", "zukanData" })
            JsonNode.DeepEquals(osave[key], asave[key]).Should().BeTrue($"block {key} must stay unchanged");
        JsonNode.DeepEquals(expected["lumi"], actual["lumi"]).Should().BeTrue();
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
