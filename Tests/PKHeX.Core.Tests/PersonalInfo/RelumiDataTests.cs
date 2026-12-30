using System.Linq;
using FluentAssertions;
using Xunit;

namespace PKHeX.Core.Tests.PersonalInfo;

public class RelumiDataTests
{
    [Fact]
    public void PersonalTableHasExpectedCounts()
    {
        var table = PersonalTable.Relumi;
        table.Count.Should().Be(1489);
        table.MaxSpeciesID.Should().Be(1025);
        table.IsSpeciesInGame(1).Should().BeTrue();
        table.IsSpeciesInGame(1025).Should().BeTrue();
        table.IsSpeciesInGame(1026).Should().BeFalse();
        table.GetFormEntry(150, 3).Should().NotBeNull();
    }

    [Fact]
    public void MewtwoForm3MapsToEntry1114()
    {
        var table = PersonalTable.Relumi;
        table.GetFormIndex(150, 3).Should().Be(1114);
        table.GetFormIndex(150, 6).Should().Be(1117);
        table.GetFormIndex(150, 7).Should().Be(150);

        var baseEntry = table[150];
        baseEntry.FormStatsIndex.Should().Be(1112);
        baseEntry.FormCount.Should().Be(7);

        var entry = table.GetFormEntry(150, 3);
        entry.Species.Should().Be(150);
        entry.HP.Should().Be(106);
        entry.ATK.Should().Be(110);
        entry.DEF.Should().Be(90);
        entry.SPE.Should().Be(130);
        entry.SPA.Should().Be(154);
        entry.SPD.Should().Be(90);
        entry.Type1.Should().Be(13);
        entry.Type2.Should().Be(13);
        entry.Ability1.Should().Be(46);
        entry.Ability2.Should().Be(46);
        entry.AbilityH.Should().Be(127);
        entry.BaseEXP.Should().Be(340);
        entry.CatchRate.Should().Be(40);
        entry.EvoStage.Should().Be(3);
        entry.Gender.Should().Be(255);
        entry.HatchCycles.Should().Be(1);
        entry.BaseFriendship.Should().Be(50);
        entry.EXPGrowth.Should().Be(5);
        entry.EggGroup1.Should().Be(15);
        entry.EggGroup2.Should().Be(15);
        entry.Height.Should().Be(200);
        entry.Weight.Should().Be(1220);
        entry.Color.Should().Be(6);
        entry.EV_SPA.Should().Be(3);
        entry.PokeDexIndex.Should().Be(0);
        entry.HatchSpecies.Should().Be(150);
        entry.HatchFormIndex.Should().Be(0);
        entry.IsPresentInGame.Should().BeTrue();
    }

    [Fact]
    public void Gen9SpeciesHavePersonalData()
    {
        var table = PersonalTable.Relumi;
        var sprigatito = table[906];
        sprigatito.HP.Should().Be(40);
        sprigatito.ATK.Should().Be(61);
        sprigatito.DEF.Should().Be(54);
        sprigatito.SPE.Should().Be(65);
        sprigatito.SPA.Should().Be(45);
        sprigatito.SPD.Should().Be(45);
        sprigatito.Type1.Should().Be(11);
        sprigatito.Ability1.Should().Be(65);
        sprigatito.AbilityH.Should().Be(168);
        sprigatito.BaseEXP.Should().Be(62);

        var gholdengo = table[1000];
        gholdengo.HP.Should().Be(87);
        gholdengo.Ability1.Should().Be(283);

        var pecharunt = table[1025];
        pecharunt.HP.Should().Be(88);
        pecharunt.DEF.Should().Be(160);
        pecharunt.Ability1.Should().Be(310);
        pecharunt.EV_DEF.Should().Be(3);
    }

