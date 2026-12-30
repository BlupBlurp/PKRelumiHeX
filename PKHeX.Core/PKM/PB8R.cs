using System;

namespace PKHeX.Core;

/// <summary>
/// Generation 8 <see cref="PKM"/> format for Relumi saves (BDSP-based hack with Gen 9 species and forms).
/// </summary>
public sealed class PB8R : PB8
{
    public PB8R() { }
    public PB8R(Memory<byte> data) : base(data) { }

    public override PersonalInfo8BDSP PersonalInfo => PersonalTable.Relumi.GetFormEntry(Species, Form);
    public override PB8R Clone() => new(Data.ToArray());

    // Relumi's move table has 921 entries; the vanilla Gen8b PP table only covers 827.
    public override int GetBasePP(ushort move) => RelumiStrings.GetMovePP(move);

    public override ushort MaxMoveID => RelumiStrings.MaxMoveID;
    public override ushort MaxSpeciesID => PersonalTableRelumi.MaxSpecies;
    public override int MaxAbilityID => RelumiStrings.MaxAbilityID;
    public override int MaxItemID => RelumiStrings.MaxItemID;
    public override int MaxBallID => RelumiStrings.MaxBallID;
}
