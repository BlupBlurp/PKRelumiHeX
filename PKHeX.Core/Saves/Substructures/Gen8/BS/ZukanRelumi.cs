using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// Pokédex block for Relumi JSON saves, backed by <c>playerWork._saveData.zukanData</c> and <c>lumi.dexForms</c>.
/// </summary>
public sealed class ZukanRelumi(SAVRelumi sav) : IZukan8bBlock
{
    private const ushort MaxSpecies = PersonalTableRelumi.MaxSpecies;
    private const int LANGUAGE_NONE = 0;
    private const int LANGUAGE_ALL = 0x1FF;

    private SAVRelumi SAV { get; } = sav;

    /// <summary>Count of unique species seen.</summary>
    public int SeenCount
    {
        get
        {
            int count = 0;
            for (ushort species = 1; species <= MaxSpecies; species++)
            {
                if (GetSeen(species))
                    count++;
            }
            return count;
        }
    }

    /// <summary>Count of unique species caught.</summary>
    public int CaughtCount
    {
        get
        {
            int count = 0;
            for (ushort species = 1; species <= MaxSpecies; species++)
            {
                if (GetCaught(species))
                    count++;
            }
            return count;
        }
    }

    private JsonObject? ZukanData => SAV.SaveData["zukanData"] as JsonObject;

    private static void ValidateSpecies(ushort species)
    {
        if (species is 0 or > MaxSpecies)
            throw new ArgumentOutOfRangeException(nameof(species));
    }

    private JsonNode? GetSpeciesNode(string key, ushort species)
    {
        ValidateSpecies(species);
        if (ZukanData is not { } zukan || zukan[key] is not JsonArray array)
            return null;
        int index = species - 1;
        return index < array.Count ? array[index] : null;
    }

    private JsonObject EnsureZukanData()
    {
        if (SAV.SaveData["zukanData"] is JsonObject zukan)
            return zukan;
        zukan = new JsonObject();
        SAV.SaveData["zukanData"] = zukan;
        return zukan;
    }

    private static JsonArray CreateArray(int count, bool boolean)
    {
        var array = new JsonArray();
        for (int i = 0; i < count; i++)
            array.Add(boolean ? JsonValue.Create(false) : JsonValue.Create(0));
        return array;
    }

    private static void GrowArray(JsonArray array, int index, bool boolean)
    {
        while (array.Count <= index)
            array.Add(boolean ? JsonValue.Create(false) : JsonValue.Create(0));
    }

