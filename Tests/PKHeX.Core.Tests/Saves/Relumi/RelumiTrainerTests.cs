using System;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.Saves.Relumi;

public class RelumiTrainerTests
{
    private const string FullJson = """
    {"playerWork":{"_saveData":{"version":52,"rivalName":"Tyson","zoneID":356,"timeScale":1440.0,"playerParty":{"members":[],"memberCount":0,"markingIndex":0},"boxTray":[],"playerData":{"mystatus":{"name":"Tester","id":123456,"gold":14024,"sex":false,"region_code":2,"badge":3,"trainer_view":1,"rom_code":0,"dp_clear":true,"body_type":4,"fashion":21,"defaultPokeType":1,"dsPlayerFlag":true,"turewalkMemberIndex":2,"grid":{"x":222,"y":758},"height":2.0,"rotation":0.5},"config":{"msg_speed":2,"msg_lang_id":2,"is_kanji":false,"window_type":15,"wazaeff_mode":0,"battle_rule":1,"party_and_box":0,"regist_nickname":true,"gyrosensor":true,"camerashake_of_fossil":true,"camera_updown":1,"camera_leftright":0,"autoreport":true,"input_mode":1,"show_nickname":true,"bgm_volume":8,"se_volume":7,"voice_volume":6},"playtime":{"hour":1,"minute":41,"second":36},"contestdata":{"contestRankPoint":123}}}},"lumi":{"main":{"version":3},"settings":{"expShareEnabled":true,"gameMode":0,"surfingMusicEnabled":true},"ayou":{"name":"Gangstercash"},"playerColorVariation":{"playerColorID":75},"unknownLumi":{"text":"keep"}}}
    """;

    private const string MinimalJson = """
    {"playerWork":{"_saveData":{"version":52,"playerParty":{"members":[],"memberCount":0,"markingIndex":0},"boxTray":[]}},"lumi":{}}
    """;

    private const string PartialLumiJson = """
    {"playerWork":{"_saveData":{"version":52,"playerParty":{"members":[],"memberCount":0,"markingIndex":0},"boxTray":[],"playerData":{"mystatus":{"name":"Tester"}}}},"lumi":{"settings":{"expShareEnabled":true,"gameMode":2,"unknownSetting":5},"unknownLumi":{"text":"keep"}}}
    """;

    private static JsonObject Parse(string json) => (JsonObject)JsonNode.Parse(json)!;

    private static SAVRelumi Load(string json)
    {
        SaveUtil.TryGetSaveFile(Encoding.UTF8.GetBytes(json), out var sav).Should().BeTrue();
        return sav.Should().BeOfType<SAVRelumi>().Subject;
    }

    private static JsonObject Export(SAVRelumi sav)
        => (JsonObject)JsonNode.Parse(sav.Write().Span)!;

