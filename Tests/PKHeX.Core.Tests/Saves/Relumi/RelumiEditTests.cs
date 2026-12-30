using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.Saves.Relumi;

public class RelumiEditTests
{
    private const int PartySlotSize = 0x158;
    private const string SaveJson = "{\"playerWork\":{\"_saveData\":{\"version\":52,\"playerParty\":{\"members\":[],\"memberCount\":0,\"markingIndex\":0},\"boxData\":{\"currentTray\":0},\"boxTray\":[],\"playerData\":{\"mystatus\":{\"name\":\"Tester\",\"id\":123456,\"rom_code\":0,\"sex\":true},\"config\":{\"msg_lang_id\":2}}}},\"lumi\":{\"settings\":{\"expShareEnabled\":true}}}";

    private static SAVRelumi CreateSave()
    {
        SaveUtil.TryGetSaveFile(Encoding.UTF8.GetBytes(SaveJson), out var sav).Should().BeTrue();
        return sav.Should().BeOfType<SAVRelumi>().Subject;
    }

    private static PK9 CreatePK9(ushort species, byte level = 30)
    {
        var pk = new PK9
        {
            Species = species,
            Form = 0,
            CurrentLevel = level,
            Ball = (byte)Ball.Poke,
            MetLocation = 30,
            OriginalTrainerName = "Red",
            ID32 = 0x12345678,
            Language = 2,
            AbilityNumber = 1,
            Move1 = 10,
        };
        pk.RefreshChecksum();
        return pk;
    }

    [Fact]
    public void EntityBlankCreatesPb8R()
    {
        EntityBlank.GetBlank(typeof(PB8R)).Should().BeOfType<PB8R>();
        EntityBlank.GetBlank("PB8R").Should().BeOfType<PB8R>();
    }

    [Fact]
    public void CanAddRemoveMoveSwapPartyAndBoxSlots()
    {
        var sav = CreateSave();
        sav.SetPartySlotAtIndex(new PB8R { Species = 906, CurrentLevel = 5 }, 0);
        sav.PartyCount.Should().Be(1);
        sav.SetPartySlotAtIndex(new PB8R { Species = 1000, CurrentLevel = 10 }, 1);
        sav.PartyCount.Should().Be(2);
        sav.GetPartySlotAtIndex(0).Species.Should().Be(906);
        sav.GetPartySlotAtIndex(1).Species.Should().Be(1000);

        sav.SwapPartySlots(0, 1).Should().BeTrue();
        sav.GetPartySlotAtIndex(0).Species.Should().Be(1000);
        sav.GetPartySlotAtIndex(1).Species.Should().Be(906);

        sav.MovePartySlot(1, 0).Should().BeTrue();
        sav.GetPartySlotAtIndex(0).Species.Should().Be(906);
        sav.GetPartySlotAtIndex(1).Species.Should().Be(1000);

        sav.DeletePartySlot(0);
        sav.PartyCount.Should().Be(1);
        sav.GetPartySlotAtIndex(0).Species.Should().Be(1000);

        // Box 40..79 must use the Relumi box offsets.
        sav.SetBoxSlotAtIndex(new PB8R { Species = 1025, CurrentLevel = 50 }, 45, 29);
        sav.GetBoxSlotAtIndex(45, 29).Species.Should().Be(1025);
        sav.SwapBoxSlots(45, 29, 79, 0).Should().BeTrue();
        sav.GetBoxSlotAtIndex(79, 0).Species.Should().Be(1025);
        sav.GetBoxSlotAtIndex(45, 29).Species.Should().Be(0);

        var output = sav.Write();
        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var relumi = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        relumi.PartyCount.Should().Be(1);
        relumi.GetPartySlotAtIndex(0).Species.Should().Be(1000);
        relumi.GetBoxSlotAtIndex(79, 0).Species.Should().Be(1025);
        relumi.GetBoxSlotAtIndex(79, 0).Should().BeOfType<PB8R>();

        var root = JsonNode.Parse(output.Span)!;
        var buffer = root["playerWork"]!["_saveData"]!["boxTray"]![79]!["pokemonParam"]![0]!["buffer"]!.AsArray();
        buffer.Count.Should().Be(PartySlotSize);
    }