    [Fact]
    public void FormNamesCoverEverySpeciesAndForm()
    {
        var table = PersonalTable.Relumi;
        for (ushort species = 1; species <= table.MaxSpeciesID; species++)
        {
            var count = table[species].FormCount;
            var names = RelumiStrings.GetFormNames(species);
            names.Should().HaveCount(count);
            names.Should().OnlyContain(n => !string.IsNullOrEmpty(n));
            RelumiStrings.GetFormName(species, 0).Should().Be(names[0]);
        }

        RelumiStrings.GetFormNames(150).Should().Equal(
            "Mewtwo", "Mega X Mewtwo", "Mega Y Mewtwo", "γ Armor Mewtwo",
            "χ Armor Mewtwo", "Shadow Mewtwo", "Shadow Mega Mewtwo");
        RelumiStrings.GetFormName(25, 8).Should().Be("Partner Pikachu");
        RelumiStrings.GetFormName(25, 10).Should().Be("Clone Pikachu");
        RelumiStrings.GetFormName(6, 4).Should().Be("Clone Charizard");
        RelumiStrings.GetFormName(94, 3).Should().Be("Stitched Gengar");
        RelumiStrings.GetFormName(95, 1).Should().Be("Crystal Onix");
        RelumiStrings.GetFormName(133, 3).Should().Be("Bandana Partner Eevee");
        RelumiStrings.GetFormName(150, 7).Should().BeEmpty();
        RelumiStrings.FormNames.ToArray().Count(n => n.Length > 0).Should().Be(1488);
    }

    [Fact]
    public void MovePPTableHasAllRelumiMoves()
    {
        RelumiStrings.MovePPTable.Length.Should().Be(921);
        RelumiStrings.GetMovePP(0).Should().Be(0);
        RelumiStrings.GetMovePP(1).Should().Be(35);
        RelumiStrings.GetMovePP(920).Should().BeGreaterThan(0);
        RelumiStrings.GetMovePP(921).Should().Be(0);
    }

    [Fact]
    public void ItemDataMatchesRelumiTable()
    {
        RelumiStrings.ItemNames.Length.Should().Be(2685);
        RelumiStrings.ItemPockets.Length.Should().Be(2685);
        RelumiStrings.GetItemName(2684).Should().Be("Canari Bread");
        RelumiStrings.GetItemName(328).Should().Be("TM001 Focus Punch");
        RelumiStrings.GetItemName(420).Should().Be("TM093 Cut");
        RelumiStrings.GetItemName(1640).Should().Be("Recipe: Poké Ball");
        RelumiStrings.GetItemPocket(1).Should().Be(1);
        RelumiStrings.GetItemPocket(76).Should().Be(4);
        RelumiStrings.GetItemPocket(2684).Should().Be(8);

        RelumiStrings.HeldItems.Length.Should().Be(370);
        var held = RelumiStrings.HeldItems.ToArray();
        held.Should().Contain((ushort)214);
        held.Should().Contain((ushort)236);
        held.Should().NotContain((ushort)1);
    }

    [Fact]
    public void BallAndAbilityNamesComeFromRelumiData()
    {
        RelumiStrings.BallNames.Length.Should().Be(39);
        RelumiStrings.BallNames.ToArray().Should().NotContain(string.Empty);
        RelumiStrings.GetBallName(1).Should().Be("Master Ball");
        RelumiStrings.GetBallName(27).Should().Be("Vintage Poké Ball");
        RelumiStrings.GetBallName(37).Should().Be("Vintage GS Ball");
        RelumiStrings.GetBallName(38).Should().Be("Clone Ball");

        RelumiStrings.GetAbilityName(65, "Overgrow").Should().Be("Overgrow");
        RelumiStrings.GetAbilityName(0, "—").Should().Be("???");
        RelumiStrings.GetAbilityName(266, "As One").Should().Be("As One with Glastrier");
        RelumiStrings.GetAbilityName(267, "As One").Should().Be("As One with Spectrier");
        RelumiStrings.GetAbilityName(301, "Embody Aspect").Should().Be("Embody Teal Aspect");
        RelumiStrings.GetAbilityName(304, "Embody Aspect").Should().Be("Embody Cornerstone Aspect");
        RelumiStrings.GetAbilityName(314, "fallback").Should().Be("???");
        RelumiStrings.GetAbilityName(317, "fallback").Should().Be("???");
    }
}
