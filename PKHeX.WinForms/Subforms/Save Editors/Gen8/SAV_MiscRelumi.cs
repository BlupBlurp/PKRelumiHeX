using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PKHeX.Core;

namespace PKHeX.WinForms;

/// <summary>
/// Misc editor for Relumi JSON saves: event unlocks, underground state/counts, and a generic JSON block view.
/// </summary>
public partial class SAV_MiscRelumi : Form
{
    private readonly SAVRelumi Origin;
    private readonly SAVRelumi SAV;
    private readonly EventUnlockerRelumi Unlocker;

    private readonly List<Button> UnlockButtons = [];
    private Button B_Spiritomb = null!;
    private Button B_Darkrai = null!;
    private Button B_Shaymin = null!;
    private Button B_Arceus = null!;
    private Button B_DialgaPalkia = null!;
    private Button B_Roamer = null!;
    private Button B_Zones = null!;
    private Button B_Fashion = null!;
    private Button B_DefeatEyecatch = null!;
    private Button B_RebattleEyecatch = null!;

    private NumericUpDown NUD_ReturnZone = null!;
    private NumericUpDown NUD_ReturnGridX = null!;
    private NumericUpDown NUD_ReturnGridY = null!;
    private NumericUpDown NUD_ReturnGridZ = null!;
    private NumericUpDown NUD_ReturnUgZone = null!;
    private NumericUpDown NUD_ZenmetsuZone = null!;
    private NumericUpDown NUD_ZenmetsuX = null!;
    private NumericUpDown NUD_ZenmetsuY = null!;
    private NumericUpDown NUD_ZenmetsuZ = null!;
    private NumericUpDown NUD_ZenmetsuDir = null!;
    private NumericUpDown NUD_TalkPlayerId = null!;
    private NumericUpDown NUD_TalkPlayerCount = null!;
    private Label L_TalkedNPC = null!;
    private NumericUpDown NUD_DigFossilCount = null!;
    private NumericUpDown NUD_StatueTVCount = null!;
    private NumericUpDown NUD_SecretBaseLikes = null!;
    private NumericUpDown NUD_SomeoneBaseLikes = null!;
    private NumericUpDown NUD_LightStoneSearches = null!;

    private ListBox LB_Blocks = null!;
    private TextBox TB_BlockJson = null!;
    private Button B_ApplyBlock = null!;

    // Key order kept stable; slot-backed and version blocks have their own editors and stay read-only here.
    private static readonly HashSet<string> ProtectedBlocks = ["version", "playerParty", "boxTray", "azukariyaData"];

    public SAV_MiscRelumi(SAVRelumi sav)
    {
        Origin = sav;
        SAV = (SAVRelumi)sav.Clone();
        Unlocker = new EventUnlockerRelumi(SAV);

        BuildUi();
        WinFormsUtil.TranslateInterface(this, Main.CurrentLanguage);
        Text = "Misc Editor";

        LoadMain();
        LoadUnderground();
        LoadBlocks();
    }

    private void BuildUi()
    {
        Name = nameof(SAV_MiscRelumi);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(560, 520);
        ClientSize = new Size(640, 580);
        Icon = Properties.Resources.Icon;

        var tabs = new TabControl { Name = "TC_Misc", Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildMainTab());
        tabs.TabPages.Add(BuildUndergroundTab());
        tabs.TabPages.Add(BuildBlocksTab());

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(tabs, 0, 0);
        root.Controls.Add(BuildButtons(), 0, 1);
        Controls.Add(root);
    }