    [Fact]
    public void EditingOneSlotKeepsOtherJsonBuffers()
    {
        var sav = CreateSave();
        var first = new PB8R { Species = 906, CurrentLevel = 10 };
        var second = new PB8R { Species = 1000, CurrentLevel = 20 };
        sav.SetBoxSlotAtIndex(first, 0, 0, EntityImportSettings.Verbatim);
        sav.SetBoxSlotAtIndex(second, 0, 1, EntityImportSettings.Verbatim);
        var before = JsonNode.Parse(sav.Write().Span)!;
        var untouchedBefore = before["playerWork"]!["_saveData"]!["boxTray"]![0]!["pokemonParam"]![1]!["buffer"]!.DeepClone();

        SaveUtil.TryGetSaveFile(sav.Write(), out var reopened).Should().BeTrue();
        var relumi = reopened.Should().BeOfType<SAVRelumi>().Subject;
        relumi.SetBoxSlotAtIndex(new PB8R { Species = 1025, CurrentLevel = 50 }, 0, 0, EntityImportSettings.Verbatim);
        var after = JsonNode.Parse(relumi.Write().Span)!;
        var untouchedAfter = after["playerWork"]!["_saveData"]!["boxTray"]![0]!["pokemonParam"]![1]!["buffer"]!;

        JsonNode.DeepEquals(untouchedBefore, untouchedAfter).Should().BeTrue();
        relumi.GetBoxSlotAtIndex(0, 0).Species.Should().Be(1025);
    }

    [Fact]
    public void DirectPb8Pb8RConversionPreservesBytes()
    {
        var pb8 = new PB8
        {
            Species = 150,
            Form = 3,
            CurrentLevel = 70,
            Move1 = 94,
            OriginalTrainerName = "Tester",
            ID32 = 0x87654321,
        };
        pb8.RefreshChecksum();
        var original = pb8.Data.ToArray();

        var converted = EntityConverter.ConvertToType(pb8, typeof(PB8R), out var result);
        result.Should().Be(EntityConverterResult.Success);
        var pb8r = converted.Should().BeOfType<PB8R>().Subject;
        pb8r.Data.ToArray().Should().Equal(original);

        var back = EntityConverter.ConvertToType(pb8r, typeof(PB8), out result);
        result.Should().Be(EntityConverterResult.Success);
        back.Should().BeOfType<PB8>();
        back.Should().NotBeOfType<PB8R>();
        back!.Data.ToArray().Should().Equal(original);
    }

    [Theory]
    [InlineData((ushort)906)]
    [InlineData((ushort)1000)]
    [InlineData((ushort)1025)]
    public void ImportsPk9IntoRelumiSave(ushort species)
    {
        var pk9 = CreatePK9(species);
        var converted = EntityConverter.ConvertToType(pk9, typeof(PB8R), out var result);
        result.Should().Be(EntityConverterResult.Success);
        var pb8r = converted.Should().BeOfType<PB8R>().Subject;

        var pi = PersonalTable.Relumi.GetFormEntry(species, 0);
        var index = Math.Min(pb8r.AbilityNumber >> 1, pi.AbilityCount - 1);
        pb8r.Species.Should().Be(species);
        pb8r.Ability.Should().Be(pi.GetAbilityAtIndex(index));
        pb8r.Ability.Should().NotBe(0);
        pb8r.OriginalTrainerName.Should().Be("Red");
        pb8r.ID32.Should().Be(0x12345678);
        pb8r.Language.Should().Be(2);
        pb8r.Ball.Should().Be((byte)Ball.Poke);
        pb8r.MetLocation.Should().Be(Locations8b.GetLocationLocal(30));
        pb8r.Stat_HPMax.Should().BeGreaterThan(0);
        pb8r.Stat_ATK.Should().BeGreaterThan(0);

        Span<ushort> expected = stackalloc ushort[4];
        RelumiLearnset.GetLearnset(species, 0).SetEncounterMoves(30, expected);
        pb8r.Move1.Should().Be(expected[0]);
        pb8r.Move2.Should().Be(expected[1]);
        pb8r.Move3.Should().Be(expected[2]);
        pb8r.Move4.Should().Be(expected[3]);
        pb8r.Move1.Should().NotBe(0);
        pb8r.Move1_PP.Should().Be(RelumiStrings.GetMovePP(expected[0]));

        // Write into a Relumi box, export and verify the imported data survives.
        var sav = CreateSave();
        sav.SetBoxSlotAtIndex(pb8r, 50, 7);
        var output = sav.Write();
        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var check = reloaded.Should().BeOfType<SAVRelumi>().Subject.GetBoxSlotAtIndex(50, 7).Should().BeOfType<PB8R>().Subject;
        check.Species.Should().Be(species);
        check.Ability.Should().Be(pb8r.Ability);
        check.Move1.Should().Be(pb8r.Move1);
        check.Move1_PP.Should().Be(pb8r.Move1_PP);
        check.Ball.Should().Be((byte)Ball.Poke);
        check.OriginalTrainerName.Should().Be("Red");
        check.ID32.Should().Be(0x12345678);
        check.Stat_HPMax.Should().Be(pb8r.Stat_HPMax);
    }

