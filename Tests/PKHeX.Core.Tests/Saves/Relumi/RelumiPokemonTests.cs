using System;
using System.IO;
using System.Linq;
using System.Text;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.Saves.Relumi;

public class RelumiPokemonTests
{
    private static SAVRelumi CreateSave()
    {
        const string json = "{\"playerWork\":{\"_saveData\":{\"playerParty\":{\"members\":[],\"memberCount\":0},\"boxTray\":[]}},\"lumi\":{}}";
        SaveUtil.TryGetSaveFile(Encoding.UTF8.GetBytes(json), out var sav).Should().BeTrue();
        return sav.Should().BeOfType<SAVRelumi>().Subject;
    }

    [Fact]
    public void SaveUsesPB8RAndRelumiLimits()
    {
        var sav = CreateSave();
        sav.PKMType.Should().Be(typeof(PB8R));
        sav.BlankPKM.Should().BeOfType<PB8R>();
        sav.Personal.Should().BeSameAs(PersonalTable.Relumi);
        sav.MaxSpeciesID.Should().Be(1025);
        sav.MaxMoveID.Should().Be(920);
        sav.MaxItemID.Should().Be(2684);
        sav.MaxAbilityID.Should().Be(319);
        sav.MaxBallID.Should().Be(38);
        sav.HeldItems.ToArray().Should().Equal(RelumiStrings.HeldItems.ToArray());
        sav.GetPartySlotAtIndex(0).Should().BeOfType<PB8R>();
        sav.GetBoxSlotAtIndex(79, 29).Should().BeOfType<PB8R>();
    }

    [Fact]
    public void ReferenceSaveSlotsUsePB8R()
    {
        var path = FindRepoFile("GameData/SaveData.bin");
        if (path is null)
            return;

        SaveUtil.TryGetSaveFile(File.ReadAllBytes(path), out var sav, path).Should().BeTrue();
        var relumi = sav.Should().BeOfType<SAVRelumi>().Subject;
        relumi.PartyCount.Should().Be(5);

        var party = Enumerable.Range(0, relumi.PartyCount).Select(i => relumi.GetPartySlotAtIndex(i)).ToArray();
        foreach (var pk in party)
        {
            pk.Should().BeOfType<PB8R>();
            pk.PersonalInfo.Should().NotBeNull();
        }
        party.Select(p => (int)p.Species).Should().Equal(570, 848, 228, 391, 133);
        // Houndour knows BDSP-move 185, but Relumi Pokémon must never get the dummied-move warning.
        party[2].Species.Should().Be(228);
        MoveInfo.IsDummiedMoveAny(party[2]).Should().BeFalse();
    }

    [Theory]
    [InlineData((ushort)906)]
    [InlineData((ushort)1000)]
    [InlineData((ushort)1025)]
    public void Gen9SpeciesUseRelumiPersonalData(ushort species)
    {
        var pk = new PB8R { Species = species };
        var pi = pk.PersonalInfo;
        pi.Should().BeSameAs(PersonalTable.Relumi.GetFormEntry(species, 0));
        pi.IsPresentInGame.Should().BeTrue();

        var forms = RelumiStrings.GetFormNames(species);
        forms.Should().NotBeEmpty();
        forms.Length.Should().Be(pi.FormCount);
        forms.Should().OnlyContain(n => n.Length > 0);

        var abilities = GameInfo.FilteredSources.GetAbilityList(pi, true);
        abilities.Should().HaveCount(3);
        abilities.Select(a => a.Value).Should().Equal(pi.GetAbilityAtIndex(0), pi.GetAbilityAtIndex(1), pi.GetAbilityAtIndex(2));
    }

    [Fact]
    public void MewtwoFormsUseRelumiPersonalEntries()
    {
        var table = PersonalTable.Relumi;
        var pk = new PB8R { Species = 150, Form = 3 };
        pk.PersonalInfo.Should().BeSameAs(table.GetFormEntry(150, 3));
        pk.PersonalInfo.SPA.Should().Be(154);
        pk.PersonalInfo.Type1.Should().Be(13);

        pk.Form = 6;
        pk.PersonalInfo.Should().BeSameAs(table.GetFormEntry(150, 6));
        RelumiStrings.GetFormNames(150).Should().HaveCount(7);
    }

