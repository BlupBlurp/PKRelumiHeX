using System;
using System.Collections.Generic;
using System.Linq;

namespace PKHeX.Core;

/// <summary>
/// <see cref="SaveFile"/> sensitive provider for <see cref="ComboItem"/> data sources.
/// </summary>
public sealed class FilteredGameDataSource
{
    public FilteredGameDataSource(SaveFile sav, GameDataSource source, bool HaX = false)
    {
        Source = source;
        Species = GetFilteredSpecies(sav, source.SpeciesDataSource, HaX);
        Moves = sav is SAVRelumi
            ? GetFilteredMovesRelumi(sav, source, HaX)
            : GetFilteredMoves(sav, sav.Context, source, HaX);
        Relearn = sav is SAV7SM sm
            ? GetFilteredMoves(sm.Context, source, HaX, Legal.MaxMoveID_7_USUM) // allow for US/UM relearn move limits on S/M
            : Moves.ToList();
        if (sav.Generation > 1)
        {
            // Relumi uses its own English item names and held-item list.
            List<ComboItem> items = sav is SAVRelumi
                ? (HaX ? Util.GetCBList(RelumiStrings.ItemNames) : Util.GetCBList(RelumiStrings.ItemNames, sav.HeldItems))
                : Source.GetItemDataSource(sav.Version, sav.Context, sav.HeldItems, HaX);
            items.RemoveAll(i => i.Value > sav.MaxItemID);
            Items = items;
        }
        else
        {
            Items = [];
        }

        var gamelist = GameUtil.GetVersionsWithinRange(sav, sav.Context).ToList();
        Games = Source.VersionDataSource.Where(g => gamelist.Contains((GameVersion)g.Value) || g.Value == 0).ToList();

        Languages = Source.LanguageDataSource(sav.Generation, sav.Context);
        Balls = sav is SAVRelumi ? GetRelumiBalls() : Source.BallDataSource.Where(b => b.Value <= sav.MaxBallID).ToList();
        Abilities = sav is SAVRelumi ? GetRelumiAbilities() : Source.AbilityDataSource.Where(a => a.Value <= sav.MaxAbilityID).ToList();

        G4GroundTiles = Source.GroundTileDataSource;
        ConsoleRegions = Source.Regions;
        Natures = Source.NatureDataSource;
    }

    private static List<ComboItem> GetFilteredSpecies<TSave>(TSave sav, IReadOnlyList<ComboItem> source, bool HaX = false) where TSave : IGameValueLimit
    {
        var result = new List<ComboItem>(source);
        if (HaX)
        {
            FilterAbove(result, sav.MaxSpeciesID);
            return result;
        }

        // Some games cannot acquire every Species that exists. Some can only acquire a subset.
        _ = sav switch
        {
            SAV7b gg => FilterUnavailable(result, gg.Personal),
            SAV8LA la => FilterUnavailable(result, la.Personal),
            // BD/SP can be handled by <= MaxSpeciesID as it as no gaps in species availability.
            SAV8SWSH g8 => FilterUnavailable(result, g8.Personal),
            SAV9SV g9 => FilterUnavailable(result, g9.Personal),
            SAV9ZA za => FilterUnavailable(result, za.Personal),
            _ => FilterAbove(result, sav.MaxSpeciesID),
        };
        return result;

        static int FilterAbove(List<ComboItem> species, ushort limit)
            => species.RemoveAll(s => s.Value > limit);

        static int FilterUnavailable<T>(List<ComboItem> source, T table) where T : IPersonalTable
            => source.RemoveAll(s => !table.IsSpeciesInGame((ushort)s.Value));
    }

    private static List<ComboItem> GetFilteredMoves<TSave>(TSave limit, EntityContext context, GameDataSource source, bool HaX = false) where TSave : IGameValueLimit
    {
        return GetFilteredMoves(context, source, HaX, limit.MaxMoveID);
    }

    // Relumi treats all 921 moves as valid, so skip the BDSP dummied-move filter.
    private static List<ComboItem> GetFilteredMovesRelumi(IGameValueLimit limit, GameDataSource source, bool HaX = false)
    {
        var legal = HaX ? source.HaXMoveDataSource : source.LegalMoveDataSource;
        return legal.Where(m => m.Value <= limit.MaxMoveID).ToList();
    }