    [Fact]
    public void ImportsPk8IntoRelumiSave()
    {
        var pk8 = new PK8
        {
            Species = 6,
            Form = 0,
            CurrentLevel = 50,
            Ball = (byte)Ball.Luxury,
            MetLocation = 30,
            OriginalTrainerName = "Blue",
            ID32 = 0x10203040,
            Language = 2,
            Move1 = 53,
        };
        pk8.RefreshChecksum();

        var converted = EntityConverter.ConvertToType(pk8, typeof(PB8R), out var result);
        result.Should().Be(EntityConverterResult.Success);
        var pb8r = converted.Should().BeOfType<PB8R>().Subject;
        var pi = PersonalTable.Relumi.GetFormEntry(6, 0);
        var index = Math.Min(pb8r.AbilityNumber >> 1, pi.AbilityCount - 1);
        pb8r.Species.Should().Be(6);
        pb8r.Ability.Should().Be(pi.GetAbilityAtIndex(index));
        pb8r.Ball.Should().Be((byte)Ball.Luxury);
        pb8r.OriginalTrainerName.Should().Be("Blue");
        pb8r.ID32.Should().Be(0x10203040);
        pb8r.Stat_HPMax.Should().BeGreaterThan(0);

        Span<ushort> expected = stackalloc ushort[4];
        RelumiLearnset.GetLearnset(6, 0).SetEncounterMoves(50, expected);
        pb8r.Move1.Should().Be(expected[0]);
        pb8r.Move1_PP.Should().Be(RelumiStrings.GetMovePP(expected[0]));
    }

    [Fact]
    public void ImportsPk4IntoRelumiSave()
    {
        var pk4 = new PK4
        {
            Species = 25,
            CurrentLevel = 10,
            Ball = (byte)Ball.Poke,
            Version = GameVersion.Pt,
            OriginalTrainerName = "Gold",
            ID32 = 0x22334455,
            Language = 2,
            PID = 12345,
            Move1 = 84,
        };
        pk4.RefreshChecksum();

        var converted = EntityConverter.ConvertToType(pk4, typeof(PB8R), out var result);
        result.Should().Be(EntityConverterResult.Success);
        var pb8r = converted.Should().BeOfType<PB8R>().Subject;
        var pi = PersonalTable.Relumi.GetFormEntry(25, 0);
        var index = Math.Min(pb8r.AbilityNumber >> 1, pi.AbilityCount - 1);
        pb8r.Species.Should().Be(25);
        pb8r.Ability.Should().Be(pi.GetAbilityAtIndex(index));
        pb8r.OriginalTrainerName.Should().Be("Gold");
        pb8r.ID32.Should().Be(0x22334455);
        pb8r.CurrentLevel.Should().Be(10);
        pb8r.Stat_HPMax.Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData((byte)27)]
    [InlineData((byte)28)]
    [InlineData((byte)34)]
    [InlineData((byte)37)]
    public void PlaBallFallsBackToPokeBallInRelumi(byte ball)
    {
        var pa8 = new PA8
        {
            Species = 133,
            CurrentLevel = 20,
            Ball = ball,
            OriginalTrainerName = "Akari",
            ID32 = 0x55667788,
            Language = 2,
        };
        pa8.RefreshChecksum();

        var converted = EntityConverter.ConvertToType(pa8, typeof(PB8R), out var result);
        result.Should().Be(EntityConverterResult.Success);
        converted.Should().BeOfType<PB8R>().Subject.Ball.Should().Be((byte)Ball.Poke);

        // Vanilla BDSP conversion must keep the raw ball ID.
        var vanilla = EntityConverter.ConvertToType(pa8.Clone(), typeof(PB8), out var vanillaResult);
        vanillaResult.Should().Be(EntityConverterResult.Success);
        vanilla.Should().BeOfType<PB8>();
        vanilla.Should().NotBeOfType<PB8R>();
        vanilla!.Ball.Should().Be(ball);
    }

