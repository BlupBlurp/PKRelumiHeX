using System.Collections.Generic;
using static PKHeX.Core.InventoryType;

namespace PKHeX.Core;

/// <summary>
/// Player bag for Relumi saves, backed by the <c>saveItem</c> JSON array.
/// </summary>
public sealed class PlayerBagRelumi : PlayerBag
{
    public override IReadOnlyList<InventoryPouchRelumi> Pouches { get; }
    public override ItemStorageRelumi Info => ItemStorageRelumi.Instance;

    public PlayerBagRelumi(SAVRelumi sav) => Pouches = GetPouches(sav);

    private static InventoryPouchRelumi[] GetPouches(SAVRelumi sav) =>
    [
        MakePouch(sav, Items),
        MakePouch(sav, KeyItems),
        MakePouch(sav, TMHMs),
        MakePouch(sav, Medicine),
        MakePouch(sav, Berries),
        MakePouch(sav, Balls),
        MakePouch(sav, BattleItems),
        MakePouch(sav, Treasure),
    ];

    private static InventoryPouchRelumi MakePouch(SAVRelumi sav, InventoryType type)
    {
        var info = ItemStorageRelumi.Instance;
        return new InventoryPouchRelumi(sav, type, info, info.GetMax(type));
    }

    public override void CopyTo(SaveFile sav) => CopyTo((SAVRelumi)sav);

    public void CopyTo(SAVRelumi sav)
    {
        foreach (var pouch in Pouches)
            pouch.Save();
    }
}
