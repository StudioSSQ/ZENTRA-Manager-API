// Janela principal do ZENTRA Manager API.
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
        private NotifyIcon tray;
        private bool exitRequested;
        private System.Windows.Forms.Timer watchdog;
        private bool watchdogBusy;

        public MainForm() : this(false) { }

        public MainForm(bool previewOnly)
        {
            cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
            CapabilitiesStore.ApplyToConfig(cfg);
            Font = new Font("Segoe UI", 9F);
            BuildInterface();
            if (!previewOnly) SynchronizeConnection(false);
            if (!previewOnly && AppSettings.Current.StartWithWindows)
            {
                // So reaplica quando o conteudo gerado realmente mudou (porta/logs),
                // evitando chamar schtasks a cada abertura do aplicativo.
                try
                {
                    string startupPath = Path.Combine(RouterAutomation.StartupFolder(), RouterAutomation.StartupScriptName);
                    if (!File.Exists(startupPath) || File.ReadAllText(startupPath) != RouterAutomation.BuildStartupScript(cfg.Porta))
                        RouterAutomation.Apply(true, cfg.Porta);
                    string taskPath = RouterAutomation.TaskScriptPath();
                    if (!File.Exists(taskPath) || File.ReadAllText(taskPath) != RouterAutomation.BuildTaskScript(cfg.Porta))
                        RouterAutomation.ApplyTask(true, cfg.Porta);
                }
                catch (Exception ex) { Diagnostics.Record("router", "autostart_check_error", ex.GetType().Name); }
            }
            if (!previewOnly) Shown += delegate { StartAutoUpdate(); EnsureRouterStarted(); };
        }

        private void BuildInterface()
        {
            building = true;
            Ui.ApplySettingsTheme();
            if (tray != null) DisposeTray();
            Controls.Clear();
            if (tips != null) tips.Dispose();
            tips = Ui.Tips();
            Text = AppInfo.Nome + " v" + AppInfo.Versao;
            Ui.SetIcon(this); ClientSize = new Size(1160, 740); MinimumSize = new Size(980, 650);
            StartPosition = FormStartPosition.CenterScreen; BackColor = Ui.Background; Padding = new Padding(0);

            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150)); Controls.Add(root);

            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Panel, Padding = new Padding(16, 10, 16, 8) };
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

            Panel footer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 0, 12, 4) }; root.Controls.Add(footer, 0, 2);
            Panel activityHost = new Panel { Name = "panelActivity", Dock = DockStyle.Fill, Padding = new Padding(1), BackColor = Ui.Panel, Margin = new Padding(0) };
            activity = new TextBox
            {
                Name = "txtActivity", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BackColor = Ui.Field, ForeColor = Ui.Ink, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 8.5F)
            };
            activityHost.Controls.Add(activity);
            footer.Controls.Add(activityHost);
            FlowLayoutPanel actions = new FlowLayoutPanel
            {
                Name = "panelActions", Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true, Padding = new Padding(0, 2, 0, 0)
            };
            footer.Controls.Add(actions);
            AddFooterButton(actions, "settings", 132, delegate { OpenSettings(); });
            AddFooterButton(actions, "repair", 150, delegate { OpenRepair(); });

            LoadGrid(); CheckHealth(false); UpdateConnectionStatus(); UpdateTitle();
            Ui.ApplyTheme(this);
            building = false;
            UpdateWatchdog();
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
                Name = "gridProviders", Dock = DockStyle.Fill, BackgroundColor = Ui.Panel, BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ReadOnly = true,
                RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, GridColor = Ui.GridLine,
                CellBorderStyle = DataGridViewCellBorderStyle.Single,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                EnableHeadersVisualStyles = false, ColumnHeadersHeight = 32, RowTemplate = { Height = 30 }
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Ui.GridHeader;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Ui.Muted;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Ui.AltRow;
            grid.DefaultCellStyle.BackColor = Ui.Panel;
            grid.DefaultCellStyle.ForeColor = Ui.Ink;
            grid.DefaultCellStyle.SelectionBackColor = Ui.Selection;
            grid.DefaultCellStyle.SelectionForeColor = Ui.Ink;
            AddColumn("", 34); AddColumn(I18n.T("col_provider"), 105); AddColumn(I18n.T("col_model"), 205);
            AddColumn(I18n.T("col_server"), 170); AddColumn(I18n.T("col_key"), 100); AddColumn(I18n.T("col_status"), 105);
            AddColumn(I18n.T("col_capabilities"), 190);
            grid.SelectionChanged += delegate { UpdateButtons(); };
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) EditProvider(); };
            Panel gridHost = new Panel { Name = "panelGrid", Dock = DockStyle.Fill, Padding = new Padding(1), BackColor = Ui.Panel, Margin = new Padding(0) };
            gridHost.Controls.Add(grid);
            body.Controls.Add(gridHost, 0, 0); tips.SetToolTip(grid, I18n.T("tip_grid"));
        }

        private void AddColumn(string title, int width)
        {
            // A grade usa AutoSizeColumnsMode.Fill: sem FillWeight proporcional,
            // todas as colunas ficam com a mesma largura e a coluna do numero
            // (que so tem 1 ou 2 digitos) fica enorme.
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn
            {
                HeaderText = title, Width = width, FillWeight = width,
                SortMode = DataGridViewColumnSortMode.NotSortable, ReadOnly = true
            };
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
            bSave.BackColor = Ui.Blue; bSave.ForeColor = Ui.OnAccent; bSave.FlatAppearance.BorderColor = Ui.Blue;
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
            string tipKey = key == "connect" ? "tip_connect" : key == "settings" ? "tip_settings" : key == "repair" ? "tip_repair" : key == "export_report" ? "tip_export" :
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
                int index = grid.Rows.Add((i + 1).ToString(), p.Id, p.Model, Diagnostics.SafeHost(p.BaseUrl), KeyStatus(p), state, CapabilitiesText(p));
                grid.Rows[index].Tag = p;
                grid.Rows[index].Cells[6].ToolTipText = CapabilitiesTooltip(p);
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

        // Coluna Capacidades: lista simples do que o provedor aceita. O texto
        // "Texto" e' sempre verdadeiro; imagem e ferramentas vem dos campos
        // declarados no provedor (marcados na tela de edicao).
        private static string CapabilitiesText(Provider p)
        {
            List<string> parts = new List<string>();
            parts.Add(I18n.T("cap_text"));
            if (p.SupportsImages) parts.Add(I18n.T("cap_image"));
            if (p.SupportsAudio) parts.Add(I18n.T("cap_audio"));
            if (p.SupportsVideo) parts.Add(I18n.T("cap_video"));
            if (p.SupportsPdf) parts.Add(I18n.T("cap_pdf"));
            if (p.SupportsTools) parts.Add(I18n.T("cap_tools"));
            return string.Join(", ", parts.ToArray());
        }

        private static string CapabilitiesTooltip(Provider p)
        {
            if (!p.HasAnyInput()) return I18n.T("tip_capabilities_plain");
            return I18n.T("tip_capabilities_multi");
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
                if (Exists(p.Id, null)) { UiMessageBox.Show(this, I18n.T("duplicate_id", p.Id), I18n.T("duplicate_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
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
                if (Exists(p.Id, current)) { UiMessageBox.Show(this, I18n.T("duplicate_id", p.Id), I18n.T("duplicate_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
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
            if (UiMessageBox.Show(this, I18n.T("remove_confirm", p.Id), I18n.T("remove_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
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
                { UiMessageBox.Show(this, I18n.T("empty_provider"), I18n.T("not_saved"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                foreach (KeyValuePair<Provider, string> item in pendingKeys)
                {
                    string name = ApiProbe.EnvNamePara(item.Key.Id);
                    Environment.SetEnvironmentVariable(name, item.Value, EnvironmentVariableTarget.User);
                    Diagnostics.RememberSecret(item.Value);
                    Write("credentials", "saved", I18n.T("key_saved", name));
                }
                CapabilitiesStore.ApplyToConfig(cfg);
                cfg.Caminho = AppPaths.ProvidersFile; cfg.Salvar(); pendingKeys.Clear(); dirty = false;
                Write("configuration", "saved", I18n.T("saved", cfg.Cadeia.Count, cfg.Desativados.Count));
                Write("configuration", "effective_hint", I18n.T("save_effective"));
                SynchronizeConnection(true); LoadGrid();
            }
            catch (Exception ex)
            {
                Write("configuration", "save_error", ex.GetType().Name + ": " + ex.Message);
                UiMessageBox.Show(this, I18n.T("save_failed", Diagnostics.Sanitize(ex.Message)), I18n.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                string token = AppPaths.ReadRouterToken();
                if (!string.IsNullOrEmpty(token)) req.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;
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
                string token = AppPaths.ReadRouterToken();
                if (!string.IsNullOrEmpty(token)) req.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse()) { }
                Write("router", "cooldowns_cleared", I18n.T("cooldowns_cleared")); CheckHealth(false);
            }
            catch (Exception ex) { Write("router", "clear_error", I18n.T("clear_failed", Diagnostics.Sanitize(ex.Message))); }
        }

        private void StopRouter()
        {
            if (UiMessageBox.Show(this, I18n.T("stop_confirm"), I18n.T("stop_router"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            BridgeResult r = ChatBridge.RouterCommand("stop", cfg.Porta);
            Write("router", r.Ok ? "stopped" : "stop_error", r.Ok ? I18n.T("router_stopped") : I18n.T("stop_failed", r.Message)); CheckHealth(false);
        }

        // Ao abrir o app, o roteador sobe sozinho se nao estiver no ar.
        private void EnsureRouterStarted()
        {
            if (cfg == null || cfg.Cadeia == null || cfg.Cadeia.Count == 0) return;
            if (ChatBridge.Healthy(cfg.Porta, 800)) { CheckHealth(false); return; }
            lblStatus.Text = I18n.T("router_starting");
            Thread thread = new Thread(delegate()
            {
                BridgeResult r = ChatBridge.RouterCommand("start", cfg.Porta);
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        Write("router", r.Ok ? "auto_started" : "auto_start_error", r.Ok ? I18n.T("router_started", cfg.Porta) : I18n.T("router_auto_failed", r.Message));
                        CheckHealth(false);
                    }));
                }
                catch { }
            });
            thread.IsBackground = true; thread.Start();
        }

        // Watchdog de backup: com "Manter na bandeja" ligado, consulta /health a cada 30 s
        // e pede ao launcher para subir o roteador de novo se ele nao responder em 2 s.
        private void UpdateWatchdog()
        {
            if (AppSettings.Current.KeepInTray)
            {
                if (watchdog == null)
                {
                    watchdog = new System.Windows.Forms.Timer();
                    watchdog.Interval = 30000;
                    watchdog.Tick += delegate { WatchdogTick(); };
                }
                if (!watchdog.Enabled) watchdog.Start();
            }
            else if (watchdog != null) watchdog.Stop();
        }

        private void StopWatchdog()
        {
            if (watchdog != null)
            {
                try { watchdog.Stop(); watchdog.Dispose(); } catch { }
                watchdog = null;
            }
        }

        private void WatchdogTick()
        {
            if (watchdogBusy || cfg == null) return;
            watchdogBusy = true;
            int port = cfg.Porta;
            Thread thread = new Thread(delegate()
            {
                try
                {
                    if (ChatBridge.Healthy(port, 2000)) return;
                    WatchdogRestart(port);
                }
                finally { watchdogBusy = false; }
            });
            thread.IsBackground = true; thread.Start();
        }

        private void WatchdogRestart(int port)
        {
            try
            {
                if (!File.Exists(AppPaths.RouterExe)) return;
                string arguments = "start --port " + port + " --config \"" + AppPaths.ProvidersFile + "\" --data-dir \"" + AppPaths.DataFolder + "\"";
                if (AppSettings.Current != null && AppSettings.Current.LogsEnabled) arguments += " -EnableLogging";
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(AppPaths.RouterExe, arguments);
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi)) { }
                WatchdogLog();
                Diagnostics.Record("watchdog", "restart", "router health check failed; restart requested");
            }
            catch (Exception ex)
            {
                Diagnostics.Record("watchdog", "restart_error", ex.GetType().Name + ": " + ex.Message);
            }
        }

        // Registro local sem token e sem segredo: apenas o evento do watchdog.
        private static void WatchdogLog()
        {
            try
            {
                AppPaths.EnsureDataFolders();
                string line = "{\"ts\":\"" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fff") + "\",\"type\":\"watchdog\",\"action\":\"restart\"}";
                File.AppendAllText(Path.Combine(AppPaths.DataFolder, "event_log.jsonl"), line + "\n", new UTF8Encoding(false));
            }
            catch { }
        }

        private void ShowTray()
        {
            if (tray == null)
            {
                ContextMenuStrip menu = new ContextMenuStrip();
                ToolStripMenuItem open = new ToolStripMenuItem(I18n.T("tray_open"));
                open.Click += delegate { RestoreFromTray(); };
                ToolStripMenuItem stop = new ToolStripMenuItem(I18n.T("tray_stop_router"));
                stop.Click += delegate { StopRouterFromTray(); };
                ToolStripMenuItem exit = new ToolStripMenuItem(I18n.T("tray_exit"));
                exit.Click += delegate { ExitFromTray(); };
                menu.Items.Add(open); menu.Items.Add(stop); menu.Items.Add(new ToolStripSeparator()); menu.Items.Add(exit);
                Ui.StyleMenu(menu);
                tray = new NotifyIcon();
                tray.Text = AppInfo.Nome;
                try { tray.Icon = File.Exists(AppPaths.IconFile) ? new Icon(AppPaths.IconFile) : SystemIcons.Application; }
                catch { tray.Icon = SystemIcons.Application; }
                tray.ContextMenuStrip = menu;
                tray.DoubleClick += delegate { RestoreFromTray(); };
            }
            tray.Visible = true;
        }

        private void RestoreFromTray()
        {
            if (tray != null) tray.Visible = false;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void StopRouterFromTray()
        {
            BridgeResult r = ChatBridge.RouterCommand("stop", cfg.Porta);
            Write("router", r.Ok ? "stopped" : "stop_error", r.Ok ? I18n.T("router_stopped") : I18n.T("stop_failed", r.Message));
            CheckHealth(false);
        }

        private void ExitFromTray()
        {
            exitRequested = true;
            try { ChatBridge.RouterCommand("stop", cfg.Porta); } catch { }
            Close();
        }

        private void DisposeTray()
        {
            if (tray != null)
            {
                try { tray.Visible = false; tray.Dispose(); } catch { }
                tray = null;
            }
        }

        private void SynchronizeConnection(bool force)
        {
            if (ChatBridge.GooseExists() && cfg.Cadeia.Count > 0)
            {
                BridgeResult r = ChatBridge.Sincronizar(cfg, AppPaths.RouterExe, force);
                if (!r.Ok) Write("connection", "sync_error", I18n.T("connect_failure", r.Message));
                else if (r.Changed) Write("connection", "sync_ok", I18n.T("connect_success"));
            }
            // Mantem a secao do ZENTRA no opencode.json sempre alinhada com as
            // capacidades e a chave atual; Apply so grava quando o texto muda.
            if (cfg.Cadeia.Count > 0)
            {
                try
                {
                    string opencode = OpenCodeSync.DefaultConfigPath();
                    if (File.Exists(opencode))
                    {
                        OpenCodeSyncResult or = OpenCodeSync.Sync(cfg, opencode, OpenCodeSync.DefaultBackupRoot(), force);
                        if (!or.Ok) Write("connection", "opencode_sync_error", I18n.T("api_sync_failed", Diagnostics.Sanitize(or.Message)));
                        else Write("connection", "opencode_sync_ok", I18n.T("opencode_auto_synced", or.Count));
                    }
                }
                catch (Exception ex)
                {
                    Write("connection", "opencode_sync_error", I18n.T("api_sync_failed", Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message)));
                }
            }
            UpdateConnectionStatus();
        }

        private void UpdateConnectionStatus()
        {
            if (!ChatBridge.GooseExists()) { lblConnection.Text = I18n.T("chat_not_found"); lblConnection.ForeColor = Ui.Muted; return; }
            bool connected = ChatBridge.Conectado(cfg.Porta);
            lblConnection.Text = I18n.T(connected ? "chat_connected" : "chat_not_connected");
            lblConnection.ForeColor = connected ? Ui.Success : Ui.Warning;
        }

        private void OpenRepair()
        {
            using (RepairForm form = new RepairForm(cfg)) form.ShowDialog(this);
            CheckHealth(false); UpdateConnectionStatus();
        }

        private void OpenSettings()
        {
            if (dirty) { UiMessageBox.Show(this, I18n.T("save_before_settings"), I18n.T("settings"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            using (SettingsForm form = new SettingsForm(cfg,
                delegate { using (ConnectionForm f = new ConnectionForm(cfg)) f.ShowDialog(this); UpdateConnectionStatus(); },
                delegate { OpenDataFolder(); },
                delegate { CheckHealth(true); },
                delegate { ClearCooldowns(); },
                delegate { StopRouter(); },
                delegate
                {
                    using (RepairForm rf = new RepairForm(cfg)) rf.ShowDialog(this);
                    CheckHealth(false);
                },
                delegate
                {
                    cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    CapabilitiesStore.ApplyToConfig(cfg);
                    SynchronizeConnection(false);
                    LoadGrid();
                    UpdateConnectionStatus();
                }))
            {
                DialogResult result = form.ShowDialog(this);
                // Recarrega sempre: cadeias/orquestrador podem ter sido salvos na aba API
                // mesmo quando o usuario fecha a janela pelo Cancelar.
                cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
                CapabilitiesStore.ApplyToConfig(cfg);
                if (result == DialogResult.OK) BuildInterface();
                else UpdateConnectionStatus();
            }
            UpdateWatchdog();
        }

        private void OpenDataFolder()
        {
            try { AppPaths.EnsureDataFolders(); System.Diagnostics.Process.Start("explorer.exe", AppPaths.DataFolder); }
            catch (Exception ex) { Write("filesystem", "open_error", I18n.T("folder_failed", Diagnostics.Sanitize(ex.Message))); }
        }

        private void StartAutoUpdate()
        {
            if (autoUpdateStarted || !AppSettings.Current.AutoUpdate || string.IsNullOrEmpty(UpdateManager.ManifestUrl())) return;
            if (UpdateManager.HasDestructiveScope())
            {
                autoUpdateStarted = true;
                Write("update", "auto_skipped_user_scope", I18n.T("updates_manual_needed"));
                return;
            }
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
            bool userClose = e.CloseReason == CloseReason.UserClosing && !exitRequested;
            if (dirty && userClose)
            {
                if (UiMessageBox.Show(this, I18n.T("close_unsaved"), AppInfo.Nome, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                { e.Cancel = true; return; }
            }
            // Opt-in: so minimiza para a bandeja se o usuario marcou a opcao.
            if (userClose && AppSettings.Current.KeepInTray)
            {
                e.Cancel = true;
                Hide();
                ShowTray();
                Diagnostics.Record("application", "minimized_to_tray", "user closed window with tray option on");
                return;
            }
            // Default OFF: o roteador tem vida propria e continua no ar depois que o app fecha.
            if (AppSettings.Current.CloseRouterOnExit)
            {
                try { ChatBridge.RouterCommand("stop", cfg.Porta); } catch { }
            }
            StopWatchdog();
            DisposeTray();
            Diagnostics.Record("application", "closing", "normal"); base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopWatchdog();
            DisposeTray();
            base.OnFormClosed(e);
        }
    }
}
