using System;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// Generation 8 <see cref="SaveFile"/> object for Relumi JSON saves (BDSP-based hack with custom <c>lumi</c> data).
/// </summary>
public sealed class SAVRelumi : SaveFile, ITrainerStatRecord, IBoxDetailName, IBoxDetailWallpaper, IDaycareStorage, IDaycareEggState, IDaycareRandomState<ulong>, IEventWorkArray<int>
{
    private const int PartySlotCount = 6;
    private const int BoxSlotCountRelumi = 30;
    private const int BoxCountRelumi = 80;
    private const int DaycareSlotCountRelumi = 2;
    private const int PartyAreaSize = PartySlotCount * PokeCrypto.SIZE_8PARTY;
    private const int BoxAreaSize = BoxCountRelumi * BoxSlotCountRelumi * PokeCrypto.SIZE_8PARTY;
    private const int DaycareOffset = PartyAreaSize + BoxAreaSize;
    private const int DaycareAreaSize = DaycareSlotCountRelumi * PokeCrypto.SIZE_8PARTY;
    private const int SlotBufferSize = PartyAreaSize + BoxAreaSize + DaycareAreaSize;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Full JSON document root, kept as the source of truth for all save data.</summary>
    public JsonObject Root { get; private set; }

    /// <summary>Relumi custom data node (<c>lumi</c>).</summary>
    public JsonObject Lumi => (JsonObject)Root["lumi"]!;

    /// <summary>Main BDSP save data node (<c>playerWork._saveData</c>).</summary>
    public JsonObject SaveData => (JsonObject)Root["playerWork"]!["_saveData"]!;

    // Snapshot of the loaded slot bytes, so only edited slots are written back to JSON on export.
    private readonly byte[] initialSlots;

    public override string Extension => ".json";
    protected internal override string ShortSummary => "Relumi";

    public SAVRelumi(JsonObject root) : base(new byte[SlotBufferSize])
    {
        Root = root;
        Trainer = new TrainerRelumi(this);
        LumiData = new RelumiLumiData(this);
        Zukan = new ZukanRelumi(this);
        InitializeBlocks();
        initialSlots = new byte[SlotBufferSize];
        Initialize();
        LoadSlots();
        Data.CopyTo(initialSlots);
    }

    private SAVRelumi(JsonObject root, byte[] slots, byte[] initial) : base(slots)
    {
        Root = root;
        Trainer = new TrainerRelumi(this);
        LumiData = new RelumiLumiData(this);
        Zukan = new ZukanRelumi(this);
        InitializeBlocks();
        initialSlots = initial;
        Initialize();
    }

    private void InitializeBlocks()
    {
        BoxLayout = new BoxLayoutRelumi(this);
        Daycare = new DaycareRelumi(this);
        EventWork = new EventWorkRelumi(this);
        Records = new RecordRelumi(this);
        BattleTrainer = new BattleTrainerRelumi(this);
        Underground = new UndergroundRelumi(this);
        SealList = new SealListRelumi(this);
        BallDeco = new BallDecoRelumi(this);
        Poffins = new PoffinRelumi(this);
        Misc = new MiscRelumi(this);
    }

    private void Initialize()
    {
        Party = 0;
        Box = 0;
        TeamSlots = BoxLayout.TeamSlots;
    }

    // Copy party and box JSON buffers into the synthetic slot buffer; missing entries stay zeroed.
    private void LoadSlots()
    {
        var save = SaveData;
        if (save["playerParty"] is JsonObject party && party["members"] is JsonArray members)
        {
            for (int i = 0; i < PartySlotCount && i < members.Count; i++)
            {
                if (members[i] is JsonObject member)
                    ReadBuffer(member["buffer"], Data.Slice(GetPartyOffset(i), SIZE_PARTY));
            }
        }

        if (save["boxTray"] is JsonArray trays)
        {
            for (int box = 0; box < BoxCountRelumi && box < trays.Count; box++)
            {
                if (trays[box] is not JsonObject tray || tray["pokemonParam"] is not JsonArray slots)
                    continue;
                for (int slot = 0; slot < BoxSlotCountRelumi && slot < slots.Count; slot++)
                {
                    if (slots[slot] is JsonObject entry)
                        ReadBuffer(entry["buffer"], Data.Slice(GetBoxSlotOffset(box, slot), SIZE_BOXSLOT));
                }
            }
        }

        if (save["azukariyaData"] is JsonObject daycare && daycare["pokemonParam"] is JsonArray parents)
        {
            for (int i = 0; i < DaycareSlotCountRelumi && i < parents.Count; i++)
            {
                if (parents[i] is JsonObject parent)
                    ReadBuffer(parent["buffer"], Data.Slice(DaycareOffset + (i * SIZE_PARTY), SIZE_PARTY));
            }
        }
    }

