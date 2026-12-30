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

public class RelumiSaveTests
{
    private const int SlotSize = 0x158;
    private const int PartySlots = 6;
    private const int Boxes = 80;
    private const int BoxSlots = 30;

    private static readonly string ZeroBuffer = "[" + string.Join(',', new byte[SlotSize]) + "]";

    private static string BuildFixture(int partyCount, bool includeUnknown = false, IReadOnlyDictionary<(int Box, int Slot), byte[]>? boxOverrides = null, IReadOnlyDictionary<int, byte[]>? partyOverrides = null)
    {
        var sb = new StringBuilder();
        sb.Append("{\"playerWork\":{\"_saveData\":{\"version\":52,\"playerParty\":{\"members\":[");
        for (int i = 0; i < PartySlots; i++)
        {
            if (i != 0)
                sb.Append(',');
            sb.Append("{\"buffer\":");
            if (partyOverrides is not null && partyOverrides.TryGetValue(i, out var pbytes))
                sb.Append('[').Append(string.Join(',', pbytes)).Append(']');
            else
                sb.Append(ZeroBuffer);
            sb.Append('}');
        }
        sb.Append("],\"memberCount\":").Append(partyCount).Append(",\"markingIndex\":3},");
        sb.Append("\"boxData\":{\"trayName\":[],\"trayMax\":80,\"currentTray\":2},");
        sb.Append("\"boxTray\":[");
        for (int box = 0; box < Boxes; box++)
        {
            if (box != 0)
                sb.Append(',');
            sb.Append("{\"pokemonParam\":[");
            for (int slot = 0; slot < BoxSlots; slot++)
            {
                if (slot != 0)
                    sb.Append(',');
                sb.Append("{\"buffer\":");
                if (boxOverrides is not null && boxOverrides.TryGetValue((box, slot), out var bytes))
                    sb.Append('[').Append(string.Join(',', bytes)).Append(']');
                else
                    sb.Append(ZeroBuffer);
                sb.Append('}');
            }
            sb.Append("]}");
        }
        sb.Append("],\"playerData\":{\"mystatus\":{\"name\":\"Tester\",\"rom_code\":0},\"config\":{\"msg_lang_id\":2}}");
        if (includeUnknown)
            sb.Append(",\"unknownBlock\":{\"flag\":true,\"values\":[1,2,3]}");
        sb.Append("}},\"lumi\":{\"settings\":{\"expShareEnabled\":true,\"levelCapEnabled\":false,\"gameMode\":0}");
        if (includeUnknown)
            sb.Append(",\"unknownLumi\":{\"text\":\"keep\"}");
        sb.Append("}}");
        return sb.ToString();
    }

    private static Memory<byte> Bytes(string json) => Encoding.UTF8.GetBytes(json);

    [Fact]
    public void DetectsSyntheticRelumiSave_AnyExtension()
    {
        var data = Bytes(BuildFixture(5, includeUnknown: true));

        SaveUtil.TryGetSaveFile(data, out var sav, "/tmp/SaveData.bin").Should().BeTrue();
        sav.Should().BeOfType<SAVRelumi>();
        sav!.Metadata.FilePath.Should().Be("/tmp/SaveData.bin");
        sav.Extension.Should().Be(".json");

        SaveUtil.TryGetSaveFile(data, out var sav2, "/tmp/other.json").Should().BeTrue();
        sav2.Should().BeOfType<SAVRelumi>();
    }