    [Fact]
    public void TrainerFieldsLoadFromJson()
    {
        var sav = Load(FullJson);

        sav.OT.Should().Be("Tester");
        sav.ID32.Should().Be(123456);
        sav.TID16.Should().Be(unchecked((ushort)123456));
        sav.SID16.Should().Be(1);
        sav.Money.Should().Be(14024);
        sav.Gender.Should().Be(1); // sex = false -> female
        sav.Language.Should().Be(2);
        sav.Version.Should().Be(GameVersion.BD);
        sav.PlayedHours.Should().Be(1);
        sav.PlayedMinutes.Should().Be(41);
        sav.PlayedSeconds.Should().Be(36);
        sav.RivalName.Should().Be("Tyson");
        sav.ZoneID.Should().Be(356);
        sav.TimeScale.Should().BeApproximately(1440.0f, 0.0001f);

        var tr = sav.Trainer;
        tr.RegionCode.Should().Be(2);
        tr.BadgeCount.Should().Be(3);
        tr.TrainerView.Should().Be(1);
        tr.ROMCode.Should().Be(0);
        tr.GameClear.Should().BeTrue();
        tr.BodyType.Should().Be(4);
        tr.Fashion.Should().Be(21);
        tr.StarterType.Should().Be(1);
        tr.DSPlayer.Should().BeTrue();
        tr.FollowIndex.Should().Be(2);
        tr.X.Should().Be(222);
        tr.Y.Should().Be(758);
        tr.Height.Should().BeApproximately(2.0f, 0.0001f);
        tr.Rotation.Should().BeApproximately(0.5f, 0.0001f);

        tr.TextSpeed.Should().Be(2);
        tr.WindowType.Should().Be(15);
        tr.MoveAnimations.Should().Be(0);
        tr.BattleRule.Should().Be(1);
        tr.PartyBox.Should().Be(0);
        tr.RegistNickname.Should().BeTrue();
        tr.GyroSensor.Should().BeTrue();
        tr.CameraShakeOfFossil.Should().BeTrue();
        tr.CameraUpDown.Should().Be(1);
        tr.CameraLeftRight.Should().Be(0);
        tr.AutoReport.Should().BeTrue();
        tr.InputMode.Should().Be(1);
        tr.ShowNicknames.Should().BeTrue();
        tr.VolumeBGM.Should().Be(8);
        tr.VolumeSE.Should().Be(7);
        tr.VolumeVoice.Should().Be(6);

        sav.LumiData.MainVersion.Should().Be(3);
        sav.LumiData.AyouName.Should().Be("Gangstercash");
        sav.LumiData.PlayerColorID.Should().Be(75);
        sav.LumiData.Settings.ExpShareEnabled.Should().BeTrue();
        sav.LumiData.Settings.SurfingMusicEnabled.Should().BeTrue();
    }

