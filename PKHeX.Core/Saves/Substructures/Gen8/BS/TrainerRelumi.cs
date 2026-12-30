using System;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed trainer block for Relumi saves, covering <c>playerData</c> and the top-level trainer fields.
/// </summary>
public sealed class TrainerRelumi(SAVRelumi sav)
{
    private const float DefaultTimeScale = 1440f;
    private const int DefaultLanguage = 2;

    private SAVRelumi SAV { get; } = sav;

    private JsonObject? PlayerData => SAV.SaveData["playerData"] as JsonObject;
    private JsonObject? MyStatus => PlayerData?["mystatus"] as JsonObject;
    private JsonObject? Config => PlayerData?["config"] as JsonObject;
    private JsonObject? PlayTime => PlayerData?["playtime"] as JsonObject;
    private JsonObject? Grid => MyStatus?["grid"] as JsonObject;

    // Create only the parent objects needed for a real edit; untouched blocks stay absent.
    private JsonObject EnsurePlayerData()
    {
        if (SAV.SaveData["playerData"] is JsonObject player)
            return player;
        player = new JsonObject();
        SAV.SaveData["playerData"] = player;
        return player;
    }

    private static JsonObject EnsureObject(JsonObject parent, string key)
    {
        if (parent[key] is JsonObject obj)
            return obj;
        obj = new JsonObject();
        parent[key] = obj;
        return obj;
    }

    private JsonObject EnsureMyStatus() => EnsureObject(EnsurePlayerData(), "mystatus");
    private JsonObject EnsureConfig() => EnsureObject(EnsurePlayerData(), "config");
    private JsonObject EnsurePlayTime() => EnsureObject(EnsurePlayerData(), "playtime");
    private JsonObject EnsureGrid() => EnsureObject(EnsureMyStatus(), "grid");

