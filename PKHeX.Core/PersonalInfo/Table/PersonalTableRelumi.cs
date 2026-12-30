using System;

namespace PKHeX.Core;

/// <summary>
/// Personal Table storing <see cref="PersonalInfo8BDSP"/> used in Relumi saves (BDSP-based hack with Gen 9 species).
/// </summary>
public sealed class PersonalTableRelumi : IPersonalTable, IPersonalTable<PersonalInfo8BDSP>
{
    private readonly PersonalInfo8BDSP[] Table;
    private const int SIZE = PersonalInfo8BDSP.SIZE;

    /// <summary>Highest species ID present in the Relumi personal table.</summary>
    public const ushort MaxSpecies = 1025;

    public ushort MaxSpeciesID => MaxSpecies;
    public int Count => Table.Length;

    public PersonalTableRelumi(Memory<byte> data)
    {
        Table = new PersonalInfo8BDSP[data.Length / SIZE];
        var count = data.Length / SIZE;
        for (int i = 0, ofs = 0; i < count; i++, ofs += SIZE)
        {
            var slice = data.Slice(ofs, SIZE);
            Table[i] = new PersonalInfo8BDSP(slice);
        }
    }

    public PersonalInfo8BDSP this[int index] => Table[(uint)index < Table.Length ? index : 0];
    public PersonalInfo8BDSP this[ushort species, byte form] => Table[GetFormIndex(species, form)];
    public PersonalInfo8BDSP GetFormEntry(ushort species, byte form) => Table[GetFormIndex(species, form)];

    public int GetFormIndex(ushort species, byte form)
    {
        if (species <= MaxSpecies)
            return Table[species].FormIndex(species, form);
        return 0;
    }

    public bool IsSpeciesInGame(ushort species)
    {
        if (species > MaxSpecies)
            return false;

        var form0 = Table[species];
        if (form0.IsPresentInGame)
            return true;

        var fc = form0.FormCount;
        for (byte i = 1; i < fc; i++)
        {
            var entry = GetFormEntry(species, i);
            if (entry.IsPresentInGame)
                return true;
        }
        return false;
    }

    public bool IsPresentInGame(ushort species, byte form)
    {
        if (species > MaxSpecies)
            return false;

        var form0 = Table[species];
        if (form == 0)
            return form0.IsPresentInGame;
        if (!form0.HasForm(form))
            return false;

        var entry = GetFormEntry(species, form);
        return entry.IsPresentInGame;
    }

    PersonalInfo IPersonalTable.this[int index] => this[index];
    PersonalInfo IPersonalTable.this[ushort species, byte form] => this[species, form];
    PersonalInfo IPersonalTable.GetFormEntry(ushort species, byte form) => GetFormEntry(species, form);
}
