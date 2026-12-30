using System;
using System.Buffers.Binary;

namespace PKHeX.Core;

/// <summary>
/// Level-up learnsets for Relumi saves, generated from the ReLumi WazaOboeTable asset.
/// </summary>
public static class RelumiLearnset
{
    private static readonly Learnset[] Learnsets = Load();

    /// <summary>
    /// Gets the level-up learnset for a species/form pair.
    /// </summary>
    public static Learnset GetLearnset(ushort species, byte form)
    {
        if (species == 0 || species > PersonalTableRelumi.MaxSpecies)
            return Learnsets[0];
        // Form entries share the Relumi personal table id space.
        var index = PersonalTable.Relumi.GetFormIndex(species, form);
        return (uint)index < (uint)Learnsets.Length ? Learnsets[index] : Learnsets[0];
    }

    private static Learnset[] Load()
    {
        var data = Util.GetBinaryResource("relumi_lvlmove");
        int count = BinaryPrimitives.ReadUInt16LittleEndian(data);
        var result = new Learnset[count];
        int offset = sizeof(ushort);
        for (int i = 0; i < count; i++)
        {
            int pairs = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset));
            offset += sizeof(ushort);
            var moves = new ushort[pairs];
            for (int m = 0; m < pairs; m++)
            {
                moves[m] = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset));
                offset += sizeof(ushort);
            }
            var levels = data.AsSpan(offset, pairs).ToArray();
            offset += pairs;
            result[i] = new Learnset(moves, levels);
        }
        return result;
    }
}
