namespace PKHeX.Core;

/// <summary>
/// Shared editing surface for BDSP-format Pokédex blocks (vanilla binary and Relumi JSON).
/// </summary>
public interface IZukan8bBlock
{
    ZukanState8b GetState(ushort species);
    void SetState(ushort species, ZukanState8b state);
    void GetGenderFlags(ushort species, out bool m, out bool f, out bool ms, out bool fs);
    void SetGenderFlags(ushort species, bool m, bool f, bool ms, bool fs);
    bool GetLanguageFlag(ushort species, int language);
    void SetLanguageFlag(ushort species, int language, bool value);
    bool HasNationalDex { get; set; }
    bool GetHasFormFlag(ushort species, byte form, bool shiny);
    void SetHasFormFlag(ushort species, byte form, bool shiny, bool value);
    string[] GetFormNames(ushort species);
    void SetAllSeen(bool value = true, bool shinyToo = false);
    void CaughtAll(bool shinyToo = false);
    void CaughtNone();
    void CompleteDex(bool shinyToo = false);
}