    [Fact]
    public void PlaNormalBallStaysInRelumi()
    {
        var pa8 = new PA8
        {
            Species = 133,
            CurrentLevel = 20,
            Ball = (byte)Ball.Heavy,
            OriginalTrainerName = "Akari",
            ID32 = 0x55667788,
            Language = 2,
        };
        pa8.RefreshChecksum();

        var converted = EntityConverter.ConvertToType(pa8, typeof(PB8R), out var result);
        result.Should().Be(EntityConverterResult.Success);
        converted.Should().BeOfType<PB8R>().Subject.Ball.Should().Be((byte)Ball.Heavy);
    }

    [Theory]
    [InlineData((byte)3)]
    [InlineData((byte)6)]
    public void MewtwoFormsRoundTripThroughRelumiJson(byte form)
    {
        var sav = CreateSave();
        var pk = new PB8R { Species = 150, Form = form, CurrentLevel = 70, Move1 = 94 };
        pk.OriginalTrainerName = "Tester";
        pk.RefreshChecksum();
        sav.SetBoxSlotAtIndex(pk, 0, 0, EntityImportSettings.Verbatim);
        sav.SetPartySlotAtIndex(new PB8R { Species = 906, CurrentLevel = 5 }, 0, EntityImportSettings.Verbatim);

        var output = sav.Write();
        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var relumi = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        var box = relumi.GetBoxSlotAtIndex(0, 0);
        box.Should().BeOfType<PB8R>();
        box.Species.Should().Be(150);
        box.Form.Should().Be(form);
        box.PersonalInfo.Should().BeSameAs(PersonalTable.Relumi.GetFormEntry(150, form));
        relumi.GetPartySlotAtIndex(0).Species.Should().Be(906);
    }

    [Fact]
    public void WrittenPb8RBytesMatchDecryptedJsonSlot()
    {
        var sav = CreateSave();
        var pk = new PB8R
        {
            Species = 150,
            Form = 3,
            CurrentLevel = 70,
            Move1 = 94,
            Move2 = 347,
            OriginalTrainerName = "Tester",
        };
        pk.RefreshChecksum();
        sav.SetBoxSlotAtIndex(pk, 41, 5, EntityImportSettings.Verbatim);

        var output = sav.Write();
        var root = JsonNode.Parse(output.Span)!;
        var buffer = root["playerWork"]!["_saveData"]!["boxTray"]![41]!["pokemonParam"]![5]!["buffer"]!.AsArray()
            .Select(n => n!.GetValue<byte>()).ToArray();
        buffer.Length.Should().Be(PartySlotSize);
        PokeCrypto.Decrypt8(buffer);
        buffer.Should().Equal(pk.Data.ToArray());
    }

    [Fact]
    public void HomeAndOutboundConversionRoutesWork()
    {
        var pb8r = new PB8R { Species = 906, CurrentLevel = 20, Move1 = 10 };
        pb8r.OriginalTrainerName = "Red";
        pb8r.ID32 = 0x12345678;
        pb8r.RefreshChecksum();

        var pkh = PKH.ConvertFromPKM(pb8r);
        pkh.DataPB8.Should().NotBeNull();
        var fromHome = EntityConverter.ConvertToType(pkh, typeof(PB8R), out var result);
        result.Should().Be(EntityConverterResult.Success);
        fromHome.Should().BeOfType<PB8R>();
        fromHome!.Species.Should().Be(906);
        fromHome.Ball.Should().Be(pb8r.Ball);

        var export = EntityConverter.ConvertToType(pb8r, typeof(PK9), out result);
        result.Should().Be(EntityConverterResult.Success);
        export.Should().BeOfType<PK9>();
        export!.Species.Should().Be(906);
    }

