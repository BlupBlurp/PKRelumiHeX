using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.Saves.Relumi;

public class RelumiPokedexTests
{
    private const int MaxSpecies = 1025;
    private const string MinimalJson = "{\"playerWork\":{\"_saveData\":{\"version\":52,\"playerParty\":{\"members\":[],\"memberCount\":0},\"boxData\":{\"currentTray\":0},\"boxTray\":[],\"playerData\":{\"mystatus\":{\"name\":\"Tester\",\"id\":123456,\"rom_code\":0,\"sex\":true},\"config\":{\"msg_lang_id\":2}}}},\"lumi\":{\"settings\":{\"expShareEnabled\":true}}}";

    private static JsonObject CreateMinimalRoot() => (JsonObject)JsonNode.Parse(MinimalJson)!;

    private static JsonArray Ints(params int[] values)
    {
        var array = new JsonArray();
        foreach (var value in values)
            array.Add(JsonValue.Create(value));
        return array;
    }

    private static JsonArray Bools(params bool[] values)
    {
        var array = new JsonArray();
        foreach (var value in values)
            array.Add(JsonValue.Create(value));
        return array;
    }

    private static JsonArray DefaultArray(int count, bool boolean)
    {
        var array = new JsonArray();
        for (int i = 0; i < count; i++)
            array.Add(boolean ? JsonValue.Create(false) : JsonValue.Create(0));
        return array;
    }

    private static JsonArray CreateDexForms()
    {
        var array = new JsonArray();
        for (int i = 0; i < MaxSpecies; i++)
            array.Add(new JsonObject { ["regularFlags"] = new JsonArray(), ["shinyFlags"] = new JsonArray() });
        return array;
    }

    private static JsonObject CreateZukanData() => new()
    {
        ["get_status"] = DefaultArray(MaxSpecies, false),
        ["male_color_flag"] = DefaultArray(MaxSpecies, true),
        ["female_color_flag"] = DefaultArray(MaxSpecies, true),
        ["male_flag"] = DefaultArray(MaxSpecies, true),
        ["female_flag"] = DefaultArray(MaxSpecies, true),
        ["UnknownTurn"] = DefaultArray(28, true),
        ["UnknownColor"] = DefaultArray(28, true),
        ["PowarunTurn"] = DefaultArray(4, true),
        ["PowarunColor"] = DefaultArray(4, true),
        ["DeokisisuTurn"] = DefaultArray(4, true),
        ["DeokisisuColor"] = DefaultArray(4, true),
        ["MinomuttiTurn"] = DefaultArray(3, true),
        ["MinomuttiColor"] = DefaultArray(3, true),
        ["MinomadamTurn"] = DefaultArray(3, true),
        ["MinomadamColor"] = DefaultArray(3, true),
        ["GaameiruTurn"] = DefaultArray(3, true),
        ["GaameiruColor"] = DefaultArray(3, true),
        ["TherimuTurn"] = DefaultArray(2, true),
        ["TherimuColor"] = DefaultArray(2, true),
        ["KaranakusiTurn"] = DefaultArray(2, true),
        ["KaranakusiColor"] = DefaultArray(2, true),
        ["ToritodonTurn"] = DefaultArray(2, true),
        ["ToritodonColor"] = DefaultArray(2, true),
        ["RotomTurn"] = DefaultArray(6, true),
        ["RotomColor"] = DefaultArray(6, true),
        ["GirathinaTurn"] = DefaultArray(2, true),
        ["GirathinaColor"] = DefaultArray(2, true),
        ["SheimiTurn"] = DefaultArray(2, true),
        ["SheimiColor"] = DefaultArray(2, true),
        ["AruseusuTurn"] = DefaultArray(18, true),
        ["AruseusuColor"] = DefaultArray(18, true),
        ["TextVersionUp"] = DefaultArray(MaxSpecies, false),
        ["zukan_get"] = false,
        ["zenkoku_flag"] = false,
    };

    // Full canonical Pokédex blocks, matching the structure of a game-written save.
    private static JsonObject CreateFullRoot()
    {
        var root = CreateMinimalRoot();
        SaveData(root)["zukanData"] = CreateZukanData();
        root["lumi"]!["dexForms"] = CreateDexForms();
        return root;
    }