    [Fact]
    public void RejectsRandomJsonAndBinary()
    {
        SaveUtil.TryGetSaveFile(Bytes("{\"hello\":\"world\"}"), out _).Should().BeFalse();
        SaveUtil.TryGetSaveFile(Bytes("{\"playerWork\":{},\"lumi\":{}}"), out _).Should().BeFalse();
        SaveUtil.TryGetSaveFile(Bytes("not json at all"), out _).Should().BeFalse();
        SaveUtil.TryGetSaveFile(new byte[0x1000], out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(6)]
    public void LoadsPartyCountFromJson(int count)
    {
        SaveUtil.TryGetSaveFile(Bytes(BuildFixture(count)), out var sav).Should().BeTrue();
        var relumi = sav.Should().BeOfType<SAVRelumi>().Subject;
        relumi.PartyCount.Should().Be(count);
        relumi.BoxCount.Should().Be(Boxes);
        relumi.CurrentBox.Should().Be(2);
    }

    [Fact]
    public void RoundTripPreservesUnknownKeysTypesAndUntouchedSlots()
    {
        var partyBytes = Enumerable.Range(0, SlotSize).Select(i => (byte)(i % 251 + 1)).ToArray();
        var boxBytes = Enumerable.Range(0, SlotSize).Select(i => (byte)(255 - (i % 250))).ToArray();
        var overrides = new Dictionary<(int, int), byte[]> { [(79, 29)] = boxBytes };
        var partyOverrides = new Dictionary<int, byte[]> { [0] = partyBytes };
        var originalText = BuildFixture(4, includeUnknown: true, overrides, partyOverrides);
        var original = JsonNode.Parse(originalText);

        SaveUtil.TryGetSaveFile(Bytes(originalText), out var sav).Should().BeTrue();
        var relumi = (SAVRelumi)sav!;

        var raw = new byte[SlotSize];
        relumi.GetPartySlotRaw(0, raw);
        raw.Should().Equal(partyBytes);
        relumi.GetBoxSlotRaw(79, 29, raw);
        raw.Should().Equal(boxBytes);

        var output = relumi.Write();
        output.Span[0].Should().Be((byte)'{');
        output.Span[^1].Should().Be((byte)'}');

        var exported = JsonNode.Parse(output.Span);
        JsonNode.DeepEquals(original, exported).Should().BeTrue();

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        reloaded.Should().BeOfType<SAVRelumi>();
        var reloadedRelumi = (SAVRelumi)reloaded!;
        reloadedRelumi.GetPartySlotRaw(0, raw);
        raw.Should().Equal(partyBytes);
        reloadedRelumi.GetBoxSlotRaw(79, 29, raw);
        raw.Should().Equal(boxBytes);

        var doc = JsonDocument.Parse(output);
        var root = doc.RootElement;
        root.GetProperty("lumi").GetProperty("unknownLumi").GetProperty("text").GetString().Should().Be("keep");
        root.GetProperty("playerWork").GetProperty("_saveData").GetProperty("unknownBlock").GetProperty("flag").GetBoolean().Should().BeTrue();
        root.GetProperty("lumi").GetProperty("settings").GetProperty("expShareEnabled").ValueKind.Should().Be(JsonValueKind.True);
        root.GetProperty("playerWork").GetProperty("_saveData").GetProperty("version").GetInt32().Should().Be(52);
    }

    [Fact]
    public void EditedSlotIsWrittenBackAndReloads()
    {
        var original = BuildFixture(4, includeUnknown: true);
        SaveUtil.TryGetSaveFile(Bytes(original), out var sav).Should().BeTrue();
        var relumi = (SAVRelumi)sav!;

        var edited = Enumerable.Range(0, SlotSize).Select(i => (byte)(i * 7 + 3)).ToArray();
        relumi.SetBoxSlotRaw(edited, 40, 10);
        var output = relumi.Write();

        SaveUtil.TryGetSaveFile(output, out var reloaded).Should().BeTrue();
        var raw = new byte[SlotSize];
        ((SAVRelumi)reloaded!).GetBoxSlotRaw(40, 10, raw);
        raw.Should().Equal(edited);
        ((SAVRelumi)reloaded!).GetBoxSlotRaw(0, 0, raw);
        raw.Should().Equal(new byte[SlotSize]);
    }

    [Fact]
    public void CloneAndCopyChangesAreIsolated()
    {
        SaveUtil.TryGetSaveFile(Bytes(BuildFixture(2, includeUnknown: true)), out var sav).Should().BeTrue();
        var origin = (SAVRelumi)sav!;
        var clone = (SAVRelumi)origin.Clone();
        clone.Root.Should().NotBeSameAs(origin.Root);

        var slot = new byte[SlotSize];
        slot[0] = 99;
        clone.SetPartySlotRaw(slot, 0, updatePartyCount: false);
        clone.Lumi["unknownLumi"]!["text"] = "changed";

        var originOutput = origin.Write();
        JsonNode.Parse(originOutput.Span)!["lumi"]!["unknownLumi"]!["text"]!.GetValue<string>().Should().Be("keep");
        var raw = new byte[SlotSize];
        origin.GetPartySlotRaw(0, raw);
        raw[0].Should().Be(0);

        origin.CopyChangesFrom(clone);
        var absorbed = origin.Write();
        JsonNode.Parse(absorbed.Span)!["lumi"]!["unknownLumi"]!["text"]!.GetValue<string>().Should().Be("changed");
        origin.GetPartySlotRaw(0, raw);
        raw[0].Should().Be(99);

        slot[0] = 42;
        clone.SetPartySlotRaw(slot, 0, updatePartyCount: false);
        clone.Lumi["unknownLumi"]!["text"] = "again";
        origin.GetPartySlotRaw(0, raw);
        raw[0].Should().Be(99);
    }

    [Fact]
    public void VanillaBdspSaveStillDetectsAndLoads()
    {
        var sav = new SAV8BS();
        var data = sav.Write();
        SaveUtil.TryGetSaveFile(data, out var loaded).Should().BeTrue();
        var bdsp = loaded.Should().BeOfType<SAV8BS>().Subject;
        bdsp.BoxCount.Should().Be(40);
        bdsp.ChecksumsValid.Should().BeTrue();
    }

    [Fact]
    public void ReferenceSaveLoadsAndRoundTrips()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;

        var originalBytes = File.ReadAllBytes(path);
        SaveUtil.TryGetSaveFile(originalBytes, out var sav, path).Should().BeTrue();
        var relumi = sav.Should().BeOfType<SAVRelumi>().Subject;

        relumi.Root.Count.Should().Be(2);
        relumi.SaveData.Count.Should().Be(52);
        relumi.PartyCount.Should().Be(5);
        relumi.BoxCount.Should().Be(80);

        var partySpecies = Enumerable.Range(0, relumi.PartyCount).Select(i => (int)relumi.GetPartySlotAtIndex(i).Species).ToArray();
        partySpecies.Should().Equal(570, 848, 228, 391, 133);

        for (int box = 0; box < relumi.BoxCount; box++)
        {
            for (int slot = 0; slot < relumi.BoxSlotCount; slot++)
                relumi.GetBoxSlotAtIndex(box, slot).Species.Should().Be(0);
        }

        var originalDoc = (JsonObject)JsonNode.Parse(originalBytes)!;
        var save = (JsonObject)originalDoc["playerWork"]!["_saveData"]!;
        var status = save["zukanData"]!["get_status"]!.AsArray();
        var nonZero = status.Where(n => n!.GetValue<int>() != 0).ToList();
        nonZero.Count.Should().Be(30);
        var caught = status.Select((n, index) => (n, species: index + 1)).Where(x => x.n!.GetValue<int>() == 3).Select(x => x.species).ToArray();
        caught.Should().Equal(133, 228, 390, 391, 570, 848);
        var dexForms = originalDoc["lumi"]!["dexForms"]!.AsArray();
        dexForms.Count(x => x!["regularFlags"]!.AsArray().Count > 0).Should().Be(30);

        var output = relumi.Write();
        output.Span[0].Should().Be((byte)'{');
        output.Span[^1].Should().Be((byte)'}');
        JsonNode.DeepEquals(originalDoc, JsonNode.Parse(output.Span)).Should().BeTrue();
        File.ReadAllBytes(path).Should().Equal(originalBytes);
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
