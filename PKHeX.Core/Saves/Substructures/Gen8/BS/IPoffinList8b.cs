using System.Collections.Generic;

namespace PKHeX.Core;

/// <summary>
/// Shared poffin storage access for BDSP and Relumi saves.
/// </summary>
public interface IPoffinList8b
{
    Poffin8b[] GetPoffins();
    void SetPoffins(IReadOnlyCollection<Poffin8b> value);
    int CookingCount { get; set; }
}
