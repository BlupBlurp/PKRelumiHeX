using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// Read-only view of the Relumi <c>lumi</c> custom data; values are preserved as read and never edited.
/// </summary>
public sealed class RelumiLumiData(SAVRelumi sav)
{
    private SAVRelumi SAV { get; } = sav;

    /// <summary>Relumi mod save format version (<c>lumi.main.version</c>), read-only info.</summary>
    public int MainVersion => SAVRelumi.ReadInt(SAV.Lumi["main"] is JsonObject main ? main["version"] : null, 0);

    /// <summary>Ayou name (<c>lumi.ayou.name</c>), read-only.</summary>
    public string AyouName => SAVRelumi.ReadString(SAV.Lumi["ayou"] is JsonObject ayou ? ayou["name"] : null);

    /// <summary>Player color variation preset ID (<c>lumi.playerColorVariation.playerColorID</c>), read-only.</summary>
    public int PlayerColorID => SAVRelumi.ReadInt(SAV.Lumi["playerColorVariation"] is JsonObject colors ? colors["playerColorID"] : null, 0);

    /// <summary>Relumi feature settings (<c>lumi.settings</c>), read-only with defaults for missing fields.</summary>
    public RelumiLumiSettings Settings { get; } = new(sav);
}

/// <summary>
/// Read-only view of <c>lumi.settings</c>; missing fields report their game defaults without writing them back.
/// </summary>
public sealed class RelumiLumiSettings(SAVRelumi sav)
{
    private SAVRelumi SAV { get; } = sav;
    private JsonObject? Settings => SAV.Lumi["settings"] as JsonObject;

    public bool ExpShareEnabled => SAVRelumi.ReadBool(Settings?["expShareEnabled"], false);
    public bool AffectionEnabled => SAVRelumi.ReadBool(Settings?["affectionEnabled"], false);
    public bool LevelCapEnabled => SAVRelumi.ReadBool(Settings?["levelCapEnabled"], false);
    public bool ShinyEggsEnabled => SAVRelumi.ReadBool(Settings?["shinyEggsEnabled"], false);
    public int GameMode => SAVRelumi.ReadInt(Settings?["gameMode"], 0);
    public int RandomTeamMode => SAVRelumi.ReadInt(Settings?["randomTeamMode"], 0);
    public bool SurfingMusicEnabled => SAVRelumi.ReadBool(Settings?["surfingMusicEnabled"], true);
    public bool BikingMusicEnabled => SAVRelumi.ReadBool(Settings?["bikingMusicEnabled"], true);
}