    private static void ReadBuffer(JsonNode? node, Span<byte> dest)
    {
        if (node is not JsonArray array)
            return;

        int count = Math.Min(array.Count, dest.Length);
        for (int i = 0; i < count; i++)
        {
            if (array[i] is not JsonValue value)
                continue;
            if (value.TryGetValue<JsonElement>(out var element))
            {
                if (element.ValueKind == JsonValueKind.Number && element.TryGetByte(out var b))
                    dest[i] = b;
            }
            else if (value.TryGetValue<byte>(out var b))
            {
                dest[i] = b;
            }
            else if (value.TryGetValue<int>(out var integer) && (uint)integer <= byte.MaxValue)
            {
                dest[i] = (byte)integer;
            }
        }
    }

    internal static JsonArray CreateBuffer(ReadOnlySpan<byte> data)
    {
        var array = new JsonArray();
        foreach (var b in data)
            array.Add(JsonValue.Create(b));
        return array;
    }

    internal static bool TryReadInt(JsonNode? node, out int value)
    {
        value = 0;
        if (node is not JsonValue direct)
            return false;
        if (direct.TryGetValue<JsonElement>(out var element))
            return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value);
        return direct.TryGetValue<int>(out value);
    }

    internal static int ReadInt(JsonNode? node, int fallback)
        => TryReadInt(node, out var i) ? i : fallback;

    internal static ulong ReadUInt64(JsonNode? node, ulong fallback)
    {
        if (node is not JsonValue value)
            return fallback;
        if (value.TryGetValue<JsonElement>(out var element))
        {
            if (element.ValueKind != JsonValueKind.Number)
                return fallback;
            if (element.TryGetUInt64(out var u))
                return u;
            return element.TryGetInt64(out var l) ? unchecked((ulong)l) : fallback;
        }
        if (value.TryGetValue<ulong>(out var direct))
            return direct;
        return value.TryGetValue<long>(out var signed) ? unchecked((ulong)signed) : fallback;
    }

    internal static long ReadInt64(JsonNode? node, long fallback)
    {
        if (node is not JsonValue value)
            return fallback;
        if (value.TryGetValue<JsonElement>(out var element))
        {
            if (element.ValueKind != JsonValueKind.Number)
                return fallback;
            if (element.TryGetInt64(out var l))
                return l;
            return element.TryGetUInt64(out var u) ? unchecked((long)u) : fallback;
        }
        if (value.TryGetValue<long>(out var direct))
            return direct;
        return value.TryGetValue<ulong>(out var wide) ? unchecked((long)wide) : fallback;
    }

    internal static uint ReadUInt32(JsonNode? node, uint fallback)
    {
        if (node is not JsonValue value)
            return fallback;
        if (value.TryGetValue<JsonElement>(out var element))
            return element.ValueKind == JsonValueKind.Number && element.TryGetUInt32(out var u) ? u : fallback;
        return value.TryGetValue<uint>(out var direct) ? direct : fallback;
    }

    internal static float ReadSingle(JsonNode? node, float fallback)
    {
        if (node is not JsonValue value)
            return fallback;
        if (value.TryGetValue<JsonElement>(out var element))
            return element.ValueKind == JsonValueKind.Number && element.TryGetSingle(out var f) ? f : fallback;
        if (value.TryGetValue<float>(out var direct))
            return direct;
        return value.TryGetValue<double>(out var wide) ? (float)wide : fallback;
    }

    internal static bool ReadBool(JsonNode? node, bool fallback)
    {
        if (node is not JsonValue value)
            return fallback;
        if (value.TryGetValue<JsonElement>(out var element))
        {
            return element.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => fallback,
            };
        }
        return value.TryGetValue<bool>(out var direct) ? direct : fallback;
    }

    internal static string ReadString(JsonNode? node)
    {
        if (node is not JsonValue value)
            return string.Empty;
        if (value.TryGetValue<JsonElement>(out var element))
            return element.ValueKind == JsonValueKind.String ? element.GetString() ?? string.Empty : string.Empty;
        return value.TryGetValue<string>(out var direct) ? direct : string.Empty;
    }

    private bool IsSlotChanged(int offset)
        => !Data.Slice(offset, SIZE_PARTY).SequenceEqual(initialSlots.AsSpan(offset, SIZE_PARTY));

    // Write back only slots whose bytes differ from the loaded snapshot, keeping untouched JSON entries intact.
    private void FlushSlots()
    {
        var save = SaveData;
        for (int i = 0; i < PartySlotCount; i++)
        {
            int offset = GetPartyOffset(i);
            if (!IsSlotChanged(offset))
                continue;
            if (save["playerParty"] is not JsonObject party)
            {
                party = new JsonObject();
                save["playerParty"] = party;
            }
            if (party["members"] is not JsonArray members)
            {
                members = new JsonArray();
                party["members"] = members;
            }
            while (members.Count <= i)
                members.Add(new JsonObject());
            if (members[i] is not JsonObject member)
            {
                member = new JsonObject();
                members[i] = member;
            }
            member["buffer"] = CreateBuffer(Data.Slice(offset, SIZE_PARTY));
        }

        for (int box = 0; box < BoxCountRelumi; box++)
        {
            for (int slot = 0; slot < BoxSlotCountRelumi; slot++)
            {
                int offset = GetBoxSlotOffset(box, slot);
                if (!IsSlotChanged(offset))
                    continue;
                if (save["boxTray"] is not JsonArray trays)
                {
                    trays = new JsonArray();
                    save["boxTray"] = trays;
                }
                while (trays.Count <= box)
                    trays.Add(new JsonObject { ["pokemonParam"] = new JsonArray() });
                if (trays[box] is not JsonObject tray)
                {
                    tray = new JsonObject();
                    trays[box] = tray;
                }
                if (tray["pokemonParam"] is not JsonArray slots)
                {
                    slots = new JsonArray();
                    tray["pokemonParam"] = slots;
                }
                while (slots.Count <= slot)
                    slots.Add(new JsonObject());
                if (slots[slot] is not JsonObject entry)
                {
                    entry = new JsonObject();
                    slots[slot] = entry;
                }
                entry["buffer"] = CreateBuffer(Data.Slice(offset, SIZE_PARTY));
            }
        }

        for (int i = 0; i < DaycareSlotCountRelumi; i++)
        {
            int offset = DaycareOffset + (i * SIZE_PARTY);
            if (!IsSlotChanged(offset))
                continue;
            Daycare.FlushSlot(i, Data.Slice(offset, SIZE_PARTY));
        }
    }

    protected override Memory<byte> GetFinalData()
    {
        BoxLayout.SaveBattleTeams();
        FlushSlots();
        var json = Root.ToJsonString(JsonOptions);
        return Encoding.UTF8.GetBytes(json);
    }

    public override void CopyChangesFrom(SaveFile sav)
    {
        if (sav is not SAVRelumi other)
            return;
        // Absorb the edited clone's JSON tree, raw slot buffer and battle team pointers.
        other.BoxLayout.SaveBattleTeams();
        Root = (JsonObject)other.Root.DeepClone();
        other.Data.CopyTo(Data);
        other.initialSlots.CopyTo(initialSlots, 0);
        BoxLayout.Reload();
        State.Edited = true;
    }

    protected override SAVRelumi CloneInternal()
        => new((JsonObject)Root.DeepClone(), Data.ToArray(), [.. initialSlots]);

    public override bool ChecksumsValid => true;
    public override string ChecksumInfo => string.Empty;
    protected override void SetChecksums() { }

    public override byte Generation => 8;
    public override EntityContext Context => EntityContext.Gen8b;
    public override bool HasPokeDex => true;
    public ZukanRelumi Zukan { get; }
    public override IPersonalTable Personal => PersonalTable.Relumi;

    public override int SIZE_STORED => PokeCrypto.SIZE_8STORED;
    public override int SIZE_PARTY => PokeCrypto.SIZE_8PARTY;
    public override int SIZE_BOXSLOT => PokeCrypto.SIZE_8PARTY;
    public override PB8R BlankPKM => new();
    public override Type PKMType => typeof(PB8R);

    public override int BoxCount => BoxCountRelumi;
    public override int MaxEV => EffortValues.Max252;
    public override int MaxStringLengthTrainer => 12;
    public override int MaxStringLengthNickname => 12;
    public override ushort MaxMoveID => RelumiStrings.MaxMoveID;
    public override ushort MaxSpeciesID => PersonalTableRelumi.MaxSpecies;
    public override int MaxItemID => RelumiStrings.MaxItemID;
    public override int MaxBallID => RelumiStrings.MaxBallID;
    public override GameVersion MaxGameID => Legal.MaxGameID_HOME;
    public override int MaxAbilityID => RelumiStrings.MaxAbilityID;
    public override ReadOnlySpan<ushort> HeldItems => RelumiStrings.HeldItems;

    protected override PB8R GetPKM(Memory<byte> data) => new(data);
    protected override void DecryptPKM(Span<byte> data) => PokeCrypto.Decrypt8(data);

    public override PlayerBagRelumi Inventory => new(this);

    public override PB8R GetDecryptedPKM(Memory<byte> data)
    {
        DecryptPKM(data.Span);
        return GetPKM(data);
    }

    // Box slots use party format (344 bytes) in Relumi JSON.
    protected override PB8R GetBoxSlot(int offset) => GetDecryptedPKM(Data.Slice(offset, SIZE_PARTY).ToArray());
    protected override void WriteSlotBox(PKM pk, Span<byte> data, bool raw = false) => WriteSlotParty(pk, data, raw);

    // Adapt imported entities to the Relumi trainer data and refresh their checksum.
    protected override void SetPKM(PKM pk, bool isParty = false)
    {
        var pb8 = (PB8)pk;
        pb8.UpdateHandler(this);
        pb8.RefreshChecksum();
    }

    protected override void SetDex(PKM pk) => Zukan.SetDex(pk);
    public override bool GetSeen(ushort species) => Zukan.GetSeen(species);
    public override bool GetCaught(ushort species) => Zukan.GetCaught(species);

    // Mirror vanilla BDSP: slot writes bump the egg or capture record counter.
    protected override void SetRecord(PKM pk) => Records.AddRecord(pk.WasEgg ? 4 : 2);

    public override int GetPartyOffset(int slot) => SIZE_PARTY * slot;
    public override int GetBoxOffset(int box) => PartyAreaSize + (SIZE_PARTY * BoxSlotCountRelumi * box);
    protected override Span<byte> PartyBuffer => Data;
    protected override Span<byte> BoxBuffer => Data;

    public override int PartyCount
    {
        get => SaveData["playerParty"] is JsonObject party ? ReadInt(party["memberCount"], 0) : 0;
        protected set
        {
            if (SaveData["playerParty"] is not JsonObject party)
            {
                if (value == 0)
                    return;
                party = new JsonObject { ["members"] = new JsonArray(), ["markingIndex"] = 0 };
                SaveData["playerParty"] = party;
            }
            party["memberCount"] = value;
        }
    }

    public BoxLayoutRelumi BoxLayout { get; private set; } = null!;
    public DaycareRelumi Daycare { get; private set; } = null!;
    public EventWorkRelumi EventWork { get; private set; } = null!;
    public RecordRelumi Records { get; private set; } = null!;
    public BattleTrainerRelumi BattleTrainer { get; private set; } = null!;
    public UndergroundRelumi Underground { get; private set; } = null!;
    public SealListRelumi SealList { get; private set; } = null!;
    public BallDecoRelumi BallDeco { get; private set; } = null!;
    public PoffinRelumi Poffins { get; private set; } = null!;
    public MiscRelumi Misc { get; private set; } = null!;

    public override int CurrentBox { get => BoxLayout.CurrentBox; set => BoxLayout.CurrentBox = value; }
    public override int BoxesUnlocked { get => BoxLayout.BoxesUnlocked; set => BoxLayout.BoxesUnlocked = value; }
    public override StorageSlotSource GetBoxSlotFlags(int index) => BoxLayout.GetSlotFlags(index);
    public string GetBoxName(int box) => BoxLayout.GetBoxName(box);
    public void SetBoxName(int box, ReadOnlySpan<char> value) => BoxLayout.SetBoxName(box, value);
    public int GetBoxWallpaper(int box) => BoxLayout.GetBoxWallpaper(box);
    public void SetBoxWallpaper(int box, int value) => BoxLayout.SetBoxWallpaper(box, value);

    #region Daycare
    public int DaycareSlotCount => DaycareRelumi.SlotCount;

    // Daycare buffers use the same encrypted party layout as party/box slots.
    public bool IsDaycareOccupied(int slot) => GetDecryptedPKM(GetDaycareSlot(slot).ToArray()).Species != 0;

    public void SetDaycareOccupied(int slot, bool occupied)
    {
        if (occupied)
            return;
        var span = GetDaycareSlot(slot).Span;
        if (span.IndexOfAnyExcept((byte)0) < 0)
            return;
        span.Clear();
        State.Edited = true;
    }

    public Memory<byte> GetDaycareSlot(int index)
    {
        if ((uint)index >= DaycareSlotCountRelumi)
            throw new ArgumentOutOfRangeException(nameof(index));
        return Buffer.Slice(DaycareOffset + (index * SIZE_PARTY), SIZE_PARTY);
    }

    public bool IsEggAvailable { get => Daycare.IsEggAvailable; set => Daycare.IsEggAvailable = value; }
    ulong IDaycareRandomState<ulong>.Seed { get => Daycare.Seed; set => Daycare.Seed = value; }
    #endregion

    #region Event Work
    public int EventWorkCount => EventWorkRelumi.WorkCount;
    public int GetWork(int index) => EventWork.GetWork(index);
    public void SetWork(int index, int value = 0) => EventWork.SetWork(index, value);
    #endregion

    #region Records
    public int RecordCount => Record8b.RecordCount;
    public int GetRecord(int recordID) => Records.GetRecord(recordID);
    public int GetRecordOffset(int recordID) => Record8b.GetRecordOffset(recordID);
    public int GetRecordMax(int recordID) => Record8b.GetMax(recordID);
    public void SetRecord(int recordID, int value) => Records.SetRecord(recordID, value);
    #endregion

    public TrainerRelumi Trainer { get; }
    public RelumiLumiData LumiData { get; }

    public override string OT { get => Trainer.OT; set => Trainer.OT = value; }
    public override uint ID32 { get => Trainer.ID32; set => Trainer.ID32 = value; }
    public override ushort TID16 { get => Trainer.TID16; set => Trainer.TID16 = value; }
    public override ushort SID16 { get => Trainer.SID16; set => Trainer.SID16 = value; }
    public override byte Gender { get => Trainer.Gender; set => Trainer.Gender = value; }
    public override int Language { get => Trainer.Language; set => Trainer.Language = value; }
    public override uint Money { get => Trainer.Money; set => Trainer.Money = value; }
    public override int MaxMoney => MyStatus8b.MAX_MONEY;
    public override GameVersion Version { get => Trainer.Version; set => Trainer.Version = value; }
    public override int PlayedHours { get => Trainer.PlayedHours; set => Trainer.PlayedHours = value; }
    public override int PlayedMinutes { get => Trainer.PlayedMinutes; set => Trainer.PlayedMinutes = value; }
    public override int PlayedSeconds { get => Trainer.PlayedSeconds; set => Trainer.PlayedSeconds = value; }
    public string RivalName { get => Trainer.RivalName; set => Trainer.RivalName = value; }
    public short ZoneID { get => Trainer.ZoneID; set => Trainer.ZoneID = value; }
    public float TimeScale { get => Trainer.TimeScale; set => Trainer.TimeScale = value; }

    public override bool IsVersionValid() => Version is GameVersion.BD or GameVersion.SP;

    public override string GetString(ReadOnlySpan<byte> data) => StringConverter8.GetString(data);
    public override int LoadString(ReadOnlySpan<byte> data, Span<char> text) => StringConverter8.LoadString(data, text);
    public override int SetString(Span<byte> destBuffer, ReadOnlySpan<char> value, int maxLength, StringConverterOption option)
        => StringConverter8.SetString(destBuffer, value, maxLength, option);
}
