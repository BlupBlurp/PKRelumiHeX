using System.Collections.Generic;

namespace PKHeX.Core;

/// <summary>
/// Shared seal sticker storage access for BDSP and Relumi saves.
/// </summary>
public interface ISealList8b
{
    IReadOnlyList<SealSticker8b> ReadItems();
    void WriteItems(IReadOnlyList<SealSticker8b> items);
}
