using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PKHeX.Core;
using PKHeX.WinForms.Controls;

namespace PKHeX.WinForms;

/// <summary>
/// Trainer editor for Relumi JSON saves; edits playerData and top-level trainer fields, leaving lumi data read-only.
/// </summary>
public partial class SAV_TrainerRelumi : Form
{
    private readonly SAVRelumi Origin;
    private readonly SAVRelumi SAV;
    private readonly TrainerRelumi Trainer;

    private RenderedString TB_OTName = null!;
    private RenderedString TB_Rival = null!;
    private MaskedTextBox MT_TID = null!;
    private MaskedTextBox MT_SID = null!;
    private MaskedTextBox MT_Money = null!;
    private MaskedTextBox MT_Hours = null!;
    private MaskedTextBox MT_Minutes = null!;
    private MaskedTextBox MT_Seconds = null!;
    private ComboBox CB_Gender = null!;
    private ComboBox CB_Language = null!;
    private NumericUpDown NUD_RegionCode = null!;
    private NumericUpDown NUD_Badge = null!;
    private NumericUpDown NUD_TrainerView = null!;
    private NumericUpDown NUD_BodyType = null!;
    private NumericUpDown NUD_Fashion = null!;
    private NumericUpDown NUD_StarterType = null!;
    private NumericUpDown NUD_FollowIndex = null!;
    private NumericUpDown NUD_ZoneID = null!;
    private NumericUpDown NUD_GridX = null!;
    private NumericUpDown NUD_GridY = null!;
    private NumericUpDown NUD_Height = null!;
    private NumericUpDown NUD_Rotation = null!;
    private NumericUpDown NUD_TimeScale = null!;
    private NumericUpDown NUD_TextSpeed = null!;
    private NumericUpDown NUD_WindowType = null!;
    private NumericUpDown NUD_MoveAnimations = null!;
    private NumericUpDown NUD_BattleRule = null!;
    private NumericUpDown NUD_PartyBox = null!;
    private NumericUpDown NUD_InputMode = null!;
    private NumericUpDown NUD_CameraUpDown = null!;
    private NumericUpDown NUD_CameraLeftRight = null!;
    private NumericUpDown NUD_VolumeBGM = null!;
    private NumericUpDown NUD_VolumeSE = null!;
    private NumericUpDown NUD_VolumeVoice = null!;
    private CheckBox CHK_DSPlayer = null!;
    private CheckBox CHK_IsKanji = null!;
    private CheckBox CHK_RegistNickname = null!;
    private CheckBox CHK_GyroSensor = null!;
    private CheckBox CHK_CameraShakeOfFossil = null!;
    private CheckBox CHK_AutoReport = null!;
    private CheckBox CHK_ShowNicknames = null!;
    private Button B_MaxCash = null!;
    private Label L_LumiInfo = null!;

    public SAV_TrainerRelumi(SAVRelumi sav)
    {
        Origin = sav;
        SAV = (SAVRelumi)sav.Clone();
        Trainer = SAV.Trainer;
        BuildUi();
        WinFormsUtil.TranslateInterface(this, Main.CurrentLanguage);
        if (!Main.Unicode)
            TB_OTName.DisableInGameFont = TB_Rival.DisableInGameFont = true;

        B_MaxCash.Click += (_, _) => MT_Money.Text = SAV.MaxMoney.ToString();
        MT_Minutes.TextChanged += Change255;
        MT_Seconds.TextChanged += Change255;

        CB_Gender.Items.Clear();
        CB_Gender.Items.AddRange([.. Main.GenderSymbols.Take(2)]); // m/f depending on unicode selection
        CB_Language.InitializeBinding();
        CB_Language.DataSource = GameInfo.LanguageDataSource(SAV.Generation, SAV.Context);

        LoadTrainer();
    }