    [Fact]
    public void RelumiMovePPUsesRelumiTable()
    {
        var pk = new PB8R { Species = 1025, Move1 = 920 };
        var pp = RelumiStrings.GetMovePP(920);
        pp.Should().BeGreaterThan(0);
        pk.GetBasePP(920).Should().Be(pp);
        pk.GetMovePP(920, 0).Should().Be(pp);
        pk.GetMovePP(920, 3).Should().Be(pp * 8 / 5);
        pk.GetBasePP(921).Should().Be(0);
    }

    [Fact]
    public void FilteredSourcesShowRelumiData()
    {
        var sav = CreateSave();
        var source = new FilteredGameDataSource(sav, GameInfo.Sources);

        source.Species.Should().Contain(s => s.Value == 1025);
        source.Species.Should().NotContain(s => s.Value > 1025);

        // A move hidden as dummied in vanilla BDSP must stay selectable in Relumi.
        var dummied = MoveInfo.GetDummiedMovesHashSet(EntityContext.Gen8b).ToArray();
        var hidden = GameInfo.Sources.LegalMoveDataSource.First(m => m.Value <= 920 && MoveInfo.IsDummiedMove(dummied, (ushort)m.Value));
        source.Moves.Should().Contain(m => m.Value == hidden.Value);
        source.Moves.Should().Contain(m => m.Value == 920);

        source.Items.Should().HaveCount(sav.HeldItems.Length + 1);
        source.Items.Should().OnlyContain(i => i.Value <= sav.MaxItemID && i.Text == RelumiStrings.GetItemName(i.Value));

        source.Balls.Should().HaveCount(38);
        source.Balls.Should().Contain(b => b.Value == 27 && b.Text == "Vintage Poké Ball");
        source.Balls.Should().Contain(b => b.Value == 38 && b.Text == "Clone Ball");

        source.Abilities.Should().HaveCount(320);
        source.Abilities.Should().Contain(a => a.Value == 314 && a.Text == "???");
        source.Abilities.Should().NotContain(a => a.Value > sav.MaxAbilityID);
    }

    [Fact]
    public void LegalityAnalysisTreatsPB8RAsLegalWithoutChecks()
    {
        var pk = new PB8R { Species = 1025, Move1 = 920, HeldItem = 2684 };
        var la = new LegalityAnalysis(pk, PersonalTable.Relumi);
        la.Parsed.Should().BeFalse();
        la.Valid.Should().BeTrue();
        new LegalityAnalysis(pk).Valid.Should().BeTrue();
    }

    [Fact]
    public void DummiedMoveWarningsAreDisabledForPB8R()
    {
        const ushort dummied = 185; // dummied in BDSP, valid in Relumi
        MoveInfo.IsDummiedMove(MoveInfo.GetDummiedMovesHashSet(EntityContext.Gen8b), dummied).Should().BeTrue();

        var relumi = new PB8R { Species = 228, Move1 = dummied };
        MoveInfo.IsDummiedMove(relumi, dummied).Should().BeFalse();
        MoveInfo.IsDummiedMove(relumi, 0).Should().BeFalse();
        MoveInfo.IsDummiedMoveAny(relumi).Should().BeFalse();

        var vanilla = new PB8 { Species = 228, Move1 = dummied };
        MoveInfo.IsDummiedMove(vanilla, dummied).Should().BeTrue();
        MoveInfo.IsDummiedMove(vanilla, 0).Should().BeTrue();
        MoveInfo.IsDummiedMoveAny(vanilla).Should().BeTrue();
    }

    [Fact]
    public void VanillaPB8BehaviorIsUnchanged()
    {
        var sav = new SAV8BS();
        var pk = new PB8 { Species = 150, Form = 3 };
        pk.Context.Should().Be(EntityContext.Gen8b);
        pk.Clone().Should().BeOfType<PB8>();
        pk.Clone().Should().NotBeOfType<PB8R>();
        pk.PersonalInfo.Should().BeSameAs(PersonalTable.BDSP.GetFormEntry(150, 3));
        pk.MaxSpeciesID.Should().Be(sav.MaxSpeciesID);
        pk.MaxMoveID.Should().Be(sav.MaxMoveID);
        pk.MaxAbilityID.Should().Be(sav.MaxAbilityID);
        pk.MaxItemID.Should().Be(sav.MaxItemID);
        pk.MaxBallID.Should().Be(sav.MaxBallID);
        pk.GetBasePP(920).Should().Be(0);
        pk.GetBasePP(1).Should().Be(MoveInfo.GetPP(EntityContext.Gen8b, 1));

        new PB8R().Clone().Should().BeOfType<PB8R>();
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