    private TabPage BuildMainTab()
    {
        var tab = new TabPage("Main") { Name = "TAB_Main", Padding = new Padding(6) };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
            AutoScroll = true,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        B_Spiritomb = CreateButton("B_Spiritomb", "Greet all Underground NPCs (Spiritomb)", B_Spiritomb_Click);
        B_Shaymin = CreateButton("B_Shaymin", "Unlock Shaymin Event", B_Shaymin_Click);
        B_Darkrai = CreateButton("B_Darkrai", "Unlock Darkrai Event", B_Darkrai_Click);
        B_Arceus = CreateButton("B_Arceus", "Unlock Arceus Event", B_Arceus_Click);
        B_DialgaPalkia = CreateButton("B_DialgaPalkia", "Reset Dialga/Palkia Encounter", B_DialgaPalkia_Click);
        B_Roamer = CreateButton("B_Roamer", "Reset Roamers", B_Roamer_Click);
        B_DefeatEyecatch = CreateButton("B_DefeatEyecatch", "Defeat all Eyecatch Trainers", B_DefeatEyecatch_Click);
        B_RebattleEyecatch = CreateButton("B_RebattleEyecatch", "Rebattle all Eyecatch Trainers", B_RebattleEyecatch_Click);
        B_Zones = CreateButton("B_Zones", "Unlock All Zones", B_Zones_Click);
        B_Fashion = CreateButton("B_Fashion", "Unlock All Fashion", B_Fashion_Click);

        // Two-column grid matching the vanilla misc editor button layout.
        Button[] buttons = [B_Spiritomb, B_DialgaPalkia, B_Shaymin, B_Roamer, B_Darkrai, B_DefeatEyecatch, B_Arceus, B_RebattleEyecatch, B_Zones, B_Fashion];
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = buttons[i];
            button.Dock = DockStyle.Fill;
            button.Height = 56;
            layout.Controls.Add(button, i % 2, i / 2);
            if (button != B_DefeatEyecatch && button != B_RebattleEyecatch)
                UnlockButtons.Add(button);
        }
        tab.Controls.Add(layout);
        return tab;
    }

    private TabPage BuildUndergroundTab()
    {
        var tab = new TabPage("Underground") { Name = "TAB_Underground", AutoScroll = true, Padding = new Padding(6) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        NUD_ReturnZone = CreateNumeric("NUD_ReturnZone", -999999, 999999);
        NUD_ReturnGridX = CreateNumeric("NUD_ReturnGridX", -999999, 999999);
        NUD_ReturnGridY = CreateNumeric("NUD_ReturnGridY", -999999, 999999);
        NUD_ReturnGridZ = CreateNumeric("NUD_ReturnGridZ", -999999, 999999);
        NUD_ReturnUgZone = CreateNumeric("NUD_ReturnUgZone", -999999, 999999);
        NUD_ZenmetsuZone = CreateNumeric("NUD_ZenmetsuZone", -999999, 999999);
        NUD_ZenmetsuX = CreateNumeric("NUD_ZenmetsuX", -999999, 999999, 4);
        NUD_ZenmetsuY = CreateNumeric("NUD_ZenmetsuY", -999999, 999999, 4);
        NUD_ZenmetsuZ = CreateNumeric("NUD_ZenmetsuZ", -999999, 999999, 4);
        NUD_ZenmetsuDir = CreateNumeric("NUD_ZenmetsuDir", -999999, 999999);
        NUD_TalkPlayerId = CreateNumeric("NUD_TalkPlayerId", 0, uint.MaxValue);
        NUD_TalkPlayerCount = CreateNumeric("NUD_TalkPlayerCount", 0, uint.MaxValue);
        L_TalkedNPC = new Label { Name = "L_TalkedNPC", AutoSize = true, Anchor = AnchorStyles.Left };

        var returnTable = CreateFieldTable(2);
        AddRow(returnTable, "L_ReturnZone", "Return Zone ID:", NUD_ReturnZone);
        AddRow(returnTable, "L_ReturnGridX", "Grid X:", NUD_ReturnGridX);
        AddRow(returnTable, "L_ReturnGridY", "Grid Y:", NUD_ReturnGridY);
        AddRow(returnTable, "L_ReturnGridZ", "Grid Z:", NUD_ReturnGridZ);
        AddRow(returnTable, "L_ReturnUgZone", "Return UG Zone ID:", NUD_ReturnUgZone);

        var recordTable = CreateFieldTable(2);
        AddRow(recordTable, "L_TalkPlayerId", "Talk Player Data ID:", NUD_TalkPlayerId);
        AddRow(recordTable, "L_TalkPlayerCount", "Talk Player Count:", NUD_TalkPlayerCount);
        AddRow(recordTable, "L_TalkedNPC", "Talked NPCs (Spiritomb):", L_TalkedNPC);

        var zenmetsuTable = CreateFieldTable(2);
        AddRow(zenmetsuTable, "L_ZenmetsuZone", "Zenmetsu Zone ID:", NUD_ZenmetsuZone);
        AddRow(zenmetsuTable, "L_ZenmetsuX", "Position X:", NUD_ZenmetsuX);
        AddRow(zenmetsuTable, "L_ZenmetsuY", "Position Y:", NUD_ZenmetsuY);
        AddRow(zenmetsuTable, "L_ZenmetsuZ", "Position Z:", NUD_ZenmetsuZ);
        AddRow(zenmetsuTable, "L_ZenmetsuDir", "Direction:", NUD_ZenmetsuDir);

        NUD_DigFossilCount = CreateNumeric("NUD_DigFossilCount", short.MinValue, short.MaxValue);
        NUD_StatueTVCount = CreateNumeric("NUD_StatueTVCount", short.MinValue, short.MaxValue);
        NUD_SecretBaseLikes = CreateNumeric("NUD_SecretBaseLikes", 0, int.MaxValue);
        NUD_SomeoneBaseLikes = CreateNumeric("NUD_SomeoneBaseLikes", 0, int.MaxValue);
        NUD_LightStoneSearches = CreateNumeric("NUD_LightStoneSearches", 0, int.MaxValue);

        var countTable = CreateFieldTable(2);
        AddRow(countTable, "L_DigFossilCount", "Fossil Dig Play Count:", NUD_DigFossilCount);
        AddRow(countTable, "L_StatueTVCount", "Statue TV Broadcasts:", NUD_StatueTVCount);
        AddRow(countTable, "L_SecretBaseLikes", "Secret Base TV Likes:", NUD_SecretBaseLikes);
        AddRow(countTable, "L_SomeoneBaseLikes", "Someone Base Like Count:", NUD_SomeoneBaseLikes);
        AddRow(countTable, "L_LightStoneSearches", "Light Stone Searches:", NUD_LightStoneSearches);

        layout.Controls.Add(CreateGroup("GB_Return", "Return Position", returnTable), 0, 0);
        layout.Controls.Add(CreateGroup("GB_TalkRecord", "Underground Record", recordTable), 1, 0);
        layout.Controls.Add(CreateGroup("GB_Zenmetsu", "Zenmetsu Ground", zenmetsuTable), 0, 1);
        layout.Controls.Add(CreateGroup("GB_UgCount", "Underground Counts", countTable), 1, 1);
        tab.Controls.Add(layout);
        return tab;
    }

    private TabPage BuildBlocksTab()
    {
        var tab = new TabPage("Blocks") { Name = "TAB_Blocks", Padding = new Padding(6) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        LB_Blocks = new ListBox { Name = "LB_Blocks", Dock = DockStyle.Fill };
        LB_Blocks.SelectedIndexChanged += LB_Blocks_SelectedIndexChanged;

        TB_BlockJson = new TextBox
        {
            Name = "TB_BlockJson",
            Dock = DockStyle.Fill,
            Multiline = true,
            AcceptsReturn = true,
            AcceptsTab = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font(FontFamily.GenericMonospace, 9F),
            Margin = new Padding(6, 3, 3, 3),
        };
        B_ApplyBlock = CreateButton("B_ApplyBlock", "Apply JSON", B_ApplyBlock_Click);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(TB_BlockJson, 0, 0);
        right.Controls.Add(B_ApplyBlock, 0, 1);
        layout.Controls.Add(LB_Blocks, 0, 0);
        layout.Controls.Add(right, 1, 0);
        tab.Controls.Add(layout);
        return tab;
    }

    private Control BuildButtons()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(6),
        };
        var save = new Button { Name = "B_Save", Text = "Save", Width = 88, Height = 27 };
        var cancel = new Button { Name = "B_Cancel", Text = "Cancel", Width = 88, Height = 27 };
        save.Click += B_Save_Click;
        cancel.Click += B_Cancel_Click;
        panel.Controls.Add(save);
        panel.Controls.Add(cancel);
        return panel;
    }

    private static Button CreateButton(string name, string text, EventHandler handler)
    {
        var button = new Button { Name = name, Text = text, UseVisualStyleBackColor = true, AutoSize = true };
        button.Click += handler;
        return button;
    }

    private static NumericUpDown CreateNumeric(string name, decimal min, decimal max, int decimals = 0) => new()
    {
        Name = name,
        Minimum = min,
        Maximum = max,
        DecimalPlaces = decimals,
        Width = 120,
    };

    private static TableLayoutPanel CreateFieldTable(int columns)
    {
        var table = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            ColumnCount = columns,
        };
        for (int i = 0; i < columns; i++)
            table.ColumnStyles.Add(new ColumnStyle(i % 2 == 0 ? SizeType.AutoSize : SizeType.Percent, i % 2 == 0 ? 0 : 100));
        return table;
    }

    private static GroupBox CreateGroup(string name, string text, Control content)
    {
        var group = new GroupBox
        {
            Name = name,
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };
        group.Controls.Add(content);
        return group;
    }

    private static void AddRow(TableLayoutPanel table, string labelName, string labelText, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        control.Margin = new Padding(3, 2, 3, 2);
        var label = new Label { Name = labelName, Text = labelText, AutoSize = true, Anchor = AnchorStyles.Left };
        table.Controls.Add(label, 0, row);
        table.Controls.Add(control, 1, row);
    }

    private static void SetNud(NumericUpDown nud, decimal value)
        => nud.Value = Math.Clamp(value, nud.Minimum, nud.Maximum);

    private void LoadMain()
    {
        B_Spiritomb.Enabled = Unlocker.UnlockReadySpiritomb;
        B_Darkrai.Enabled = Unlocker.UnlockReadyDarkrai;
        B_Shaymin.Enabled = Unlocker.UnlockReadyShaymin;
        B_Arceus.Enabled = Unlocker.UnlockReadyArceus;
        B_DialgaPalkia.Enabled = Unlocker.UnlockReadyBoxLegend;
        B_Roamer.Enabled = Unlocker.ResetReadyRoamerMesprit || Unlocker.ResetReadyRoamerCresselia;

        B_RebattleEyecatch.Enabled = SAV.BattleTrainer.AnyDefeated;
        B_DefeatEyecatch.Enabled = SAV.BattleTrainer.AnyUndefeated;
    }

    private void LoadUnderground()
    {
        var ug = SAV.Underground;
        SetNud(NUD_ReturnZone, ug.ReturnZoneID);
        SetNud(NUD_ReturnGridX, ug.ReturnGridPositionX);
        SetNud(NUD_ReturnGridY, ug.ReturnGridPositionY);
        SetNud(NUD_ReturnGridZ, ug.ReturnGridPositionZ);
        SetNud(NUD_ReturnUgZone, ug.ReturnUgZoneID);
        SetNud(NUD_ZenmetsuZone, ug.ZenmetsuZoneID);
        SetNud(NUD_ZenmetsuX, (decimal)ug.ZenmetsuPositionX);
        SetNud(NUD_ZenmetsuY, (decimal)ug.ZenmetsuPositionY);
        SetNud(NUD_ZenmetsuZ, (decimal)ug.ZenmetsuPositionZ);
        SetNud(NUD_ZenmetsuDir, ug.ZenmetsuDirection);
        SetNud(NUD_TalkPlayerId, ug.TalkPlayerDataID);
        SetNud(NUD_TalkPlayerCount, ug.TalkPlayerCount);
        L_TalkedNPC.Text = $"{ug.TalkedNPC} / 32";

        SetNud(NUD_DigFossilCount, ug.DigFossilPlayCount);
        SetNud(NUD_StatueTVCount, ug.NumStatueBroadcastOnTV);
        SetNud(NUD_SecretBaseLikes, ug.NumTimesSecretBaseBroadcastOnTVWereLiked);
        SetNud(NUD_SomeoneBaseLikes, ug.SomeoneSecretBaseLikeCount);
        SetNud(NUD_LightStoneSearches, ug.NumSuccessfulLightStoneSearches);
    }

    private void SaveUnderground()
    {
        var ug = SAV.Underground;
        ug.ReturnZoneID = (int)NUD_ReturnZone.Value;
        ug.ReturnGridPositionX = (int)NUD_ReturnGridX.Value;
        ug.ReturnGridPositionY = (int)NUD_ReturnGridY.Value;
        ug.ReturnGridPositionZ = (int)NUD_ReturnGridZ.Value;
        ug.ReturnUgZoneID = (int)NUD_ReturnUgZone.Value;
        ug.ZenmetsuZoneID = (int)NUD_ZenmetsuZone.Value;
        ug.ZenmetsuPositionX = (float)NUD_ZenmetsuX.Value;
        ug.ZenmetsuPositionY = (float)NUD_ZenmetsuY.Value;
        ug.ZenmetsuPositionZ = (float)NUD_ZenmetsuZ.Value;
        ug.ZenmetsuDirection = (int)NUD_ZenmetsuDir.Value;
        ug.TalkPlayerDataID = (uint)NUD_TalkPlayerId.Value;
        ug.TalkPlayerCount = (uint)NUD_TalkPlayerCount.Value;

        ug.DigFossilPlayCount = (int)NUD_DigFossilCount.Value;
        ug.NumStatueBroadcastOnTV = (int)NUD_StatueTVCount.Value;
        ug.NumTimesSecretBaseBroadcastOnTVWereLiked = (int)NUD_SecretBaseLikes.Value;
        ug.SomeoneSecretBaseLikeCount = (int)NUD_SomeoneBaseLikes.Value;
        ug.NumSuccessfulLightStoneSearches = (int)NUD_LightStoneSearches.Value;
    }

    private void LoadBlocks()
    {
        LB_Blocks.Items.Clear();
        foreach (var key in SAV.SaveData.Select(z => z.Key))
        {
            if (!ProtectedBlocks.Contains(key))
                LB_Blocks.Items.Add(key);
        }
        if (LB_Blocks.Items.Count != 0)
            LB_Blocks.SelectedIndex = 0;
    }

    private void LB_Blocks_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (LB_Blocks.SelectedItem is not string key)
            return;
        TB_BlockJson.Text = SAV.Misc.GetBlockJson(key);
    }

    private void B_ApplyBlock_Click(object? sender, EventArgs e)
    {
        if (LB_Blocks.SelectedItem is not string key)
            return;
        if (!SAV.Misc.TrySetBlockJson(key, TB_BlockJson.Text, out var error))
        {
            WinFormsUtil.Alert(error);
            return;
        }
        TB_BlockJson.Text = SAV.Misc.GetBlockJson(key);
        WinFormsUtil.Asterisk();
    }

    private void RefreshUnlockButtons()
    {
        B_Spiritomb.Enabled = Unlocker.UnlockReadySpiritomb;
        B_Darkrai.Enabled = Unlocker.UnlockReadyDarkrai;
        B_Shaymin.Enabled = Unlocker.UnlockReadyShaymin;
        B_Arceus.Enabled = Unlocker.UnlockReadyArceus;
        B_DialgaPalkia.Enabled = Unlocker.UnlockReadyBoxLegend;
        B_Roamer.Enabled = Unlocker.ResetReadyRoamerMesprit || Unlocker.ResetReadyRoamerCresselia;
        L_TalkedNPC.Text = $"{SAV.Underground.TalkedNPC} / 32";
    }

    private void B_Spiritomb_Click(object? sender, EventArgs e)
    {
        Unlocker.UnlockSpiritomb();
        WinFormsUtil.Asterisk();
        RefreshUnlockButtons();
    }

    private void B_Shaymin_Click(object? sender, EventArgs e)
    {
        Unlocker.UnlockShaymin();
        WinFormsUtil.Asterisk();
        RefreshUnlockButtons();
    }

    private void B_Darkrai_Click(object? sender, EventArgs e)
    {
        Unlocker.UnlockDarkrai();
        WinFormsUtil.Asterisk();
        RefreshUnlockButtons();
    }

    private void B_Arceus_Click(object? sender, EventArgs e)
    {
        Unlocker.UnlockArceus();
        WinFormsUtil.Asterisk();
        RefreshUnlockButtons();
    }

    private void B_DialgaPalkia_Click(object? sender, EventArgs e)
    {
        Unlocker.UnlockBoxLegend();
        WinFormsUtil.Asterisk();
        RefreshUnlockButtons();
    }

    private void B_Roamer_Click(object? sender, EventArgs e)
    {
        Unlocker.RespawnRoamer();
        WinFormsUtil.Asterisk();
        RefreshUnlockButtons();
    }

    private void B_Zones_Click(object? sender, EventArgs e)
    {
        Unlocker.UnlockZones();
        WinFormsUtil.Asterisk();
        B_Zones.Enabled = false;
    }

    private void B_Fashion_Click(object? sender, EventArgs e)
    {
        Unlocker.UnlockFashion();
        WinFormsUtil.Asterisk();
        B_Fashion.Enabled = false;
    }

    private void B_DefeatEyecatch_Click(object? sender, EventArgs e)
    {
        SAV.BattleTrainer.DefeatAll();
        WinFormsUtil.Asterisk();
        B_DefeatEyecatch.Enabled = false;
        B_RebattleEyecatch.Enabled = true;
    }

    private void B_RebattleEyecatch_Click(object? sender, EventArgs e)
    {
        SAV.BattleTrainer.RebattleAll();
        WinFormsUtil.Asterisk();
        B_RebattleEyecatch.Enabled = false;
        B_DefeatEyecatch.Enabled = true;
    }

    private void B_Cancel_Click(object? sender, EventArgs e) => Close();

    private void B_Save_Click(object? sender, EventArgs e)
    {
        SaveUnderground();
        Origin.CopyChangesFrom(SAV);
        Close();
    }
}