    private void BuildUi()
    {
        Name = nameof(SAV_TrainerRelumi);
        Text = "Trainer Info";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(640, 520);
        Icon = Properties.Resources.Icon;

        TB_OTName = new RenderedString { Name = "TB_OTName", DisplayContext = SAV.Context, MaxLength = SAV.MaxStringLengthTrainer, Width = 150 };
        TB_Rival = new RenderedString { Name = "TB_Rival", DisplayContext = SAV.Context, MaxLength = SAV.MaxStringLengthTrainer, Width = 150 };
        MT_TID = CreateMasked("MT_TID", "00000");
        MT_SID = CreateMasked("MT_SID", "00000");
        MT_Money = CreateMasked("MT_Money", "0000000");
        MT_Hours = CreateMasked("MT_Hours", "00000");
        MT_Minutes = CreateMasked("MT_Minutes", "00");
        MT_Seconds = CreateMasked("MT_Seconds", "00");
        CB_Gender = CreateCombo("CB_Gender");
        CB_Language = CreateCombo("CB_Language");

        NUD_RegionCode = CreateNumeric("NUD_RegionCode", 0, 255);
        NUD_Badge = CreateNumeric("NUD_Badge", 0, MyStatus8b.MAX_BADGE);
        NUD_TrainerView = CreateNumeric("NUD_TrainerView", 0, 255);
        NUD_BodyType = CreateNumeric("NUD_BodyType", 0, 255);
        NUD_Fashion = CreateNumeric("NUD_Fashion", 0, 255);
        NUD_StarterType = CreateNumeric("NUD_StarterType", 0, 255);
        NUD_FollowIndex = CreateNumeric("NUD_FollowIndex", 0, 9999);
        NUD_ZoneID = CreateNumeric("NUD_ZoneID", 0, short.MaxValue);
        NUD_GridX = CreateNumeric("NUD_GridX", -999999, 999999);
        NUD_GridY = CreateNumeric("NUD_GridY", -999999, 999999);
        NUD_Height = CreateNumeric("NUD_Height", -999999, 999999, 5);
        NUD_Rotation = CreateNumeric("NUD_Rotation", -999999, 999999, 5);
        NUD_TimeScale = CreateNumeric("NUD_TimeScale", 0, 999999, 4);
        NUD_TextSpeed = CreateNumeric("NUD_TextSpeed", 0, 255);
        NUD_WindowType = CreateNumeric("NUD_WindowType", 0, 9999);
        NUD_MoveAnimations = CreateNumeric("NUD_MoveAnimations", 0, 255);
        NUD_BattleRule = CreateNumeric("NUD_BattleRule", 0, 255);
        NUD_PartyBox = CreateNumeric("NUD_PartyBox", 0, 255);
        NUD_InputMode = CreateNumeric("NUD_InputMode", 0, 255);
        NUD_CameraUpDown = CreateNumeric("NUD_CameraUpDown", 0, 255);
        NUD_CameraLeftRight = CreateNumeric("NUD_CameraLeftRight", 0, 255);
        NUD_VolumeBGM = CreateNumeric("NUD_VolumeBGM", 0, 255);
        NUD_VolumeSE = CreateNumeric("NUD_VolumeSE", 0, 255);
        NUD_VolumeVoice = CreateNumeric("NUD_VolumeVoice", 0, 255);

        CHK_DSPlayer = CreateCheck("CHK_DSPlayer", "DS Player");
        CHK_IsKanji = CreateCheck("CHK_IsKanji", "Kanji");
        CHK_RegistNickname = CreateCheck("CHK_RegistNickname", "Register Nickname");
        CHK_GyroSensor = CreateCheck("CHK_GyroSensor", "Gyro Sensor");
        CHK_CameraShakeOfFossil = CreateCheck("CHK_CameraShakeOfFossil", "Camera Shake of Fossil");
        CHK_AutoReport = CreateCheck("CHK_AutoReport", "Auto Report");
        CHK_ShowNicknames = CreateCheck("CHK_ShowNicknames", "Show Nicknames");

        B_MaxCash = new Button { Name = "B_MaxCash", Text = "+", Width = 24, Height = 23 };
        L_LumiInfo = new Label { Name = "L_LumiInfo", AutoSize = true };

        var tabs = new TabControl { Name = "TC_Editor", Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildTrainerTab());
        tabs.TabPages.Add(BuildOptionsTab());

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(tabs, 0, 0);
        root.Controls.Add(BuildButtons(), 0, 1);
        Controls.Add(root);
    }

