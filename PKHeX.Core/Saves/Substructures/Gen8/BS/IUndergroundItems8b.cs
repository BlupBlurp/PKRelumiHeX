using System.Collections.Generic;

namespace PKHeX.Core;

/// <summary>
/// Shared underground item storage access for BDSP and Relumi saves.
/// </summary>
public interface IUndergroundItems8b
{
    IReadOnlyList<UndergroundItem8b> ReadItems();
    void WriteItems(IReadOnlyList<UndergroundItem8b> items);
}
