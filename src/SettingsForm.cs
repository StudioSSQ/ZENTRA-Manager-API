// Configuracoes gerais, diagnostico opcional e atualizacoes.
using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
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
        private readonly ComboBox cboLanguage = new ThemedComboBox();
        private readonly TextBox txtData = Ui.TextBox(false);
        private readonly CheckBox chkDesktop = new ThemedCheckBox();
        private readonly CheckBox chkTaskbar = new ThemedCheckBox();
        private readonly CheckBox chkLogs = new ThemedCheckBox();
        private readonly CheckBox chkUpdates = new ThemedCheckBox();
        private readonly CheckBox chkCloseRouter = new ThemedCheckBox();
        private readonly CheckBox chkTray = new ThemedCheckBox();
        private readonly CheckBox chkStartup = new ThemedCheckBox();
        private readonly CheckBox chkShowTooltips = new ThemedCheckBox();
        private readonly Label lblUpdate = new Label();
        private readonly Button btnCheck = Ui.Button(I18n.T("check_now"), false, 150);
        private readonly TextBox txtApiUrl = Ui.TextBox(false);
        private readonly TextBox txtApiToken = Ui.TextBox(false);
        private readonly CheckBox chkShowToken = new ThemedCheckBox();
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

        public SettingsForm(ConfigStore config, Action connect = null, Action openDataFolder = null, Action refresh = null, Action clearCooldowns = null, Action stopRouter = null, Action repair = null)
        {
            cfg = config;
            connectAction = connect; openDataFolderAction = openDataFolder; refreshAction = refresh;
            clearCooldownsAction = clearCooldowns; stopRouterAction = stopRouter; repairAction = repair;
            Text = I18n.T("settings"); Ui.SetIcon(this);
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(720, 520); MinimumSize = new Size(620, 460);
            Font = new Font("Segoe UI", 9F); BackColor = Ui.Background; Padding = new Padding(12);
            InitThemeFields();

            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); Controls.Add(root);
            TabControl tabs = new ThemedTabControl { Dock = DockStyle.Fill, Padding = new Point(15, 5), ItemSize = new Size(120, 30), SizeMode = TabSizeMode.Fixed, Name = "tabsSettings" }; root.Controls.Add(tabs, 0, 0);
            tabs.TabPages.Add(GeneralTab()); tabs.TabPages.Add(AppearanceTab()); tabs.TabPages.Add(DiagnosticsTab()); tabs.TabPages.Add(UpdatesTab());
            TabPage apiPage = ApiTab(); tabs.TabPages.Add(apiPage);
            tabs.SelectedIndexChanged += delegate { if (ReferenceEquals(tabs.SelectedTab, apiPage)) RefreshToken(); };

            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            root.Controls.Add(buttons, 0, 1);
            Button save = Ui.Button(I18n.T("save"), true, 110); save.Name = "btnSettingsSave"; buttons.Controls.Add(save);
            tips.SetToolTip(save, I18n.T("tip_settings_save"));
            Button cancel = Ui.Button(I18n.T("cancel"), false, 110); cancel.DialogResult = DialogResult.Cancel; buttons.Controls.Add(cancel);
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
            return page;
        }

        private TabPage UpdatesTab()
        {
            TabPage page = new TabPage(I18n.T("settings_updates")); page.BackColor = Ui.Background; page.Padding = new Padding(18);
            TableLayoutPanel table = BaseTable(page);
            chkUpdates.Name = "chkAutoUpdate"; chkUpdates.Text = I18n.T("auto_update"); chkUpdates.AutoSize = true; chkUpdates.Checked = AppSettings.Current.AutoUpdate;
            table.Controls.Add(chkUpdates, 0, 0); table.SetColumnSpan(chkUpdates, 2);
            Label help = new Label { Text = I18n.T("updates_help"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted };
            table.Controls.Add(help, 0, 1); table.SetColumnSpan(help, 2);
            btnCheck.Name = "btnCheckUpdates"; table.Controls.Add(btnCheck, 0, 2);
            lblUpdate.AutoSize = true; lblUpdate.MaximumSize = new Size(600, 0); lblUpdate.ForeColor = Ui.Muted;
            lblUpdate.Text = string.IsNullOrEmpty(UpdateManager.ManifestUrl()) ? I18n.T("update_not_configured") : "";
            table.Controls.Add(lblUpdate, 0, 3); table.SetColumnSpan(lblUpdate, 2);
            btnCheck.Click += delegate { CheckUpdate(); };
            return page;
        }

        private TabPage ApiTab()
        {
            TabPage page = new TabPage(I18n.T("settings_api"));
            page.Name = "tabSettingsApi"; page.BackColor = Ui.Background; page.Padding = new Padding(18);
            TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 10 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Controls.Add(table);

            string baseUrl = "http://127.0.0.1:" + cfg.Porta + "/v1";

            Label lblUrl = new Label { Text = I18n.T("api_endpoint_label"), AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
            table.Controls.Add(lblUrl, 0, 0);
            Panel urlPanel = new Panel { Dock = DockStyle.Fill, Height = 31, Margin = new Padding(0, 0, 0, 14) };
            txtApiUrl.Name = "txtApiEndpoint"; txtApiUrl.ReadOnly = true; txtApiUrl.Text = baseUrl; txtApiUrl.Dock = DockStyle.Fill;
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
            table.Controls.Add(chkShowToken, 0, 4);

            lblTokenStatus.Name = "lblApiTokenStatus"; lblTokenStatus.AutoSize = true; lblTokenStatus.MaximumSize = new Size(600, 0);
            lblTokenStatus.ForeColor = Ui.Muted; lblTokenStatus.Margin = new Padding(0, 0, 0, 14);
            table.Controls.Add(lblTokenStatus, 0, 5);

            Label helpOpenCode = new Label { Text = I18n.T("api_help_opencode"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 0, 0, 6) };
            table.Controls.Add(helpOpenCode, 0, 6);
            Label helpLegacy = new Label { Text = I18n.T("api_help_legacy"), AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 0, 0, 6) };
            table.Controls.Add(helpLegacy, 0, 7);

            FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 6, 0, 0) };
            table.Controls.Add(actions, 0, 8);
            Button sync = Ui.Button(I18n.T("api_sync_opencode"), false, 310); sync.Name = "btnSyncOpencode"; actions.Controls.Add(sync);
            Button connect = Ui.Button(I18n.T("connect"), false, 248); connect.Name = "btnConnectChat"; actions.Controls.Add(connect);
            sync.Click += delegate { SyncOpenCode(); };
            tips.SetToolTip(sync, I18n.T("tip_sync_models"));
            connect.Click += delegate { if (connectAction != null) connectAction(); };
            tips.SetToolTip(connect, I18n.T("tip_connect"));

            RefreshToken();
            return page;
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
            UiMessageBox.Show(this, I18n.T("api_sync_ok", r.Count), I18n.T("settings_api"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RotateKey()
        {
            if (UiMessageBox.Show(this, I18n.T("api_rotate_confirm"), I18n.T("settings_api"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            btnRotateKey.Enabled = false;
            Cursor = Cursors.WaitCursor;
            try
            {
                string oldToken = AppPaths.ReadRouterToken();
                bool hadToken = oldToken.Length > 0;

                string backupPath = "";
                bool backupCreated = false;
                if (hadToken)
                {
                    try
                    {
                        string backupDir = Path.Combine(Path.GetDirectoryName(AppPaths.BaseDir), "00_SECRETARIA", "Backups");
                        Directory.CreateDirectory(backupDir);
                        string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                        backupPath = Path.Combine(backupDir, "router-token-" + timestamp + ".txt");
                        File.WriteAllText(backupPath, oldToken, new UTF8Encoding(false));
                        backupCreated = true;
                    }
                    catch (Exception ex)
                    {
                        Diagnostics.Record("settings", "key_rotation_backup_error", ex.GetType().Name + ": " + ex.Message);
                    }
                }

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
                    string pathToShow = backupCreated ? backupPath : AppPaths.RouterTokenFile;
                    UiMessageBox.Show(this, I18n.T("api_rotate_router_fail", pathToShow), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Diagnostics.Record("settings", "key_rotation_failed", r.Message);
                    return;
                }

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
                AppSettings.Current.DesktopShortcut = chkDesktop.Checked;
                AppSettings.Current.TaskbarShortcut = chkTaskbar.Checked;
                AppSettings.Current.CloseRouterOnExit = chkCloseRouter.Checked;
                AppSettings.Current.KeepInTray = chkTray.Checked;
                AppSettings.Current.StartWithWindows = chkStartup.Checked;
                AppSettings.Current.ShowTooltips = chkShowTooltips.Checked;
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
                if (chkStartup.Checked)
                {
                    RouterAutomation.Apply(true, cfg.Porta);
                    RouterAutomation.ApplyTask(true, cfg.Porta);
                }
                else if (oldStartup)
                {
                    RouterAutomation.Apply(false, cfg.Porta);
                    RouterAutomation.ApplyTask(false, cfg.Porta);
                }
                AppSettings.Current.Save();
                Diagnostics.Record("settings", "saved", "language=" + AppSettings.Current.Language + "; logs=" + AppSettings.Current.LogsEnabled + "; auto_update=" + AppSettings.Current.AutoUpdate + "; close_router=" + AppSettings.Current.CloseRouterOnExit + "; tray=" + AppSettings.Current.KeepInTray + "; startup=" + AppSettings.Current.StartWithWindows + "; theme=" + AppSettings.Current.Theme);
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
                            if (UiMessageBox.Show(this, downloaded.Message, I18n.T("settings_updates"), MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == DialogResult.OK)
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