    // Relumi has its own ball IDs 1..38, so use the Relumi names instead of the PLA ball names.
    private static List<ComboItem> GetRelumiBalls()
    {
        // Keep the common balls at the top, matching the vanilla ball list order.
        var result = new List<ComboItem>(RelumiStrings.MaxBallID);
        result.Add(new ComboItem(RelumiStrings.GetBallName(4), 4)); // Poké
        result.Add(new ComboItem(RelumiStrings.GetBallName(3), 3)); // Great
        result.Add(new ComboItem(RelumiStrings.GetBallName(2), 2)); // Ultra
        var rest = new List<ComboItem>(RelumiStrings.MaxBallID - 3);
        for (int ball = 1; ball <= RelumiStrings.MaxBallID; ball++)
        {
            if (ball is 2 or 3 or 4)
                continue;
            rest.Add(new ComboItem(RelumiStrings.GetBallName(ball), ball));
        }
        rest.Sort(static (a, b) => string.CompareOrdinal(a.Text, b.Text));
        result.AddRange(rest);
        return result;
    }

    // Use Relumi ability names (a few differ from upstream) and stop at the Relumi max ID.
    private List<ComboItem> GetRelumiAbilities()
    {
        var result = new List<ComboItem>();
        foreach (var ability in Source.AbilityDataSource)
        {
            if (ability.Value > RelumiStrings.MaxAbilityID)
                continue;
            var name = RelumiStrings.GetAbilityName(ability.Value, ability.Text);
            result.Add(new ComboItem(name, ability.Value));
        }
        return result;
    }

    // return a new list every time
    private static List<ComboItem> GetFilteredMoves(EntityContext context, GameDataSource source, bool HaX, ushort max)
    {
        if (HaX)
            return source.HaXMoveDataSource.Where(m => m.Value <= max).ToList();

        var legal = source.LegalMoveDataSource;
        if (context is EntityContext.Gen7b)
            return legal.Where(s => MoveInfo7b.IsAllowedMoveGG((ushort)s.Value)).ToList();

        var dummied = MoveInfo.GetDummiedMovesHashSet(context);
        if (dummied.Length == 0 || context is EntityContext.Gen8) // Gen8 indicates dummied via Yellow Triangle
            return legal.Where(m => m.Value <= max).ToList();

        return GetMovesWithoutDummy(legal, max, dummied);
    }

    private static List<ComboItem> GetMovesWithoutDummy(IReadOnlyList<ComboItem> legal, ushort max, ReadOnlySpan<byte> dummied)
    {
        var result = new List<ComboItem>(legal.Count);
        foreach (var item in legal)
        {
            var value = item.Value;
            if (value > max)
                continue;
            if (MoveInfo.IsDummiedMove(dummied, (ushort)value))
                continue;
            result.Add(item);
        }
        return result;
    }

    public readonly GameDataSource Source;

    public readonly IReadOnlyList<ComboItem> Moves;
    public readonly IReadOnlyList<ComboItem> Relearn;
    public readonly IReadOnlyList<ComboItem> Balls;
    public readonly IReadOnlyList<ComboItem> Games;
    public readonly IReadOnlyList<ComboItem> Items;
    public readonly IReadOnlyList<ComboItem> Species;
    public readonly IReadOnlyList<ComboItem> Languages;
    public readonly IReadOnlyList<ComboItem> Abilities;
    public readonly IReadOnlyList<ComboItem> Natures;
    public readonly IReadOnlyList<ComboItem> G4GroundTiles;
    public readonly IReadOnlyList<ComboItem> ConsoleRegions;

    private const char HiddenAbilitySuffix = 'H';
    private const char AbilityIndexSuffix = '1';

    public IReadOnlyList<ComboItem> GetAbilityList(IPersonalAbility pi, bool relumi = false)
    {
        var list = new ComboItem[pi.AbilityCount];
        LoadAbilityList(pi, list, Source.Strings.abilitylist, relumi);
        return list;
    }

    private static void LoadAbilityList(IPersonalAbility pi, Span<ComboItem> list, ReadOnlySpan<string> names, bool relumi = false)
    {
        for (int i = 0; i < list.Length; i++)
        {
            var value = pi.GetAbilityAtIndex(i);
            char suffix = i == 2 ? HiddenAbilitySuffix : (char)(AbilityIndexSuffix + i);
            var name = relumi ? RelumiStrings.GetAbilityName(value, names[value]) : names[value];
            var item = GetAbilityItem(name, suffix, value);
            list[i] = item;
        }
    }

    public static ComboItem GetAbilityItem(ReadOnlySpan<string> names, int value, char suffix)
        => GetAbilityItem(names[value], suffix, value);

    public static ComboItem GetAbilityItem(string name, char suffix, int value)
    {
        var display = $"{name} ({suffix})";
        return new ComboItem(display, value);
    }
}