    private static bool ReadFlag(JsonNode? node)
    {
        if (node is not JsonValue value)
            return false;
        if (value.TryGetValue<JsonElement>(out var element))
        {
            if (element.ValueKind is JsonValueKind.True)
                return true;
            if (element.ValueKind is JsonValueKind.False)
                return false;
            return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var integer) && integer != 0;
        }
        if (value.TryGetValue<bool>(out var b))
            return b;
        if (value.TryGetValue<byte>(out var by))
            return by != 0;
        return value.TryGetValue<int>(out var direct) && direct != 0;
    }

    private static bool IsNumber(JsonValue value)
    {
        if (value.TryGetValue<JsonElement>(out var element))
            return element.ValueKind == JsonValueKind.Number;
        return value.TryGetValue<int>(out _) || value.TryGetValue<byte>(out _);
    }

    // Write a species-indexed int without touching an equal existing value or inventing a missing block for defaults.
    private bool SetSpeciesInt(string key, ushort species, int value)
    {
        ValidateSpecies(species);
        int index = species - 1;
        var zukan = ZukanData;
        if (zukan?[key] is not JsonArray array)
        {
            if (value == 0)
                return false;
            zukan ??= EnsureZukanData();
            array = CreateArray(MaxSpecies, false);
            zukan[key] = array;
        }

        if (index >= array.Count)
        {
            if (value == 0)
                return false;
            GrowArray(array, index, false);
        }

        var current = array[index];
        if (current is JsonValue existing && IsNumber(existing) && SAVRelumi.ReadInt(existing, int.MinValue) == value)
            return false;
        array[index] = JsonValue.Create(value);
        return true;
    }

    // Write a species-indexed bool while preserving existing JSON node types when the value is unchanged.
    private bool SetSpeciesBool(string key, ushort species, bool value)
    {
        ValidateSpecies(species);
        int index = species - 1;
        var zukan = ZukanData;
        if (zukan?[key] is not JsonArray array)
        {
            if (!value)
                return false;
            zukan ??= EnsureZukanData();
            array = CreateArray(MaxSpecies, true);
            zukan[key] = array;
        }

        if (index >= array.Count)
        {
            if (!value)
                return false;
            GrowArray(array, index, true);
        }

        var current = array[index];
        if (current is not null && ReadFlag(current) == value)
            return false;
        array[index] = JsonValue.Create(value);
        return true;
    }

    private void SetTopLevelBool(string key, bool value)
    {
        var zukan = ZukanData;
        if (zukan is null)
        {
            if (!value)
                return;
            zukan = EnsureZukanData();
        }
        if (zukan[key] is null)
        {
            if (!value)
                return;
        }
        else if (ReadFlag(zukan[key]) == value)
        {
            return;
        }

        zukan[key] = JsonValue.Create(value);
        SAV.State.Edited = true;
    }

    public ZukanState8b GetState(ushort species)
        => (ZukanState8b)SAVRelumi.ReadInt(GetSpeciesNode("get_status", species), 0);

    public void SetState(ushort species, ZukanState8b state)
    {
        if (SetSpeciesInt("get_status", species, (int)state))
            SAV.State.Edited = true;
    }

    public bool GetHeard(ushort species) => GetState(species) >= ZukanState8b.HeardOf;
    public bool GetSeen(ushort species) => GetState(species) >= ZukanState8b.Seen;
    public bool GetCaught(ushort species) => GetState(species) >= ZukanState8b.Caught;

    public void GetGenderFlags(ushort species, out bool m, out bool f, out bool ms, out bool fs)
    {
        m = ReadFlag(GetSpeciesNode("male_flag", species));
        f = ReadFlag(GetSpeciesNode("female_flag", species));
        ms = ReadFlag(GetSpeciesNode("male_color_flag", species));
        fs = ReadFlag(GetSpeciesNode("female_color_flag", species));
    }

    public void SetGenderFlags(ushort species, bool m, bool f, bool ms, bool fs)
    {
        bool changed = false;
        changed |= SetSpeciesBool("male_flag", species, m);
        changed |= SetSpeciesBool("female_flag", species, f);
        changed |= SetSpeciesBool("male_color_flag", species, ms);
        changed |= SetSpeciesBool("female_color_flag", species, fs);
        if (changed)
            SAV.State.Edited = true;
    }

    private bool GetGenderFlagMale(ushort species, bool shiny)
        => ReadFlag(GetSpeciesNode(shiny ? "male_color_flag" : "male_flag", species));

    private bool GetGenderFlagFemale(ushort species, bool shiny)
        => ReadFlag(GetSpeciesNode(shiny ? "female_color_flag" : "female_flag", species));

    // Same language bit layout as Zukan8b: skip unused language 6 and shift Spanish and above down by one.
    private static int GetLanguageBit(int language)
    {
        if (language is 0 or (int)LanguageID.UNUSED_6 or > (int)LanguageID.ChineseT)
            return -1;
        if (language >= (int)LanguageID.Spanish)
            return language - 2;
        return language - 1;
    }

    public bool GetLanguageFlag(ushort species, int language)
    {
        ValidateSpecies(species);
        int bit = GetLanguageBit(language);
        if (bit == -1)
            return false;
        int current = SAVRelumi.ReadInt(GetSpeciesNode("TextVersionUp", species), 0);
        return (current & (1 << bit)) != 0;
    }

    public void SetLanguageFlag(ushort species, int language, bool value)
    {
        ValidateSpecies(species);
        int bit = GetLanguageBit(language);
        if (bit == -1)
            return;
        int current = SAVRelumi.ReadInt(GetSpeciesNode("TextVersionUp", species), 0);
        int mask = 1 << bit;
        int updated = value ? current | mask : current & ~mask;
        if (updated == current)
            return;
        if (SetSpeciesInt("TextVersionUp", species, updated))
            SAV.State.Edited = true;
    }

    public void SetLanguageFlags(ushort species, int value)
    {
        if (SetSpeciesInt("TextVersionUp", species, value))
            SAV.State.Edited = true;
    }

    public bool HasRegionalDex
    {
        get => ReadFlag(ZukanData?["zukan_get"]);
        set => SetTopLevelBool("zukan_get", value);
    }

    public bool HasNationalDex
    {
        get => ReadFlag(ZukanData?["zenkoku_flag"]);
        set => SetTopLevelBool("zenkoku_flag", value);
    }

    public int GetFormCount(ushort species)
        => species is 0 or > MaxSpecies ? 0 : PersonalTable.Relumi[species].FormCount;

    public string[] GetFormNames(ushort species)
        => species is 0 or > MaxSpecies ? [] : RelumiStrings.GetFormNames(species);

    public bool GetHasFormFlag(ushort species, byte form, bool shiny)
    {
        if (species is 0 or > MaxSpecies || form >= PersonalTable.Relumi[species].FormCount)
            return false;
        if (SAV.Lumi["dexForms"] is not JsonArray dexForms)
            return false;
        int index = species - 1;
        if (index >= dexForms.Count || dexForms[index] is not JsonObject entry)
            return false;
        if (entry[shiny ? "shinyFlags" : "regularFlags"] is not JsonArray flags || form >= flags.Count)
            return false;
        return ReadFlag(flags[form]);
    }

    private static JsonObject CreateEmptyDexForm() => new()
    {
        ["regularFlags"] = new JsonArray(),
        ["shinyFlags"] = new JsonArray(),
    };

    public void SetHasFormFlag(ushort species, byte form, bool shiny, bool value)
    {
        if (species is 0 or > MaxSpecies || form >= PersonalTable.Relumi[species].FormCount)
            return;
        if (GetHasFormFlag(species, form, shiny) == value)
            return;

        var lumi = SAV.Lumi;
        if (lumi["dexForms"] is not JsonArray dexForms)
        {
            if (!value)
                return;
            dexForms = new JsonArray();
            for (int i = 0; i < MaxSpecies; i++)
                dexForms.Add(CreateEmptyDexForm());
            lumi["dexForms"] = dexForms;
        }

        int index = species - 1;
        while (dexForms.Count <= index)
            dexForms.Add(CreateEmptyDexForm());
        if (dexForms[index] is not JsonObject entry)
        {
            entry = CreateEmptyDexForm();
            dexForms[index] = entry;
        }

        var key = shiny ? "shinyFlags" : "regularFlags";
        if (entry[key] is not JsonArray flags)
        {
            flags = new JsonArray();
            entry[key] = flags;
        }

        // Grow only for a real set; clearing an unset form must not append zero bytes.
        if (form >= flags.Count)
        {
            if (!value)
                return;
            while (flags.Count <= form)
                flags.Add(JsonValue.Create(0));
        }
        if (ReadFlag(flags[form]) == value)
            return;
        flags[form] = JsonValue.Create(value ? 1 : 0);
        SAV.State.Edited = true;
    }

    // Relumi keeps the vanilla per-form zukanData turn/color arrays; form flags themselves live in lumi.dexForms.
    private static (string Turn, string Color, int Count)? GetTurnArrays(ushort species) => species switch
    {
        (int)Species.Unown => ("UnknownTurn", "UnknownColor", 28),
        (int)Species.Castform => ("PowarunTurn", "PowarunColor", 4),
        (int)Species.Deoxys => ("DeokisisuTurn", "DeokisisuColor", 4),
        (int)Species.Burmy => ("MinomuttiTurn", "MinomuttiColor", 3),
        (int)Species.Wormadam => ("MinomadamTurn", "MinomadamColor", 3),
        (int)Species.Mothim => ("GaameiruTurn", "GaameiruColor", 3),
        (int)Species.Cherrim => ("TherimuTurn", "TherimuColor", 2),
        (int)Species.Shellos => ("KaranakusiTurn", "KaranakusiColor", 2),
        (int)Species.Gastrodon => ("ToritodonTurn", "ToritodonColor", 2),
        (int)Species.Rotom => ("RotomTurn", "RotomColor", 6),
        (int)Species.Giratina => ("GirathinaTurn", "GirathinaColor", 2),
        (int)Species.Shaymin => ("SheimiTurn", "SheimiColor", 2),
        (int)Species.Arceus => ("AruseusuTurn", "AruseusuColor", 18),
        _ => null,
    };

    public bool GetFormTurnFlag(ushort species, byte form, bool shiny)
    {
        if (GetTurnArrays(species) is not { } info || form >= info.Count)
            return false;
        if (ZukanData is not { } zukan || zukan[shiny ? info.Color : info.Turn] is not JsonArray array || form >= array.Count)
            return false;
        return ReadFlag(array[form]);
    }

    public void SetFormTurnFlag(ushort species, byte form, bool shiny, bool value)
    {
        if (GetTurnArrays(species) is not { } info || form >= info.Count)
            return;
        var key = shiny ? info.Color : info.Turn;
        var zukan = ZukanData;
        if (zukan?[key] is not JsonArray array)
        {
            if (!value)
                return;
            zukan ??= EnsureZukanData();
            array = CreateArray(info.Count, true);
            zukan[key] = array;
        }
        if (form >= array.Count)
        {
            if (!value)
                return;
            GrowArray(array, form, true);
        }
        if (ReadFlag(array[form]) == value)
            return;
        array[form] = JsonValue.Create(value);
        SAV.State.Edited = true;
    }

    public void SetDex(PKM pk)
    {
        ushort species = pk.Species;
        if (species is 0 or > MaxSpecies)
            return;
        if (pk.IsEgg)
            return;

        bool shiny = pk.IsShiny;
        SetState(species, ZukanState8b.Caught);
        SetGenderFlag(species, pk.Gender, shiny);
        SetLanguageFlag(species, pk.Language, true);
        SetHasFormFlag(species, pk.Form, shiny, true);
    }

    private void SetGenderFlag(ushort species, byte gender, bool shiny)
    {
        bool changed = false;
        switch (gender)
        {
            case 0:
                changed |= SetSpeciesBool(shiny ? "male_color_flag" : "male_flag", species, true);
                break;
            case 1:
                changed |= SetSpeciesBool(shiny ? "female_color_flag" : "female_flag", species, true);
                break;
            case 2: // Genderless sets both gender flags, matching the game hook.
                changed |= SetSpeciesBool(shiny ? "male_color_flag" : "male_flag", species, true);
                changed |= SetSpeciesBool(shiny ? "female_color_flag" : "female_flag", species, true);
                break;
        }
        if (changed)
            SAV.State.Edited = true;
    }

    public void SeenNone()
    {
        for (ushort species = 1; species <= MaxSpecies; species++)
            ClearDexEntryAll(species);
    }

    public void CaughtNone()
    {
        for (ushort species = 1; species <= MaxSpecies; species++)
        {
            if (GetCaught(species))
                SetState(species, ZukanState8b.Seen);
            SetLanguageFlags(species, 0);
        }
    }

    public void SeenAll(bool shinyToo = false)
    {
        var pt = PersonalTable.Relumi;
        for (ushort species = 1; species <= MaxSpecies; species++)
        {
            if (!GetSeen(species))
                SetState(species, ZukanState8b.Seen);
            var pi = pt[species];
            var m = !pi.OnlyFemale;
            var f = !pi.OnlyMale;
            var ms = m && (shinyToo || GetGenderFlagMale(species, true));
            var fs = f && (shinyToo || GetGenderFlagFemale(species, true));
            SetGenderFlags(species, m, f, ms, fs);
        }
    }

    public void CompleteDex(bool shinyToo = false)
    {
        // Relumi expects Complete Dex to mark both regular and shiny forms, so always include the shiny dex flags.
        for (ushort species = 1; species <= MaxSpecies; species++)
            SetDexEntryAll(species, true);
    }

    public void CaughtAll(bool shinyToo = false)
    {
        var pt = PersonalTable.Relumi;
        for (ushort species = 1; species <= MaxSpecies; species++)
        {
            SetState(species, ZukanState8b.Caught);
            var pi = pt[species];
            var m = !pi.OnlyFemale;
            var f = !pi.OnlyMale;
            SetGenderFlags(species, m, f, m && shinyToo, f && shinyToo);
            SetLanguageFlag(species, SAV.Language, true);
        }
    }

    public void SetAllSeen(bool value = true, bool shinyToo = false)
    {
        var pt = PersonalTable.Relumi;
        for (ushort species = 1; species <= MaxSpecies; species++)
        {
            if (value)
            {
                if (!GetSeen(species))
                    SetState(species, ZukanState8b.Seen);
                var pi = pt[species];
                var m = !pi.OnlyFemale;
                var f = !pi.OnlyMale;
                var ms = m && (shinyToo || GetGenderFlagMale(species, true));
                var fs = f && (shinyToo || GetGenderFlagFemale(species, true));
                SetGenderFlags(species, m, f, ms, fs);
            }
            else
            {
                ClearDexEntryAll(species);
            }
        }
    }

    public void SetDexEntryAll(ushort species, bool shinyToo = false)
    {
        ValidateSpecies(species);
        SetState(species, ZukanState8b.Caught);

        var pi = PersonalTable.Relumi[species];
        var m = !pi.OnlyFemale;
        var f = !pi.OnlyMale;
        var ms = m && (shinyToo || GetGenderFlagMale(species, true));
        var fs = f && (shinyToo || GetGenderFlagFemale(species, true));
        SetGenderFlags(species, m, f, ms, fs);

        int formCount = GetFormCount(species);
        for (byte form = 0; form < formCount; form++)
        {
            SetHasFormFlag(species, form, false, true);
            if (shinyToo)
                SetHasFormFlag(species, form, true, true);
        }
        SetLanguageFlags(species, LANGUAGE_ALL);
    }

    public void ClearDexEntryAll(ushort species)
    {
        ValidateSpecies(species);
        SetState(species, ZukanState8b.None);
        SetGenderFlags(species, false, false, false, false);

        int formCount = GetFormCount(species);
        for (byte form = 0; form < formCount; form++)
        {
            SetHasFormFlag(species, form, false, false);
            SetHasFormFlag(species, form, true, false);
        }
        SetLanguageFlags(species, LANGUAGE_NONE);
    }
}
