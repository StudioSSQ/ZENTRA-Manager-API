// Configuracoes gerais, diagnostico opcional e atualizacoes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ZentraManager
{
    public sealed class SettingsForm : Form
    {
        private readonly ConfigStore cfg;
        private readonly Action connectAction;
        private readonly Action openDataFolderAction;
        private readonly Action refreshAction;
        private readonly Action clearCooldownsAction;
        private readonly Action stopRouterAction;
        private readonly Action repairAction;
        private readonly Action providersChangedAction;
        private Action loadLimitsAction;
        private Action loadCapabilitiesAction;
        private readonly ComboBox cboLanguage = new ThemedComboBox();
        private readonly TextBox txtData = Ui.TextBox(false);
        private readonly CheckBox chkDesktop = new ThemedCheckBox();
        private readonly CheckBox chkTaskbar = new ThemedCheckBox();
        private readonly CheckBox chkLogs = new ThemedCheckBox();
        private readonly CheckBox chkUpdates = new ThemedCheckBox();
        private readonly Button btnAdvancedUpdate = Ui.Button("", false, 380);
        private readonly Button btnAdvancedCaps = Ui.Button("", false, 430);
        private bool advancedUpdateOn;
        private bool advancedCapsOn;
        private readonly CheckBox chkCloseRouter = new ThemedCheckBox();
        private readonly CheckBox chkTray = new ThemedCheckBox();
        private readonly CheckBox chkStartup = new ThemedCheckBox();
        private readonly CheckBox chkShowTooltips = new ThemedCheckBox();
        private readonly CheckBox chkExperimentalMode = new ThemedCheckBox();
        private readonly ComboBox cboChainProfile = new ThemedComboBox();
        private readonly CheckBox chkCompactMode = new ThemedCheckBox();
        private readonly Label lblUpdate = new Label();
        private readonly Button btnCheck = Ui.Button(I18n.T("check_now"), false, 150);
        private readonly DataGridView gridUpdateScope = new DataGridView();
        private readonly TextBox txtApiUrl = Ui.TextBox(false);
        private readonly TextBox txtApiToken = Ui.TextBox(false);
        private readonly CheckBox chkShowToken = new ThemedCheckBox();
        private readonly CheckBox chkOrchestrator = new ThemedCheckBox();
        private readonly Button btnCopyUrl = Ui.Button(I18n.T("api_copy_url"), false, 130);
        private readonly Button btnCopyToken = Ui.Button(I18n.T("api_copy_key"), false, 130);
        private readonly Button btnRotateKey = Ui.Button(I18n.T("api_rotate_key"), false, 150);
        private readonly ToolTip tips = Ui.Tips();
        private readonly Label lblTokenStatus = new Label();
        private string apiToken = "";
        private bool checking;
        private readonly ComboBox cboTheme = new ThemedComboBox();
        private readonly Button btnThemeBackground = Ui.Button("", false, 86);
        private readonly Button btnThemeText = Ui.Button("", false, 86);
        private readonly Button btnThemeAccent = Ui.Button("", false, 86);
        private readonly Label lblThemeBackground = new Label();
        private readonly Label lblThemeText = new Label();
        private readonly Label lblThemeAccent = new Label();
        private readonly Label lblThemeContrast = new Label();
        private readonly Button btnThemeReset = Ui.Button(I18n.T("theme_restore"), false, 160);
        private Color customBg = Color.FromArgb(30, 30, 30);
        private Color customText = Color.FromArgb(230, 230, 230);
        private Color customAccent = Color.FromArgb(37, 99, 235);

        public SettingsForm(ConfigStore config, Action connect = null, Action openDataFolder = null, Action refresh = null, Action clearCooldowns = null, Action stopRouter = null, Action repair = null, Action providersChanged = null)
        {
            cfg = config;
            connectAction = connect; openDataFolderAction = openDataFolder; refreshAction = refresh;
            clearCooldownsAction = clearCooldowns; stopRouterAction = stopRouter; repairAction = repair;
            providersChangedAction = providersChanged;
            Text = I18n.T("settings"); Ui.SetIcon(this);
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(900, 720); MinimumSize = new Size(760, 560);
            Font = new Font("Segoe UI", 9F); BackColor = Ui.Background; Padding = new Padding(12);
            InitThemeFields();

            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); Controls.Add(root);
            TabControl tabs = new ThemedTabControl { Dock = DockStyle.Fill, Padding = new Point(15, 5), ItemSize = new Size(120, 30), SizeMode = TabSizeMode.Fixed, Name = "tabsSettings" }; root.Controls.Add(tabs, 0, 0);
            tabs.TabPages.Add(GeneralTab()); tabs.TabPages.Add(AppearanceTab()); tabs.TabPages.Add(DiagnosticsTab()); tabs.TabPages.Add(UpdatesTab());
            TabPage apiPage = ApiTab(); tabs.TabPages.Add(apiPage);
            TabPage expPage = ExperimentTab(); tabs.TabPages.Add(expPage);
            tabs.SelectedIndexChanged += delegate { if (ReferenceEquals(tabs.SelectedTab, apiPage)) RefreshToken(); };

            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            root.Controls.Add(buttons, 0, 1);
            Button save = Ui.Button(I18n.T("save"), true, 110); save.Name = "btnSettingsSave"; buttons.Controls.Add(save);
            tips.SetToolTip(save, I18n.T("tip_settings_save"));
            Button cancel = Ui.Button(I18n.T("cancel"), false, 110); cancel.DialogResult = DialogResult.Cancel; buttons.Controls.Add(cancel);
            tips.SetToolTip(cancel, I18n.T("tip_cancel"));
            AcceptButton = save; CancelButton = cancel;
            save.Click += delegate { SaveSettings(); };
            Ui.ApplyTheme(this);
            UpdateThemeControls();
        }

        private void InitThemeFields()
        {
            if (!Ui.TryParseHex(AppSettings.Current.ThemeCustomBackground, out customBg)) Ui.TryParseHex(Ui.DefaultCustomBackground, out customBg);
            if (!Ui.TryParseHex(AppSettings.Current.ThemeCustomText, out customText)) Ui.TryParseHex(Ui.DefaultCustomText, out customText);
            if (!Ui.TryParseHex(AppSettings.Current.ThemeCustomAccent, out customAccent)) Ui.TryParseHex(Ui.DefaultCustomAccent, out customAccent);
            btnThemeBackground.Name = "btnThemeBackground"; btnThemeBackground.Tag = "swatch";
            btnThemeText.Name = "btnThemeText"; btnThemeText.Tag = "swatch";
            btnThemeAccent.Name = "btnThemeAccent"; btnThemeAccent.Tag = "swatch";
            btnThemeBackground.Click += delegate { customBg = PickColor(I18n.T("theme_choose_background"), customBg); UpdateThemeControls(); };
            btnThemeText.Click += delegate { customText = PickColor(I18n.T("theme_choose_text"), customText); UpdateThemeControls(); };
            btnThemeAccent.Click += delegate { customAccent = PickColor(I18n.T("theme_choose_accent"), customAccent); UpdateThemeControls(); };
            btnThemeReset.Click += delegate
            {
                cboTheme.SelectedIndex = (int)TemaApp.Escuro;
                Ui.TryParseHex(Ui.DefaultCustomBackground, out customBg);
                Ui.TryParseHex(Ui.DefaultCustomText, out customText);
                Ui.TryParseHex(Ui.DefaultCustomAccent, out customAccent);
                UpdateThemeControls();
            };
        }

        private Color PickColor(string title, Color current)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.FullOpen = true;
                dialog.Color = current;
                if (dialog.ShowDialog(this) != DialogResult.OK) return current;
                return dialog.Color;
            }
        }

        private TabPage AppearanceTab()
        {
            TabPage page = new TabPage(I18n.T("settings_appearance"));
            page.Name = "tabSettingsAppearance"; page.Padding = new Padding(18); page.BackColor = Ui.Background;
            TableLayoutPanel table = BaseTable(page);
            AddLabel(table, 0, I18n.T("theme_label"));
            cboTheme.Name = "cboTheme"; cboTheme.DropDownStyle = ComboBoxStyle.DropDownList;
            cboTheme.Items.AddRange(new object[] { I18n.T("theme_dark"), I18n.T("theme_light"), I18n.T("theme_custom") });
            cboTheme.SelectedIndex = (int)AppSettings.Current.Theme;
            cboTheme.Dock = DockStyle.Top;
            cboTheme.SelectedIndexChanged += delegate { UpdateThemeControls(); };
            table.Controls.Add(cboTheme, 1, 0);
            AddWrapped(table, 1, I18n.T("theme_help"));
            AddThemeRow(table, 2, I18n.T("theme_background"), btnThemeBackground, lblThemeBackground);
            AddThemeRow(table, 3, I18n.T("theme_text"), btnThemeText, lblThemeText);
            AddThemeRow(table, 4, I18n.T("theme_accent"), btnThemeAccent, lblThemeAccent);
            lblThemeContrast.AutoSize = true; lblThemeContrast.MaximumSize = new Size(520, 0);
            lblThemeContrast.ForeColor = Ui.Warning; lblThemeContrast.Name = "lblThemeContrast"; lblThemeContrast.Margin = new Padding(0, 6, 0, 10);
            table.Controls.Add(lblThemeContrast, 1, 5);
            btnThemeReset.Name = "btnThemeReset"; table.Controls.Add(btnThemeReset, 1, 6);
            tips.SetToolTip(cboTheme, I18n.T("tip_theme"));
            tips.SetToolTip(btnThemeBackground, I18n.T("tip_theme_background"));
            tips.SetToolTip(btnThemeText, I18n.T("tip_theme_text"));
            tips.SetToolTip(btnThemeAccent, I18n.T("tip_theme_accent"));
            tips.SetToolTip(btnThemeReset, I18n.T("tip_theme_reset"));
            return page;
        }

        private void AddThemeRow(TableLayoutPanel table, int row, string label, Button swatch, Label hex)
        {
            AddLabel(table, row, label);
            FlowLayoutPanel line = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 4) };
            swatch.Width = 86; swatch.Height = 27; swatch.Margin = new Padding(0, 0, 8, 0);
            hex.AutoSize = true; hex.ForeColor = Ui.Muted; hex.Margin = new Padding(0, 6, 0, 0);
            line.Controls.Add(swatch); line.Controls.Add(hex);
            table.Controls.Add(line, 1, row);
        }

        private void UpdateThemeControls()
        {
            bool custom = cboTheme.SelectedIndex == (int)TemaApp.Personalizado;
            btnThemeBackground.Enabled = custom; btnThemeText.Enabled = custom; btnThemeAccent.Enabled = custom;
            btnThemeBackground.BackColor = customBg; btnThemeText.BackColor = customText; btnThemeAccent.BackColor = customAccent;
            btnThemeBackground.FlatAppearance.BorderColor = Ui.Border;
            btnThemeText.FlatAppearance.BorderColor = Ui.Border;
            btnThemeAccent.FlatAppearance.BorderColor = Ui.Border;
            lblThemeBackground.Text = Ui.ToHex(customBg);
            lblThemeText.Text = Ui.ToHex(customText);
            lblThemeAccent.Text = Ui.ToHex(customAccent);
            string warning = "";
            if (custom)
            {
                double bgText = Ui.ContrastRatio(customBg, customText);
                double accentText = Ui.ContrastRatio(customAccent, Ui.TextOnAccent(customAccent));
                double worst = Math.Min(bgText, accentText);
                if (worst < 4.5)
                    warning = bgText <= accentText ? I18n.T("theme_contrast_warning", bgText.ToString("0.0")) : I18n.T("theme_contrast_warning_accent", accentText.ToString("0.0"));
            }
            lblThemeContrast.Text = warning;
        }

        private TabPage GeneralTab()
        {
            TabPage page = new TabPage(I18n.T("settings_general")); page.BackColor = Ui.Background; page.Padding = new Padding(18);
            TableLayoutPanel table = BaseTable(page);
            AddLabel(table, 0, I18n.T("language"));
            cboLanguage.Name = "cboSettingsLanguage"; cboLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
            cboLanguage.Items.AddRange(new object[] { "Português (Brasil)", "English" });
            cboLanguage.SelectedIndex = (int)AppSettings.Current.Language; cboLanguage.Dock = DockStyle.Fill; table.Controls.Add(cboLanguage, 1, 0);
            AddWrapped(table, 1, I18n.T("more_languages"));
            AddLabel(table, 2, I18n.T("data_folder"));
            Panel data = new Panel { Dock = DockStyle.Fill, Height = 33 };
            txtData.Name = "txtDataFolder"; txtData.Text = AppPaths.DataFolder; txtData.Dock = DockStyle.Fill; data.Controls.Add(txtData);
            FlowLayoutPanel dataButtons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            Button browse = Ui.Button(I18n.T("browse"), false, 95); browse.Name = "btnBrowseData"; browse.Margin = new Padding(6, 2, 0, 0); dataButtons.Controls.Add(browse);
            tips.SetToolTip(browse, I18n.T("tip_browse_data"));
            Button openFolder = Ui.Button(I18n.T("open_folder"), false, 150); openFolder.Name = "btnOpenDataFolderField"; openFolder.Margin = new Padding(6, 2, 0, 0); dataButtons.Controls.Add(openFolder);
            tips.SetToolTip(openFolder, I18n.T("tip_open_data_folder"));
            data.Controls.Add(dataButtons);
            table.Controls.Add(data, 1, 2); AddWrapped(table, 3, I18n.T("data_folder_help"));
            openFolder.Click += delegate
            {
                if (openDataFolderAction != null) openDataFolderAction();
                else { try { AppPaths.EnsureDataFolders(); System.Diagnostics.Process.Start("explorer.exe", AppPaths.DataFolder); } catch { } }
            };
            browse.Click += delegate
            {
                using (FolderBrowserDialog dialog = new FolderBrowserDialog())
                {
                    dialog.SelectedPath = txtData.Text; dialog.Description = I18n.T("data_folder");
                    if (dialog.ShowDialog(this) == DialogResult.OK) txtData.Text = dialog.SelectedPath;
                }
            };
            chkDesktop.Name = "chkSettingsDesktop"; chkDesktop.Text = I18n.T("desktop_shortcut"); chkDesktop.AutoSize = true;
            chkDesktop.Checked = AppSettings.Current.DesktopShortcut; table.Controls.Add(chkDesktop, 1, 4);
            chkTaskbar.Name = "chkSettingsTaskbar"; chkTaskbar.Text = I18n.T("pin_taskbar"); chkTaskbar.AutoSize = true;
            chkTaskbar.Checked = AppSettings.Current.TaskbarShortcut; table.Controls.Add(chkTaskbar, 1, 5);
            Button terms = Ui.Button(I18n.T("view_terms"), false, 190); terms.Name = "btnViewTerms"; table.Controls.Add(terms, 1, 6);
            tips.SetToolTip(terms, I18n.T("tip_view_terms"));
            terms.Click += delegate
            {
                using (TermosForm termsForm = new TermosForm(true)) termsForm.ShowDialog(this);
                cboLanguage.SelectedIndex = (int)AppSettings.Current.Language;
            };
            chkCloseRouter.Name = "chkCloseRouterOnExit"; chkCloseRouter.Text = I18n.T("close_router_on_exit"); chkCloseRouter.AutoSize = true;
            chkCloseRouter.Checked = AppSettings.Current.CloseRouterOnExit; table.Controls.Add(chkCloseRouter, 1, 7);
            chkTray.Name = "chkKeepInTray"; chkTray.Text = I18n.T("keep_in_tray"); chkTray.AutoSize = true;
            chkTray.Checked = AppSettings.Current.KeepInTray; table.Controls.Add(chkTray, 1, 8);
            chkStartup.Name = "chkStartWithWindows"; chkStartup.Text = I18n.T("start_with_windows"); chkStartup.AutoSize = true;
            chkStartup.Checked = AppSettings.Current.StartWithWindows; table.Controls.Add(chkStartup, 1, 9);
            chkShowTooltips.Name = "chkShowTooltips"; chkShowTooltips.Text = I18n.T("show_tooltips"); chkShowTooltips.AutoSize = true;
            chkShowTooltips.Checked = AppSettings.Current.ShowTooltips; table.Controls.Add(chkShowTooltips, 1, 10);
            tips.SetToolTip(cboLanguage, I18n.T("tip_language"));
            tips.SetToolTip(chkDesktop, I18n.T("tip_desktop_shortcut"));
            tips.SetToolTip(chkTaskbar, I18n.T("tip_taskbar_shortcut"));
            tips.SetToolTip(chkCloseRouter, I18n.T("tip_close_router"));
            tips.SetToolTip(chkTray, I18n.T("tip_keep_in_tray"));
            tips.SetToolTip(chkStartup, I18n.T("tip_start_with_windows"));
            tips.SetToolTip(chkShowTooltips, I18n.T("tip_show_tooltips"));
            return page;
        }

        private TabPage DiagnosticsTab()
        {
            TabPage page = new TabPage(I18n.T("settings_diagnostics")); page.BackColor = Ui.Background; page.Padding = new Padding(18);
            TableLayoutPanel table = BaseTable(page);
            chkLogs.Name = "chkLogsEnabled"; chkLogs.Text = I18n.T("logs_enabled"); chkLogs.AutoSize = true; chkLogs.Checked = AppSettings.Current.LogsEnabled;
            table.Controls.Add(chkLogs, 0, 0); table.SetColumnSpan(chkLogs, 2);
            Label help = new Label { Text = I18n.T("logs_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted };
            table.Controls.Add(help, 0, 1); table.SetColumnSpan(help, 2);
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            table.Controls.Add(buttons, 0, 2); table.SetColumnSpan(buttons, 2);
            Button open = Ui.Button(I18n.T("open_logs"), false, 170); open.Name = "btnOpenLogs"; buttons.Controls.Add(open);
            Button export = Ui.Button(I18n.T("export_report"), false, 160); export.Name = "btnExportReportSettings"; buttons.Controls.Add(export);
            Button clear = Ui.Button(I18n.T("clear_session"), false, 205); clear.Name = "btnClearSession"; buttons.Controls.Add(clear);
            Button refresh = Ui.Button(I18n.T("refresh"), false, 150); refresh.Name = "btnRefreshStateSettings"; buttons.Controls.Add(refresh);
            Button clearCooldowns = Ui.Button(I18n.T("clear_cooldowns"), false, 150); clearCooldowns.Name = "btnClearCooldownsSettings"; buttons.Controls.Add(clearCooldowns);
            Button stop = Ui.Button(I18n.T("stop_router"), false, 140); stop.Name = "btnStopRouterSettings"; buttons.Controls.Add(stop);
            Button repair = Ui.Button(I18n.T("repair"), true, 170); repair.Name = "btnRepairSettings"; buttons.Controls.Add(repair);
            repair.Click += delegate { if (repairAction != null) repairAction(); };
            open.Click += delegate { AppPaths.EnsureDataFolders(); System.Diagnostics.Process.Start("explorer.exe", AppPaths.LogsFolder); };
            export.Click += delegate { ReportExporter.Export(this, cfg); };
            clear.Click += delegate { Diagnostics.ClearRecent(); Diagnostics.Record("diagnostics", "session_cleared", "memory only"); };
            refresh.Click += delegate { if (refreshAction != null) refreshAction(); };
            clearCooldowns.Click += delegate { if (clearCooldownsAction != null) clearCooldownsAction(); };
            stop.Click += delegate { if (stopRouterAction != null) stopRouterAction(); };
            tips.SetToolTip(chkLogs, I18n.T("tip_logs_enabled"));
            tips.SetToolTip(open, I18n.T("tip_open_logs"));
            tips.SetToolTip(export, I18n.T("tip_export_report_settings"));
            tips.SetToolTip(clear, I18n.T("tip_clear_session"));
            tips.SetToolTip(refresh, I18n.T("tip_refresh_state"));
            tips.SetToolTip(clearCooldowns, I18n.T("tip_clear_cooldowns"));
            tips.SetToolTip(stop, I18n.T("tip_stop_router_settings"));
            tips.SetToolTip(repair, I18n.T("tip_repair_settings"));
            return page;
        }

        private TabPage UpdatesTab()
        {
            TabPage page = new TabPage(I18n.T("settings_updates")); page.Name = "tabSettingsUpdates";
            page.BackColor = Ui.Background; page.Padding = new Padding(18); page.AutoScroll = true;
            TableLayoutPanel table = BaseTable(page);
            table.ColumnCount = 2;
            table.ColumnStyles.Clear();
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            chkUpdates.Name = "chkAutoUpdate"; chkUpdates.Text = I18n.T("auto_update"); chkUpdates.AutoSize = true; chkUpdates.Checked = AppSettings.Current.AutoUpdate;
            table.Controls.Add(chkUpdates, 0, 0); table.SetColumnSpan(chkUpdates, 2);
            Label help = new Label { Text = I18n.T("updates_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted };
            table.Controls.Add(help, 0, 1); table.SetColumnSpan(help, 2);
            btnCheck.Name = "btnCheckUpdates"; table.Controls.Add(btnCheck, 0, 2);
            lblUpdate.AutoSize = true; lblUpdate.MaximumSize = new Size(600, 0); lblUpdate.ForeColor = Ui.Muted;
            lblUpdate.Text = string.IsNullOrEmpty(UpdateManager.ManifestUrl()) ? I18n.T("update_not_configured") : "";
            table.Controls.Add(lblUpdate, 0, 3); table.SetColumnSpan(lblUpdate, 2);
            btnCheck.Click += delegate { CheckUpdate(); };

            // Modo avancado opcional: botao normal (sem ficar azul preso);
            // desligado, a atualizacao preserva tudo o que o usuario configurou.
            // UpdateResyncOpenCode era true por padrao em versoes antigas; so os
            // resets destrutivos ligam o modo avancado automaticamente.
            advancedUpdateOn = AppSettings.Current.UpdateResetPreferences || AppSettings.Current.UpdateResetProviders;
            btnAdvancedUpdate.Name = "btnAdvancedUpdate";
            btnAdvancedUpdate.Text = I18n.T(advancedUpdateOn ? "updates_advanced_on" : "updates_advanced_off");
            table.Controls.Add(btnAdvancedUpdate, 0, 4); table.SetColumnSpan(btnAdvancedUpdate, 2);
            tips.SetToolTip(btnAdvancedUpdate, I18n.T("tip_updates_advanced"));

            Label warning = new Label
            {
                Name = "lblUpdateWarning", Text = I18n.T("updates_warning"), AutoSize = true,
                MaximumSize = new Size(600, 0), ForeColor = Ui.Warning, Margin = new Padding(0, 12, 0, 8)
            };
            table.Controls.Add(warning, 0, 5); table.SetColumnSpan(warning, 2);

            Label scopeTitle = new Label
            {
                Text = I18n.T("updates_scope_title"), AutoSize = true, ForeColor = Ui.Ink, Margin = new Padding(0, 4, 0, 2)
            };
            table.Controls.Add(scopeTitle, 0, 6); table.SetColumnSpan(scopeTitle, 2);
            Label scopeHelp = new Label
            {
                Text = I18n.T("updates_scope_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted
            };
            table.Controls.Add(scopeHelp, 0, 7); table.SetColumnSpan(scopeHelp, 2);

            gridUpdateScope.Name = "gridUpdateScope";
            gridUpdateScope.Dock = DockStyle.Top; gridUpdateScope.Height = 165;
            gridUpdateScope.AllowUserToAddRows = false; gridUpdateScope.AllowUserToDeleteRows = false;
            gridUpdateScope.AllowUserToResizeRows = false; gridUpdateScope.RowHeadersVisible = false;
            gridUpdateScope.SelectionMode = DataGridViewSelectionMode.CellSelect;
            gridUpdateScope.MultiSelect = false; gridUpdateScope.AutoGenerateColumns = false;
            gridUpdateScope.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridUpdateScope.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            gridUpdateScope.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            gridUpdateScope.Font = new Font("Segoe UI", 9F);
            gridUpdateScope.Margin = new Padding(0, 6, 0, 8);
            DataGridViewTextBoxColumn colItem = new DataGridViewTextBoxColumn { Name = "colUpdateItem", HeaderText = I18n.T("updates_col_item"), ReadOnly = true, FillWeight = 22 };
            DataGridViewCheckBoxColumn colChange = new DataGridViewCheckBoxColumn { Name = "colUpdateChange", HeaderText = I18n.T("updates_col_change"), FillWeight = 14, Resizable = DataGridViewTriState.False };
            DataGridViewTextBoxColumn colEffect = new DataGridViewTextBoxColumn { Name = "colUpdateEffect", HeaderText = I18n.T("updates_col_effect"), ReadOnly = true, FillWeight = 64 };
            gridUpdateScope.Columns.Add(colItem); gridUpdateScope.Columns.Add(colChange); gridUpdateScope.Columns.Add(colEffect);

            int r0 = gridUpdateScope.Rows.Add(I18n.T("updates_scope_program"), true, I18n.T("updates_scope_program_effect"));
            gridUpdateScope.Rows[r0].Cells[1].ReadOnly = true;
            gridUpdateScope.Rows[r0].Cells[1].Style.BackColor = Ui.Panel; gridUpdateScope.Rows[r0].Cells[1].Style.ForeColor = Ui.Muted;
            gridUpdateScope.Rows[r0].Cells[1].Style.SelectionBackColor = Ui.Panel; gridUpdateScope.Rows[r0].Cells[1].Style.SelectionForeColor = Ui.Muted;
            gridUpdateScope.Rows[r0].Tag = "required";
            AddScopeRow("prefs", I18n.T("updates_scope_prefs"), AppSettings.Current.UpdateResetPreferences, I18n.T("updates_scope_prefs_effect"));
            AddScopeRow("providers", I18n.T("updates_scope_providers"), AppSettings.Current.UpdateResetProviders, I18n.T("updates_scope_providers_effect"));
            AddScopeRow("opencode", I18n.T("updates_scope_opencode"), AppSettings.Current.UpdateResyncOpenCode, I18n.T("updates_scope_opencode_effect"));
            table.Controls.Add(gridUpdateScope, 0, 8); table.SetColumnSpan(gridUpdateScope, 2);

            Label neverTitle = new Label { Text = I18n.T("updates_never_title"), AutoSize = true, ForeColor = Ui.Ink, Margin = new Padding(0, 4, 0, 2) };
            table.Controls.Add(neverTitle, 0, 9); table.SetColumnSpan(neverTitle, 2);
            Label neverList = new Label { Name = "lblUpdateNever", Text = I18n.T("updates_never_list"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 0, 0, 10) };
            table.Controls.Add(neverList, 0, 10); table.SetColumnSpan(neverList, 2);
            Action updateAdvancedVisibility = delegate
            {
                bool on = advancedUpdateOn;
                warning.Visible = on; scopeTitle.Visible = on; scopeHelp.Visible = on; gridUpdateScope.Visible = on;
            };
            btnAdvancedUpdate.Click += delegate
            {
                advancedUpdateOn = !advancedUpdateOn;
                btnAdvancedUpdate.Text = I18n.T(advancedUpdateOn ? "updates_advanced_on" : "updates_advanced_off");
                updateAdvancedVisibility();
            };
            updateAdvancedVisibility();
            tips.SetToolTip(chkUpdates, I18n.T("tip_auto_update"));
            tips.SetToolTip(btnCheck, I18n.T("tip_check_updates"));
            tips.SetToolTip(gridUpdateScope, I18n.T("tip_update_scope"));
            return page;
        }



        private void AddScopeRow(string key, string item, bool allowed, string effect)
        {
            int idx = gridUpdateScope.Rows.Add(item, allowed, effect);
            gridUpdateScope.Rows[idx].Tag = key;
        }

        private static bool CellBool(object v)
        {
            if (v is bool) return (bool)v;
            if (v == null || v == DBNull.Value) return false;
            bool parsed;
            return bool.TryParse(Convert.ToString(v).Trim(), out parsed) && parsed;
        }

        private bool ScopeAllowed(string key, bool fallback)
        {
            try { gridUpdateScope.EndEdit(); } catch { }
            foreach (DataGridViewRow row in gridUpdateScope.Rows)
            {
                if (string.Equals(Convert.ToString(row.Tag), key, StringComparison.Ordinal))
                    return CellBool(row.Cells[1].Value);
            }
            return fallback;
        }

        private TabPage ApiTab()
        {
            TabPage page = new TabPage(I18n.T("settings_api"));
            page.Name = "tabSettingsApi"; page.BackColor = Ui.Background; page.Padding = new Padding(18);
            page.AutoScroll = true;
            TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 22 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Controls.Add(table);

            string baseUrl = "http://127.0.0.1:" + cfg.Porta + "/v1";

            Label lblUrl = new Label { Text = I18n.T("api_endpoint_label"), AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
            table.Controls.Add(lblUrl, 0, 0);
            Panel urlPanel = new Panel { Dock = DockStyle.Fill, Height = 31, Margin = new Padding(0, 0, 0, 14) };
            txtApiUrl.Name = "txtApiEndpoint"; txtApiUrl.ReadOnly = true; txtApiUrl.Text = baseUrl; txtApiUrl.Dock = DockStyle.Fill;
            tips.SetToolTip(txtApiUrl, I18n.T("tip_copy_url"));
            btnCopyUrl.Name = "btnCopyApiUrl"; btnCopyUrl.Dock = DockStyle.Right; btnCopyUrl.Margin = new Padding(0);
            btnCopyUrl.Click += delegate { CopyText(baseUrl); };
            tips.SetToolTip(btnCopyUrl, I18n.T("tip_copy_url"));
            urlPanel.Controls.Add(txtApiUrl);
            urlPanel.Controls.Add(btnCopyUrl);
            table.Controls.Add(urlPanel, 0, 1);

            Label lblToken = new Label { Text = I18n.T("api_key_label"), AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
            table.Controls.Add(lblToken, 0, 2);
            Panel tokenPanel = new Panel { Dock = DockStyle.Fill, Height = 31, Margin = new Padding(0, 0, 0, 8) };
            txtApiToken.Name = "txtApiToken"; txtApiToken.ReadOnly = true; txtApiToken.Dock = DockStyle.Fill;
            txtApiToken.PasswordChar = '•';
            tips.SetToolTip(txtApiToken, I18n.T("tip_api_token"));
            btnCopyToken.Name = "btnCopyApiToken"; btnCopyToken.Dock = DockStyle.Right; btnCopyToken.Margin = new Padding(0);
            btnCopyToken.Click += delegate { if (apiToken.Length > 0) CopyText(apiToken); };
            tips.SetToolTip(btnCopyToken, I18n.T("tip_copy_key"));
            btnRotateKey.Name = "btnRotateApiToken"; btnRotateKey.Dock = DockStyle.Right; btnRotateKey.Margin = new Padding(0, 0, 6, 0);
            btnRotateKey.Click += delegate { RotateKey(); };
            tips.SetToolTip(btnRotateKey, I18n.T("tip_rotate_key"));
            tokenPanel.Controls.Add(txtApiToken);
            tokenPanel.Controls.Add(btnRotateKey);
            tokenPanel.Controls.Add(btnCopyToken);
            table.Controls.Add(tokenPanel, 0, 3);

            chkShowToken.Name = "chkShowApiToken"; chkShowToken.Text = I18n.T("api_show_key"); chkShowToken.AutoSize = true; chkShowToken.Margin = new Padding(0, 0, 0, 8);
            chkShowToken.CheckedChanged += delegate { ApplyTokenMask(); };
            tips.SetToolTip(chkShowToken, I18n.T("tip_show_api_token"));
            table.Controls.Add(chkShowToken, 0, 4);

            lblTokenStatus.Name = "lblApiTokenStatus"; lblTokenStatus.AutoSize = true; lblTokenStatus.MaximumSize = new Size(600, 0);
            lblTokenStatus.ForeColor = Ui.Muted; lblTokenStatus.Margin = new Padding(0, 0, 0, 14);
            table.Controls.Add(lblTokenStatus, 0, 5);

            table.Controls.Add(MakeSeparator(), 0, 6);

            FlowLayoutPanel topActions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 6, 0, 8) };
            Button syncAll = Ui.Button(I18n.T("integration_sync_all"), false, 260); syncAll.Name = "btnSyncAllIntegrations"; topActions.Controls.Add(syncAll);
            Button addUnknown = Ui.Button(I18n.T("integration_add_unknown"), false, 260); addUnknown.Name = "btnAddUnknownIntegration"; topActions.Controls.Add(addUnknown);
            tips.SetToolTip(syncAll, I18n.T("tip_sync_all"));
            tips.SetToolTip(addUnknown, I18n.T("tip_add_unknown"));
            table.Controls.Add(topActions, 0, 7);

            DataGridView grid = new DataGridView();
            grid.Name = "gridIntegrations";
            grid.Dock = DockStyle.Top;
            grid.Height = 120;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.ReadOnly = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.RowHeadersVisible = false;
            grid.AutoGenerateColumns = false;
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colApp", HeaderText = I18n.T("integration_col_app"), Width = 140 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colStatus", HeaderText = I18n.T("integration_col_status"), Width = 140 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", HeaderText = "Id", Width = 0, Visible = false });
            tips.SetToolTip(grid, I18n.T("tip_integrations_grid"));
            table.Controls.Add(grid, 0, 8);

            FlowLayoutPanel clientActions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 8) };
            Button btnDiff = Ui.Button(I18n.T("integration_diff"), false, 120); btnDiff.Name = "btnIntegrationDiff"; clientActions.Controls.Add(btnDiff);
            Button btnSync = Ui.Button(I18n.T("integration_sync"), false, 120); btnSync.Name = "btnIntegrationSync"; clientActions.Controls.Add(btnSync);
            Button btnRevert = Ui.Button(I18n.T("integration_revert"), false, 120); btnRevert.Name = "btnIntegrationRevert"; clientActions.Controls.Add(btnRevert);
            tips.SetToolTip(btnDiff, I18n.T("tip_integration_diff"));
            tips.SetToolTip(btnSync, I18n.T("tip_integration_sync"));
            tips.SetToolTip(btnRevert, I18n.T("tip_integration_revert"));
            table.Controls.Add(clientActions, 0, 9);

            table.Controls.Add(MakeSeparator(), 0, 10);

            GroupBox limitsBox = new ThemedGroupBox { Text = I18n.T("integration_limits_title"), Dock = DockStyle.Top, Height = 260, Padding = new Padding(12), Margin = new Padding(0, 0, 0, 8) };
            TableLayoutPanel limitsTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            limitsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            limitsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            limitsBox.Controls.Add(limitsTable);
            DataGridView limitsGrid = new DataGridView();
            limitsGrid.Name = "gridLimits";
            limitsGrid.Dock = DockStyle.Fill;
            limitsGrid.AllowUserToAddRows = false;
            limitsGrid.AllowUserToDeleteRows = false;
            limitsGrid.AllowUserToResizeRows = false;
            limitsGrid.RowHeadersVisible = false;
            limitsGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            limitsGrid.MultiSelect = false;
            limitsGrid.EditMode = DataGridViewEditMode.EditOnEnter;
            limitsGrid.AutoGenerateColumns = false;
            limitsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            limitsGrid.Font = new Font("Segoe UI", 9F);
            limitsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colLimitModel", HeaderText = I18n.T("col_model"), ReadOnly = true, FillWeight = 34 });
            limitsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colLimitContext", HeaderText = I18n.T("integration_limits_context"), FillWeight = 33 });
            limitsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colLimitOutput", HeaderText = I18n.T("integration_limits_output"), FillWeight = 33 });
            tips.SetToolTip(limitsGrid, I18n.T("tip_limits_grid"));
            limitsTable.Controls.Add(limitsGrid, 0, 0);
            FlowLayoutPanel limitsButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            Button btnSaveLimits = Ui.Button(I18n.T("integration_limits_save"), true, 140); btnSaveLimits.Name = "btnSaveLimits"; limitsButtons.Controls.Add(btnSaveLimits);
            tips.SetToolTip(btnSaveLimits, I18n.T("tip_limits_save"));
            Button btnLimitsDefaults = Ui.Button(I18n.T("integration_limits_apply_all"), false, 250); btnLimitsDefaults.Name = "btnLimitsDefaults"; limitsButtons.Controls.Add(btnLimitsDefaults);
            tips.SetToolTip(btnLimitsDefaults, I18n.T("tip_limits_apply_all"));
            Label lblLimitsAllCtx = new Label { Text = I18n.T("integration_limits_ctx_all"), AutoSize = true, ForeColor = Ui.Ink, Margin = new Padding(12, 6, 4, 0) };
            limitsButtons.Controls.Add(lblLimitsAllCtx);
            TextBox txtLimitsAllCtx = Ui.TextBox(false); txtLimitsAllCtx.Name = "txtLimitsAllCtx"; txtLimitsAllCtx.Width = 70; limitsButtons.Controls.Add(txtLimitsAllCtx);
            tips.SetToolTip(txtLimitsAllCtx, I18n.T("tip_limits_ctx_all"));
            Label lblLimitsAllOut = new Label { Text = I18n.T("integration_limits_out_all"), AutoSize = true, ForeColor = Ui.Ink, Margin = new Padding(8, 6, 4, 0) };
            limitsButtons.Controls.Add(lblLimitsAllOut);
            TextBox txtLimitsAllOut = Ui.TextBox(false); txtLimitsAllOut.Name = "txtLimitsAllOut"; txtLimitsAllOut.Width = 70; limitsButtons.Controls.Add(txtLimitsAllOut);
            tips.SetToolTip(txtLimitsAllOut, I18n.T("tip_limits_out_all"));
            Button btnLimitsApplyAll = Ui.Button(I18n.T("integration_limits_apply_custom"), false, 150); btnLimitsApplyAll.Name = "btnLimitsApplyAll"; limitsButtons.Controls.Add(btnLimitsApplyAll);
            tips.SetToolTip(btnLimitsApplyAll, I18n.T("tip_limits_apply_custom"));
            Button btnLimitsExpand = Ui.Button(I18n.T("expand_area"), false, 90); btnLimitsExpand.Name = "btnLimitsExpand"; limitsButtons.Controls.Add(btnLimitsExpand);
            tips.SetToolTip(btnLimitsExpand, I18n.T("tip_expand_area"));
            Label limitsHelp = new Label { Text = I18n.T("integration_limits_help"), AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Ui.Muted, Margin = new Padding(8, 6, 0, 0) };
            limitsButtons.Controls.Add(limitsHelp);
            limitsTable.Controls.Add(limitsButtons, 0, 1);
            table.Controls.Add(limitsBox, 0, 11);
            btnLimitsDefaults.Click += delegate
            {
                limitsGrid.EndEdit();
                foreach (DataGridViewRow row in limitsGrid.Rows)
                {
                    row.Cells["colLimitContext"].Value = LimitsStore.DefaultContext;
                    row.Cells["colLimitOutput"].Value = LimitsStore.DefaultOutput;
                }
            };
            btnLimitsApplyAll.Click += delegate
            {
                limitsGrid.EndEdit();
                int ctx = 0, outv = 0;
                int.TryParse(txtLimitsAllCtx.Text.Trim(), out ctx);
                int.TryParse(txtLimitsAllOut.Text.Trim(), out outv);
                foreach (DataGridViewRow row in limitsGrid.Rows)
                {
                    row.Cells["colLimitContext"].Value = ctx > 0 ? ctx : LimitsStore.DefaultContext;
                    row.Cells["colLimitOutput"].Value = outv > 0 ? outv : LimitsStore.DefaultOutput;
                }
            };
            btnLimitsExpand.Click += delegate
            {
                bool expanded = limitsBox.Height > 300;
                limitsBox.Height = expanded ? 260 : 460;
                btnLimitsExpand.Text = I18n.T(expanded ? "expand_area" : "collapse_area");
            };

            GroupBox capsBox = new ThemedGroupBox { Text = I18n.T("integration_caps_title"), Dock = DockStyle.Top, Height = 260, Padding = new Padding(12), Margin = new Padding(0, 0, 0, 8) };
            TableLayoutPanel capsTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            capsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            capsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            DataGridView capsGrid = new DataGridView();
            capsGrid.Name = "gridCapabilities";
            capsGrid.Dock = DockStyle.Fill;
            capsGrid.AllowUserToAddRows = false;
            capsGrid.AllowUserToDeleteRows = false;
            capsGrid.AllowUserToResizeRows = false;
            capsGrid.RowHeadersVisible = false;
            capsGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            capsGrid.MultiSelect = false;
            capsGrid.AutoGenerateColumns = false;
            capsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            capsGrid.EditMode = DataGridViewEditMode.EditOnEnter;
            capsGrid.Font = new Font("Segoe UI", 9F);
            capsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCapProvider", HeaderText = I18n.T("col_provider"), ReadOnly = true, FillWeight = 20 });
            capsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCapModel", HeaderText = I18n.T("col_model"), ReadOnly = true, FillWeight = 34 });
            capsGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colCapImages", HeaderText = I18n.T("model_col_images"), FillWeight = 9 });
            capsGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colCapAudio", HeaderText = I18n.T("model_col_audio"), FillWeight = 9 });
            capsGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colCapVideo", HeaderText = I18n.T("model_col_video"), FillWeight = 9 });
            capsGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colCapPdf", HeaderText = I18n.T("model_col_pdf"), FillWeight = 9 });
            capsGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colCapTools", HeaderText = I18n.T("model_col_tools"), FillWeight = 10 });
            tips.SetToolTip(capsGrid, I18n.T("tip_caps_grid"));
            capsGrid.CurrentCellDirtyStateChanged += delegate
            {
                try
                {
                    if (capsGrid.IsCurrentCellDirty && capsGrid.CurrentCell is DataGridViewCheckBoxCell)
                        capsGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
                catch { }
            };
            capsTable.Controls.Add(capsGrid, 0, 0);
            FlowLayoutPanel capsButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            Button btnSaveCapabilities = Ui.Button(I18n.T("integration_caps_save"), true, 180); btnSaveCapabilities.Name = "btnSaveCapabilities"; capsButtons.Controls.Add(btnSaveCapabilities);
            tips.SetToolTip(btnSaveCapabilities, I18n.T("tip_caps_save"));
            Button btnCapsExpand = Ui.Button(I18n.T("expand_area"), false, 90); btnCapsExpand.Name = "btnCapsExpand"; capsButtons.Controls.Add(btnCapsExpand);
            tips.SetToolTip(btnCapsExpand, I18n.T("tip_expand_area"));
            Label capsHelp = new Label { Text = I18n.T("integration_caps_help"), AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Ui.Muted, Margin = new Padding(8, 6, 0, 0) };
            capsButtons.Controls.Add(capsHelp);
            capsTable.Controls.Add(capsButtons, 0, 1);
            table.Controls.Add(capsBox, 0, 12);
            // Opcional e avancado: por padrao o ZENTRA detecta as capacidades pelo
            // nome do modelo. A grade so aparece se o usuario quiser corrigir.
            // Botao normal: pisca ao clicar e volta a cor normal, nao fica azul preso.
            btnAdvancedCaps.Name = "btnAdvancedCaps";
            btnAdvancedCaps.Text = I18n.T(advancedCapsOn ? "caps_advanced_on" : "caps_advanced_off");
            capsBox.Controls.Add(capsTable);
            capsBox.Controls.Add(btnAdvancedCaps);
            capsTable.Visible = advancedCapsOn;
            capsBox.Height = advancedCapsOn ? 300 : 78;
            btnAdvancedCaps.Click += delegate
            {
                advancedCapsOn = !advancedCapsOn;
                btnAdvancedCaps.Text = I18n.T(advancedCapsOn ? "caps_advanced_on" : "caps_advanced_off");
                capsTable.Visible = advancedCapsOn;
                capsBox.Height = advancedCapsOn ? 300 : 78;
                btnCapsExpand.Text = I18n.T("expand_area");
            };
            tips.SetToolTip(btnAdvancedCaps, I18n.T("tip_caps_advanced"));
            btnCapsExpand.Click += delegate
            {
                bool expanded = capsBox.Height > 300;
                capsBox.Height = expanded ? 260 : 460;
                btnCapsExpand.Text = I18n.T(expanded ? "expand_area" : "collapse_area");
            };

            table.Controls.Add(MakeSeparator(), 0, 13);

            Label helpOpenCode = new Label { Text = I18n.T("api_help_opencode"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 6, 0, 6) };
            table.Controls.Add(helpOpenCode, 0, 14);
            Label helpLegacy = new Label { Text = I18n.T("api_help_legacy"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 0, 0, 6) };
            table.Controls.Add(helpLegacy, 0, 15);

            FlowLayoutPanel helpActions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 6, 0, 0) };
            Button sync = Ui.Button(I18n.T("api_sync_opencode"), false, 310); sync.Name = "btnSyncOpencode"; helpActions.Controls.Add(sync);
            Button connect = Ui.Button(I18n.T("connect"), false, 248); connect.Name = "btnConnectChat"; helpActions.Controls.Add(connect);
            sync.Click += delegate { SyncOpenCode(); };
            tips.SetToolTip(sync, I18n.T("tip_sync_models"));
            connect.Click += delegate { if (connectAction != null) connectAction(); };
            tips.SetToolTip(connect, I18n.T("tip_connect"));
            table.Controls.Add(helpActions, 0, 16);

            GroupBox chainsBox = new ThemedGroupBox { Text = I18n.T("chains_title"), Dock = DockStyle.Top, Height = 280, Padding = new Padding(12), Margin = new Padding(0, 8, 0, 8) };
            TableLayoutPanel chainsTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            chainsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            chainsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            chainsTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            chainsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            chainsBox.Controls.Add(chainsTable);
            ListBox lstChains = new ListBox { Name = "lstChains", Dock = DockStyle.Fill, IntegralHeight = false };
            CheckedListBox clbProviders = new CheckedListBox { Name = "clbChainProviders", Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
            chainsTable.Controls.Add(lstChains, 0, 0);
            chainsTable.Controls.Add(clbProviders, 1, 0);
            FlowLayoutPanel chainsBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 0) };
            TextBox txtChainName = Ui.TextBox(false); txtChainName.Name = "txtChainName"; txtChainName.Width = 150;
            Button btnChainNew = Ui.Button(I18n.T("chains_new"), false, 80); btnChainNew.Name = "btnChainNew";
            Button btnChainSave = Ui.Button(I18n.T("chains_save"), true, 140); btnChainSave.Name = "btnChainSave";
            Button btnChainRemove = Ui.Button(I18n.T("chains_remove"), false, 100); btnChainRemove.Name = "btnChainRemove";
            Button btnChainsExpand = Ui.Button(I18n.T("expand_area"), false, 90); btnChainsExpand.Name = "btnChainsExpand";
            chainsBar.Controls.Add(txtChainName); chainsBar.Controls.Add(btnChainNew); chainsBar.Controls.Add(btnChainSave); chainsBar.Controls.Add(btnChainRemove); chainsBar.Controls.Add(btnChainsExpand);
            chainsTable.Controls.Add(chainsBar, 0, 1);
            chainsTable.SetColumnSpan(chainsBar, 2);
            tips.SetToolTip(lstChains, I18n.T("tip_chains_list"));
            tips.SetToolTip(clbProviders, I18n.T("tip_chains_providers"));
            tips.SetToolTip(txtChainName, I18n.T("tip_chain_name"));
            tips.SetToolTip(btnChainNew, I18n.T("tip_chain_new"));
            tips.SetToolTip(btnChainSave, I18n.T("tip_chain_save"));
            tips.SetToolTip(btnChainRemove, I18n.T("tip_chain_remove"));
            tips.SetToolTip(btnChainsExpand, I18n.T("tip_expand_area"));
            table.Controls.Add(chainsBox, 0, 17);
            Label chainsHelp = new Label { Text = I18n.T("chains_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 0, 0, 8) };
            table.Controls.Add(chainsHelp, 0, 18);
            btnChainsExpand.Click += delegate
            {
                bool expanded = chainsBox.Height > 320;
                chainsBox.Height = expanded ? 280 : 480;
                btnChainsExpand.Text = I18n.T(expanded ? "expand_area" : "collapse_area");
            };

            chkOrchestrator.Name = "chkOrchestrator";
            chkOrchestrator.Text = I18n.T("orchestrator_enabled");
            chkOrchestrator.AutoSize = true;
            chkOrchestrator.Checked = cfg.OrchestratorEnabled;
            chkOrchestrator.Margin = new Padding(0, 4, 0, 4);
            table.Controls.Add(chkOrchestrator, 0, 19);
            Label orchHelp = new Label { Text = I18n.T("orchestrator_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 0, 0, 8) };
            table.Controls.Add(orchHelp, 0, 20);
            tips.SetToolTip(chkOrchestrator, I18n.T("tip_orchestrator"));

            foreach (Provider cp in cfg.Cadeia) if (cp != null && !string.IsNullOrWhiteSpace(cp.Id)) clbProviders.Items.Add(cp.Id);
            Action refreshChainList = delegate
            {
                string selected = lstChains.SelectedItem as string;
                lstChains.Items.Clear();
                List<string> names = new List<string>(cfg.Cadeias.Keys);
                names.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string n in names) lstChains.Items.Add(n);
                if (selected != null && lstChains.Items.Contains(selected)) lstChains.SelectedItem = selected;
            };
            Action clearChainChecks = delegate
            {
                for (int i = 0; i < clbProviders.Items.Count; i++) clbProviders.SetItemChecked(i, false);
            };
            refreshChainList();
            lstChains.SelectedIndexChanged += delegate
            {
                clearChainChecks();
                string name = lstChains.SelectedItem as string;
                if (string.IsNullOrEmpty(name)) return;
                txtChainName.Text = name;
                List<string> ids;
                if (!cfg.Cadeias.TryGetValue(name, out ids) || ids == null) return;
                for (int i = 0; i < clbProviders.Items.Count; i++)
                {
                    string id = Convert.ToString(clbProviders.Items[i]);
                    clbProviders.SetItemChecked(i, ids.Contains(id));
                }
            };
            btnChainNew.Click += delegate
            {
                lstChains.SelectedIndex = -1;
                txtChainName.Text = "";
                clearChainChecks();
                txtChainName.Focus();
            };
            btnChainSave.Click += delegate
            {
                string name = (txtChainName.Text ?? "").Trim().ToLowerInvariant();
                if (name.Length == 0 || !System.Text.RegularExpressions.Regex.IsMatch(name, "^[a-z0-9_-]{1,32}$"))
                {
                    UiMessageBox.Show(this, I18n.T("chains_invalid_name"), I18n.T("chains_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                List<string> ids = new List<string>();
                foreach (object item in clbProviders.CheckedItems)
                {
                    string id = Convert.ToString(item);
                    if (id.Length > 0 && !ids.Contains(id)) ids.Add(id);
                }
                if (ids.Count == 0)
                {
                    UiMessageBox.Show(this, I18n.T("chains_no_providers"), I18n.T("chains_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SaveChain(cfg, name, ids);
                refreshChainList();
                lstChains.SelectedItem = name;
                if (loadLimitsAction != null) loadLimitsAction();
                if (loadCapabilitiesAction != null) loadCapabilitiesAction();
                if (providersChangedAction != null) providersChangedAction();
                UiMessageBox.Show(this, I18n.T("chains_saved") + "  model: " + name, I18n.T("chains_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            btnChainRemove.Click += delegate
            {
                string name = lstChains.SelectedItem as string;
                if (string.IsNullOrEmpty(name))
                {
                    UiMessageBox.Show(this, I18n.T("chains_select"), I18n.T("chains_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                RemoveChain(cfg, name);
                refreshChainList();
                txtChainName.Text = "";
                clearChainChecks();
                if (loadLimitsAction != null) loadLimitsAction();
                if (loadCapabilitiesAction != null) loadCapabilitiesAction();
                if (providersChangedAction != null) providersChangedAction();
                UiMessageBox.Show(this, I18n.T("chains_removed"), I18n.T("chains_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            List<IntegrationRow> rows = new List<IntegrationRow>();
            rows.Add(new IntegrationRow { Id = "opencode", Name = "OpenCode", Adapter = new OpenCodeAdapter(), Path = OpenCodeAdapter.DefaultConfigPath() });
            rows.Add(new IntegrationRow { Id = "goose", Name = "Goose", Adapter = new GooseAdapter(), Path = GooseAdapter.DefaultConfigPath() });

            Action refreshGrid = delegate
            {
                grid.Rows.Clear();
                foreach (IntegrationRow row in rows)
                {
                    string status;
                    if (!row.Adapter.IsDetected()) status = I18n.T("integration_status_not_detected");
                    else
                    {
                        status = I18n.T("integration_status_detected");
                        try
                        {
                            if (File.Exists(row.Path))
                            {
                                status = I18n.T("integration_status_detected");
                            }
                        }
                        catch { }
                    }
                    grid.Rows.Add(row.Name, status, row.Id);
                }
            };
            refreshGrid();

            Action<IntegrationRow> doSync = delegate(IntegrationRow row)
            {
                try
                {
                    ConfigStore current = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    IntegrationPlan plan = row.Adapter.BuildPlan(current, row.Path);
                    if (plan.HasErrors)
                    {
                        UiMessageBox.Show(this, I18n.T("integration_sync_failed", row.Name, plan.ErrorMessage), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    row.Adapter.Apply(plan, row.Adapter is OpenCodeAdapter ? OpenCodeAdapter.DefaultBackupRoot() : GooseAdapter.DefaultBackupRoot());
                    if (plan.HasErrors)
                    {
                        UiMessageBox.Show(this, I18n.T("integration_sync_failed", row.Name, plan.ErrorMessage), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (loadLimitsAction != null) loadLimitsAction();
                    if (loadCapabilitiesAction != null) loadCapabilitiesAction();
                    UiMessageBox.Show(this, I18n.T("integration_sync_ok", row.Name), I18n.T("settings_integrations"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    refreshGrid();
                }
                catch (Exception ex)
                {
                    UiMessageBox.Show(this, I18n.T("integration_sync_failed", row.Name, Diagnostics.Sanitize(ex.Message)), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            syncAll.Click += delegate
            {
                foreach (IntegrationRow row in rows)
                {
                    if (row.Adapter.IsDetected()) doSync(row);
                }
                refreshGrid();
            };

            addUnknown.Click += delegate
            {
                using (Form dlg = new Form())
                {
                    dlg.Text = I18n.T("integration_custom_title");
                    dlg.ClientSize = new Size(420, 180);
                    dlg.StartPosition = FormStartPosition.CenterParent;
                    dlg.BackColor = Ui.Background; dlg.ForeColor = Ui.Ink;
                    Label l1 = new Label { Text = I18n.T("integration_custom_name"), AutoSize = true, Location = new Point(12, 12) };
                    TextBox t1 = Ui.TextBox(false); t1.Location = new Point(12, 32); t1.Width = 396;
                    Label l2 = new Label { Text = I18n.T("integration_custom_path"), AutoSize = true, Location = new Point(12, 62) };
                    TextBox t2 = Ui.TextBox(false); t2.Location = new Point(12, 82); t2.Width = 396;
                    Button ok = Ui.Button(I18n.T("save"), true, 100); ok.Location = new Point(308, 130); ok.DialogResult = DialogResult.OK;
                    dlg.Controls.Add(l1); dlg.Controls.Add(t1); dlg.Controls.Add(l2); dlg.Controls.Add(t2); dlg.Controls.Add(ok);
                    dlg.AcceptButton = ok;
                    Ui.ApplyTheme(dlg);
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        try
                        {
                            AppPaths.EnsureDataFolders();
                            string file = Path.Combine(AppPaths.DataFolder, "custom_integrations.json");
                            List<Dictionary<string, string>> list = new List<Dictionary<string, string>>();
                            if (File.Exists(file))
                            {
                                try
                                {
                                    JavaScriptSerializer ser = new JavaScriptSerializer();
                                    list = ser.Deserialize<List<Dictionary<string, string>>>(File.ReadAllText(file, Encoding.UTF8));
                                    if (list == null) list = new List<Dictionary<string, string>>();
                                }
                                catch { list = new List<Dictionary<string, string>>(); }
                            }
                            Dictionary<string, string> entry = new Dictionary<string, string>();
                            entry["name"] = t1.Text.Trim();
                            entry["path"] = t2.Text.Trim();
                            list.Add(entry);
                            string json = new JavaScriptSerializer().Serialize(list);
                            AppSettings.AtomicWrite(file, json);
                            if (AppSettings.Current != null && AppSettings.Current.LogsEnabled)
                            {
                                try
                                {
                                    string line = "{\"type\":\"custom_integration\",\"name\":\"" + Diagnostics.Sanitize(t1.Text.Trim()) + "\"}";
                                    File.AppendAllText(Path.Combine(AppPaths.DataFolder, "event_log.jsonl"), line + "\n", new UTF8Encoding(false));
                                }
                                catch { }
                            }
                            UiMessageBox.Show(this, I18n.T("integration_custom_saved", file), I18n.T("settings_integrations"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        catch (Exception ex)
                        {
                            UiMessageBox.Show(this, Diagnostics.Sanitize(ex.Message), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            };

            btnDiff.Click += delegate
            {
                if (grid.CurrentRow == null) return;
                string id = Convert.ToString(grid.CurrentRow.Cells["colId"].Value);
                IntegrationRow row = null;
                foreach (IntegrationRow r in rows) if (r.Id == id) { row = r; break; }
                if (row == null) return;
                try
                {
                    ConfigStore current = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    IntegrationPlan plan = row.Adapter.BuildPlan(current, row.Path);
                    if (plan.HasErrors)
                    {
                        UiMessageBox.Show(this, plan.ErrorMessage, I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    using (Form dlg = new Form())
                    {
                        dlg.Text = I18n.T("integration_diff_title");
                        dlg.ClientSize = new Size(600, 400);
                        dlg.StartPosition = FormStartPosition.CenterParent;
                        dlg.BackColor = Ui.Background;
                        TextBox txt = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, Dock = DockStyle.Fill, Font = new Font("Consolas", 9F), Text = string.IsNullOrEmpty(plan.PreviewText) ? I18n.T("integration_diff_empty") : plan.PreviewText };
                        dlg.Controls.Add(txt);
                        Ui.ApplyTheme(dlg);
                        dlg.ShowDialog(this);
                    }
                }
                catch (Exception ex)
                {
                    UiMessageBox.Show(this, Diagnostics.Sanitize(ex.Message), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            btnSync.Click += delegate
            {
                if (grid.CurrentRow == null) return;
                string id = Convert.ToString(grid.CurrentRow.Cells["colId"].Value);
                IntegrationRow row = null;
                foreach (IntegrationRow r in rows) if (r.Id == id) { row = r; break; }
                if (row == null) return;
                doSync(row);
            };

            btnRevert.Click += delegate
            {
                if (grid.CurrentRow == null) return;
                string id = Convert.ToString(grid.CurrentRow.Cells["colId"].Value);
                IntegrationRow row = null;
                foreach (IntegrationRow r in rows) if (r.Id == id) { row = r; break; }
                if (row == null) return;
                try
                {
                    string backupRoot = row.Adapter is OpenCodeAdapter ? OpenCodeAdapter.DefaultBackupRoot() : GooseAdapter.DefaultBackupRoot();
                    row.Adapter.Revert(backupRoot);
                    UiMessageBox.Show(this, I18n.T("integration_revert_ok", row.Name), I18n.T("settings_integrations"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    UiMessageBox.Show(this, Diagnostics.Sanitize(ex.Message), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            loadLimitsAction = delegate
            {
                limitsGrid.Rows.Clear();
                Dictionary<string, ModelLimit> limits = LimitsStore.Load();
                List<string> modelIds = new List<string>();
                try
                {
                    ConfigStore c = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    if (c != null && c.Cadeia != null)
                        foreach (Provider p in c.Cadeia) if (!string.IsNullOrWhiteSpace(p.Id) && !modelIds.Contains(p.Id)) modelIds.Add(p.Id);
                }
                catch { }
                if (!modelIds.Contains("auto")) modelIds.Insert(0, "auto");
                foreach (string mid in modelIds)
                {
                    // Sempre mostra o valor efetivo (nunca 0/0): o que nao estiver
                    // salvo recebe o padrao do aplicativo (200000 / 32768).
                    ModelLimit ml = LimitsStore.Effective(limits, mid);
                    limitsGrid.Rows.Add(mid, ml.context, ml.output);
                }
            };
            loadLimitsAction();

            loadCapabilitiesAction = delegate
            {
                capsGrid.Rows.Clear();
                Dictionary<string, ModelCapabilities> store = CapabilitiesStore.Load();
                List<Provider> list = new List<Provider>();
                List<string> seen = new List<string>();
                try
                {
                    ConfigStore c = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    if (c != null)
                    {
                        if (c.Cadeia != null)
                            foreach (Provider p in c.Cadeia)
                                if (p != null && !string.IsNullOrWhiteSpace(p.Id) && !seen.Contains(p.Id))
                                { seen.Add(p.Id); list.Add(p); }
                        if (c.Desativados != null)
                            foreach (Provider p in c.Desativados)
                                if (p != null && !string.IsNullOrWhiteSpace(p.Id) && !seen.Contains(p.Id))
                                { seen.Add(p.Id); list.Add(p); }
                    }
                }
                catch { }
                foreach (Provider p in list)
                {
                    ModelCapabilities e = CapabilitiesStore.EffectiveForProvider(store, p);
                    int idx = capsGrid.Rows.Add(p.Id, p.Model, e.images, e.audio, e.video, e.pdf, e.tools);
                    capsGrid.Rows[idx].Tag = p;
                }
            };
            loadCapabilitiesAction();

            btnSaveCapabilities.Click += delegate
            {
                try
                {
                    capsGrid.EndEdit();
                    Dictionary<string, ModelCapabilities> store = CapabilitiesStore.Load();
                    foreach (DataGridViewRow r in capsGrid.Rows)
                    {
                        Provider p = r.Tag as Provider;
                        if (p == null) continue;
                        string key = !string.IsNullOrWhiteSpace(p.Model) ? p.Model.Trim() : p.Id.Trim();
                        if (key.Length == 0) continue;
                        store[key] = new ModelCapabilities
                        {
                            images = CellBool(r.Cells["colCapImages"].Value),
                            audio = CellBool(r.Cells["colCapAudio"].Value),
                            video = CellBool(r.Cells["colCapVideo"].Value),
                            pdf = CellBool(r.Cells["colCapPdf"].Value),
                            tools = CellBool(r.Cells["colCapTools"].Value)
                        };
                        if (!string.Equals(key, p.Id.Trim(), StringComparison.OrdinalIgnoreCase) && store.ContainsKey(p.Id.Trim()))
                            store.Remove(p.Id.Trim());
                    }
                    CapabilitiesStore.Save(store);
                    ConfigStore disk = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    CapabilitiesStore.ApplyToConfig(disk, store);
                    disk.Salvar();
                    cfg.Cadeia = disk.Cadeia; cfg.Desativados = disk.Desativados;
                    loadCapabilitiesAction();
                    string syncNote = "";
                    try
                    {
                        string opencode = OpenCodeSync.DefaultConfigPath();
                        if (File.Exists(opencode))
                        {
                            OpenCodeSyncResult sr = OpenCodeSync.Sync(disk, opencode, OpenCodeSync.DefaultBackupRoot(), false);
                            syncNote = sr.Ok ? " " + I18n.T("integration_limits_synced", sr.Count) : " " + I18n.T("api_sync_failed", Diagnostics.Sanitize(sr.Message));
                        }
                    }
                    catch (Exception ex) { syncNote = " " + I18n.T("api_sync_failed", Diagnostics.Sanitize(ex.Message)); }
                    Diagnostics.Record("settings", "capabilities_saved", "models=" + store.Count);
                    if (providersChangedAction != null) providersChangedAction();
                    if (loadLimitsAction != null) loadLimitsAction();
                    UiMessageBox.Show(this, I18n.T("integration_caps_saved") + syncNote, I18n.T("settings_integrations"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    UiMessageBox.Show(this, Diagnostics.Sanitize(ex.Message), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            btnSaveLimits.Click += delegate
            {
                try
                {
                    limitsGrid.EndEdit();
                    Dictionary<string, ModelLimit> toSave = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase);
                    foreach (DataGridViewRow r in limitsGrid.Rows)
                    {
                        string mid = Convert.ToString(r.Cells["colLimitModel"].Value);
                        if (string.IsNullOrWhiteSpace(mid)) continue;
                        int ctx = 0, outv = 0;
                        int.TryParse(Convert.ToString(r.Cells["colLimitContext"].Value), out ctx);
                        int.TryParse(Convert.ToString(r.Cells["colLimitOutput"].Value), out outv);
                        ModelLimit resolved = LimitsStore.Resolve(ctx, outv);
                        toSave[mid] = resolved;
                    }
                    LimitsStore.Save(toSave);
                    loadLimitsAction();
                    string syncNote = "";
                    try
                    {
                        string opencode = OpenCodeSync.DefaultConfigPath();
                        if (File.Exists(opencode))
                        {
                            ConfigStore current = ConfigStore.Carregar(AppPaths.ProvidersFile);
                            OpenCodeSyncResult sr = OpenCodeSync.Sync(current, opencode, OpenCodeSync.DefaultBackupRoot(), false);
                            syncNote = sr.Ok ? " " + I18n.T("integration_limits_synced", sr.Count) : " " + I18n.T("api_sync_failed", Diagnostics.Sanitize(sr.Message));
                        }
                    }
                    catch (Exception ex) { syncNote = " " + I18n.T("api_sync_failed", Diagnostics.Sanitize(ex.Message)); }
                    Diagnostics.Record("settings", "limits_saved", "models=" + toSave.Count);
                    UiMessageBox.Show(this, I18n.T("integration_limits_saved") + syncNote, I18n.T("settings_integrations"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    UiMessageBox.Show(this, Diagnostics.Sanitize(ex.Message), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            RefreshToken();
            Ui.ApplyTheme(page);
            return page;
        }

        private static Panel MakeSeparator()
        {
            return new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Ui.Border, Margin = new Padding(0, 6, 0, 6) };
        }

        private class IntegrationRow
        {
            public string Id;
            public string Name;
            public IIntegrationAdapter Adapter;
            public string Path;
        }

        // Grava a cadeia nomeada em providers.json (recarrega do disco para nao
        // levar junto edicoes pendentes da tela principal) e espelha na copia em
        // memoria usada por esta janela.
        private static void SaveChain(ConfigStore memory, string name, List<string> ids)
        {
            ConfigStore disk = ConfigStore.Carregar(AppPaths.ProvidersFile);
            disk.Cadeias[name] = new List<string>(ids);
            disk.Salvar();
            memory.Cadeias[name] = new List<string>(ids);
            Diagnostics.Record("settings", "chain_saved", "name=" + name + "; providers=" + string.Join(",", ids.ToArray()));
        }

        private static void RemoveChain(ConfigStore memory, string name)
        {
            ConfigStore disk = ConfigStore.Carregar(AppPaths.ProvidersFile);
            disk.Cadeias.Remove(name);
            disk.Salvar();
            memory.Cadeias.Remove(name);
            Diagnostics.Record("settings", "chain_removed", "name=" + name);
        }

        private void SyncOpenCode()
        {
            ConfigStore current;
            try { current = ConfigStore.Carregar(AppPaths.ProvidersFile); }
            catch (Exception ex)
            {
                Diagnostics.Record("settings", "opencode_sync_error", ex.GetType().Name + ": " + ex.Message);
                UiMessageBox.Show(this, I18n.T("api_sync_failed", Diagnostics.Sanitize(ex.Message)), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            OpenCodeSyncResult r = OpenCodeSync.Sync(current, OpenCodeSync.DefaultConfigPath(), OpenCodeSync.DefaultBackupRoot());
            if (!r.Ok)
            {
                Diagnostics.Record("settings", "opencode_sync_error", r.Message);
                UiMessageBox.Show(this, I18n.T("api_sync_failed", Diagnostics.Sanitize(r.Message)), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Diagnostics.Record("settings", "opencode_sync_ok", "models=" + r.Count + "; backup=" + (r.BackupPath.Length > 0 ? "created" : "none"));
            if (loadLimitsAction != null) loadLimitsAction();
            if (loadCapabilitiesAction != null) loadCapabilitiesAction();
            UiMessageBox.Show(this, I18n.T("api_sync_ok", r.Count), I18n.T("settings_api"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RotateKey()
        {
            if (UiMessageBox.Show(this, I18n.T("api_rotate_confirm"), I18n.T("settings_api"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            btnRotateKey.Enabled = false;
            Cursor = Cursors.WaitCursor;
            try
            {
                // Token antigo fica somente em memoria durante a rotação (nunca em disco).
                string oldToken = AppPaths.ReadRouterToken();
                bool hadToken = oldToken.Length > 0;

                try { ConnectionProbe.StopRouterPids(cfg.Porta, AppPaths.DataFolder); }
                catch (Exception ex) { Diagnostics.Record("settings", "key_rotation_stop_error", ex.GetType().Name + ": " + ex.Message); }

                for (int i = 0; i < 30; i++)
                {
                    if (ConnectionProbe.RouterPids(cfg.Porta, AppPaths.DataFolder).Length == 0 && !ConnectionProbe.IsPortListening(cfg.Porta)) break;
                    System.Threading.Thread.Sleep(150);
                }

                try { if (File.Exists(AppPaths.RouterTokenFile)) File.Delete(AppPaths.RouterTokenFile); }
                catch (Exception ex) { Diagnostics.Record("settings", "key_rotation_delete_error", ex.GetType().Name + ": " + ex.Message); }

                BridgeResult r = ChatBridge.RouterCommand("start", cfg.Porta);
                if (!r.Ok)
                {
                    // Falha: restaurar a chave antiga em disco e subir o roteador de novo.
                    bool restored = false;
                    if (hadToken)
                    {
                        try
                        {
                            File.WriteAllText(AppPaths.RouterTokenFile, oldToken, new UTF8Encoding(false));
                            restored = true;
                        }
                        catch (Exception ex) { Diagnostics.Record("settings", "key_rotation_restore_error", ex.GetType().Name + ": " + ex.Message); }
                        try { ChatBridge.RouterCommand("start", cfg.Porta); } catch { }
                    }
                    if (restored)
                        UiMessageBox.Show(this, I18n.T("api_rotate_router_fail"), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    else
                        UiMessageBox.Show(this, I18n.T("api_rotate_router_fail_lost"), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Diagnostics.Record("settings", "key_rotation_failed", r.Message);
                    return;
                }

                // Sucesso: descartar o token antigo da memoria (sem arquivo em disco).
                oldToken = null;

                RefreshToken();

                UiMessageBox.Show(this, I18n.T("api_rotate_success"), I18n.T("settings_api"), MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (AppSettings.Current != null && AppSettings.Current.LogsEnabled)
                {
                    try
                    {
                        AppPaths.EnsureDataFolders();
                        string line = "{\"type\":\"key_rotation\",\"action\":\"rotated\"}";
                        File.AppendAllText(Path.Combine(AppPaths.DataFolder, "event_log.jsonl"), line + "\n", new UTF8Encoding(false));
                    }
                    catch { }
                }
                Diagnostics.Record("settings", "key_rotation_ok", "rotated");
            }
            finally
            {
                Cursor = Cursors.Default;
                btnRotateKey.Enabled = true;
            }
        }

        private void RefreshToken()
        {
            apiToken = AppPaths.ReadRouterToken();
            if (apiToken.Length == 0)
            {
                txtApiToken.PasswordChar = '\0';
                txtApiToken.Text = I18n.T("api_token_missing");
                chkShowToken.Checked = false;
                chkShowToken.Enabled = false;
                btnCopyToken.Enabled = false;
                return;
            }
            txtApiToken.Text = apiToken;
            chkShowToken.Enabled = true;
            btnCopyToken.Enabled = true;
            ApplyTokenMask();
        }

        private void ApplyTokenMask()
        {
            if (apiToken.Length == 0) return;
            txtApiToken.PasswordChar = chkShowToken.Checked ? '\0' : '•';
        }

        private void CopyText(string value)
        {
            try
            {
                Clipboard.SetText(value);
            }
            catch (Exception ex)
            {
                Diagnostics.Record("settings", "api_copy_error", ex.GetType().Name);
                UiMessageBox.Show(this, I18n.T("api_copy_failed"), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static TableLayoutPanel BaseTable(Control parent)
        {
            TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 10 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130)); table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            parent.Controls.Add(table); return table;
        }

        private static void AddLabel(TableLayoutPanel table, int row, string text)
        {
            table.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(0, 8, 8, 0) }, 0, row);
        }

        private static void AddWrapped(TableLayoutPanel table, int row, string text)
        {
            Label l = new Label { Text = text, AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 4, 0, 14) };
            table.Controls.Add(l, 1, row);
        }

        private void SaveSettings()
        {
            string oldData = AppPaths.DataFolder;
            bool oldTaskbar = AppSettings.Current.TaskbarShortcut;
            bool oldDesktop = AppSettings.Current.DesktopShortcut;
            bool oldStartup = AppSettings.Current.StartWithWindows;
            bool oldLogs = AppSettings.Current.LogsEnabled;
            string newData = txtData.Text.Trim();
            try
            {
                TemaApp newTheme = (TemaApp)cboTheme.SelectedIndex;
                if (newTheme == TemaApp.Personalizado)
                {
                    double bgText = Ui.ContrastRatio(customBg, customText);
                    double accentText = Ui.ContrastRatio(customAccent, Ui.TextOnAccent(customAccent));
                    double worst = Math.Min(bgText, accentText);
                    if (worst < 4.5 && UiMessageBox.Show(this, I18n.T("theme_contrast_save_confirm", worst.ToString("0.0")), I18n.T("theme_contrast_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                }
                if (string.IsNullOrWhiteSpace(newData)) throw new InvalidOperationException(I18n.T("data_folder"));
                newData = Path.GetFullPath(Environment.ExpandEnvironmentVariables(newData));
                if (!Directory.Exists(newData)) Directory.CreateDirectory(newData);
                AppSettings.Current.Language = (Idioma)cboLanguage.SelectedIndex;
                AppSettings.Current.LogsEnabled = chkLogs.Checked;
                AppSettings.Current.AutoUpdate = chkUpdates.Checked;
                // Sem o modo avancado ligado, a atualizacao preserva tudo.
                bool advanced = advancedUpdateOn;
                AppSettings.Current.UpdateResetPreferences = advanced && ScopeAllowed("prefs", false);
                AppSettings.Current.UpdateResetProviders = advanced && ScopeAllowed("providers", false);
                AppSettings.Current.UpdateResyncOpenCode = advanced && ScopeAllowed("opencode", false);
                AppSettings.Current.DesktopShortcut = chkDesktop.Checked;
                AppSettings.Current.TaskbarShortcut = chkTaskbar.Checked;
                AppSettings.Current.CloseRouterOnExit = chkCloseRouter.Checked;
                AppSettings.Current.KeepInTray = chkTray.Checked;
                AppSettings.Current.StartWithWindows = chkStartup.Checked;
                AppSettings.Current.ShowTooltips = chkShowTooltips.Checked;
                AppSettings.Current.ExperimentalMode = chkExperimentalMode.Checked;
                AppSettings.Current.ChainProfile = (AppSettings.ChainProfileType)cboChainProfile.SelectedIndex;
                AppSettings.Current.CompactMode = chkCompactMode.Checked;
                AppSettings.Current.Theme = newTheme;
                AppSettings.Current.ThemeCustomBackground = Ui.ToHex(customBg);
                AppSettings.Current.ThemeCustomText = Ui.ToHex(customText);
                AppSettings.Current.ThemeCustomAccent = Ui.ToHex(customAccent);
                AppSettings.Current.DataFolder = newData;
                AppSettings.Current.Save();
                if (!string.Equals(oldData, newData, StringComparison.OrdinalIgnoreCase))
                {
                    CopyIfMissing(oldData, newData);
                    Diagnostics.Record("settings", "data_folder_changed", "configuration copied without overwriting destination");
                }
                if (chkDesktop.Checked != oldDesktop) ShortcutManager.ApplyDesktop(chkDesktop.Checked);
                if (chkTaskbar.Checked != oldTaskbar) ShortcutManager.ApplyTaskbar(chkTaskbar.Checked);
                // So mexe no auto-start/tarefa agendada quando o estado muda (ou quando
                // os logs mudaram e o roteador roda por script/tarefa), evitando
                // reaplicar schtasks a cada salvamento.
                bool startupChanged = chkStartup.Checked != oldStartup;
                bool logsChanged = chkLogs.Checked != oldLogs;
                if (startupChanged || (logsChanged && chkStartup.Checked))
                {
                    RouterAutomation.Apply(chkStartup.Checked, cfg.Porta);
                    RouterAutomation.ApplyTask(chkStartup.Checked, cfg.Porta);
                }
                bool orchChanged = chkOrchestrator.Checked != cfg.OrchestratorEnabled;
                if (orchChanged)
                {
                    ConfigStore disk = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    disk.OrchestratorEnabled = chkOrchestrator.Checked;
                    disk.Salvar();
                    cfg.OrchestratorEnabled = chkOrchestrator.Checked;
                    Diagnostics.Record("settings", "orchestrator", chkOrchestrator.Checked ? "enabled" : "disabled");
                }
                Diagnostics.Record("settings", "saved", "language=" + AppSettings.Current.Language + "; logs=" + AppSettings.Current.LogsEnabled + "; auto_update=" + AppSettings.Current.AutoUpdate + "; close_router=" + AppSettings.Current.CloseRouterOnExit + "; tray=" + AppSettings.Current.KeepInTray + "; startup=" + AppSettings.Current.StartWithWindows + "; theme=" + AppSettings.Current.Theme + "; orchestrator=" + cfg.OrchestratorEnabled);
                DialogResult = DialogResult.OK; Close();
            }
            catch (Exception ex)
            {
                Diagnostics.Record("settings", "save_error", ex.GetType().Name + ": " + ex.Message);
                UiMessageBox.Show(this, Diagnostics.Sanitize(ex.Message), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void CopyIfMissing(string source, string destination)
        {
            if (!Directory.Exists(source)) return;
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(source.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar);
                string target = Path.Combine(destination, relative);
                if (File.Exists(target)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(file, target, false);
            }
        }

        private void CheckUpdate()
        {
            if (checking) return; checking = true; btnCheck.Enabled = false; lblUpdate.Text = I18n.T("check_now") + "…";
            Thread thread = new Thread(delegate()
            {
                UpdateResult check = UpdateManager.Check();
                UpdateResult downloaded = null;
                if (check.Ok && check.NewVersion) downloaded = UpdateManager.Download(check.Info);
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        checking = false; btnCheck.Enabled = true;
                        if (!check.Ok) lblUpdate.Text = I18n.T("update_failed", check.Message);
                        else if (!check.NewVersion) lblUpdate.Text = check.Message;
                        else if (downloaded == null || !downloaded.Ok) lblUpdate.Text = I18n.T("update_failed", downloaded == null ? "download" : downloaded.Message);
                        else
                        {
                            lblUpdate.Text = downloaded.Message;
                            string version = downloaded.Info != null ? downloaded.Info.Version : "";
                            if (UiMessageBox.Show(this, UpdateManager.BuildConfirmText(version), I18n.T("updates_confirm_title"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK)
                            {
                                UpdateManager.StartApplyAndRestart(downloaded.StagingFolder); Application.Exit();
                            }
                        }
                    }));
                }
                catch { }
            });
            thread.IsBackground = true; thread.Start();
        }

        private TabPage ExperimentTab()
        {
            TabPage page = new TabPage(I18n.T("experiment_title")); page.Name = "tabSettingsExperiment";
            page.BackColor = Ui.Background; page.Padding = new Padding(18); page.AutoScroll = true;
            TableLayoutPanel table = BaseTable(page);
            table.ColumnCount = 2; table.ColumnStyles.Clear();
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            chkExperimentalMode.Name = "chkExperimentalMode";
            chkExperimentalMode.Text = I18n.T("experimental_mode");
            chkExperimentalMode.AutoSize = true;
            chkExperimentalMode.Checked = AppSettings.Current.ExperimentalMode;
            table.Controls.Add(chkExperimentalMode, 0, 0); table.SetColumnSpan(chkExperimentalMode, 2);
            tips.SetToolTip(chkExperimentalMode, I18n.T("tip_experimental_mode"));

            Label profileTitle = new Label { Text = I18n.T("chain_profile_title"), AutoSize = true, ForeColor = Ui.Ink, Margin = new Padding(0, 12, 0, 2) };
            table.Controls.Add(profileTitle, 0, 1); table.SetColumnSpan(profileTitle, 2);
            Label profileHelp = new Label { Text = I18n.T("chain_profile_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted };
            table.Controls.Add(profileHelp, 0, 2); table.SetColumnSpan(profileHelp, 2);

            cboChainProfile.Name = "cboChainProfile"; cboChainProfile.DropDownStyle = ComboBoxStyle.DropDownList;
            cboChainProfile.Items.Add(I18n.T("chain_profile_fast"));   // r�pido
            cboChainProfile.Items.Add(I18n.T("chain_profile_quality"));// qualidade
            cboChainProfile.Items.Add(I18n.T("chain_profile_economy"));// econ�mico
            cboChainProfile.SelectedIndex = (int)AppSettings.Current.ChainProfile;
            table.Controls.Add(cboChainProfile, 0, 3); table.SetColumnSpan(cboChainProfile, 2);
            tips.SetToolTip(cboChainProfile, I18n.T("tip_chain_profile"));

            Label compactTitle = new Label { Text = I18n.T("compact_mode_title"), AutoSize = true, ForeColor = Ui.Ink, Margin = new Padding(0, 12, 0, 2) };
            table.Controls.Add(compactTitle, 0, 4); table.SetColumnSpan(compactTitle, 2);
            Label compactHelp = new Label { Text = I18n.T("compact_mode_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted };
            table.Controls.Add(compactHelp, 0, 5); table.SetColumnSpan(compactHelp, 2);

            chkCompactMode.Name = "chkCompactMode";
            chkCompactMode.Text = I18n.T("compact_mode");
            chkCompactMode.AutoSize = true;
            chkCompactMode.Checked = AppSettings.Current.CompactMode;
            table.Controls.Add(chkCompactMode, 0, 6); table.SetColumnSpan(chkCompactMode, 2);
            tips.SetToolTip(chkCompactMode, I18n.T("tip_compact_mode"));

            Label warning = new Label { Text = I18n.T("experiment_warning"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Warning, Margin = new Padding(0, 14, 0, 4) };
            table.Controls.Add(warning, 0, 7); table.SetColumnSpan(warning, 2);

            return page;
        }
    }

    public static class ReportExporter
    {
        public static void Export(IWin32Window owner, ConfigStore cfg)
        {
            try
            {
                using (SaveFileDialog dialog = new SaveFileDialog())
                {
                    dialog.Title = I18n.T("report_title"); dialog.Filter = "Text (*.txt)|*.txt";
                    dialog.FileName = "zentra-diagnostic-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
                    if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                    File.WriteAllText(dialog.FileName, Diagnostics.BuildReport(cfg), new System.Text.UTF8Encoding(false));
                    Diagnostics.Record("diagnostics", "report_exported", "user selected destination");
                    UiMessageBox.Show(owner, I18n.T("report_saved", dialog.FileName), I18n.T("export_report"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                Diagnostics.Record("diagnostics", "report_error", ex.GetType().Name + ": " + ex.Message);
                UiMessageBox.Show(owner, Diagnostics.Sanitize(ex.Message), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
