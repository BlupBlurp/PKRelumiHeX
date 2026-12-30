using System;

namespace PKHeX.Core;

/// <summary>
/// Event and zone unlock helpers for Relumi saves, mirroring <see cref="EventUnlocker8b"/> on JSON-backed blocks.
/// </summary>
public sealed class EventUnlockerRelumi(SAVRelumi sav)
{
    private SAVRelumi SAV { get; } = sav;

    public bool UnlockReadySpiritomb => SAV.Underground.TalkedNPC < 32;
    public bool UnlockReadyBoxLegend => SAV.EventWork.GetFlag(308) && SAV.EventWork.GetWork(84) != 5;

    public bool UnlockReadyShaymin => SAV.EventWork.GetFlag(545) || !(SAV.EventWork.GetWork(276) == 1 && SAV.Zukan.HasNationalDex && SAV.Inventory.GetItemQuantity(452) == 1 && SAV.EventWork.GetSystemFlag(5));
    public bool UnlockReadyDarkrai => SAV.EventWork.GetFlag(301) || !(SAV.EventWork.GetWork(275) == 1 && SAV.Zukan.HasNationalDex && SAV.Inventory.GetItemQuantity(454) == 1);
    public bool UnlockReadyArceus => SAV.EventWork.GetFlag(531) || !(SAV.EventWork.GetWork(188) == 0 && SAV.Zukan.HasNationalDex && SAV.Inventory.GetItemQuantity(455) == 1 && SAV.EventWork.GetSystemFlag(5));

    // 0 = inactive, 1 = roaming, 2 = KOed, 3 = captured
    public bool UnlockReadyRoamerMesprit => SAV.Misc.Encounter.Roamer1Encount != 1;
    public bool UnlockReadyRoamerCresselia => SAV.Misc.Encounter.Roamer2Encount != 1;
    public bool ResetReadyRoamerMesprit => SAV.Misc.Encounter.Roamer1Encount != 0;
    public bool ResetReadyRoamerCresselia => SAV.Misc.Encounter.Roamer2Encount != 0;

    public void UnlockBoxLegend()
    {
        SAV.EventWork.SetFlag(308, false); // captured
        SAV.EventWork.SetFlag(393, false); // clear vanish
        SAV.EventWork.SetFlag(1623, false); // can retry
        SAV.EventWork.SetWork(84, 5); // can retry
    }

    public void UnlockSpiritomb()
    {
        // Greet 32 underground NPCs to spawn Spiritomb.
        for (int i = 0; i < 32; i++)
            SAV.Underground.SetNPCSeen(i, (byte)(i + 1));
        SAV.State.Edited = true;
    }

    public void UnlockShaymin()
    {
        SAV.Zukan.HasNationalDex = true;
        SAV.EventWork.SetSystemFlag(5, true);
        SAV.EventWork.SetWork(276, 1);
        SAV.Inventory.SetItemQuantity(452, 1); // Oak's Letter
        SAV.EventWork.SetFlag(545, false);
    }

    public void UnlockDarkrai()
    {
        SAV.Zukan.HasNationalDex = true;
        SAV.EventWork.SetWork(275, 1);
        SAV.Inventory.SetItemQuantity(454, 1); // Member Card
        SAV.EventWork.SetFlag(301, false);
    }

    public void UnlockArceus()
    {
        SAV.Zukan.HasNationalDex = true;
        SAV.Inventory.SetItemQuantity(455, 1); // Azure Flute
        SAV.EventWork.SetSystemFlag(5, true);
        SAV.EventWork.SetFlag(1508, true); // wildcard
        SAV.EventWork.SetFlag(244, false); // captured
        SAV.EventWork.SetFlag(531, false); // clear vanish
        SAV.EventWork.SetWork(188, 0); // staircase
    }

    public void UnlockZones()
    {
        const int ZONE_START = 134; // FLAG_ARRIVE_C01
        const int ZONE_END = 757; // FLAG_ARRIVE_UGSECRETBASE04

        for (int i = ZONE_START; i <= ZONE_END; i++)
            SAV.EventWork.SetSystemFlag(i, true);

        // Uncover hidden zones.
        SAV.EventWork.SetWork(278, 1); // Fullmoon Island
        SAV.EventWork.SetWork(279, 1); // Newmoon Island
        SAV.EventWork.SetWork(280, 1); // Spring Path / Sendoff Spring
        SAV.EventWork.SetWork(281, 1); // Seabreak Path / Flower Paradise
        SAV.EventWork.SetWork(291, 1); // Pokemon League
        SAV.EventWork.SetWork(292, 1); // Ramanas Park
    }

    public void RespawnRoamer()
    {
        RespawnMesprit();
        RespawnCresselia();
    }

    public void RespawnMesprit()
    {
        SAV.EventWork.SetFlag(249, false); // clear met
        SAV.EventWork.SetFlag(420, false); // clear vanish
        SAV.Misc.Encounter.Roamer1Encount = 0;
    }

    public void RespawnCresselia()
    {
        SAV.EventWork.SetFlag(245, false); // clear met
        SAV.EventWork.SetFlag(532, false); // clear vanish
        SAV.Misc.Encounter.Roamer2Encount = 0;
    }

    public void UnlockFashion()
    {
        const int FASHION_START = 1246;
        const int FASHION_END = 1257;
        for (int i = FASHION_START; i <= FASHION_END; i++)
            SAV.EventWork.SetFlag(i, true);
    }
}
