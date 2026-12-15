// Janela principal do ZENTRA Manager API.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ZentraManager
{
    public sealed class MainForm : Form
    {
        private ConfigStore cfg;
        private readonly Dictionary<Provider, string> pendingKeys = new Dictionary<Provider, string>();
        private readonly Dictionary<string, string> health = new Dictionary<string, string>();
        private DataGridView grid;
        private TextBox activity;
        private Label lblStatus;
        private Label lblConnection;
        private ToolTip tips;
        private Button bEdit, bRemove, bUp, bDown, bTest, bTestAll, bSave;
        private bool dirty;
        private bool building;
        private bool autoUpdateStarted;

        public MainForm()
        {
            cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
            Font = new Font("Segoe UI", 9F);
            BuildInterface();
            SynchronizeConnection(false);
            Shown += delegate { StartAutoUpdate(); };
        }

        private void BuildInterface()
        {
            building = true;
            Controls.Clear();
            if (tips != null) tips.Dispose();
            tips = Ui.Tips();
            Text = AppInfo.Nome + " v" + AppInfo.Versao;
            Ui.SetIcon(this); ClientSize = new Size(1160, 740); MinimumSize = new Size(980, 650);
            StartPosition = FormStartPosition.CenterScreen; BackColor = Ui.Background; Padding = new Padding(0);

            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 205)); Controls.Add(root);

            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(16, 10, 16, 8) };
            root.Controls.Add(header, 0, 0);
            PictureBox logo = Ui.Logo(40); logo.Location = new Point(16, 14); header.Controls.Add(logo);
            Label title = new Label { Text = AppInfo.Nome, Font = new Font("Segoe UI", 14F, FontStyle.Bold), ForeColor = Ui.Ink, AutoSize = true, Location = new Point(68, 8) };
            header.Controls.Add(title);
            Label sub = new Label { Text = I18n.T("version_line", AppInfo.Versao), ForeColor = Ui.Muted, AutoSize = true, Location = new Point(70, 42) };
            header.Controls.Add(sub);
            lblStatus = new Label { TextAlign = ContentAlignment.MiddleRight, Anchor = AnchorStyles.Top | AnchorStyles.Right, Size = new Size(310, 24), ForeColor = Ui.Muted };
            header.Controls.Add(lblStatus);
            lblConnection = new Label { TextAlign = ContentAlignment.MiddleRight, Anchor = AnchorStyles.Top | AnchorStyles.Right, Size = new Size(310, 20), ForeColor = Ui.Muted, Font = new Font("Segoe UI", 8.25F), Text = I18n.T("chat_checking") };
            header.Controls.Add(lblConnection);
            PositionHeaderLabels(header); header.Resize += delegate { PositionHeaderLabels(header); };

            TableLayoutPanel body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(12, 8, 12, 8) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 164)); root.Controls.Add(body, 0, 1);
            BuildGrid(body);
            BuildSideButtons(body);

            Panel footer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 0, 12, 10) }; root.Controls.Add(footer, 0, 2);
            activity = new TextBox
            {
                Name = "txtActivity", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(252, 252, 253), BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 8.5F)
            };
            footer.Controls.Add(activity);
            FlowLayoutPanel actions = new FlowLayoutPanel
            {
                Name = "panelActions", Dock = DockStyle.Bottom, Height = 78, FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true, Padding = new Padding(0, 3, 0, 0)
            };
            footer.Controls.Add(actions);
            AddFooterButton(actions, "connect", 248, delegate { using (ConnectionForm f = new ConnectionForm(cfg)) f.ShowDialog(this); UpdateConnectionStatus(); });
            AddFooterButton(actions, "settings", 132, delegate { OpenSettings(); });
            AddFooterButton(actions, "export_report", 145, delegate { ReportExporter.Export(this, cfg); });
            AddFooterButton(actions, "refresh", 145, delegate { CheckHealth(true); });
            AddFooterButton(actions, "clear_cooldowns", 135, delegate { ClearCooldowns(); });
            AddFooterButton(actions, "stop_router", 130, delegate { StopRouter(); });
            AddFooterButton(actions, "open_folder", 160, delegate { OpenDataFolder(); });

            LoadGrid(); CheckHealth(false); UpdateConnectionStatus(); UpdateTitle();
            building = false;
        }

        private void PositionHeaderLabels(Control header)
        {
            lblStatus.Location = new Point(header.Width - lblStatus.Width - 16, 8);
            lblConnection.Location = new Point(header.Width - lblConnection.Width - 16, 40);
        }

        private void BuildGrid(TableLayoutPanel body)
        {
            grid = new DataGridView
            {
                Name = "gridProviders", Dock = DockStyle.Fill, BackgroundColor = Color.White, BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ReadOnly = true,
                RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, GridColor = Color.FromArgb(232, 235, 240),
                EnableHeadersVisualStyles = false, ColumnHeadersHeight = 32, RowTemplate = { Height = 30 }
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 249, 251);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(80, 86, 96);
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 253);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(226, 236, 254);
            grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(20, 24, 30);
            AddColumn("", 34); AddColumn(I18n.T("col_provider"), 105); AddColumn(I18n.T("col_model"), 205);
            AddColumn(I18n.T("col_server"), 170); AddColumn(I18n.T("col_key"), 100); AddColumn(I18n.T("col_status"), 105);
            grid.SelectionChanged += delegate { UpdateButtons(); };
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) EditProvider(); };
            body.Controls.Add(grid, 0, 0); tips.SetToolTip(grid, I18n.T("tip_grid"));
        }

        private void AddColumn(string title, int width)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn { HeaderText = title, Width = width, SortMode = DataGridViewColumnSortMode.NotSortable, ReadOnly = true };
            grid.Columns.Add(c);
        }

        private void BuildSideButtons(TableLayoutPanel body)
        {
            FlowLayoutPanel panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(10, 4, 0, 0) };
            body.Controls.Add(panel, 1, 0);
            AddSideButton(panel, "add", "btnAdd", delegate { AddProvider(); }, "tip_add");
            bEdit = AddSideButton(panel, "edit", "btnEdit", delegate { EditProvider(); }, "tip_edit");
            bRemove = AddSideButton(panel, "remove", "btnRemove", delegate { RemoveProvider(); }, "tip_remove");
            bUp = AddSideButton(panel, "move_up", "btnUp", delegate { MoveProvider(-1); }, "tip_up");
            bDown = AddSideButton(panel, "move_down", "btnDown", delegate { MoveProvider(1); }, "tip_down");
            
            bTest = AddSideButton(panel, "test_this", "btnTest", delegate { TestSelected(); }, "tip_test");
            bTestAll = AddSideButton(panel, "test_all", "btnTestAll", delegate { TestAll(); }, "tip_test_all");
            bSave = AddSideButton(panel, "save", "btnSave", delegate { SaveConfig(); }, "tip_save");
            bSave.BackColor = Ui.Blue; bSave.ForeColor = Color.White; bSave.FlatAppearance.BorderColor = Ui.Blue;
        }

        private Button AddSideButton(Control parent, string key, string name, EventHandler action, string tipKey)
        {
            Button b = Ui.Button(I18n.T(key), false, 140); b.Name = name; b.Margin = new Padding(0, 0, 0, 8);
            b.Click += action; parent.Controls.Add(b); tips.SetToolTip(b, I18n.T(tipKey)); return b;
        }

        private void AddFooterButton(Control parent, string key, int width, EventHandler action)
        {
            Button b = Ui.Button(I18n.T(key), false, width); b.Name = "btn_" + key; b.Height = 29; b.Margin = new Padding(0, 2, 7, 2);
            b.Click += action; parent.Controls.Add(b);
            string tipKey = key == "connect" ? "tip_connect" : key == "settings" ? "tip_settings" : key == "export_report" ? "tip_export" :
                key == "refresh" ? "tip_refresh" : key == "clear_cooldowns" ? "tip_clear" : key == "stop_router" ? "tip_stop" : "data_folder_help";
            tips.SetToolTip(b, I18n.T(tipKey));
        }

        private void Write(string area, string action, string text)
        {
            if (activity != null && !activity.IsDisposed) activity.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + text + Environment.NewLine);
            Diagnostics.Record(area, action, text);
        }

        private void LoadGrid()
        {
            grid.Rows.Clear();
            for (int i = 0; i < cfg.Cadeia.Count; i++)
            {
                Provider p = cfg.Cadeia[i];
                string state = health.ContainsKey(p.Id) ? health[p.Id] : I18n.T("not_checked");
                int index = grid.Rows.Add((i + 1).ToString(), p.Id, p.Model, Diagnostics.SafeHost(p.BaseUrl), KeyStatus(p), state);
                grid.Rows[index].Tag = p;
            }
            if (grid.Rows.Count > 0) { grid.Rows[0].Selected = true; grid.CurrentCell = grid.Rows[0].Cells[0]; }
            UpdateButtons(); UpdateTitle();
        }

        private static string KeyStatus(Provider p)
        {
            if (string.IsNullOrEmpty(p.KeySource)) return I18n.T("key_none");
            if (p.KeySource == "kilo") return I18n.T("key_kilo");
            return string.IsNullOrEmpty(ApiProbe.LerChave(p.KeySource)) ? I18n.T("key_missing") : I18n.T("key_configured");
        }

        private void UpdateTitle()
        {
            Text = AppInfo.Nome + " v" + AppInfo.Versao + (dirty ? "  |  " + I18n.T("unsaved") : "");
        }

        private void UpdateButtons()
        {
            if (building || grid == null) return;
            bool has = grid.SelectedRows.Count > 0; int pos = has ? grid.SelectedRows[0].Index : -1;
            bEdit.Enabled = has; bRemove.Enabled = has; bTest.Enabled = has;
            bUp.Enabled = has && pos > 0; bDown.Enabled = has && pos >= 0 && pos < cfg.Cadeia.Count - 1;
        }

        private Provider Selected()
        {
            return grid.SelectedRows.Count == 0 ? null : grid.SelectedRows[0].Tag as Provider;
        }

        private int SelectedIndex()
        {
            Provider p = Selected(); return p == null ? -1 : cfg.Cadeia.IndexOf(p);
        }

        private void AddProvider()
        {
            Diagnostics.Record("provider", "add_open", "form opened");
            using (ProviderForm form = new ProviderForm(null))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                Provider p = form.Resultado;
                if (Exists(p.Id, null)) { MessageBox.Show(this, I18n.T("duplicate_id", p.Id), I18n.T("duplicate_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                cfg.Cadeia.Add(p); if (!string.IsNullOrEmpty(form.ChaveNova)) pendingKeys[p] = form.ChaveNova;
                dirty = true; LoadGrid(); grid.ClearSelection(); grid.Rows[grid.Rows.Count - 1].Selected = true;
                Write("provider", "added_pending", I18n.T("added", p.Id, p.Model));
            }
        }

        private void EditProvider()
        {
            int i = SelectedIndex(); if (i < 0) return;
            Provider current = cfg.Cadeia[i];
            Diagnostics.Record("provider", "edit_open", "name=" + current.Id);
            using (ProviderForm form = new ProviderForm(current))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                Provider p = form.Resultado;
                if (Exists(p.Id, current)) { MessageBox.Show(this, I18n.T("duplicate_id", p.Id), I18n.T("duplicate_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                cfg.Cadeia[i] = p;
                if (pendingKeys.ContainsKey(current)) pendingKeys.Remove(current);
                if (!string.IsNullOrEmpty(form.ChaveNova)) pendingKeys[p] = form.ChaveNova;
                dirty = true; LoadGrid(); Write("provider", "edited_pending", I18n.T("edited", p.Id));
            }
        }

        private bool Exists(string id, Provider ignore)
        {
            foreach (Provider p in cfg.Cadeia) if (!object.ReferenceEquals(p, ignore) && string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private void RemoveProvider()
        {
            int i = SelectedIndex(); if (i < 0) return; Provider p = cfg.Cadeia[i];
            if (MessageBox.Show(this, I18n.T("remove_confirm", p.Id), I18n.T("remove_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            cfg.Cadeia.RemoveAt(i); cfg.Desativados.Add(p); if (pendingKeys.ContainsKey(p)) pendingKeys.Remove(p);
            dirty = true; LoadGrid(); Write("provider", "removed_pending", I18n.T("removed", p.Id));
        }

        private void MoveProvider(int direction)
        {
            int i = SelectedIndex(); if (i < 0) return; int j = i + direction; if (j < 0 || j >= cfg.Cadeia.Count) return;
            Provider p = cfg.Cadeia[i]; cfg.Cadeia[i] = cfg.Cadeia[j]; cfg.Cadeia[j] = p; dirty = true; LoadGrid();
            grid.ClearSelection(); grid.Rows[j].Selected = true;
            Write("provider", "reordered_pending", I18n.T("order_changed", p.Id, j + 1));
        }

        private void SaveConfig()
        {
            foreach (Provider p in cfg.Cadeia)
                if (string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Model) || string.IsNullOrWhiteSpace(p.BaseUrl))
                { MessageBox.Show(this, I18n.T("empty_provider"), I18n.T("not_saved"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                foreach (KeyValuePair<Provider, string> item in pendingKeys)
                {
                    string name = ApiProbe.EnvNamePara(item.Key.Id);
                    Environment.SetEnvironmentVariable(name, item.Value, EnvironmentVariableTarget.User);
                    Diagnostics.RememberSecret(item.Value);
                    Write("credentials", "saved", I18n.T("key_saved", name));
                }
                cfg.Caminho = AppPaths.ProvidersFile; cfg.Salvar(); pendingKeys.Clear(); dirty = false;
                Write("configuration", "saved", I18n.T("saved", cfg.Cadeia.Count, cfg.Desativados.Count));
                Write("configuration", "effective_hint", I18n.T("save_effective"));
                SynchronizeConnection(true); LoadGrid();
            }
            catch (Exception ex)
            {
                Write("configuration", "save_error", ex.GetType().Name + ": " + ex.Message);
                MessageBox.Show(this, I18n.T("save_failed", Diagnostics.Sanitize(ex.Message)), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void TestSelected()
        {
            Provider p = Selected(); if (p == null) return;
            bTest.Enabled = false; bTestAll.Enabled = false;
            Provider copy = p.Copy();
            Thread thread = new Thread(delegate()
            {
                ResultadoTeste r = ApiProbe.Rodar(copy, cfg.Timeout);
                Diagnostics.ProviderResult(copy.Id, copy.Model, r.Ok, r.Codigo, r.Ms, r.Causa);
                try { BeginInvoke(new Action(delegate { Write("provider", r.Ok ? "test_ok" : "test_error", (r.Ok ? "[OK] " : "[FAIL] ") + copy.Id + " - " + r.Mensagem); bTest.Enabled = true; bTestAll.Enabled = true; })); } catch { }
            });
            thread.IsBackground = true; thread.Start();
        }

        private void TestAll()
        {
            List<Provider> copy = new List<Provider>(); foreach (Provider p in cfg.Cadeia) copy.Add(p.Copy());
            bTest.Enabled = false; bTestAll.Enabled = false; Write("provider", "test_all_start", I18n.T("testing_count", copy.Count));
            Thread thread = new Thread(delegate()
            {
                List<string> lines = new List<string>();
                foreach (Provider p in copy)
                {
                    ResultadoTeste r = ApiProbe.Rodar(p, cfg.Timeout);
                    Diagnostics.ProviderResult(p.Id, p.Model, r.Ok, r.Codigo, r.Ms, r.Causa);
                    lines.Add((r.Ok ? "[OK] " : "[FAIL] ") + p.Id + " - " + r.Mensagem);
                }
                try { BeginInvoke(new Action(delegate { foreach (string line in lines) Write("provider", "test_all_result", line); bTest.Enabled = true; bTestAll.Enabled = true; })); } catch { }
            });
            thread.IsBackground = true; thread.Start();
        }

        private void CheckHealth(bool write)
        {
            health.Clear(); bool online = false; string error = "";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + cfg.Porta + "/health");
                req.Proxy = null; req.Timeout = 2200; req.ReadWriteTimeout = 2200;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream()))
                {
                    Dictionary<string, object> root = new JavaScriptSerializer().DeserializeObject(sr.ReadToEnd()) as Dictionary<string, object>;
                    object[] arr = root != null && root.ContainsKey("cadeia") ? root["cadeia"] as object[] : null;
                    if (arr != null)
                    {
                        foreach (object o in arr)
                        {
                            Dictionary<string, object> d = o as Dictionary<string, object>; if (d == null) continue;
                            string id = Convert.ToString(d["id"]); string state = Convert.ToString(d["estado"]);
                            if (state == "cooldown")
                            {
                                int seconds = Convert.ToInt32(d["faltam_seg"]); int min = seconds / 60;
                                state = I18n.T("cooldown", min > 0 ? I18n.T("minutes_short", min) : I18n.T("seconds_short", seconds));
                            }
                            else state = I18n.T("ready");
                            health[id] = state;
                        }
                    }
                    online = true;
                }
            }
            catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
            lblStatus.Text = I18n.T(online ? "router_online" : "router_offline", cfg.Porta);
            int selected = SelectedIndex();
            for (int i = 0; i < grid.Rows.Count && i < cfg.Cadeia.Count; i++)
            {
                Provider p = cfg.Cadeia[i]; grid.Rows[i].Cells[5].Value = health.ContainsKey(p.Id) ? health[p.Id] : "-";
            }
            if (selected >= 0 && selected < grid.Rows.Count) { grid.ClearSelection(); grid.Rows[selected].Selected = true; }
            if (write)
            {
                if (online) Write("router", "health_ok", I18n.T("status_updated", cfg.Cadeia.Count));
                else { Write("router", "health_offline", I18n.T("router_closed_normal")); Diagnostics.ConnectionResult("local-router", false, error); }
            }
        }

        private void ClearCooldowns()
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + cfg.Porta + "/admin/reset");
                req.Method = "POST"; req.ContentLength = 0; req.Timeout = 3000; req.Proxy = null;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse()) { }
                Write("router", "cooldowns_cleared", I18n.T("cooldowns_cleared")); CheckHealth(false);
            }
            catch (Exception ex) { Write("router", "clear_error", I18n.T("clear_failed", Diagnostics.Sanitize(ex.Message))); }
        }

        private void StopRouter()
        {
            if (MessageBox.Show(this, I18n.T("stop_confirm"), I18n.T("stop_router"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            BridgeResult r = ChatBridge.RouterCommand("stop", cfg.Porta);
            Write("router", r.Ok ? "stopped" : "stop_error", r.Ok ? I18n.T("router_stopped") : I18n.T("stop_failed", r.Message)); CheckHealth(false);
        }

        private void SynchronizeConnection(bool force)
        {
            if (ChatBridge.GooseExists() && cfg.Cadeia.Count > 0)
            {
                BridgeResult r = ChatBridge.Sincronizar(cfg, AppPaths.RouterExe, force);
                if (!r.Ok) Write("connection", "sync_error", I18n.T("connect_failure", r.Message));
                else if (r.Changed) Write("connection", "sync_ok", I18n.T("connect_success"));
            }
            UpdateConnectionStatus();
        }

        private void UpdateConnectionStatus()
        {
            if (!ChatBridge.GooseExists()) { lblConnection.Text = I18n.T("chat_not_found"); lblConnection.ForeColor = Ui.Muted; return; }
            bool connected = ChatBridge.Conectado();
            lblConnection.Text = I18n.T(connected ? "chat_connected" : "chat_not_connected");
            lblConnection.ForeColor = connected ? Color.ForestGreen : Color.FromArgb(150, 110, 30);
        }

        private void OpenSettings()
        {
            if (dirty) { MessageBox.Show(this, I18n.T("save_before_settings"), I18n.T("settings"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string oldData = AppPaths.DataFolder;
            using (SettingsForm form = new SettingsForm(cfg))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
            }
            if (!string.Equals(oldData, AppPaths.DataFolder, StringComparison.OrdinalIgnoreCase)) cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
            BuildInterface();
        }

        private void OpenDataFolder()
        {
            try { AppPaths.EnsureDataFolders(); System.Diagnostics.Process.Start("explorer.exe", AppPaths.DataFolder); }
            catch (Exception ex) { Write("filesystem", "open_error", I18n.T("folder_failed", Diagnostics.Sanitize(ex.Message))); }
        }

        private void StartAutoUpdate()
        {
            if (autoUpdateStarted || !AppSettings.Current.AutoUpdate || string.IsNullOrEmpty(UpdateManager.ManifestUrl())) return;
            autoUpdateStarted = true;
            Thread thread = new Thread(delegate()
            {
                UpdateResult check = UpdateManager.Check();
                if (!check.Ok || !check.NewVersion) return;
                UpdateResult download = UpdateManager.Download(check.Info);
                if (!download.Ok) return;
                try { BeginInvoke(new Action(delegate { Write("update", "installing", download.Message); UpdateManager.StartApplyAndRestart(download.StagingFolder); Application.Exit(); })); } catch { }
            });
            thread.IsBackground = true; thread.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (dirty && e.CloseReason == CloseReason.UserClosing)
            {
                if (MessageBox.Show(this, I18n.T("close_unsaved"), AppInfo.Nome, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                { e.Cancel = true; return; }
            }
            Diagnostics.Record("application", "closing", "normal"); base.OnFormClosing(e);
        }
    }
}