    [Fact]
    public void TrainerEditsRoundTripAndPreserveLumiData()
    {
        var original = Parse(FullJson);
        var sav = Load(FullJson);

        sav.OT = "Ash";
        sav.RivalName = "Gary";
        sav.ID32 = 0xAABBCCDD;
        sav.Money = 54321;
        sav.Gender = 0;
        sav.Language = 1;
        sav.PlayedHours = 12;
        sav.PlayedMinutes = 34;
        sav.PlayedSeconds = 56;
        sav.ZoneID = 400;
        sav.TimeScale = 720.5f;

        var tr = sav.Trainer;
        tr.RegionCode = 4;
        tr.BadgeCount = 8;
        tr.TrainerView = 2;
        tr.GameClear = false;
        tr.BodyType = 1;
        tr.Fashion = 3;
        tr.StarterType = 2;
        tr.DSPlayer = false;
        tr.FollowIndex = 1;
        tr.X = -12;
        tr.Y = 345;
        tr.Height = 1.5f;
        tr.Rotation = -0.25f;

        tr.TextSpeed = 3;
        tr.WindowType = 5;
        tr.MoveAnimations = 1;
        tr.BattleRule = 0;
        tr.PartyBox = 1;
        tr.RegistNickname = false;
        tr.GyroSensor = false;
        tr.CameraShakeOfFossil = false;
        tr.CameraUpDown = 0;
        tr.CameraLeftRight = 1;
        tr.AutoReport = false;
        tr.InputMode = 0;
        tr.ShowNicknames = false;
        tr.VolumeBGM = 1;
        tr.VolumeSE = 2;
        tr.VolumeVoice = 3;

        var output = Export(sav);
        var exported = Load(Encoding.UTF8.GetString(sav.Write().Span));

        exported.OT.Should().Be("Ash");
        exported.RivalName.Should().Be("Gary");
        exported.ID32.Should().Be(0xAABBCCDD);
        exported.Money.Should().Be(54321);
        exported.Gender.Should().Be(0);
        exported.Language.Should().Be(1);
        exported.PlayedHours.Should().Be(12);
        exported.PlayedMinutes.Should().Be(34);
        exported.PlayedSeconds.Should().Be(56);
        exported.ZoneID.Should().Be(400);
        exported.TimeScale.Should().BeApproximately(720.5f, 0.0001f);

        var etr = exported.Trainer;
        etr.RegionCode.Should().Be(4);
        etr.BadgeCount.Should().Be(8);
        etr.TrainerView.Should().Be(2);
        etr.GameClear.Should().BeFalse();
        etr.BodyType.Should().Be(1);
        etr.Fashion.Should().Be(3);
        etr.StarterType.Should().Be(2);
        etr.DSPlayer.Should().BeFalse();
        etr.FollowIndex.Should().Be(1);
        etr.X.Should().Be(-12);
        etr.Y.Should().Be(345);
        etr.Height.Should().BeApproximately(1.5f, 0.0001f);
        etr.Rotation.Should().BeApproximately(-0.25f, 0.0001f);
        etr.TextSpeed.Should().Be(3);
        etr.WindowType.Should().Be(5);
        etr.MoveAnimations.Should().Be(1);
        etr.BattleRule.Should().Be(0);
        etr.PartyBox.Should().Be(1);
        etr.RegistNickname.Should().BeFalse();
        etr.GyroSensor.Should().BeFalse();
        etr.CameraShakeOfFossil.Should().BeFalse();
        etr.CameraUpDown.Should().Be(0);
        etr.CameraLeftRight.Should().Be(1);
        etr.AutoReport.Should().BeFalse();
        etr.InputMode.Should().Be(0);
        etr.ShowNicknames.Should().BeFalse();
        etr.VolumeBGM.Should().Be(1);
        etr.VolumeSE.Should().Be(2);
        etr.VolumeVoice.Should().Be(3);

        var exportedSave = (JsonObject)output["playerWork"]!["_saveData"]!;
        var originalSave = (JsonObject)original["playerWork"]!["_saveData"]!;
        var exportedLumi = (JsonObject)output["lumi"]!;
        var originalLumi = (JsonObject)original["lumi"]!;

        // Version metadata, lumi custom data and contest data must stay untouched.
        exportedSave["version"]!.GetValue<int>().Should().Be(52);
        JsonNode.DeepEquals(exportedLumi["main"], originalLumi["main"]).Should().BeTrue();
        JsonNode.DeepEquals(exportedLumi["settings"], originalLumi["settings"]).Should().BeTrue();
        JsonNode.DeepEquals(exportedLumi["ayou"], originalLumi["ayou"]).Should().BeTrue();
        JsonNode.DeepEquals(exportedLumi["playerColorVariation"], originalLumi["playerColorVariation"]).Should().BeTrue();
        JsonNode.DeepEquals(exportedLumi["unknownLumi"], originalLumi["unknownLumi"]).Should().BeTrue();
        JsonNode.DeepEquals(exportedSave["playerData"]!["contestdata"], originalSave["playerData"]!["contestdata"]).Should().BeTrue();
        exportedSave["playerData"]!["mystatus"]!["rom_code"]!.GetValue<int>().Should().Be(0);
        exportedSave["playerData"]!["mystatus"]!["sex"]!.GetValue<bool>().Should().BeTrue();
        exportedSave["playerData"]!["mystatus"]!["gold"]!.GetValue<int>().Should().Be(54321);
    }

    [Fact]
    public void MoneyClampsToMax()
    {
        var sav = Load(FullJson);
        sav.MaxMoney.Should().Be(999999);
        sav.Money = 2_000_000;
        sav.Money.Should().Be(999999);
        Export(sav)["playerWork"]!["_saveData"]!["playerData"]!["mystatus"]!["gold"]!.GetValue<int>().Should().Be(999999);
    }