    // Compare against the current/default value first so missing JSON fields are never invented.
    private bool SetInt(JsonObject? parent, Func<JsonObject> ensure, string key, int value, int fallback = 0)
    {
        if (SAVRelumi.ReadInt(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        SAV.State.Edited = true;
        return true;
    }

    private bool SetUInt32(JsonObject? parent, Func<JsonObject> ensure, string key, uint value)
    {
        if (SAVRelumi.ReadUInt32(parent?[key], 0) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        SAV.State.Edited = true;
        return true;
    }

    private bool SetBool(JsonObject? parent, Func<JsonObject> ensure, string key, bool value, bool fallback = false)
    {
        if (SAVRelumi.ReadBool(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        SAV.State.Edited = true;
        return true;
    }

    private bool SetString(JsonObject? parent, Func<JsonObject> ensure, string key, string value, int maxLength)
    {
        if (value.Length > maxLength)
            value = value[..maxLength];
        if (SAVRelumi.ReadString(parent?[key]) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        SAV.State.Edited = true;
        return true;
    }

    private bool SetSingle(JsonObject? parent, Func<JsonObject> ensure, string key, float value, float fallback = 0)
    {
        if (SAVRelumi.ReadSingle(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        SAV.State.Edited = true;
        return true;
    }

    private bool SetStatusInt(string key, int value, int fallback = 0)
        => SetInt(MyStatus, EnsureMyStatus, key, value, fallback);

    private bool SetConfigInt(string key, int value, int fallback = 0)
        => SetInt(Config, EnsureConfig, key, value, fallback);

    private bool SetPlayTimeInt(string key, int value)
        => SetInt(PlayTime, EnsurePlayTime, key, value);

    #region MyStatus
    public string OT
    {
        get => SAVRelumi.ReadString(MyStatus?["name"]);
        set => SetString(MyStatus, EnsureMyStatus, "name", value, SAV.MaxStringLengthTrainer);
    }

    public uint ID32
    {
        get => SAVRelumi.ReadUInt32(MyStatus?["id"], 0);
        set => SetUInt32(MyStatus, EnsureMyStatus, "id", value);
    }

    public ushort TID16
    {
        get => (ushort)ID32;
        set => ID32 = (ID32 & 0xFFFF_0000) | value;
    }

    public ushort SID16
    {
        get => (ushort)(ID32 >> 16);
        set => ID32 = (ID32 & 0x0000_FFFF) | ((uint)value << 16);
    }

    public uint Money
    {
        get => (uint)Math.Max(0, SAVRelumi.ReadInt(MyStatus?["gold"], 0));
        set => SetStatusInt("gold", (int)Math.Min(MyStatus8b.MAX_MONEY, value));
    }

    // mystatus.sex is false for female.
    public bool Male
    {
        get => SAVRelumi.ReadBool(MyStatus?["sex"], false);
        set => SetBool(MyStatus, EnsureMyStatus, "sex", value);
    }

    public byte Gender
    {
        get => Male ? (byte)0 : (byte)1;
        set => Male = value == 0;
    }

    public int RegionCode
    {
        get => SAVRelumi.ReadInt(MyStatus?["region_code"], 0);
        set => SetStatusInt("region_code", value);
    }

    public int BadgeCount
    {
        get => SAVRelumi.ReadInt(MyStatus?["badge"], 0);
        set => SetStatusInt("badge", Math.Clamp(value, 0, MyStatus8b.MAX_BADGE));
    }

    public int TrainerView
    {
        get => SAVRelumi.ReadInt(MyStatus?["trainer_view"], 0);
        set => SetStatusInt("trainer_view", value);
    }

    public int ROMCode
    {
        get => SAVRelumi.ReadInt(MyStatus?["rom_code"], 0);
        set => SetStatusInt("rom_code", value);
    }

    public GameVersion Version
    {
        get => ROMCode == 1 ? GameVersion.SP : GameVersion.BD;
        set => ROMCode = value == GameVersion.SP ? 1 : 0;
    }

    public bool GameClear
    {
        get => SAVRelumi.ReadBool(MyStatus?["dp_clear"], false);
        set => SetBool(MyStatus, EnsureMyStatus, "dp_clear", value);
    }

    public int BodyType
    {
        get => SAVRelumi.ReadInt(MyStatus?["body_type"], 0);
        set => SetStatusInt("body_type", value);
    }

    public int Fashion
    {
        get => SAVRelumi.ReadInt(MyStatus?["fashion"], 0);
        set => SetStatusInt("fashion", value);
    }

    public int StarterType
    {
        get => SAVRelumi.ReadInt(MyStatus?["defaultPokeType"], 0);
        set => SetStatusInt("defaultPokeType", value);
    }

    public bool DSPlayer
    {
        get => SAVRelumi.ReadBool(MyStatus?["dsPlayerFlag"], false);
        set => SetBool(MyStatus, EnsureMyStatus, "dsPlayerFlag", value);
    }

    public int FollowIndex
    {
        get => SAVRelumi.ReadInt(MyStatus?["turewalkMemberIndex"], 0);
        set => SetStatusInt("turewalkMemberIndex", value);
    }

    public int X
    {
        get => SAVRelumi.ReadInt(Grid?["x"], 0);
        set => SetInt(Grid, EnsureGrid, "x", value);
    }

    public int Y
    {
        get => SAVRelumi.ReadInt(Grid?["y"], 0);
        set => SetInt(Grid, EnsureGrid, "y", value);
    }

    public float Height
    {
        get => SAVRelumi.ReadSingle(MyStatus?["height"], 0);
        set => SetSingle(MyStatus, EnsureMyStatus, "height", value);
    }

    public float Rotation
    {
        get => SAVRelumi.ReadSingle(MyStatus?["rotation"], 0);
        set => SetSingle(MyStatus, EnsureMyStatus, "rotation", value);
    }
    #endregion

    #region Config
    public int TextSpeed
    {
        get => SAVRelumi.ReadInt(Config?["msg_speed"], 0);
        set => SetConfigInt("msg_speed", value);
    }

    public int Language
    {
        get => SAVRelumi.ReadInt(Config?["msg_lang_id"], DefaultLanguage);
        set => SetConfigInt("msg_lang_id", value, DefaultLanguage);
    }

    public bool IsKanji
    {
        get => SAVRelumi.ReadBool(Config?["is_kanji"], false);
        set => SetBool(Config, EnsureConfig, "is_kanji", value);
    }

    public int WindowType
    {
        get => SAVRelumi.ReadInt(Config?["window_type"], 0);
        set => SetConfigInt("window_type", value);
    }

    public int MoveAnimations
    {
        get => SAVRelumi.ReadInt(Config?["wazaeff_mode"], 0);
        set => SetConfigInt("wazaeff_mode", value);
    }

    public int BattleRule
    {
        get => SAVRelumi.ReadInt(Config?["battle_rule"], 0);
        set => SetConfigInt("battle_rule", value);
    }

    public int PartyBox
    {
        get => SAVRelumi.ReadInt(Config?["party_and_box"], 0);
        set => SetConfigInt("party_and_box", value);
    }

    public bool RegistNickname
    {
        get => SAVRelumi.ReadBool(Config?["regist_nickname"], false);
        set => SetBool(Config, EnsureConfig, "regist_nickname", value);
    }

    public bool GyroSensor
    {
        get => SAVRelumi.ReadBool(Config?["gyrosensor"], false);
        set => SetBool(Config, EnsureConfig, "gyrosensor", value);
    }

    public bool CameraShakeOfFossil
    {
        get => SAVRelumi.ReadBool(Config?["camerashake_of_fossil"], false);
        set => SetBool(Config, EnsureConfig, "camerashake_of_fossil", value);
    }

    public int CameraUpDown
    {
        get => SAVRelumi.ReadInt(Config?["camera_updown"], 0);
        set => SetConfigInt("camera_updown", value);
    }

    public int CameraLeftRight
    {
        get => SAVRelumi.ReadInt(Config?["camera_leftright"], 0);
        set => SetConfigInt("camera_leftright", value);
    }

    public bool AutoReport
    {
        get => SAVRelumi.ReadBool(Config?["autoreport"], false);
        set => SetBool(Config, EnsureConfig, "autoreport", value);
    }

    public int InputMode
    {
        get => SAVRelumi.ReadInt(Config?["input_mode"], 0);
        set => SetConfigInt("input_mode", value);
    }

    public bool ShowNicknames
    {
        get => SAVRelumi.ReadBool(Config?["show_nickname"], false);
        set => SetBool(Config, EnsureConfig, "show_nickname", value);
    }

    public int VolumeBGM
    {
        get => SAVRelumi.ReadInt(Config?["bgm_volume"], 0);
        set => SetConfigInt("bgm_volume", value);
    }

    public int VolumeSE
    {
        get => SAVRelumi.ReadInt(Config?["se_volume"], 0);
        set => SetConfigInt("se_volume", value);
    }

    public int VolumeVoice
    {
        get => SAVRelumi.ReadInt(Config?["voice_volume"], 0);
        set => SetConfigInt("voice_volume", value);
    }
    #endregion

    #region PlayTime and top-level fields
    public int PlayedHours
    {
        get => SAVRelumi.ReadInt(PlayTime?["hour"], 0);
        set => SetPlayTimeInt("hour", value);
    }

    public int PlayedMinutes
    {
        get => SAVRelumi.ReadInt(PlayTime?["minute"], 0);
        set => SetPlayTimeInt("minute", value);
    }

    public int PlayedSeconds
    {
        get => SAVRelumi.ReadInt(PlayTime?["second"], 0);
        set => SetPlayTimeInt("second", value);
    }

    public string RivalName
    {
        get => SAVRelumi.ReadString(SAV.SaveData["rivalName"]);
        set => SetString(SAV.SaveData, () => SAV.SaveData, "rivalName", value, SAV.MaxStringLengthTrainer);
    }

    public short ZoneID
    {
        get => (short)SAVRelumi.ReadInt(SAV.SaveData["zoneID"], 0);
        set => SetInt(SAV.SaveData, () => SAV.SaveData, "zoneID", value);
    }

    public float TimeScale
    {
        get => SAVRelumi.ReadSingle(SAV.SaveData["timeScale"], DefaultTimeScale);
        set => SetSingle(SAV.SaveData, () => SAV.SaveData, "timeScale", value, DefaultTimeScale);
    }
    #endregion
}