    [Fact]
    public void VanillaPk9ToPb8ConversionIsUnchanged()
    {
        var pk9 = CreatePK9(25, 20);
        var converted = EntityConverter.ConvertToType(pk9, typeof(PB8), out var result);
        result.Should().Be(EntityConverterResult.Success);
        var pb8 = converted.Should().BeOfType<PB8>().Subject;
        pb8.Should().NotBeOfType<PB8R>();
        pb8.Species.Should().Be(25);
        var pi = PersonalTable.BDSP.GetFormEntry(25, 0);
        var index = Math.Min(pb8.AbilityNumber >> 1, pi.AbilityCount - 1);
        pb8.Ability.Should().Be(pi.GetAbilityAtIndex(index));
        pb8.OriginalTrainerName.Should().Be("Red");
        pb8.ID32.Should().Be(0x12345678);
        pb8.Stat_HPMax.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ReferenceSaveEditPreservesProtectedBlocks()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;
        var originalBytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(originalBytes, out var sav, path).Should().BeTrue();
        var relumi = sav.Should().BeOfType<SAVRelumi>().Subject;
        var original = (JsonObject)JsonNode.Parse(originalBytes)!;

        var party0 = relumi.GetPartySlotAtIndex(0);
        party0.CurrentLevel = 50;
        relumi.SetPartySlotAtIndex(party0, 0);
        relumi.SetBoxSlotAtIndex(new PB8R { Species = 1000, CurrentLevel = 40 }, 40, 0);

        var output = relumi.Write();
        var exported = (JsonObject)JsonNode.Parse(output.Span)!;
        var exportedSave = (JsonObject)exported["playerWork"]!["_saveData"]!;
        var origSave = (JsonObject)original["playerWork"]!["_saveData"]!;

        exportedSave["version"]!.GetValue<int>().Should().Be(origSave["version"]!.GetValue<int>());
        exportedSave.Count.Should().Be(52);
        JsonNode.DeepEquals(exported["lumi"]!["settings"], original["lumi"]!["settings"]).Should().BeTrue();
        JsonNode.DeepEquals(exported["lumi"]!["ayou"], original["lumi"]!["ayou"]).Should().BeTrue();
        JsonNode.DeepEquals(exported["lumi"]!["playerColorVariation"], original["lumi"]!["playerColorVariation"]).Should().BeTrue();
        // W6: slot writes update the Pokédex, so only the protected blocks and unrelated blocks stay untouched.
        var dexForms = exported["lumi"]!["dexForms"]!.AsArray();
        var entry = dexForms[1000 - 1]!.AsObject();
        var flags = entry["regularFlags"]!.AsArray().Count > 0 ? entry["regularFlags"]!.AsArray() : entry["shinyFlags"]!.AsArray();
        flags.Should().ContainSingle().Which!.GetValue<int>().Should().Be(1);
        exportedSave["zukanData"]!["get_status"]![1000 - 1]!.GetValue<int>().Should().Be(3);
        JsonNode.DeepEquals(exportedSave["saveItem"], origSave["saveItem"]).Should().BeTrue();

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var rel = reloaded.Should().BeOfType<SAVRelumi>().Subject;
        rel.GetBoxSlotAtIndex(40, 0).Species.Should().Be(1000);
        rel.GetPartySlotAtIndex(0).CurrentLevel.Should().Be(50);
        rel.GetPartySlotAtIndex(1).Species.Should().Be(848);
        File.ReadAllBytes(path).Should().Equal(originalBytes);
    }

    [Fact]
    public void RelumiTrainerFieldsAreReadFromJson()
    {
        var sav = CreateSave();
        sav.OT.Should().Be("Tester");
        sav.ID32.Should().Be(123456);
        sav.TID16.Should().Be(unchecked((ushort)123456));
        sav.SID16.Should().Be(1);
        sav.Gender.Should().Be(0); // sex = true -> male
        sav.Language.Should().Be(2);
        sav.Version.Should().Be(GameVersion.BD);

        sav.OT = "Other";
        sav.ID32 = 0xAABBCCDD;
        sav.Gender = 1;
        sav.Language = 1;
        sav.OT.Should().Be("Other");
        sav.ID32.Should().Be(0xAABBCCDD);
        sav.TID16.Should().Be(0xCCDD);
        sav.SID16.Should().Be(0xAABB);
        sav.Gender.Should().Be(1);
        sav.Language.Should().Be(1);
        sav.SaveData["playerData"]!["mystatus"]!["sex"]!.GetValue<bool>().Should().BeFalse();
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