    [Fact]
    public void MissingFieldsDefaultWithoutInventingData()
    {
        var original = Parse(MinimalJson);
        var sav = Load(MinimalJson);

        sav.OT.Should().BeEmpty();
        sav.ID32.Should().Be(0);
        sav.Money.Should().Be(0);
        sav.Gender.Should().Be(1); // missing sex defaults to false -> female
        sav.Language.Should().Be(2);
        sav.PlayedHours.Should().Be(0);
        sav.PlayedMinutes.Should().Be(0);
        sav.PlayedSeconds.Should().Be(0);
        sav.RivalName.Should().BeEmpty();
        sav.ZoneID.Should().Be(0);
        sav.TimeScale.Should().BeApproximately(1440.0f, 0.0001f);
        sav.Trainer.RegionCode.Should().Be(0);
        sav.Trainer.BadgeCount.Should().Be(0);
        sav.Trainer.StarterType.Should().Be(0);
        sav.Trainer.X.Should().Be(0);
        sav.Trainer.Y.Should().Be(0);
        sav.Trainer.Height.Should().Be(0);
        sav.Trainer.Rotation.Should().Be(0);
        sav.Trainer.TextSpeed.Should().Be(0);
        sav.Trainer.WindowType.Should().Be(0);
        sav.LumiData.MainVersion.Should().Be(0);
        sav.LumiData.AyouName.Should().BeEmpty();
        sav.LumiData.PlayerColorID.Should().Be(0);

        var settings = sav.LumiData.Settings;
        settings.ExpShareEnabled.Should().BeFalse();
        settings.AffectionEnabled.Should().BeFalse();
        settings.LevelCapEnabled.Should().BeFalse();
        settings.ShinyEggsEnabled.Should().BeFalse();
        settings.GameMode.Should().Be(0);
        settings.RandomTeamMode.Should().Be(0);
        settings.SurfingMusicEnabled.Should().BeTrue();
        settings.BikingMusicEnabled.Should().BeTrue();

        JsonNode.DeepEquals(original, Export(sav)).Should().BeTrue();

        // Editing one field must create only that field's path, not the whole block.
        sav.OT = "Ash";
        var exported = Export(sav);
        var savedata = (JsonObject)exported["playerWork"]!["_saveData"]!;
        savedata["version"]!.GetValue<int>().Should().Be(52);
        savedata.ContainsKey("rivalName").Should().BeFalse();
        savedata.ContainsKey("zoneID").Should().BeFalse();
        savedata.ContainsKey("timeScale").Should().BeFalse();
        var player = savedata["playerData"]!.AsObject();
        player.Count.Should().Be(1);
        var status = player["mystatus"]!.AsObject();
        status.Count.Should().Be(1);
        status["name"]!.GetValue<string>().Should().Be("Ash");
        var lumi = exported["lumi"]!.AsObject();
        lumi.Count.Should().Be(0);
    }

    [Fact]
    public void MissingLumiSettingsFieldsDefaultWithoutInventingData()
    {
        var original = Parse(PartialLumiJson);
        var sav = Load(PartialLumiJson);

        var settings = sav.LumiData.Settings;
        settings.ExpShareEnabled.Should().BeTrue();
        settings.AffectionEnabled.Should().BeFalse();
        settings.LevelCapEnabled.Should().BeFalse();
        settings.ShinyEggsEnabled.Should().BeFalse();
        settings.GameMode.Should().Be(2);
        settings.RandomTeamMode.Should().Be(0);
        settings.SurfingMusicEnabled.Should().BeTrue();
        settings.BikingMusicEnabled.Should().BeTrue();

        sav.Money = 100;
        var output = Export(sav);
        JsonNode.DeepEquals(output["lumi"]!["settings"], original["lumi"]!["settings"]).Should().BeTrue();
        JsonNode.DeepEquals(output["lumi"]!["unknownLumi"], original["lumi"]!["unknownLumi"]).Should().BeTrue();
        output["playerWork"]!["_saveData"]!["playerData"]!["mystatus"]!["gold"]!.GetValue<int>().Should().Be(100);
    }

    [Fact]
    public void CloneAndCopyChangesKeepTrainerEditsIsolated()
    {
        var sav = Load(FullJson);
        var clone = (SAVRelumi)sav.Clone();
        clone.OT = "Changed";
        clone.Trainer.WindowType = 9;

        sav.OT.Should().Be("Tester");
        sav.Trainer.WindowType.Should().Be(15);

        sav.CopyChangesFrom(clone);
        var exported = Load(Encoding.UTF8.GetString(sav.Write().Span));
        exported.OT.Should().Be("Changed");
        exported.Trainer.WindowType.Should().Be(9);
        exported.Money.Should().Be(14024);
    }

