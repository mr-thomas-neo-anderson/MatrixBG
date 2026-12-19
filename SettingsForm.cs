// Copyright (c) 2026 Thomas (NEO) Anderson. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using StringSet = System.Collections.Generic.HashSet<string>;
using StringList = System.Collections.Generic.List<string>;

public class SettingsForm : Form
{
    class MonitorListItem
    {
        public string DeviceName;
        public string DisplayText;
        public override string ToString() { return DisplayText; }
    }

    class ProfileComboItem
    {
        public MatrixProfile Profile;
        public bool IsRu;
        public override string ToString()
        {
            string tag = Profile.IsBuiltIn
                ? (IsRu ? "[Встроенный] " : "[Built-in] ")
                : (IsRu ? "[Мой] " : "[Custom] ");
            return tag + Profile.Name;
        }
    }

    readonly string exePath;
    readonly string appName = "MatrixWallpaper";
    readonly WallConfig cfg;

    Thread wallThread;
    MatrixHost wallHost;

    Label lblStatus;
    Button btnAbout;
    Button btnLangRu;
    Button btnLangEn;
    Button btnToggle;

    Label lblProfileTitle;
    ComboBox cmbProfiles;
    Button btnNewProfile;
    Button btnDeleteProfile;
    Label lblProfileHint;
    bool updatingProfileUi = false;

    CheckBox chkAutoStart;
    CheckBox chkTrayOnClose;
    CheckBox chkOverIcons;
    Label lblMonitors;
    CheckBox chkSelectAllMonitors;
    CheckBox chkDeselectAllMonitors;
    CheckedListBox clbMonitors;
    bool updatingMonitorUi = false;

    Label lblCharsetTitle;
    ComboBox cmbCharset;
    Label lblWord;
    TextBox txtWord;
    Button btnClearWord;
    Label lblWordSpeedTitle, lblWordSpeedVal; TrackBar tbWordSpeed;
    System.Windows.Forms.Timer wordSaveTimer;

    Label lblDensityTitle, lblDensityVal; TrackBar tbDensity;
    Label lblTrailTitle, lblTrailVal; TrackBar tbTrail;
    Label lblIntensityTitle, lblIntensityVal; TrackBar tbIntensity;
    Label lblContrastTitle, lblContrastVal; TrackBar tbContrast;
    Label lblSpeedTitle, lblSpeedVal; TrackBar tbSpeed;
    Label lblFontSizeTitle, lblFontSizeVal; TrackBar tbFontSize;
    Label lblMutationTitle, lblMutationVal; TrackBar tbMutation;
    Label lblGlowTitle, lblGlowVal; TrackBar tbGlow;
    Label lblFpsTitle;
    ComboBox cmbTargetFps;
    Label lblAnimModeTitle;
    ComboBox cmbAnimMode;
    System.Collections.Generic.List<int> currentFpsOptions = new System.Collections.Generic.List<int>();