    private TabPage BuildTrainerTab()
    {
        var tab = new TabPage("Trainer") { Name = "Tab_Trainer", AutoScroll = true, Padding = new Padding(6) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        var trainerTable = CreateFieldTable(2);
        AddRow(trainerTable, "L_TrainerName", "Trainer Name:", TB_OTName);
        AddRow(trainerTable, "L_RivalName", "Rival Name:", TB_Rival);
        AddRow(trainerTable, "L_TID", "TID16:", MT_TID);
        AddRow(trainerTable, "L_SID", "SID16:", MT_SID);
        AddRow(trainerTable, "L_Money", "Money:", MakeMoneyPanel());
        AddRow(trainerTable, "L_Gender", "Gender:", CB_Gender);
        AddRow(trainerTable, "L_Language", "Language:", CB_Language);
        AddRow(trainerTable, "L_RegionCode", "Region Code:", NUD_RegionCode);
        AddRow(trainerTable, "L_Badge", "Badges:", NUD_Badge);
        AddRow(trainerTable, "L_TrainerView", "Trainer View:", NUD_TrainerView);
        AddRow(trainerTable, "L_BodyType", "Body Type:", NUD_BodyType);

        var playerTable = CreateFieldTable(2);
        AddRow(playerTable, "L_Fashion", "Fashion:", NUD_Fashion);
        AddRow(playerTable, "L_StarterType", "Starter Type:", NUD_StarterType);
        AddRow(playerTable, "L_FollowIndex", "Follow Index:", NUD_FollowIndex);
        AddRow(playerTable, "L_DSPlayer", string.Empty, CHK_DSPlayer);

        var timeTable = CreateFieldTable(2);
        AddRow(timeTable, "L_PlayTime", "Play Time:", MakePlayTimePanel());

        var mapTable = CreateFieldTable(2);
        AddRow(mapTable, "L_CurrentMap", "Zone ID:", NUD_ZoneID);
        AddRow(mapTable, "L_GridX", "Grid X:", NUD_GridX);
        AddRow(mapTable, "L_GridY", "Grid Y:", NUD_GridY);
        AddRow(mapTable, "L_Height", "Height:", NUD_Height);
        AddRow(mapTable, "L_Rotation", "Rotation:", NUD_Rotation);
        AddRow(mapTable, "L_TimeScale", "Time Scale:", NUD_TimeScale);

        layout.Controls.Add(CreateGroup("GB_Trainer", "Trainer", trainerTable), 0, 0);
        layout.Controls.Add(CreateGroup("GB_Player", "Player", playerTable), 1, 0);
        layout.Controls.Add(CreateGroup("GB_Adventure", "Adventure Info", timeTable), 0, 1);
        layout.Controls.Add(CreateGroup("GB_Map", "Map Position", mapTable), 1, 1);
        tab.Controls.Add(layout);
        return tab;
    }

    private TabPage BuildOptionsTab()
    {
        var tab = new TabPage("Options") { Name = "Tab_Options", AutoScroll = true, Padding = new Padding(6) };
        var table = CreateFieldTable(4);

        AddField(table, 0, 0, "L_TextSpeed", "Text Speed:", NUD_TextSpeed);
        AddField(table, 0, 2, "L_WindowType", "Window Type:", NUD_WindowType);
        AddField(table, 1, 0, "L_MoveAnimations", "Move Animations:", NUD_MoveAnimations);
        AddField(table, 1, 2, "L_BattleRule", "Battle Rule:", NUD_BattleRule);
        AddField(table, 2, 0, "L_PartyBox", "Party and Box:", NUD_PartyBox);
        AddField(table, 2, 2, "L_InputMode", "Input Mode:", NUD_InputMode);
        AddField(table, 3, 0, "L_CameraUpDown", "Camera Up/Down:", NUD_CameraUpDown);
        AddField(table, 3, 2, "L_CameraLeftRight", "Camera Left/Right:", NUD_CameraLeftRight);
        AddField(table, 4, 0, "L_VolumeBGM", "BGM Volume:", NUD_VolumeBGM);
        AddField(table, 4, 2, "L_VolumeSE", "SE Volume:", NUD_VolumeSE);
        AddField(table, 5, 0, "L_VolumeVoice", "Voice Volume:", NUD_VolumeVoice);
        AddField(table, 6, 0, "L_IsKanji", string.Empty, CHK_IsKanji);
        AddField(table, 6, 2, "L_RegistNickname", string.Empty, CHK_RegistNickname);
        AddField(table, 7, 0, "L_GyroSensor", string.Empty, CHK_GyroSensor);
        AddField(table, 7, 2, "L_CameraShakeOfFossil", string.Empty, CHK_CameraShakeOfFossil);
        AddField(table, 8, 0, "L_AutoReport", string.Empty, CHK_AutoReport);
        AddField(table, 8, 2, "L_ShowNicknames", string.Empty, CHK_ShowNicknames);
        AddField(table, 9, 0, "L_LumiVersion", string.Empty, L_LumiInfo);
        table.SetColumnSpan(L_LumiInfo, 3);

        tab.Controls.Add(table);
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

    private Control MakeMoneyPanel()
    {
        var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        panel.Controls.Add(MT_Money);
        panel.Controls.Add(B_MaxCash);
        return panel;
    }

    private Control MakePlayTimePanel()
    {
        var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        panel.Controls.Add(MakeLabel("L_Hours", "Hrs:"));
        panel.Controls.Add(MT_Hours);
        panel.Controls.Add(MakeLabel("L_Minutes", "Min:"));
        panel.Controls.Add(MT_Minutes);
        panel.Controls.Add(MakeLabel("L_Seconds", "Sec:"));
        panel.Controls.Add(MT_Seconds);
        return panel;
    }

    private static Label MakeLabel(string name, string text) => new()
    {
        Name = name,
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
    };

    private static MaskedTextBox CreateMasked(string name, string mask) => new()
    {
        Name = name,
        Mask = mask,
        TextAlign = HorizontalAlignment.Center,
        Width = 100,
    };

    private static ComboBox CreateCombo(string name) => new()
    {
        Name = name,
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 120,
    };

    private static NumericUpDown CreateNumeric(string name, decimal min, decimal max, int decimals = 0) => new()
    {
        Name = name,
        Minimum = min,
        Maximum = max,
        DecimalPlaces = decimals,
        Width = 120,
    };

    private static CheckBox CreateCheck(string name, string text) => new()
    {
        Name = name,
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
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
        table.Controls.Add(MakeLabel(labelName, labelText), 0, row);
        table.Controls.Add(control, 1, row);
    }

    private static void AddField(TableLayoutPanel table, int row, int col, string labelName, string labelText, Control control)
    {
        if (table.RowCount <= row)
        {
            table.RowCount = row + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        control.Margin = new Padding(3, 2, 3, 2);
        table.Controls.Add(MakeLabel(labelName, labelText), col, row);
        table.Controls.Add(control, col + 1, row);
    }

    private static void SetNud(NumericUpDown nud, decimal value)
        => nud.Value = Math.Clamp(value, nud.Minimum, nud.Maximum);

    private void LoadTrainer()
    {
        TB_OTName.Text = SAV.OT;
        TB_Rival.Text = SAV.RivalName;
        MT_TID.Text = SAV.TID16.ToString("00000");
        MT_SID.Text = SAV.SID16.ToString("00000");
        MT_Money.Text = SAV.Money.ToString();
        CB_Gender.SelectedIndex = SAV.Gender;
        CB_Language.SelectedValue = SAV.Language;

        SetNud(NUD_RegionCode, Trainer.RegionCode);
        SetNud(NUD_Badge, Trainer.BadgeCount);
        SetNud(NUD_TrainerView, Trainer.TrainerView);
        SetNud(NUD_BodyType, Trainer.BodyType);
        SetNud(NUD_Fashion, Trainer.Fashion);
        SetNud(NUD_StarterType, Trainer.StarterType);
        SetNud(NUD_FollowIndex, Trainer.FollowIndex);
        CHK_DSPlayer.Checked = Trainer.DSPlayer;

        MT_Hours.Text = SAV.PlayedHours.ToString();
        MT_Minutes.Text = SAV.PlayedMinutes.ToString();
        MT_Seconds.Text = SAV.PlayedSeconds.ToString();

        SetNud(NUD_ZoneID, SAV.ZoneID);
        SetNud(NUD_GridX, Trainer.X);
        SetNud(NUD_GridY, Trainer.Y);
        SetNud(NUD_Height, (decimal)Trainer.Height);
        SetNud(NUD_Rotation, (decimal)Trainer.Rotation);
        SetNud(NUD_TimeScale, (decimal)SAV.TimeScale);

        SetNud(NUD_TextSpeed, Trainer.TextSpeed);
        SetNud(NUD_WindowType, Trainer.WindowType);
        SetNud(NUD_MoveAnimations, Trainer.MoveAnimations);
        SetNud(NUD_BattleRule, Trainer.BattleRule);
        SetNud(NUD_PartyBox, Trainer.PartyBox);
        SetNud(NUD_InputMode, Trainer.InputMode);
        SetNud(NUD_CameraUpDown, Trainer.CameraUpDown);
        SetNud(NUD_CameraLeftRight, Trainer.CameraLeftRight);
        SetNud(NUD_VolumeBGM, Trainer.VolumeBGM);
        SetNud(NUD_VolumeSE, Trainer.VolumeSE);
        SetNud(NUD_VolumeVoice, Trainer.VolumeVoice);
        CHK_IsKanji.Checked = Trainer.IsKanji;
        CHK_RegistNickname.Checked = Trainer.RegistNickname;
        CHK_GyroSensor.Checked = Trainer.GyroSensor;
        CHK_CameraShakeOfFossil.Checked = Trainer.CameraShakeOfFossil;
        CHK_AutoReport.Checked = Trainer.AutoReport;
        CHK_ShowNicknames.Checked = Trainer.ShowNicknames;

        // lumi data is read-only; show the mod save version for reference only.
        L_LumiInfo.Text = $"Relumi data version: {SAV.LumiData.MainVersion} (read-only)";
    }

    private void SaveTrainer()
    {
        // Only changed values reach JSON; the setters keep missing fields and untouched types intact.
        if (SAV.OT != TB_OTName.Text)
            SAV.OT = TB_OTName.Text;
        if (SAV.RivalName != TB_Rival.Text)
            SAV.RivalName = TB_Rival.Text;

        SAV.TID16 = (ushort)Util.ToUInt32(MT_TID.Text);
        SAV.SID16 = (ushort)Util.ToUInt32(MT_SID.Text);
        SAV.Money = Util.ToUInt32(MT_Money.Text);
        SAV.Gender = (byte)CB_Gender.SelectedIndex;
        SAV.Language = WinFormsUtil.GetIndex(CB_Language);

        Trainer.RegionCode = (int)NUD_RegionCode.Value;
        Trainer.BadgeCount = (int)NUD_Badge.Value;
        Trainer.TrainerView = (int)NUD_TrainerView.Value;
        Trainer.BodyType = (int)NUD_BodyType.Value;
        Trainer.Fashion = (int)NUD_Fashion.Value;
        Trainer.StarterType = (int)NUD_StarterType.Value;
        Trainer.FollowIndex = (int)NUD_FollowIndex.Value;
        Trainer.DSPlayer = CHK_DSPlayer.Checked;

        SAV.PlayedHours = ushort.TryParse(MT_Hours.Text, out var hours) ? hours : 0;
        SAV.PlayedMinutes = (ushort.TryParse(MT_Minutes.Text, out var minutes) ? minutes : 0) % 60;
        SAV.PlayedSeconds = (ushort.TryParse(MT_Seconds.Text, out var seconds) ? seconds : 0) % 60;

        SAV.ZoneID = (short)NUD_ZoneID.Value;
        Trainer.X = (int)NUD_GridX.Value;
        Trainer.Y = (int)NUD_GridY.Value;
        Trainer.Height = (float)NUD_Height.Value;
        Trainer.Rotation = (float)NUD_Rotation.Value;
        SAV.TimeScale = (float)NUD_TimeScale.Value;

        Trainer.TextSpeed = (int)NUD_TextSpeed.Value;
        Trainer.WindowType = (int)NUD_WindowType.Value;
        Trainer.MoveAnimations = (int)NUD_MoveAnimations.Value;
        Trainer.BattleRule = (int)NUD_BattleRule.Value;
        Trainer.PartyBox = (int)NUD_PartyBox.Value;
        Trainer.InputMode = (int)NUD_InputMode.Value;
        Trainer.CameraUpDown = (int)NUD_CameraUpDown.Value;
        Trainer.CameraLeftRight = (int)NUD_CameraLeftRight.Value;
        Trainer.VolumeBGM = (int)NUD_VolumeBGM.Value;
        Trainer.VolumeSE = (int)NUD_VolumeSE.Value;
        Trainer.VolumeVoice = (int)NUD_VolumeVoice.Value;
        Trainer.IsKanji = CHK_IsKanji.Checked;
        Trainer.RegistNickname = CHK_RegistNickname.Checked;
        Trainer.GyroSensor = CHK_GyroSensor.Checked;
        Trainer.CameraShakeOfFossil = CHK_CameraShakeOfFossil.Checked;
        Trainer.AutoReport = CHK_AutoReport.Checked;
        Trainer.ShowNicknames = CHK_ShowNicknames.Checked;
    }

    private void Change255(object? sender, EventArgs e)
    {
        if (sender is not MaskedTextBox box)
            return;
        if (box.Text.Length == 0)
            box.Text = "0";
        if (Util.ToInt32(box.Text) > 255)
            box.Text = "255";
    }

    private void B_Cancel_Click(object? sender, EventArgs e) => Close();

    private void B_Save_Click(object? sender, EventArgs e)
    {
        SaveTrainer();
        Origin.CopyChangesFrom(SAV);
        Close();
    }
}