    private static SAVRelumi Load(JsonObject root)
    {
        var bytes = Encoding.UTF8.GetBytes(root.ToJsonString());
        SaveUtil.TryGetSaveFile(bytes, out var sav).Should().BeTrue();
        return sav.Should().BeOfType<SAVRelumi>().Subject;
    }

    private static JsonObject Export(SAVRelumi sav)
        => (JsonObject)JsonNode.Parse(sav.Write().Span)!;

    private static JsonObject SaveData(JsonObject root)
        => root["playerWork"]!["_saveData"]!.AsObject();

    private static JsonArray GetStatus(JsonObject exported)
        => SaveData(exported)["zukanData"]!["get_status"]!.AsArray();

    private static JsonObject DexForm(JsonObject exported, ushort species)
        => exported["lumi"]!["dexForms"]![species - 1]!.AsObject();

    private static JsonArray FormFlags(JsonObject exported, ushort species, bool shiny)
        => DexForm(exported, species)[shiny ? "shinyFlags" : "regularFlags"]!.AsArray();

    [Fact]
    public void ReferenceSaveLoadsPokedex()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;
        var originalBytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(originalBytes, out var sav, path).Should().BeTrue();
        var relumi = sav.Should().BeOfType<SAVRelumi>().Subject;

        relumi.HasPokeDex.Should().BeTrue();
        relumi.SeenCount.Should().Be(30);
        relumi.CaughtCount.Should().Be(6);
        relumi.Zukan.SeenCount.Should().Be(30);
        relumi.Zukan.CaughtCount.Should().Be(6);

        var caught = Enumerable.Range(1, relumi.MaxSpeciesID)
            .Where(s => relumi.GetCaught((ushort)s))
            .ToArray();
        caught.Should().Equal(133, 228, 390, 391, 570, 848);
        relumi.GetSeen(19).Should().BeTrue();
        relumi.GetCaught(19).Should().BeFalse();
        relumi.Zukan.GetState(19).Should().Be(ZukanState8b.Seen);
        relumi.Zukan.GetState(133).Should().Be(ZukanState8b.Caught);
        relumi.Zukan.GetHeard(19).Should().BeTrue();

        relumi.Zukan.GetGenderFlags(133, out var m, out var f, out var ms, out var fs);
        m.Should().BeFalse();
        f.Should().BeTrue();
        ms.Should().BeFalse();
        fs.Should().BeFalse();
        // Genderless species (Staryu) mark both gender flags, matching the game hook.
        relumi.Zukan.GetGenderFlags(120, out m, out f, out _, out _);
        m.Should().BeTrue();
        f.Should().BeTrue();

        relumi.Zukan.GetLanguageFlag(133, (int)LanguageID.English).Should().BeTrue();
        relumi.Zukan.GetLanguageFlag(133, (int)LanguageID.Japanese).Should().BeFalse();
        relumi.Zukan.HasNationalDex.Should().BeTrue();
        relumi.Zukan.HasRegionalDex.Should().BeTrue();

        relumi.Zukan.GetHasFormFlag(133, 0, false).Should().BeTrue();
        // Eevee has a 4-byte flag array, but only form 0 is marked in the reference save.
        relumi.Zukan.GetHasFormFlag(133, 3, false).Should().BeFalse();
        relumi.Zukan.GetHasFormFlag(570, 1, false).Should().BeTrue();
        relumi.Zukan.GetHasFormFlag(570, 0, false).Should().BeFalse();
        relumi.Zukan.GetHasFormFlag(133, 0, true).Should().BeFalse();

        relumi.Zukan.GetFormCount(150).Should().Be(7);
        relumi.Zukan.GetFormNames(150)[3].Should().Be("γ Armor Mewtwo");
        relumi.Zukan.GetFormTurnFlag((ushort)Species.Rotom, 0, false).Should().BeFalse();

        var dexForms = relumi.Lumi["dexForms"]!.AsArray();
        dexForms.Count.Should().Be(MaxSpecies);
        dexForms.Count(x => x!["regularFlags"]!.AsArray().Count > 0).Should().Be(30);