    int GetMaxMonitorHz()
    {
        int maxHz = 60;
        try
        {
            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                if (cfg.SelectedMonitors != null && cfg.SelectedMonitors.Count > 0)
                {
                    bool selected = false;
                    for (int j = 0; j < cfg.SelectedMonitors.Count; j++)
                    {
                        if (string.Equals(cfg.SelectedMonitors[j], screens[i].DeviceName, StringComparison.OrdinalIgnoreCase))
                        {
                            selected = true;
                            break;
                        }
                    }
                    if (!selected) continue;
                }
                int hz = NativeMethods.GetMonitorRefreshRate(screens[i].DeviceName);
                if (hz > maxHz) maxHz = hz;
            }
        }
        catch { }
        return Math.Max(30, maxHz);
    }

    int DetectRecommendedFps(int maxHz)
    {
        int cores = Environment.ProcessorCount;
        bool isBattery = (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline);
        if (isBattery) return 30;
        if (maxHz >= 60 && cores >= 4) return 60;
        return 30;
    }

    System.Collections.Generic.List<int> BuildFpsOptionsList(int maxHz)
    {
        var list = new System.Collections.Generic.List<int>();
        list.Add(0);  // Авто (Рекомендуется)
        list.Add(-1); // Максимум (Герцовка каждого монитора)
        int[] presets = new int[] { 24, 30, 60, 120, 144, 240 };
        for (int i = 0; i < presets.Length; i++)
        {
            if (presets[i] < maxHz)
                list.Add(presets[i]);
        }
        return list;
    }

    NotifyIcon trayIcon;
    Icon trayIconHandle;
    ToolStripMenuItem trayOpenItem;
    ToolStripMenuItem trayToggleItem;
    ToolStripMenuItem trayExitItem;
    bool allowClose = false;
    bool closingToTray = false;

    bool IsRu { get { return cfg.Language == "ru"; } }

    public SettingsForm(string exePath, bool startMinimized)
    {
        this.exePath = exePath;
        this.cfg = WallConfig.Load();

        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.StartPosition = FormStartPosition.CenterScreen;
        this.ClientSize = new Size(740, 676);
        this.Padding = new Padding(1);
        this.BackColor = Color.FromArgb(8, 11, 8);
        this.ForeColor = Color.FromArgb(50, 255, 90);
        this.Font = new Font("Consolas", 9.5f);

        lblStatus = new Label();
        lblStatus.Location = new Point(20, 14);
        lblStatus.Size = new Size(360, 22);
        lblStatus.Font = new Font("Consolas", 10f, FontStyle.Bold);
        this.Controls.Add(lblStatus);

        btnAbout = new Button();
        btnAbout.Text = "[i]"; btnAbout.FlatAppearance.BorderColor = Color.FromArgb(35, 150, 55);
        btnAbout.Location = new Point(592, 12);
        btnAbout.Size = new Size(36, 24);
        btnAbout.FlatStyle = FlatStyle.Flat;
        btnAbout.Font = new Font("Consolas", 9f, FontStyle.Bold);
        btnAbout.BackColor = Color.FromArgb(12, 22, 12);
        btnAbout.ForeColor = Color.FromArgb(180, 255, 180);
        btnAbout.Cursor = Cursors.Hand;
        btnAbout.Click += delegate { ShowAboutDialog(); };
        this.Controls.Add(btnAbout);

        btnLangRu = new Button();
        btnLangRu.Text = "RU"; btnLangRu.FlatAppearance.BorderColor = Color.FromArgb(35, 150, 55);
        btnLangRu.Location = new Point(634, 12);
        btnLangRu.Size = new Size(36, 24);
        btnLangRu.FlatStyle = FlatStyle.Flat;
        btnLangRu.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        btnLangRu.Cursor = Cursors.Hand;
        btnLangRu.Click += delegate { SetLanguage("ru"); };
        this.Controls.Add(btnLangRu);

        btnLangEn = new Button();
        btnLangEn.Text = "EN"; btnLangEn.FlatAppearance.BorderColor = Color.FromArgb(35, 150, 55);
        btnLangEn.Location = new Point(674, 12);
        btnLangEn.Size = new Size(36, 24);
        btnLangEn.FlatStyle = FlatStyle.Flat;
        btnLangEn.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
        btnLangEn.Cursor = Cursors.Hand;
        btnLangEn.Click += delegate { SetLanguage("en"); };
        this.Controls.Add(btnLangEn);

        btnToggle = new Button();
        btnToggle.Location = new Point(20, 44);
        btnToggle.Size = new Size(690, 36);
        btnToggle.FlatStyle = FlatStyle.Flat;
        btnToggle.Font = new Font("Consolas", 10f, FontStyle.Bold);
        btnToggle.Cursor = Cursors.Hand;
        btnToggle.Click += OnToggleClick;
        this.Controls.Add(btnToggle);

        lblProfileTitle = new Label();
        lblProfileTitle.Location = new Point(20, 90);
        lblProfileTitle.Size = new Size(160, 22);
        lblProfileTitle.Font = new Font("Consolas", 9.5f, FontStyle.Bold);
        this.Controls.Add(lblProfileTitle);

        cmbProfiles = new ComboBox();
        cmbProfiles.Location = new Point(185, 88);
        cmbProfiles.Size = new Size(315, 25);
        cmbProfiles.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbProfiles.BackColor = Color.FromArgb(13, 19, 13);
        cmbProfiles.ForeColor = Color.FromArgb(70, 255, 105);
        cmbProfiles.SelectedIndexChanged += OnProfileSelected;
        this.Controls.Add(cmbProfiles);

        btnNewProfile = new Button();
        btnNewProfile.Location = new Point(508, 87);
        btnNewProfile.Size = new Size(105, 26);
        btnNewProfile.FlatStyle = FlatStyle.Flat;
        btnNewProfile.BackColor = Color.FromArgb(15, 55, 22);
        btnNewProfile.ForeColor = Color.White;
        btnNewProfile.Cursor = Cursors.Hand;
        btnNewProfile.Click += OnCreateProfileClick;
        this.Controls.Add(btnNewProfile);

        btnDeleteProfile = new Button();
        btnDeleteProfile.Location = new Point(620, 87);
        btnDeleteProfile.Size = new Size(90, 26);
        btnDeleteProfile.FlatStyle = FlatStyle.Flat;
        btnDeleteProfile.BackColor = Color.FromArgb(55, 16, 16);
        btnDeleteProfile.ForeColor = Color.White;
        btnDeleteProfile.Cursor = Cursors.Hand;
        btnDeleteProfile.Click += OnDeleteProfileClick;
        this.Controls.Add(btnDeleteProfile);

        lblProfileHint = new Label();
        lblProfileHint.Location = new Point(20, 117);
        lblProfileHint.Size = new Size(690, 18);
        lblProfileHint.Font = new Font("Consolas", 8.2f, FontStyle.Italic);
        lblProfileHint.ForeColor = Color.FromArgb(30, 165, 60);
        this.Controls.Add(lblProfileHint);

        // Левая колонка
        chkAutoStart = new CheckBox();
        chkAutoStart.Location = new Point(20, 144);
        chkAutoStart.Size = new Size(330, 23);
        chkAutoStart.Checked = IsAutoStartEnabled();
        chkAutoStart.CheckedChanged += delegate { SetAutoStart(chkAutoStart.Checked); };
        this.Controls.Add(chkAutoStart);

        chkTrayOnClose = new CheckBox();
        chkTrayOnClose.Location = new Point(20, 169);
        chkTrayOnClose.Size = new Size(330, 23);
        chkTrayOnClose.Checked = cfg.MinimizeToTrayOnClose;
        chkTrayOnClose.CheckedChanged += delegate
        {
            cfg.MinimizeToTrayOnClose = chkTrayOnClose.Checked;
            SaveConfigSafe();
        };
        this.Controls.Add(chkTrayOnClose);

        chkOverIcons = new CheckBox();
        chkOverIcons.Location = new Point(20, 194);
        chkOverIcons.Size = new Size(330, 23);
        chkOverIcons.Checked = cfg.OverIcons;
        chkOverIcons.CheckedChanged += delegate
        {
            if (updatingProfileUi) return;
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.OverIcons = chkOverIcons.Checked;
            SaveConfigSafe();
        };
        this.Controls.Add(chkOverIcons);

        lblMonitors = new Label();
        lblMonitors.Location = new Point(20, 224);
        lblMonitors.Size = new Size(340, 20);
        this.Controls.Add(lblMonitors);

        chkSelectAllMonitors = new CheckBox();
        chkSelectAllMonitors.Location = new Point(20, 246);
        chkSelectAllMonitors.Size = new Size(155, 22);
        chkSelectAllMonitors.CheckedChanged += OnSelectAllMonitorsChanged;
        this.Controls.Add(chkSelectAllMonitors);

        chkDeselectAllMonitors = new CheckBox();
        chkDeselectAllMonitors.Location = new Point(180, 246);
        chkDeselectAllMonitors.Size = new Size(170, 22);
        chkDeselectAllMonitors.CheckedChanged += OnDeselectAllMonitorsChanged;
        this.Controls.Add(chkDeselectAllMonitors);

        clbMonitors = new CheckedListBox();
        clbMonitors.Location = new Point(20, 270);
        clbMonitors.Size = new Size(330, 82);
        clbMonitors.CheckOnClick = true;
        clbMonitors.BorderStyle = BorderStyle.FixedSingle;
        clbMonitors.BackColor = Color.FromArgb(13, 19, 13);
        clbMonitors.ForeColor = Color.FromArgb(70, 255, 105);
        clbMonitors.ItemCheck += OnMonitorItemCheck;
        this.Controls.Add(clbMonitors);

        lblCharsetTitle = new Label();
        lblCharsetTitle.Location = new Point(20, 362);
        lblCharsetTitle.Size = new Size(330, 20);
        this.Controls.Add(lblCharsetTitle);

        cmbCharset = new ComboBox();
        cmbCharset.Location = new Point(20, 384);
        cmbCharset.Size = new Size(330, 25);
        cmbCharset.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbCharset.BackColor = Color.FromArgb(13, 19, 13);
        cmbCharset.ForeColor = Color.FromArgb(70, 255, 105);
        cmbCharset.SelectedIndexChanged += delegate
        {
            if (updatingProfileUi) return;
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.CharsetMode = Math.Max(0, cmbCharset.SelectedIndex);
            SaveConfigSafe();
        };
        this.Controls.Add(cmbCharset);

        wordSaveTimer = new System.Windows.Forms.Timer();
        wordSaveTimer.Interval = 300;
        wordSaveTimer.Tick += delegate
        {
            wordSaveTimer.Stop();
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.BgWord = txtWord.Text;
            SaveConfigSafe();
        };

        lblWord = new Label();
        lblWord.Location = new Point(20, 422);
        lblWord.Size = new Size(330, 20);
        this.Controls.Add(lblWord);
        txtWord = new TextBox();
        txtWord.Location = new Point(20, 444);
        txtWord.Size = new Size(238, 26);
        txtWord.BackColor = Color.FromArgb(13, 19, 13);
        txtWord.ForeColor = Color.FromArgb(70, 255, 105);
        txtWord.BorderStyle = BorderStyle.FixedSingle;
        txtWord.Text = cfg.BgWord;
        txtWord.TextChanged += delegate
        {
            if (updatingProfileUi) return;
            wordSaveTimer.Stop();
            wordSaveTimer.Start();
        };
        this.Controls.Add(txtWord);
        btnClearWord = new Button();
        btnClearWord.Location = new Point(264, 443);
        btnClearWord.Size = new Size(86, 26);
        btnClearWord.FlatStyle = FlatStyle.Flat;
        btnClearWord.BackColor = Color.FromArgb(18, 30, 18);
        btnClearWord.ForeColor = Color.White;
        btnClearWord.Click += delegate
        {
            if (!EnsureEditableProfile()) return;
            wordSaveTimer.Stop();
            updatingProfileUi = true;
            txtWord.Text = "";
            updatingProfileUi = false;
            cfg.BgWord = "";
            SaveConfigSafe();
        };
        this.Controls.Add(btnClearWord);

        int initWordSpd = (cfg.WordRevealSpeed >= 1 && cfg.WordRevealSpeed <= 100) ? cfg.WordRevealSpeed : 50;
        AddSlider(20, 472, 330, initWordSpd, 0, 100, "%", out lblWordSpeedTitle, out tbWordSpeed, out lblWordSpeedVal);
        tbWordSpeed.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.WordRevealSpeed = tbWordSpeed.Value;
            lblWordSpeedVal.Text = cfg.WordRevealSpeed + "%";
            SaveConfigSafe();
        };
        AddSlider(20, 538, 330, cfg.MutationRate, 0, 100, "%", out lblMutationTitle, out tbMutation, out lblMutationVal);
        tbMutation.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.MutationRate = tbMutation.Value;
            lblMutationVal.Text = cfg.MutationRate + "%";
            SaveConfigSafe();
        };
        AddSlider(20, 604, 330, cfg.Glow, 0, 100, "%", out lblGlowTitle, out tbGlow, out lblGlowVal);
        tbGlow.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.Glow = tbGlow.Value;
            lblGlowVal.Text = cfg.Glow + "%";
            SaveConfigSafe();
        };
        // Правая колонка
        AddSlider(375, 144, 335, cfg.Density, 0, 100, "%", out lblDensityTitle, out tbDensity, out lblDensityVal);
        tbDensity.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.Density = tbDensity.Value;
            lblDensityVal.Text = cfg.Density + "%";
            SaveConfigSafe();
        };
        AddSlider(375, 212, 335, cfg.TrailLength, 0, 100, "%", out lblTrailTitle, out tbTrail, out lblTrailVal);
        tbTrail.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.TrailLength = tbTrail.Value;
            lblTrailVal.Text = cfg.TrailLength + "%";
            SaveConfigSafe();
        };
        AddSlider(375, 280, 335, cfg.Intensity, 0, 100, "%", out lblIntensityTitle, out tbIntensity, out lblIntensityVal);
        tbIntensity.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.Intensity = tbIntensity.Value;
            lblIntensityVal.Text = cfg.Intensity + "%";
            SaveConfigSafe();
        };
        AddSlider(375, 348, 335, cfg.TrailContrast, 0, 100, "%", out lblContrastTitle, out tbContrast, out lblContrastVal);
        tbContrast.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.TrailContrast = tbContrast.Value;
            lblContrastVal.Text = cfg.TrailContrast + "%";
            SaveConfigSafe();
        };
        AddSlider(375, 416, 335, cfg.Speed, 0, 100, "%", out lblSpeedTitle, out tbSpeed, out lblSpeedVal);
        tbSpeed.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.Speed = tbSpeed.Value;
            lblSpeedVal.Text = cfg.Speed + "%";
            SaveConfigSafe();
        };
        int initFontSize = (cfg.FontSize >= 8 && cfg.FontSize <= 36) ? cfg.FontSize : 16;
        AddSlider(375, 484, 335, initFontSize, 8, 36, " px", out lblFontSizeTitle, out tbFontSize, out lblFontSizeVal);
        tbFontSize.TickFrequency = 4;
        tbFontSize.Scroll += delegate
        {
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.FontSize = tbFontSize.Value;
            lblFontSizeVal.Text = cfg.FontSize + " px";
            SaveConfigSafe();
        };
        lblFpsTitle = new Label();
        lblFpsTitle.Location = new Point(375, 552);
        lblFpsTitle.Size = new Size(335, 20);
        lblFpsTitle.ForeColor = Color.FromArgb(45, 220, 80);
        this.Controls.Add(lblFpsTitle);

        cmbTargetFps = new ComboBox();
        cmbTargetFps.Location = new Point(375, 574);
        cmbTargetFps.Size = new Size(335, 25);
        cmbTargetFps.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbTargetFps.BackColor = Color.FromArgb(13, 19, 13);
        cmbTargetFps.ForeColor = Color.FromArgb(70, 255, 105);
        cmbTargetFps.SelectedIndexChanged += delegate
        {
            if (updatingProfileUi) return;
            int idx = cmbTargetFps.SelectedIndex;
            if (idx >= 0 && idx < currentFpsOptions.Count)
            {
                cfg.TargetFps = currentFpsOptions[idx];
                SaveConfigSafe();
            }
        };
        this.Controls.Add(cmbTargetFps);

        lblAnimModeTitle = new Label();
        lblAnimModeTitle.Location = new Point(375, 608);
        lblAnimModeTitle.Size = new Size(335, 20);
        lblAnimModeTitle.ForeColor = Color.FromArgb(45, 220, 80);
        this.Controls.Add(lblAnimModeTitle);

        cmbAnimMode = new ComboBox();
        cmbAnimMode.Location = new Point(375, 630);
        cmbAnimMode.Size = new Size(335, 25);
        cmbAnimMode.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbAnimMode.BackColor = Color.FromArgb(13, 19, 13);
        cmbAnimMode.ForeColor = Color.FromArgb(70, 255, 105);
        cmbAnimMode.SelectedIndexChanged += delegate
        {
            if (updatingProfileUi) return;
            if (!EnsureEditableProfile()) { SyncUiFromConfig(); return; }
            cfg.AnimationMode = Math.Max(0, cmbAnimMode.SelectedIndex);
            if (lblTrailTitle != null)
                lblTrailTitle.Text = (cfg.AnimationMode == 1) ? (IsRu ? "Время затухания:" : "Fade duration:") : (IsRu ? "Длина шлейфа:" : "Trail length:");
            SaveConfigSafe();
        };
        this.Controls.Add(cmbAnimMode);

        InitTray();
        ApplyLanguage();
        if (startMinimized)
        {
            StartWallpaper();
            NativeMethods.PostMessage(this.Handle, NativeMethods.WM_SYSCOMMAND, (IntPtr)NativeMethods.SC_MINIMIZE, IntPtr.Zero);
            this.ShowInTaskbar = false;
        }
        UpdateStatusUI();
    }
    bool EnsureEditableProfile()
    {
        if (!cfg.ActiveProfileIsBuiltIn)
            return true;
        bool ru = IsRu;
        string msg = ru
        ? "Выбран предопределённый профиль — его изменение запрещено.\nСоздать на его основе новый пользовательский профиль?"
        : "A built-in profile is active and cannot be modified.\nCreate a new custom profile based on it?";
        string cap = ru ? "Предопределённый профиль" : "Built-in Profile";
        if (MessageBox.Show(this, msg, cap, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            CreateCustomProfileFromCurrent();
            return !cfg.ActiveProfileIsBuiltIn;
        }
        return false;
    }
    void CreateCustomProfileFromCurrent()
    {
        bool ru = IsRu;
        string defaultName = (ru ? "Мой профиль " : "My Profile ") + (cfg.UserProfiles.Count + 1);
        string name = PromptProfileName(
        ru ? "Новый пользовательский профиль" : "New Custom Profile",
        ru ? "Введите название профиля:" : "Enter profile name:",
        defaultName);
        if (string.IsNullOrWhiteSpace(name))
            return;
        name = name.Trim();
        var builtIns = MatrixProfile.GetBuiltInProfiles(ru);
        for (int i = 0; i < builtIns.Count; i++)
        {
            if (string.Equals(builtIns[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                name += " (Custom)";
                break;
            }
        }
        for (int i = 0; i < cfg.UserProfiles.Count; i++)
        {
            if (string.Equals(cfg.UserProfiles[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this,
                ru ? "Профиль с таким именем уже существует." : "A profile with this name already exists.",
                ru ? "Ошибка" : "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        MatrixProfile cur = new MatrixProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            IsBuiltIn = false,
            Speed = cfg.Speed,
            Density = cfg.Density,
            TrailLength = cfg.TrailLength,
            TrailContrast = cfg.TrailContrast,
            Intensity = cfg.Intensity,
            FontSize = cfg.FontSize,
            CharsetMode = cfg.CharsetMode,
            AnimationMode = cfg.AnimationMode,
            MutationRate = cfg.MutationRate,
            Glow = cfg.Glow,
            BgWord = cfg.BgWord ?? "",
            WordRevealSpeed = cfg.WordRevealSpeed,
            OverIcons = cfg.OverIcons
        };
        cfg.UserProfiles.Add(cur);
        cfg.ApplyProfile(cur);
        SaveConfigSafe();
        PopulateProfilesCombo();
    }
    string PromptProfileName(string title, string labelText, string defaultVal)
    {
        using (Form dlg = new Form())
        {
            dlg.Text = title;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.ClientSize = new Size(340, 125);
            dlg.BackColor = Color.FromArgb(8, 11, 8);
            dlg.ForeColor = Color.FromArgb(70, 255, 105);
            dlg.Font = new Font("Consolas", 9.5f);

            Label lbl = new Label { Text = labelText, Location = new Point(15, 14), Size = new Size(310, 20) };
            TextBox tb = new TextBox
            {
                Text = defaultVal,
                Location = new Point(15, 40),
                Size = new Size(310, 25),
                BackColor = Color.FromArgb(30, 38, 30),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            Button btnOk = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(155, 80), Size = new Size(80, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(15, 65, 25), ForeColor = Color.White };
            Button btnCancel = new Button { Text = IsRu ? "Отмена" : "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(245, 80), Size = new Size(80, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(50, 50, 50), ForeColor = Color.White };
            dlg.Controls.Add(lbl);
            dlg.Controls.Add(tb);
            dlg.Controls.Add(btnOk);
            dlg.Controls.Add(btnCancel);
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            return (dlg.ShowDialog(this) == DialogResult.OK) ? tb.Text : null;
        }
    }

    void OnCreateProfileClick(object sender, EventArgs e)
    {
        CreateCustomProfileFromCurrent();
    }
    void OnDeleteProfileClick(object sender, EventArgs e)
    {
        if (cfg.ActiveProfileIsBuiltIn) return;
        bool ru = IsRu;
        string msg = ru
            ? string.Format("Удалить пользовательский профиль «{0}»?", cfg.ActiveProfileName)
            : string.Format("Delete custom profile '{0}'?", cfg.ActiveProfileName);

        if (MessageBox.Show(this, msg, ru ? "Удаление профиля" : "Delete Profile",
        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        for (int i = cfg.UserProfiles.Count - 1; i >= 0; i--)
        {
            if (string.Equals(cfg.UserProfiles[i].Name, cfg.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
            {
                cfg.UserProfiles.RemoveAt(i);
                break;
            }
        }
        var builtIns = MatrixProfile.GetBuiltInProfiles(ru);
        cfg.ApplyProfile(builtIns[0]);
        SaveConfigSafe();
        PopulateProfilesCombo();
        SyncUiFromConfig();
    }
    void OnProfileSelected(object sender, EventArgs e)
    {
        if (updatingProfileUi) return;
        ProfileComboItem item = cmbProfiles.SelectedItem as ProfileComboItem;
        if (item == null) return;
        cfg.ApplyProfile(item.Profile);
        SaveConfigSafe();
        SyncUiFromConfig();
        UpdateProfileButtonsState();
    }
    void PopulateProfilesCombo()
    {
        updatingProfileUi = true;
        try
        {
            bool ru = IsRu;
            cmbProfiles.Items.Clear();
            var builtIns = MatrixProfile.GetBuiltInProfiles(ru);
            int selectIdx = 0;
            for (int i = 0; i < builtIns.Count; i++)
            {
                cmbProfiles.Items.Add(new ProfileComboItem { Profile = builtIns[i], IsRu = ru });
                if (cfg.ActiveProfileIsBuiltIn &&
                string.Equals(builtIns[i].Id, cfg.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                {
                    selectIdx = cmbProfiles.Items.Count - 1;
                }
            }
            if (cfg.UserProfiles != null)
            {
                for (int i = 0; i < cfg.UserProfiles.Count; i++)
                {
                    cmbProfiles.Items.Add(new ProfileComboItem { Profile = cfg.UserProfiles[i], IsRu = ru });
                    if (!cfg.ActiveProfileIsBuiltIn &&
                    string.Equals(cfg.UserProfiles[i].Name, cfg.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
                    {
                        selectIdx = cmbProfiles.Items.Count - 1;
                    }
                }
            }
            if (cmbProfiles.Items.Count > 0)
                cmbProfiles.SelectedIndex = selectIdx;
            UpdateProfileButtonsState();
        }
        finally
        {
            updatingProfileUi = false;
        }
    }
    void UpdateProfileButtonsState()
    {
        bool ru = IsRu;
        bool isBuiltIn = cfg.ActiveProfileIsBuiltIn;
        btnDeleteProfile.Enabled = !isBuiltIn;
        btnDeleteProfile.BackColor = isBuiltIn ? Color.FromArgb(40, 40, 40) : Color.FromArgb(65, 18, 18);
        lblProfileHint.Text = isBuiltIn
        ? (ru ? "# READ-ONLY: нажмите [+ СОЗДАТЬ] для клонирования профиля"
        : "# READ-ONLY: click [+ CREATE] to clone profile")
        : (ru ? "# RW-MODE: автосохранение изменений в конфиг"
        : "# RW-MODE: changes auto-saved to config");
    }
    void SyncUiFromConfig()
    {
        updatingProfileUi = true;
        try
        {
            chkOverIcons.Checked = cfg.OverIcons;
            tbDensity.Value = Clamp(cfg.Density, tbDensity.Minimum, tbDensity.Maximum);
            lblDensityVal.Text = tbDensity.Value + "%";
            tbTrail.Value = Clamp(cfg.TrailLength, tbTrail.Minimum, tbTrail.Maximum);
            lblTrailVal.Text = tbTrail.Value + "%";
            if (lblTrailTitle != null)
                lblTrailTitle.Text = (cfg.AnimationMode == 1) ? (IsRu ? "Время затухания:" : "Fade duration:") : (IsRu ? "Длина шлейфа:" : "Trail length:");
            tbIntensity.Value = Clamp(cfg.Intensity, tbIntensity.Minimum, tbIntensity.Maximum);
            lblIntensityVal.Text = tbIntensity.Value + "%";
            tbContrast.Value = Clamp(cfg.TrailContrast, tbContrast.Minimum, tbContrast.Maximum);
            lblContrastVal.Text = tbContrast.Value + "%";
            tbSpeed.Value = Clamp(cfg.Speed, tbSpeed.Minimum, tbSpeed.Maximum);
            lblSpeedVal.Text = tbSpeed.Value + "%";
            tbFontSize.Value = Clamp(cfg.FontSize, tbFontSize.Minimum, tbFontSize.Maximum);
            lblFontSizeVal.Text = tbFontSize.Value + " px";
            tbMutation.Value = Clamp(cfg.MutationRate, tbMutation.Minimum, tbMutation.Maximum);
            lblMutationVal.Text = tbMutation.Value + "%";
            tbGlow.Value = Clamp(cfg.Glow, tbGlow.Minimum, tbGlow.Maximum);
            lblGlowVal.Text = tbGlow.Value + "%";
            if (cmbAnimMode != null && cmbAnimMode.Items.Count > 0)
                cmbAnimMode.SelectedIndex = Clamp(cfg.AnimationMode, 0, cmbAnimMode.Items.Count - 1);
            if (cmbCharset.Items.Count > 0)
                cmbCharset.SelectedIndex = Clamp(cfg.CharsetMode, 0, cmbCharset.Items.Count - 1);
            txtWord.Text = cfg.BgWord ?? "";
            tbWordSpeed.Value = Clamp(cfg.WordRevealSpeed, tbWordSpeed.Minimum, tbWordSpeed.Maximum);
            lblWordSpeedVal.Text = tbWordSpeed.Value + "%";
            if (cmbTargetFps != null && currentFpsOptions.Count > 0)
            {
                int fpsIdx = 0;
                for (int i = 0; i < currentFpsOptions.Count; i++)
                {
                    if (currentFpsOptions[i] == cfg.TargetFps) { fpsIdx = i; break; }
                }
                cmbTargetFps.SelectedIndex = fpsIdx;
            }
        }
        finally
        {
            updatingProfileUi = false;
        }
    }
    static int Clamp(int v, int min, int max)
    {
        return (v < min) ? min : ((v > max) ? max : v);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_CLOSE && !allowClose && cfg.MinimizeToTrayOnClose)
        {
            closingToTray = true;
            NativeMethods.PostMessage(this.Handle, NativeMethods.WM_SYSCOMMAND, (IntPtr)NativeMethods.SC_MINIMIZE, IntPtr.Zero);
            return;
        }
        if (m.Msg == NativeMethods.WM_SYSCOMMAND)
        {
            int cmd = m.WParam.ToInt32() & 0xFFF0;
            if (cmd == NativeMethods.SC_CLOSE && !allowClose && cfg.MinimizeToTrayOnClose)
            {
                closingToTray = true;
                NativeMethods.PostMessage(this.Handle, NativeMethods.WM_SYSCOMMAND, (IntPtr)NativeMethods.SC_MINIMIZE, IntPtr.Zero);
                return;
            }
            if (cmd == NativeMethods.SC_MINIMIZE || cmd == NativeMethods.SC_RESTORE || cmd == NativeMethods.SC_MAXIMIZE)
            {
                NativeMethods.SendAllWallpapersToBottom();
            }
        }
        base.WndProc(ref m);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (Pen pBorder = new Pen(Color.FromArgb(35, 150, 55), 1))
        using (Pen pSep = new Pen(Color.FromArgb(22, 95, 38), 1))
        {
            e.Graphics.DrawRectangle(pBorder, 0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1);
            e.Graphics.DrawLine(pSep, 20, 138, this.ClientSize.Width - 20, 138);
            e.Graphics.DrawLine(pSep, 362, 146, 362, this.ClientSize.Height - 16);
        }
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        NativeMethods.SetWindowPos(this.Handle, NativeMethods.HWND_TOP, 0, 0, 0, 0, NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOACTIVATE);
    }
    void SetLanguage(string lang)
    {
        if (cfg.Language == lang) return;
        cfg.Language = lang;
        cfg.EnforceBuiltInIntegrity();
        SaveConfigSafe();
        ApplyLanguage();
    }
    void ApplyLanguage()
    {
        bool ru = IsRu;
        this.Text = ru ? "Matrix Wallpaper — Настройки" : "Matrix Wallpaper — Settings";
        lblProfileTitle.Text = ru ? "Профиль настроек:" : "Settings profile:";
        btnNewProfile.Text = ru ? "[+ СОЗДАТЬ]" : "[+ CREATE]"; btnNewProfile.FlatAppearance.BorderColor = Color.FromArgb(40, 180, 65);
        btnDeleteProfile.Text = ru ? "[× УДАЛИТЬ]" : "[× DELETE]"; btnDeleteProfile.FlatAppearance.BorderColor = Color.FromArgb(160, 45, 45);
        chkAutoStart.Text = ru ? "Запускать обои вместе с Windows" : "Start wallpaper with Windows";
        chkTrayOnClose.Text = ru ? "Сворачивать в трей при закрытии окна" : "Minimize to tray on close";
        chkOverIcons.Text = ru ? "Отображать поверх ярлыков" : "Display over desktop icons";
        lblMonitors.Text = ru ? "Мониторы для отображения:" : "Monitors to display on:";
        chkSelectAllMonitors.Text = ru ? "Выбрать все" : "Select all";
        chkDeselectAllMonitors.Text = ru ? "Снять выбор" : "Deselect all";
        lblCharsetTitle.Text = ru ? "Набор символов:" : "Character set:";
        if (lblAnimModeTitle != null && cmbAnimMode != null)
        {
            lblAnimModeTitle.Text = ru ? "Режим анимации:" : "Animation mode:";
            updatingProfileUi = true;
            try
            {
                cmbAnimMode.Items.Clear();
                cmbAnimMode.Items.Add(ru ? "Падающие потоки (Классика)" : "Falling streams (Classic)");
                cmbAnimMode.Items.Add(ru ? "Мерцающее поле (Вспышки на месте)" : "Twinkling field (Static flashes)");
                cmbAnimMode.SelectedIndex = Clamp(cfg.AnimationMode, 0, cmbAnimMode.Items.Count - 1);
            }
            finally
            {
                updatingProfileUi = false;
            }
        }
        updatingProfileUi = true;
        cmbCharset.Items.Clear();
        cmbCharset.Items.Add(ru ? "По умолчанию (Катакана + цифры)" : "Default (Katakana + Digits)");
        cmbCharset.Items.Add(ru ? "Фильм 1999 (Зеркальная катакана)" : "Movie 1999 (Mirrored Katakana)");
        cmbCharset.Items.Add(ru ? "Двоичный код (0 и 1)" : "Binary (0 and 1)");
        cmbCharset.Items.Add(ru ? "Хакерский (Hex / ASCII)" : "Hacker (Hex / ASCII)");
        updatingProfileUi = false;
        lblDensityTitle.Text = ru ? "Плотность:" : "Density:";
        lblTrailTitle.Text = (cfg.AnimationMode == 1) ? (ru ? "Время затухания:" : "Fade duration:") : (ru ? "Длина шлейфа:" : "Trail length:");
        lblIntensityTitle.Text = ru ? "Яркость:" : "Brightness:";
        lblContrastTitle.Text = ru ? "Контраст:" : "Contrast:";
        lblSpeedTitle.Text = ru ? "Интенсивность:" : "Intensity:";
        lblFontSizeTitle.Text = ru ? "Размер символов:" : "Character size:";
        lblMutationTitle.Text = ru ? "Мутация символов:" : "Glyph mutation:";
        lblGlowTitle.Text = ru ? "Неоновое свечение (Glow):" : "Neon glow:";
        if (lblFpsTitle != null && cmbTargetFps != null)
        {
            int maxHz = GetMaxMonitorHz();
            int recFps = DetectRecommendedFps(maxHz);
            currentFpsOptions = BuildFpsOptionsList(maxHz);
            lblFpsTitle.Text = ru ? "Лимит частоты кадров (FPS):" : "Frame rate limit (FPS):";
            updatingProfileUi = true;
            try
            {
                cmbTargetFps.Items.Clear();
                for (int i = 0; i < currentFpsOptions.Count; i++)
                {
                    int val = currentFpsOptions[i];
                    if (val == 0)
                    {
                        cmbTargetFps.Items.Add(ru
                            ? string.Format("Авто — {0} FPS ★ Рекомендуется (баланс GPU)", recFps)
                            : string.Format("Auto — {0} FPS ★ Recommended (GPU balance)", recFps));
                    }
                    else if (val == -1)
                    {
                        cmbTargetFps.Items.Add(ru
                            ? string.Format("Максимум — частота мониторов (до {0} FPS)", maxHz)
                            : string.Format("Maximum — monitors refresh rate (up to {0} FPS)", maxHz));
                    }
                    else if (val == recFps)
                    {
                        cmbTargetFps.Items.Add(ru
                            ? string.Format("{0} FPS ★ (Рекомендуется)", val)
                            : string.Format("{0} FPS ★ (Recommended)", val));
                    }
                    else if (val == maxHz)
                    {
                        cmbTargetFps.Items.Add(ru
                            ? string.Format("{0} FPS (Макс. частота монитора)", val)
                            : string.Format("{0} FPS (Monitor max Hz)", val));
                    }
                    else
                    {
                        cmbTargetFps.Items.Add(val + " FPS");
                    }
                }
                int sel = 0;
                for (int i = 0; i < currentFpsOptions.Count; i++)
                {
                    if (currentFpsOptions[i] == cfg.TargetFps || (cfg.TargetFps >= maxHz && currentFpsOptions[i] == -1)) { sel = i; break; }
                }
                cmbTargetFps.SelectedIndex = sel;
            }
            finally
            {
updatingProfileUi = false;
}
}
        lblWord.Text = ru ? "Слово на фоне (пусто — без слова):" : "Background word (empty — none):";
        if (lblWordSpeedTitle != null) lblWordSpeedTitle.Text = ru ? "Скорость формирования слова:" : "Word formation speed:";
        btnClearWord.Text = ru ? "[СБРОС]" : "[CLEAR]"; btnClearWord.FlatAppearance.BorderColor = Color.FromArgb(35, 150, 55);
        if (trayOpenItem != null)
            trayOpenItem.Text = ru ? "Открыть настройки" : "Open settings";
        if (trayExitItem != null)
            trayExitItem.Text = ru ? "Выход" : "Exit";
        btnLangRu.BackColor = ru ? Color.FromArgb(20, 95, 35) : Color.FromArgb(12, 22, 12);
        btnLangRu.ForeColor = ru ? Color.White : Color.FromArgb(150, 190, 150);
        btnLangEn.BackColor = !ru ? Color.FromArgb(20, 95, 35) : Color.FromArgb(12, 22, 12);
        btnLangEn.ForeColor = !ru ? Color.White : Color.FromArgb(150, 190, 150);
        PopulateProfilesCombo();
        PopulateMonitorsList();
        SyncUiFromConfig();
        UpdateStatusUI();
    }
    void PopulateMonitorsList()
    {
        updatingMonitorUi = true;
        try
        {
            bool ru = IsRu;
            clbMonitors.Items.Clear();
            Screen[] screens = Screen.AllScreens;
            bool selectAllByDefault = (cfg.SelectedMonitors == null);
            StringSet savedSet = selectAllByDefault
            ? new StringSet(StringComparer.OrdinalIgnoreCase)
            : new StringSet(cfg.SelectedMonitors, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < screens.Length; i++)
            {
                Screen sc = screens[i];
                string primaryTag = sc.Primary ? (ru ? " (Основной)" : " (Primary)") : "";
                string monWord = ru ? "Монитор" : "Monitor";
                string label = string.Format("{0} {1}{2} — {3}x{4}",
                monWord, i + 1, primaryTag, sc.Bounds.Width, sc.Bounds.Height);
                MonitorListItem item = new MonitorListItem
                {
                    DeviceName = sc.DeviceName,
                    DisplayText = label
                };
                bool isChecked = selectAllByDefault || savedSet.Contains(sc.DeviceName);
                clbMonitors.Items.Add(item, isChecked);
            }
            // Не перезаписываем конфиг при открытии
            UpdateSelectCheckboxesState();
        }
        finally
        {
            updatingMonitorUi = false;
        }
    }
    void OnSelectAllMonitorsChanged(object sender, EventArgs e)
    {
        if (updatingMonitorUi) return;
        if (!chkSelectAllMonitors.Checked)
        {
            UpdateSelectCheckboxesState();
            return;
        }
        updatingMonitorUi = true;
        try
        {
            for (int i = 0; i < clbMonitors.Items.Count; i++)
                clbMonitors.SetItemChecked(i, true);
            chkDeselectAllMonitors.Checked = false;
            SaveSelectedMonitorsFromList();
        }
        finally
        {
            updatingMonitorUi = false;
        }
    }
    void OnDeselectAllMonitorsChanged(object sender, EventArgs e)
    {
        if (updatingMonitorUi) return;
        if (!chkDeselectAllMonitors.Checked)
        {
            UpdateSelectCheckboxesState();
            return;
        }
        updatingMonitorUi = true;
        try
        {
            for (int i = 0; i < clbMonitors.Items.Count; i++)
                clbMonitors.SetItemChecked(i, false);
            chkSelectAllMonitors.Checked = false;
            SaveSelectedMonitorsFromList();
        }
        finally
        {
            updatingMonitorUi = false;
        }
    }
    void OnMonitorItemCheck(object sender, ItemCheckEventArgs e)
    {
        if (updatingMonitorUi) return;
        this.BeginInvoke((Action)delegate
        {
            updatingMonitorUi = true;
            try
            {
                UpdateSelectCheckboxesState();
                SaveSelectedMonitorsFromList();
            }
            finally
            {
                updatingMonitorUi = false;
            }
        });
    }
    void UpdateSelectCheckboxesState()
    {
        int total = clbMonitors.Items.Count;
        int checkedCount = clbMonitors.CheckedItems.Count;
        chkSelectAllMonitors.Checked = (total > 0 && checkedCount == total);
        chkDeselectAllMonitors.Checked = (checkedCount == 0);
    }
    void SaveSelectedMonitorsFromList()
    {
        StringList list = new StringList();
        for (int i = 0; i < clbMonitors.Items.Count; i++)
        {
            if (clbMonitors.GetItemChecked(i))
            {
                MonitorListItem item = clbMonitors.Items[i] as MonitorListItem;
                if (item != null)
                    list.Add(item.DeviceName);
            }
        }
        cfg.SelectedMonitors = list;
        SaveConfigSafe();
    }
    void SaveConfigSafe()
    {
        for (int i = 0; i < 3; i++)
        {
            try
            {
                cfg.Save();
                return;
            }
            catch
            {
                Thread.Sleep(15);
            }
        }
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (this.WindowState == FormWindowState.Minimized)
            this.Hide();
    }
    bool IsWallpaperRunning()
    {
        return (wallThread != null && wallThread.IsAlive && wallHost != null);
    }
    void StartWallpaper()
    {
        if (IsWallpaperRunning()) return;
        ManualResetEvent ready = new ManualResetEvent(false);
        wallThread = new Thread(delegate ()
        {
            MatrixHost host = new MatrixHost();
            wallHost = host;
            ready.Set();
            Application.Run(host);
        });
        wallThread.SetApartmentState(ApartmentState.STA);
        wallThread.IsBackground = true;
        wallThread.Priority = ThreadPriority.AboveNormal;
        wallThread.Start();
        ready.WaitOne(1000);
    }
    void StopWallpaper()
    {
        MatrixHost host = wallHost;
        wallHost = null;
        if (host != null)
        {
            try
            {
                host.RequestStop();
            }
            catch { }
        }
        if (wallThread != null && wallThread.IsAlive)
        {
            wallThread.Join(400);
            wallThread = null;
        }
    }
    void InitTray()
    {
        trayIconHandle = Icon.ExtractAssociatedIcon(exePath);
        this.Icon = trayIconHandle;
        ContextMenuStrip menu = new ContextMenuStrip();
        trayOpenItem = new ToolStripMenuItem();
        trayOpenItem.Click += delegate { RestoreFromTray(); };
        trayToggleItem = new ToolStripMenuItem();
        trayToggleItem.Click += OnToggleClick;
        trayExitItem = new ToolStripMenuItem();
        trayExitItem.Click += delegate
        {
            allowClose = true;
            StopWallpaper();
            CleanupTray();
            Application.Exit();
        };
        menu.Items.Add(trayOpenItem);
        menu.Items.Add(trayToggleItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(trayExitItem);
        trayIcon = new NotifyIcon();
        trayIcon.Icon = trayIconHandle;
        trayIcon.Text = "Matrix Wallpaper";
        trayIcon.ContextMenuStrip = menu;
        trayIcon.Visible = true;
        trayIcon.MouseClick += delegate (object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) RestoreFromTray();
        };
    }
    void CleanupTray()
    {
        if (trayIcon != null)
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayIcon = null;
        }
        if (trayIconHandle != null)
        {
            trayIconHandle.Dispose();
            trayIconHandle = null;
        }
    }
    void RestoreFromTray()
    {
        NativeMethods.SendAllWallpapersToBottom();
        PopulateMonitorsList();
        if (!this.ShowInTaskbar) this.ShowInTaskbar = true;
        this.Show();
        this.WindowState = FormWindowState.Normal;
        this.Activate();
        UpdateStatusUI();
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (this.WindowState == FormWindowState.Minimized)
        {
            NativeMethods.SendAllWallpapersToBottom();
            if (closingToTray)
            {
                closingToTray = false;
                System.Windows.Forms.Timer hideTmr = new System.Windows.Forms.Timer();
                hideTmr.Interval = 165;
                hideTmr.Tick += delegate
                {
                    hideTmr.Stop();
                    hideTmr.Dispose();
                    if (this.WindowState == FormWindowState.Minimized)
                        this.Hide();
                };
                hideTmr.Start();
            }
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!allowClose && cfg.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            this.Hide();
            NativeMethods.SendAllWallpapersToBottom();
            return;
        }
        this.Hide();
        if (trayIcon != null) trayIcon.Visible = false;
        if (wordSaveTimer != null)
        {
            wordSaveTimer.Stop();
            wordSaveTimer.Dispose();
        }
        StopWallpaper();
        CleanupTray();
        base.OnFormClosing(e);
    }
    void AddSlider(int left, int top, int width, int initial, int min, int max, string unit, out Label titleLbl, out TrackBar tb, out Label valLbl)
    {
        int clamped = Math.Max(min, Math.Min(max, initial));
        titleLbl = new Label();
        titleLbl.Location = new Point(left, top);
        titleLbl.Size = new Size(width - 75, 20);
        this.Controls.Add(titleLbl);
        valLbl = new Label();
        valLbl.Text = clamped + unit;
        valLbl.Location = new Point(left + width - 70, top);
        valLbl.Size = new Size(70, 20);
        valLbl.TextAlign = ContentAlignment.MiddleRight;
        this.Controls.Add(valLbl);
        tb = new TrackBar();
        tb.Location = new Point(left - 4, top + 21);
        tb.Size = new Size(width + 8, 28);
        tb.Minimum = min;
        tb.Maximum = max;
        tb.Value = clamped;
        tb.TickFrequency = 10;
        this.Controls.Add(tb);
    }
    bool IsAutoStartEnabled()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
            {
                return key != null && key.GetValue(appName) != null;
            }
        }
        catch { return false; }
    }
    void SetAutoStart(bool enable)
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key == null) return;
                if (enable)
                {
                    char q = (char)34;
                    key.SetValue(appName, q + exePath + q + " -tray");
                }
                else
                {
                    key.DeleteValue(appName, false);
                }
            }
        }
        catch { }
    }
    void UpdateStatusUI()
    {
        bool active = IsWallpaperRunning();
        bool ru = IsRu;
        if (active)
        {
            lblStatus.Text = ru ? "root@matrix:~# status --active [ON]" : "root@matrix:~# status --active [ON]";
            lblStatus.ForeColor = Color.FromArgb(80, 255, 100);
            btnToggle.Text = ru ? "[ ■ ОСТАНОВИТЬ ПОТОК ]" : "[ ■ STOP STREAM ]"; btnToggle.FlatAppearance.BorderColor = Color.FromArgb(190, 55, 55);
            btnToggle.BackColor = Color.FromArgb(90, 25, 25);
            btnToggle.ForeColor = Color.White;
            if (trayToggleItem != null)
                trayToggleItem.Text = ru ? "Выключить обои" : "Turn off wallpaper";
        }
        else
        {
            lblStatus.Text = ru ? "root@matrix:~# status --standby [OFF]" : "root@matrix:~# status --standby [OFF]";
            lblStatus.ForeColor = Color.FromArgb(180, 180, 180);
            btnToggle.Text = ru ? "[ ► ЗАПУСТИТЬ ПОТОК ]" : "[ ► START STREAM ]"; btnToggle.FlatAppearance.BorderColor = Color.FromArgb(50, 235, 85);
            btnToggle.BackColor = Color.FromArgb(20, 85, 30);
            btnToggle.ForeColor = Color.White;
            if (trayToggleItem != null)
                trayToggleItem.Text = ru ? "Включить обои" : "Turn on wallpaper";
        }
    }
    void ShowAboutDialog()
    {
        bool ru = IsRu;
        string versionStr = AppUpdater.GetCurrentVersion().ToString();
        string authorStr = AppUpdater.GetAuthor();
        string sigStr = AppUpdater.GetSignatureInfo(exePath, ru);
        
        using (Form dlg = new Form())
        {
            dlg.Text = ru ? "О программе — Matrix Wallpaper" : "About — Matrix Wallpaper";
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false; dlg.MinimizeBox = false;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.ClientSize = new Size(410, 242);
            dlg.BackColor = Color.FromArgb(8, 11, 8);
            dlg.ForeColor = Color.FromArgb(70, 255, 105);
            dlg.Font = new Font("Consolas", 9.5f);
            dlg.Icon = this.Icon;
            Label lblTitle = new Label { Text = "root@matrix:~# ./matrix_wall --info", Location = new Point(20, 14), Size = new Size(370, 26), Font = new Font("Consolas", 11.5f, FontStyle.Bold), ForeColor = Color.FromArgb(80, 255, 110) };
            Label lblMeta = new Label { Text = ru ? string.Format("Версия: {0}\nАвтор разработки: {1}\n© 2026 {1}. Все права защищены.", versionStr, authorStr) : string.Format("Version: {0}\nDeveloper: {1}\n© 2026 {1}. All rights reserved.", versionStr, authorStr), Location = new Point(20, 46), Size = new Size(370, 56), Font = new Font("Consolas", 9.2f, FontStyle.Bold) };
            Label lblSig = new Label { Text = sigStr, Location = new Point(20, 106), Size = new Size(370, 20), Font = new Font("Consolas", 8.2f), ForeColor = Color.FromArgb(130, 225, 180) };
            Label lblDisclaimer = new Label { Text = ru ? "ПО предоставляется «как есть» (AS IS), без каких-либо гарантий." : "Software is provided \"AS IS\", without warranty of any kind.", Location = new Point(20, 132), Size = new Size(370, 32), Font = new Font("Consolas", 8f), ForeColor = Color.FromArgb(135, 175, 135) };
            Label lblUpdStatus = new Label { Text = "", Location = new Point(20, 170), Size = new Size(370, 20), Font = new Font("Consolas", 8.5f, FontStyle.Italic), ForeColor = Color.FromArgb(150, 210, 150) };
            Button btnCheckUpd = new Button { Text = ru ? "Проверить обновления" : "Check for updates", Location = new Point(20, 198), Size = new Size(215, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(15, 65, 25), ForeColor = Color.White, Cursor = Cursors.Hand };
            Button btnClose = new Button { Text = ru ? "Закрыть" : "Close", DialogResult = DialogResult.Cancel, Location = new Point(300, 198), Size = new Size(90, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(18, 30, 18), ForeColor = Color.White, Cursor = Cursors.Hand };
            btnCheckUpd.Click += delegate {
                btnCheckUpd.Enabled = false; lblUpdStatus.ForeColor = Color.FromArgb(180, 230, 180);
                lblUpdStatus.Text = ru ? "Проверка обновлений..." : "Checking for updates...";
                System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                    UpdateCheckResult res = AppUpdater.CheckForUpdates();
                    if (dlg.IsDisposed || !dlg.IsHandleCreated) return;
                    dlg.BeginInvoke((Action)delegate {
                        if (dlg.IsDisposed) return; btnCheckUpd.Enabled = true;
                        if (!res.Success) { lblUpdStatus.ForeColor = Color.FromArgb(255, 130, 130); lblUpdStatus.Text = AppUpdater.GetFriendlyError(res.ErrorCode, ru); return; }
                        if (!res.UpdateAvailable) { lblUpdStatus.ForeColor = Color.FromArgb(110, 255, 130); lblUpdStatus.Text = ru ? string.Format("Установлена актуальная версия ({0}).", res.CurrentVersion) : string.Format("You have the latest version ({0}).", res.CurrentVersion); return; }
                        lblUpdStatus.ForeColor = Color.FromArgb(255, 230, 110);
                        lblUpdStatus.Text = ru ? string.Format("Доступна новая версия: {0}", res.LatestVersion) : string.Format("New version available: {0}", res.LatestVersion);
                        string prompt = ru ? string.Format("Доступна новая версия {0} (текущая: {1}).\nСкачать и установить обновление сейчас?", res.LatestVersion, res.CurrentVersion) : string.Format("A new version {0} is available (current: {1}).\nDownload and install the update now?", res.LatestVersion, res.CurrentVersion);
                        if (MessageBox.Show(dlg, prompt, ru ? "Обновление Matrix Wallpaper" : "Matrix Wallpaper Update", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) {
                            btnCheckUpd.Enabled = false; btnClose.Enabled = false; lblUpdStatus.ForeColor = Color.FromArgb(180, 230, 180);
                            lblUpdStatus.Text = ru ? "Скачивание обновления..." : "Downloading update...";
                            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                                string errCode; bool inTray = !this.Visible;
                                bool ok = AppUpdater.DownloadAndApplyUpdate(res.DownloadUrl, exePath, inTray, out errCode);
                                if (dlg.IsDisposed || !dlg.IsHandleCreated) return;
                                dlg.BeginInvoke((Action)delegate {
                                    if (!ok) { btnCheckUpd.Enabled = true; btnClose.Enabled = true; lblUpdStatus.ForeColor = Color.FromArgb(255, 130, 130); lblUpdStatus.Text = AppUpdater.GetFriendlyError(errCode, ru); return; }
                                    allowClose = true; StopWallpaper(); CleanupTray(); Application.Exit();
                                });
                            });
                        }
                    });
                });
            };
            dlg.Controls.AddRange(new Control[] { lblTitle, lblMeta, lblSig, lblDisclaimer, lblUpdStatus, btnCheckUpd, btnClose });
            dlg.CancelButton = btnClose; dlg.ShowDialog(this);
        }
    }
void OnToggleClick(object sender, EventArgs e)
    {
        SaveConfigSafe();
        if (IsWallpaperRunning())
            StopWallpaper();
        else
            StartWallpaper();
        UpdateStatusUI();
    }
}