    [Fact]
    public void VanillaBdspSaveTrainerUnaffected()
    {
        var sav = new SAV8BS();
        sav.OT = "Tester";
        sav.Money = 12345;
        sav.RivalName = "Tyson";
        sav.ZoneID = 356;
        sav.TimeScale = 1440f;
        sav.PlayedHours = 1;
        sav.PlayedMinutes = 41;
        sav.PlayedSeconds = 36;

        var data = sav.Write();
        SaveUtil.TryGetSaveFile(data, out var loaded).Should().BeTrue();
        var bdsp = loaded.Should().BeOfType<SAV8BS>().Subject;
        bdsp.OT.Should().Be("Tester");
        bdsp.Money.Should().Be(12345);
        bdsp.RivalName.Should().Be("Tyson");
        bdsp.ZoneID.Should().Be(356);
        bdsp.TimeScale.Should().BeApproximately(1440f, 0.0001f);
        bdsp.PlayedHours.Should().Be(1);
        bdsp.PlayedMinutes.Should().Be(41);
        bdsp.PlayedSeconds.Should().Be(36);
    }

    [Fact]
    public void ReferenceSaveTrainerValuesLoad()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;

        var bytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(bytes, out var sav, path).Should().BeTrue();
        var relumi = sav.Should().BeOfType<SAVRelumi>().Subject;

        relumi.OT.Should().Be("Cashgangster");
        relumi.ID32.Should().Be(3393137083);
        relumi.Money.Should().Be(14024);
        relumi.Language.Should().Be(2);
        relumi.Gender.Should().Be(1); // sex = false -> female
        relumi.PlayedHours.Should().Be(1);
        relumi.PlayedMinutes.Should().Be(41);
        relumi.PlayedSeconds.Should().Be(36);
        relumi.RivalName.Should().Be("Tyson");
        relumi.ZoneID.Should().Be(356);
        relumi.TimeScale.Should().BeApproximately(1440.0f, 0.0001f);
        relumi.Version.Should().Be(GameVersion.BD);

        var tr = relumi.Trainer;
        tr.RegionCode.Should().Be(2);
        tr.BadgeCount.Should().Be(0);
        tr.TrainerView.Should().Be(0);
        tr.ROMCode.Should().Be(0);
        tr.GameClear.Should().BeFalse();
        tr.BodyType.Should().Be(0);
        tr.Fashion.Should().Be(21);
        tr.StarterType.Should().Be(1);
        tr.DSPlayer.Should().BeFalse();
        tr.FollowIndex.Should().Be(0);
        tr.X.Should().Be(222);
        tr.Y.Should().Be(758);
        tr.Height.Should().BeApproximately(2.0f, 0.0001f);
        tr.Rotation.Should().BeApproximately(0.0f, 0.0001f);
        tr.TextSpeed.Should().Be(2);
        tr.WindowType.Should().Be(15);
        tr.MoveAnimations.Should().Be(0);
        tr.BattleRule.Should().Be(0);
        tr.PartyBox.Should().Be(0);
        tr.RegistNickname.Should().BeFalse();
        tr.GyroSensor.Should().BeTrue();
        tr.CameraShakeOfFossil.Should().BeTrue();
        tr.CameraUpDown.Should().Be(0);
        tr.CameraLeftRight.Should().Be(0);
        tr.AutoReport.Should().BeTrue();
        tr.InputMode.Should().Be(1);
        tr.ShowNicknames.Should().BeTrue();
        tr.VolumeBGM.Should().Be(8);
        tr.VolumeSE.Should().Be(8);
        tr.VolumeVoice.Should().Be(8);

        relumi.LumiData.MainVersion.Should().Be(3);
        relumi.LumiData.AyouName.Should().Be("Gangstercash");
        relumi.LumiData.PlayerColorID.Should().Be(75);
        var settings = relumi.LumiData.Settings;
        settings.ExpShareEnabled.Should().BeTrue();
        settings.AffectionEnabled.Should().BeTrue();
        settings.LevelCapEnabled.Should().BeTrue();
        settings.ShinyEggsEnabled.Should().BeTrue();
        settings.GameMode.Should().Be(0);
        settings.RandomTeamMode.Should().Be(0);
        settings.SurfingMusicEnabled.Should().BeTrue();
        settings.BikingMusicEnabled.Should().BeTrue();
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