        var output = relumi.Write();
        JsonNode.DeepEquals(JsonNode.Parse(originalBytes), JsonNode.Parse(output.Span)).Should().BeTrue();
        File.ReadAllBytes(path).Should().Equal(originalBytes);
    }

    [Fact]
    public void SyntheticSaveReadsWithoutCreatingMissingDexBlocks()
    {
        var sav = Load(CreateMinimalRoot());
        sav.HasPokeDex.Should().BeTrue();
        sav.SeenCount.Should().Be(0);
        sav.CaughtCount.Should().Be(0);
        sav.Zukan.GetState(1).Should().Be(ZukanState8b.None);
        sav.Zukan.GetGenderFlags(25, out var m, out var f, out var ms, out var fs);
        m.Should().BeFalse();
        f.Should().BeFalse();
        ms.Should().BeFalse();
        fs.Should().BeFalse();
        sav.Zukan.GetLanguageFlag(25, (int)LanguageID.English).Should().BeFalse();
        sav.Zukan.HasRegionalDex.Should().BeFalse();
        sav.Zukan.HasNationalDex.Should().BeFalse();
        sav.Zukan.GetHasFormFlag(150, 3, false).Should().BeFalse();
        sav.Zukan.GetFormNames(150).Should().HaveCount(7);

        // Default-valued writes and all reads must not invent missing blocks.
        sav.Zukan.SetState(1, ZukanState8b.None);
        sav.Zukan.SetGenderFlags(1, false, false, false, false);
        sav.Zukan.SetLanguageFlag(1, (int)LanguageID.English, false);
        sav.Zukan.HasNationalDex = false;
        sav.Zukan.SetHasFormFlag(150, 0, false, false);
        sav.State.Edited.Should().BeFalse();

        var exported = Export(sav);
        SaveData(exported).ContainsKey("zukanData").Should().BeFalse();
        exported["lumi"]!.AsObject().ContainsKey("dexForms").Should().BeFalse();
    }

    [Fact]
    public void SetStateGenderAndLanguageWritesJsonAndReloads()
    {
        var sav = Load(CreateFullRoot());
        var zukan = sav.Zukan;
        zukan.SetState(906, ZukanState8b.Seen);
        zukan.SetGenderFlags(906, true, false, false, true);
        zukan.SetLanguageFlag(906, (int)LanguageID.English, true);
        zukan.SetState(1025, ZukanState8b.Caught);
        zukan.SetLanguageFlag(1025, (int)LanguageID.Japanese, true);
        zukan.SetLanguageFlag(1025, (int)LanguageID.Spanish, true);
        zukan.HasNationalDex = true;
        zukan.HasRegionalDex = true;
        sav.State.Edited.Should().BeTrue();

        var exported = Export(sav);
        var data = SaveData(exported)["zukanData"]!.AsObject();
        var status = data["get_status"]!.AsArray();
        status.Count.Should().Be(MaxSpecies);
        status[906 - 1]!.GetValue<int>().Should().Be(2);
        status[1025 - 1]!.GetValue<int>().Should().Be(3);

        data["male_flag"]![906 - 1]!.GetValue<bool>().Should().BeTrue();
        data["female_color_flag"]![906 - 1]!.GetValue<bool>().Should().BeTrue();
        data["male_color_flag"]![906 - 1]!.GetValue<bool>().Should().BeFalse();
        data["female_flag"]![906 - 1]!.GetValue<bool>().Should().BeFalse();
        data["male_flag"]![906 - 1]!.GetValueKind().Should().Be(JsonValueKind.True);
        data["male_color_flag"]![906 - 1]!.GetValueKind().Should().Be(JsonValueKind.False);

        var languages = data["TextVersionUp"]!.AsArray();
        languages.Count.Should().Be(MaxSpecies);
        languages[906 - 1]!.GetValue<int>().Should().Be(1 << 1); // English bit
        languages[1025 - 1]!.GetValue<int>().Should().Be((1 << 0) | (1 << 5)); // Japanese + Spanish
        data["zukan_get"]!.GetValue<bool>().Should().BeTrue();
        data["zenkoku_flag"]!.GetValue<bool>().Should().BeTrue();

        var reloaded = Load(exported);
        reloaded.GetSeen(906).Should().BeTrue();
        reloaded.GetCaught(906).Should().BeFalse();
        reloaded.GetCaught(1025).Should().BeTrue();
        reloaded.Zukan.GetGenderFlags(906, out var m, out var f, out var ms, out var fs);
        m.Should().BeTrue();
        f.Should().BeFalse();
        ms.Should().BeFalse();
        fs.Should().BeTrue();
        reloaded.Zukan.GetLanguageFlag(1025, (int)LanguageID.Spanish).Should().BeTrue();
        reloaded.Zukan.HasNationalDex.Should().BeTrue();
        reloaded.Zukan.HasRegionalDex.Should().BeTrue();
    }

    [Fact]
    public void LanguageFlagsUseZukan8bBitMapping()
    {
        int[] languages = [1, 2, 3, 4, 5, 7, 8, 9, 10];
        var sav = Load(CreateMinimalRoot());
        for (int i = 0; i < languages.Length; i++)
            sav.Zukan.SetLanguageFlag((ushort)(i + 1), languages[i], true);

        var exported = Export(sav);
        var flags = SaveData(exported)["zukanData"]!["TextVersionUp"]!.AsArray();
        for (int i = 0; i < languages.Length; i++)
            flags[i]!.GetValue<int>().Should().Be(1 << i);

        // Invalid languages are ignored.
        sav.Zukan.SetLanguageFlag(1, 0, true);
        sav.Zukan.SetLanguageFlag(1, (int)LanguageID.UNUSED_6, true);
        sav.Zukan.SetLanguageFlag(1, 11, true);
        flags[0]!.GetValue<int>().Should().Be(1);

        // Clearing a single bit keeps the other language bits.
        sav.Zukan.SetLanguageFlag(2, (int)LanguageID.English, false);
        SaveData(Export(sav))["zukanData"]!["TextVersionUp"]![1]!.GetValue<int>().Should().Be(0);
        sav.Zukan.GetLanguageFlag(2, (int)LanguageID.English).Should().BeFalse();
        sav.Zukan.GetLanguageFlag(1, (int)LanguageID.Japanese).Should().BeTrue();
    }

    [Fact]
    public void FormFlagsWriteDexFormsAndGrowArrays()
    {
        var sav = Load(CreateMinimalRoot());
        sav.Zukan.SetHasFormFlag(150, 3, false, true);
        sav.Zukan.SetHasFormFlag(150, 6, true, true);
        sav.Zukan.GetHasFormFlag(150, 3, false).Should().BeTrue();
        sav.Zukan.GetHasFormFlag(150, 6, true).Should().BeTrue();
        sav.Zukan.GetHasFormFlag(150, 4, false).Should().BeFalse();
        sav.Zukan.GetHasFormFlag(150, 3, true).Should().BeFalse();

        var exported = Export(sav);
        var dexForms = exported["lumi"]!["dexForms"]!.AsArray();
        dexForms.Count.Should().Be(MaxSpecies);
        dexForms[0]!["regularFlags"]!.AsArray().Should().BeEmpty();
        dexForms[0]!["shinyFlags"]!.AsArray().Should().BeEmpty();

        var regular = FormFlags(exported, 150, false);
        regular.Select(n => n!.GetValue<int>()).Should().Equal(0, 0, 0, 1);
        var shiny = FormFlags(exported, 150, true);
        shiny.Select(n => n!.GetValue<int>()).Should().Equal(0, 0, 0, 0, 0, 0, 1);

        // Setting an out-of-range form does not grow the arrays.
        sav.Zukan.SetHasFormFlag(150, 7, false, true);
        FormFlags(Export(sav), 150, false).Count.Should().Be(4);

        // Clearing a flag keeps the array length.
        sav.Zukan.SetHasFormFlag(150, 3, false, false);
        sav.Zukan.GetHasFormFlag(150, 3, false).Should().BeFalse();
        exported = Export(sav);
        FormFlags(exported, 150, false).Select(n => n!.GetValue<int>()).Should().Equal(0, 0, 0, 0);
        FormFlags(exported, 150, true).Count.Should().Be(7);

        var reloaded = Load(exported);
        reloaded.Zukan.GetHasFormFlag(150, 3, false).Should().BeFalse();
        reloaded.Zukan.GetHasFormFlag(150, 6, true).Should().BeTrue();
        reloaded.Zukan.GetHasFormFlag(150, 6, false).Should().BeFalse();
    }

    [Fact]
    public void SetDexMarksCaughtGenderLanguageAndFormFlags()
    {
        var sav = Load(CreateFullRoot());
        var shinyMewtwo = new PB8R
        {
            Species = 150,
            Form = 6,
            Gender = 2,
            Language = (int)LanguageID.English,
            PID = 0,
            ID32 = 0,
            EncryptionConstant = 0,
        };
        shinyMewtwo.IsShiny.Should().BeTrue();
        sav.Zukan.SetDex(shinyMewtwo);

        var malePikachu = new PB8R
        {
            Species = 25,
            Form = 0,
            Gender = 0,
            Language = (int)LanguageID.Japanese,
            PID = 0x0010_0000,
            ID32 = 0,
        };
        malePikachu.IsShiny.Should().BeFalse();
        sav.Zukan.SetDex(malePikachu);

        var egg = new PB8R { Species = 906, Form = 0, IsEgg = true };
        sav.Zukan.SetDex(egg);

        sav.GetCaught(150).Should().BeTrue();
        sav.GetCaught(25).Should().BeTrue();
        sav.GetCaught(906).Should().BeFalse();

        var exported = Export(sav);
        var status = GetStatus(exported);
        status[150 - 1]!.GetValue<int>().Should().Be(3);
        status[25 - 1]!.GetValue<int>().Should().Be(3);
        status[906 - 1]!.GetValue<int>().Should().Be(0);

        var data = SaveData(exported)["zukanData"]!.AsObject();
        data["male_color_flag"]![150 - 1]!.GetValue<bool>().Should().BeTrue();
        data["female_color_flag"]![150 - 1]!.GetValue<bool>().Should().BeTrue();
        data["male_flag"]![150 - 1]!.GetValue<bool>().Should().BeFalse();
        data["female_flag"]![150 - 1]!.GetValue<bool>().Should().BeFalse();
        data["male_flag"]![25 - 1]!.GetValue<bool>().Should().BeTrue();
        data["female_flag"]![25 - 1]!.GetValue<bool>().Should().BeFalse();
        data["male_color_flag"]![25 - 1]!.GetValue<bool>().Should().BeFalse();

        var languages = data["TextVersionUp"]!.AsArray();
        languages[150 - 1]!.GetValue<int>().Should().Be(1 << 1);
        languages[25 - 1]!.GetValue<int>().Should().Be(1 << 0);

        FormFlags(exported, 150, true).Should().HaveCount(7);
        FormFlags(exported, 150, true)[6]!.GetValue<int>().Should().Be(1);
        FormFlags(exported, 150, false).Should().BeEmpty();
        FormFlags(exported, 25, false).Select(n => n!.GetValue<int>()).Should().Equal(1);

        var reloaded = Load(exported);
        reloaded.GetCaught(150).Should().BeTrue();
        reloaded.Zukan.GetHasFormFlag(150, 6, true).Should().BeTrue();
        reloaded.Zukan.GetHasFormFlag(25, 0, false).Should().BeTrue();
        reloaded.Zukan.GetLanguageFlag(25, (int)LanguageID.Japanese).Should().BeTrue();
    }

    [Fact]
    public void SlotWriteUpdatesPokedexThroughSaveFile()
    {
        var sav = Load(CreateFullRoot());
        var pk = new PB8R { Species = 906, Form = 0, CurrentLevel = 5, PID = 0x0010_0000, ID32 = 0 };
        pk.IsShiny.Should().BeFalse();
        sav.SetBoxSlotAtIndex(pk, 0, 0);

        sav.GetCaught(906).Should().BeTrue();
        var exported = Export(sav);
        GetStatus(exported)[906 - 1]!.GetValue<int>().Should().Be(3);
        FormFlags(exported, 906, false).Select(n => n!.GetValue<int>()).Should().Equal(1);
        SaveData(exported)["zukanData"]!["male_flag"]![906 - 1]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void SetDexEntryAllAndClearDexEntryAllCoverAllForms()
    {
        var sav = Load(CreateMinimalRoot());
        sav.Zukan.SetDexEntryAll(150, shinyToo: true);
        sav.Zukan.GetState(150).Should().Be(ZukanState8b.Caught);
        sav.Zukan.GetLanguageFlag(150, (int)LanguageID.ChineseT).Should().BeTrue();

        var exported = Export(sav);
        FormFlags(exported, 150, false).Select(n => n!.GetValue<int>()).Should().Equal(1, 1, 1, 1, 1, 1, 1);
        FormFlags(exported, 150, true).Select(n => n!.GetValue<int>()).Should().Equal(1, 1, 1, 1, 1, 1, 1);
        SaveData(exported)["zukanData"]!["TextVersionUp"]![150 - 1]!.GetValue<int>().Should().Be(0x1FF);
        sav.Zukan.GetGenderFlags(150, out var m, out var f, out var ms, out var fs);
        m.Should().BeTrue();
        f.Should().BeTrue();
        ms.Should().BeTrue();
        fs.Should().BeTrue();

        sav.Zukan.ClearDexEntryAll(150);
        sav.Zukan.GetState(150).Should().Be(ZukanState8b.None);
        exported = Export(sav);
        FormFlags(exported, 150, false).Select(n => n!.GetValue<int>()).Should().Equal(0, 0, 0, 0, 0, 0, 0);
        FormFlags(exported, 150, true).Select(n => n!.GetValue<int>()).Should().Equal(0, 0, 0, 0, 0, 0, 0);
        SaveData(exported)["zukanData"]!["TextVersionUp"]![150 - 1]!.GetValue<int>().Should().Be(0);
        sav.Zukan.GetGenderFlags(150, out m, out f, out ms, out fs);
        m.Should().BeFalse();
        f.Should().BeFalse();
        ms.Should().BeFalse();
        fs.Should().BeFalse();
    }

    [Fact]
    public void BulkOperationsCoverAllSpecies()
    {
        var sav = Load(CreateMinimalRoot());
        sav.Zukan.SeenAll();
        sav.SeenCount.Should().Be(MaxSpecies);
        sav.CaughtCount.Should().Be(0);
        sav.Zukan.GetState(906).Should().Be(ZukanState8b.Seen);
        // Pikachu is 50/50, so SeenAll marks both gender flags like Zukan8b.
        sav.Zukan.GetGenderFlags(25, out var gm, out var gf, out var gms, out var gfs);
        gm.Should().BeTrue();
        gf.Should().BeTrue();
        gms.Should().BeFalse();
        gfs.Should().BeFalse();

        sav.Zukan.CaughtAll();
        sav.CaughtCount.Should().Be(MaxSpecies);
        sav.Zukan.GetLanguageFlag(906, (int)LanguageID.English).Should().BeTrue();

        sav.Zukan.CaughtNone();
        sav.CaughtCount.Should().Be(0);
        sav.SeenCount.Should().Be(MaxSpecies);
        sav.Zukan.GetLanguageFlag(906, (int)LanguageID.English).Should().BeFalse();

        sav.Zukan.CompleteDex();
        sav.CaughtCount.Should().Be(MaxSpecies);
        var exported = Export(sav);
        FormFlags(exported, 150, false).Select(n => n!.GetValue<int>()).Should().Equal(1, 1, 1, 1, 1, 1, 1);
        SaveData(exported)["zukanData"]!["TextVersionUp"]![150 - 1]!.GetValue<int>().Should().Be(0x1FF);

        sav.Zukan.SeenNone();
        sav.SeenCount.Should().Be(0);
        sav.CaughtCount.Should().Be(0);
    }

    [Fact]
    public void CompleteDexMarksShinyFormsAndShinyGenderFlags()
    {
        var sav = Load(CreateMinimalRoot());
        sav.Zukan.CompleteDex();

        sav.CaughtCount.Should().Be(MaxSpecies);
        sav.Zukan.GetState(150).Should().Be(ZukanState8b.Caught);
        GetStatus(Export(sav))[150 - 1]!.GetValue<int>().Should().Be(3);

        var exported = Export(sav);
        FormFlags(exported, 150, false).Select(n => n!.GetValue<int>()).Should().Equal(1, 1, 1, 1, 1, 1, 1);
        FormFlags(exported, 150, true).Select(n => n!.GetValue<int>()).Should().Equal(1, 1, 1, 1, 1, 1, 1);
        FormFlags(exported, 906, false).Select(n => n!.GetValue<int>()).Should().Equal(1);
        FormFlags(exported, 906, true).Select(n => n!.GetValue<int>()).Should().Equal(1);

        sav.Zukan.GetGenderFlags(150, out var m, out var f, out var ms, out var fs);
        m.Should().BeTrue();
        f.Should().BeTrue();
        ms.Should().BeTrue();
        fs.Should().BeTrue();
        var data = SaveData(exported)["zukanData"]!.AsObject();
        data["male_color_flag"]![150 - 1]!.GetValue<bool>().Should().BeTrue();
        data["female_color_flag"]![150 - 1]!.GetValue<bool>().Should().BeTrue();

        var reloaded = Load(exported);
        reloaded.Zukan.GetHasFormFlag(150, 6, true).Should().BeTrue();
        reloaded.Zukan.GetHasFormFlag(150, 6, false).Should().BeTrue();
        reloaded.Zukan.GetGenderFlags(25, out _, out _, out var ms25, out var fs25);
        ms25.Should().BeTrue();
        fs25.Should().BeTrue();
    }

    [Fact]
    public void MissingBlocksAreCreatedOnlyWhenEdited()
    {
        var sav = Load(CreateMinimalRoot());
        sav.Zukan.SetLanguageFlag(906, (int)LanguageID.English, true);

        var exported = Export(sav);
        var zukan = SaveData(exported)["zukanData"]!.AsObject();
        zukan.ContainsKey("get_status").Should().BeFalse();
        zukan["TextVersionUp"]!.AsArray().Count.Should().Be(MaxSpecies);
        zukan["TextVersionUp"]![906 - 1]!.GetValue<int>().Should().Be(2);
        exported["lumi"]!.AsObject().ContainsKey("dexForms").Should().BeFalse();

        sav.Zukan.SetHasFormFlag(150, 3, false, true);
        exported = Export(sav);
        var dexForms = exported["lumi"]!["dexForms"]!.AsArray();
        dexForms.Count.Should().Be(MaxSpecies);
        FormFlags(exported, 150, false).Select(n => n!.GetValue<int>()).Should().Equal(0, 0, 0, 1);
        FormFlags(exported, 150, true).Should().BeEmpty();
    }

    [Fact]
    public void ExistingUnknownEntriesAndArrayLengthsArePreserved()
    {
        var root = CreateMinimalRoot();
        var data = SaveData(root);
        data["zukanData"] = new JsonObject
        {
            ["get_status"] = Ints(0, 0, 0),
            ["customData"] = new JsonObject { ["keep"] = true },
        };
        root["lumi"]!["dexForms"] = new JsonArray
        {
            new JsonObject { ["regularFlags"] = new JsonArray(), ["shinyFlags"] = new JsonArray() },
            new JsonObject { ["regularFlags"] = Ints(0, 0, 0, 0), ["shinyFlags"] = new JsonArray(), ["extra"] = "keep" },
        };

        var sav = Load(root);
        sav.Zukan.SetState(2, ZukanState8b.Caught);
        sav.Zukan.SetHasFormFlag(2, 0, false, true);
        sav.Zukan.SetHasFormFlag(2, 0, true, true);

        var exported = Export(sav);
        var zukan = SaveData(exported)["zukanData"]!.AsObject();
        zukan["get_status"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(0, 3, 0);
        zukan["customData"]!["keep"]!.GetValue<bool>().Should().BeTrue();

        var dexForms = exported["lumi"]!["dexForms"]!.AsArray();
        dexForms.Count.Should().Be(2);
        dexForms[0]!["regularFlags"]!.AsArray().Should().BeEmpty();
        var entry = dexForms[1]!.AsObject();
        entry["extra"]!.GetValue<string>().Should().Be("keep");
        entry["regularFlags"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1, 0, 0, 0);
        entry["shinyFlags"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1);

        // Setting a species beyond the existing array grows it without touching earlier entries.
        sav.Zukan.SetState(1025, ZukanState8b.Seen);
        var grown = SaveData(Export(sav))["zukanData"]!["get_status"]!.AsArray();
        grown.Count.Should().Be(MaxSpecies);
        grown[1]!.GetValue<int>().Should().Be(3);
        grown[2]!.GetValue<int>().Should().Be(0);
        grown[1024]!.GetValue<int>().Should().Be(2);
    }

    [Fact]
    public void LegacyFormTurnArraysRoundTrip()
    {
        var sav = Load(CreateFullRoot());
        sav.Zukan.SetFormTurnFlag((ushort)Species.Rotom, 2, false, true);
        sav.Zukan.SetFormTurnFlag((ushort)Species.Unown, 5, true, true);
        sav.Zukan.GetFormTurnFlag((ushort)Species.Rotom, 2, false).Should().BeTrue();
        sav.Zukan.GetFormTurnFlag((ushort)Species.Unown, 5, true).Should().BeTrue();
        sav.Zukan.GetFormTurnFlag((ushort)Species.Unown, 5, false).Should().BeFalse();
        sav.Zukan.GetFormTurnFlag(25, 0, false).Should().BeFalse();
        sav.Zukan.SetFormTurnFlag((ushort)Species.Rotom, 6, false, true);

        var exported = Export(sav);
        var zukan = SaveData(exported)["zukanData"]!.AsObject();
        zukan["RotomTurn"]!.AsArray().Count.Should().Be(6);
        zukan["RotomTurn"]![2]!.GetValue<bool>().Should().BeTrue();
        zukan["UnknownColor"]!.AsArray().Count.Should().Be(28);
        zukan["UnknownColor"]![5]!.GetValue<bool>().Should().BeTrue();
        zukan["UnknownTurn"]!.AsArray().Count.Should().Be(28);

        sav.Zukan.SetFormTurnFlag((ushort)Species.Rotom, 2, false, false);
        var cleared = Export(sav);
        SaveData(cleared)["zukanData"]!["RotomTurn"]!.AsArray().Count.Should().Be(6);
        SaveData(cleared)["zukanData"]!["RotomTurn"]![2]!.GetValue<bool>().Should().BeFalse();
        var reloaded = Load(cleared);
        reloaded.Zukan.GetFormTurnFlag((ushort)Species.Unown, 5, true).Should().BeTrue();
        reloaded.Zukan.GetFormTurnFlag((ushort)Species.Rotom, 2, false).Should().BeFalse();
    }

    [Fact]
    public void VanillaBdspPokedexIsUnaffected()
    {
        var sav = new SAV8BS();
        sav.HasPokeDex.Should().BeTrue();
        sav.MaxSpeciesID.Should().Be(493);
        Zukan8b.GetFormCount(150).Should().Be(0);
        Zukan8b.GetFormCount((ushort)Species.Unown).Should().Be(28);

        sav.Zukan.SetState(25, ZukanState8b.Caught);
        sav.Zukan.SetGenderFlags(25, true, false, false, false);
        sav.Zukan.SetLanguageFlag(25, (int)LanguageID.English, true);
        sav.Zukan.SetHasFormFlag((ushort)Species.Unown, 0, false, true);

        sav.GetSeen(25).Should().BeTrue();
        sav.GetCaught(25).Should().BeTrue();
        sav.Zukan.GetGenderFlags(25, out var m, out var f, out var ms, out var fs);
        m.Should().BeTrue();
        f.Should().BeFalse();
        ms.Should().BeFalse();
        fs.Should().BeFalse();
        sav.Zukan.GetLanguageFlag(25, (int)LanguageID.English).Should().BeTrue();
        sav.Zukan.GetHasFormFlag((ushort)Species.Unown, 0, false).Should().BeTrue();
        sav.Zukan.HasNationalDex = true;
        sav.Zukan.HasNationalDex.Should().BeTrue();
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
