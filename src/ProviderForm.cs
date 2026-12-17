// Formulario de provedor e gaveta pesquisavel de modelos.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace ZentraManager
{
    public sealed class ProviderForm : Form
    {
        public Provider Resultado;
        public string ChaveNova = "";

        private readonly string originalKeySource;
        private readonly ComboBox cboPreset = new ThemedComboBox();
        private readonly Label lblPresetInfo = new Label();
        private readonly TextBox txtId = Ui.TextBox(false);
        private readonly TextBox txtModel = Ui.TextBox(false);
        private readonly TextBox txtUrl = Ui.TextBox(false);
        private readonly TextBox txtKey = Ui.TextBox(true);
        private readonly CheckBox chkImages = new ThemedCheckBox();
        private readonly CheckBox chkAudio = new ThemedCheckBox();
        private readonly CheckBox chkVideo = new ThemedCheckBox();
        private readonly CheckBox chkPdf = new ThemedCheckBox();
        private readonly CheckBox chkTools = new ThemedCheckBox();
        private readonly Label lblKeyInfo = new Label();
        private readonly Label lblTest = new Label();
        private readonly Button btnModels = Ui.Button(I18n.T("browse_models"), false, 150);
        private readonly Button btnTest = Ui.Button(I18n.T("test_now"), false, 120);
        private readonly ToolTip tips = Ui.Tips();
        private bool loading;

        public ProviderForm(Provider existing)
        {
            originalKeySource = existing == null ? "" : existing.KeySource;
            Text = I18n.T(existing == null ? "add_provider" : "edit_provider");
            Ui.SetIcon(this); StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(680, 600); Font = new Font("Segoe UI", 9F); BackColor = Ui.Background; Padding = new Padding(14);

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Top; table.AutoSize = true; table.ColumnCount = 2; table.RowCount = 8;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(table);

            cboPreset.Name = "cboPreset"; cboPreset.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (Preset p in Presets()) cboPreset.Items.Add(p);
            cboPreset.SelectedIndex = 0; cboPreset.Dock = DockStyle.Fill;
            AddRow(table, 0, I18n.T("preset"), cboPreset, I18n.T("tip_preset"));
            lblPresetInfo.AutoSize = true; lblPresetInfo.MaximumSize = new Size(510, 0); lblPresetInfo.ForeColor = Ui.Muted;
            lblPresetInfo.Font = new Font("Segoe UI", 8.25F, FontStyle.Italic);
            table.Controls.Add(new Label(), 0, 1); table.Controls.Add(lblPresetInfo, 1, 1);

            txtId.Name = "txtId"; AddRow(table, 2, I18n.T("identifier"), txtId, I18n.T("tip_identifier"));
            Panel modelLine = new Panel { Dock = DockStyle.Fill, Height = 30, MinimumSize = new Size(0, 30) };
            txtModel.Name = "txtModel"; txtModel.Dock = DockStyle.Fill; modelLine.Controls.Add(txtModel);
            btnModels.Name = "btnModels"; btnModels.Dock = DockStyle.Right; btnModels.Margin = new Padding(0); modelLine.Controls.Add(btnModels);
            AddRow(table, 3, I18n.T("model"), modelLine, I18n.T("tip_model"));
            tips.SetToolTip(btnModels, I18n.T("tip_browse_models"));
            txtUrl.Name = "txtUrl"; AddRow(table, 4, I18n.T("api_url"), txtUrl, I18n.T("tip_url"));
            txtKey.Name = "txtKey"; AddRow(table, 5, I18n.T("api_key"), txtKey, I18n.T("tip_key"));
            FlowLayoutPanel caps = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 2, 0, 0) };
            chkImages.Name = "chkSupportsImages"; chkImages.Text = I18n.T("provider_images"); chkImages.AutoSize = true; chkImages.Margin = new Padding(0, 2, 14, 2);
            chkAudio.Name = "chkSupportsAudio"; chkAudio.Text = I18n.T("provider_audio"); chkAudio.AutoSize = true; chkAudio.Margin = new Padding(0, 2, 14, 2);
            chkVideo.Name = "chkSupportsVideo"; chkVideo.Text = I18n.T("provider_video"); chkVideo.AutoSize = true; chkVideo.Margin = new Padding(0, 2, 14, 2);
            chkPdf.Name = "chkSupportsPdf"; chkPdf.Text = I18n.T("provider_pdf"); chkPdf.AutoSize = true; chkPdf.Margin = new Padding(0, 2, 14, 2);
            chkTools.Name = "chkSupportsTools"; chkTools.Text = I18n.T("provider_tools"); chkTools.AutoSize = true; chkTools.Margin = new Padding(0, 2, 14, 2);
            caps.Controls.Add(chkImages); caps.Controls.Add(chkAudio); caps.Controls.Add(chkVideo); caps.Controls.Add(chkPdf); caps.Controls.Add(chkTools);
            AddRow(table, 6, I18n.T("provider_capabilities"), caps, I18n.T("tip_provider_capabilities"));
            lblKeyInfo.AutoSize = true; lblKeyInfo.MaximumSize = new Size(510, 0); lblKeyInfo.ForeColor = Ui.Muted;
            table.Controls.Add(new Label(), 0, 7); table.Controls.Add(lblKeyInfo, 1, 7);

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 100 };
            Controls.Add(footer);
            lblTest.Dock = DockStyle.Top; lblTest.Height = 48; lblTest.ForeColor = Ui.Muted; footer.Controls.Add(lblTest);
            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, WrapContents = false
            };
            footer.Controls.Add(buttons);
            Button ok = Ui.Button(I18n.T("save"), true, 104); ok.Name = "btnProviderSave"; buttons.Controls.Add(ok);
            Button cancel = Ui.Button(I18n.T("cancel"), false, 104); cancel.Name = "btnProviderCancel"; buttons.Controls.Add(cancel);
            btnTest.Name = "btnTest"; buttons.Controls.Add(btnTest);
            AcceptButton = ok; CancelButton = cancel;
            tips.SetToolTip(ok, I18n.T("tip_provider_save"));
            tips.SetToolTip(btnTest, I18n.T("tip_test"));

            cboPreset.SelectedIndexChanged += PresetChanged;
            btnModels.Click += delegate { BrowseModels(); };
            btnTest.Click += delegate { Test(); };
            ok.Click += delegate { Confirm(); };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            if (existing != null)
            {
                loading = true;
                txtId.Text = existing.Id; txtModel.Text = existing.Model; txtUrl.Text = existing.BaseUrl;
                chkImages.Checked = existing.SupportsImages; chkAudio.Checked = existing.SupportsAudio;
                chkVideo.Checked = existing.SupportsVideo; chkPdf.Checked = existing.SupportsPdf;
                chkTools.Checked = existing.SupportsTools;
                UpdateExistingKeyInfo(existing);
                loading = false;
            }
            Ui.ApplyTheme(this);
        }

        private static Preset[] Presets()
        {
            return new[]
            {
                new Preset(I18n.T("choose_preset"), "", "", "", "", ""),
                new Preset("Gemini", "gemini", "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions", "gemini-3.8-flash",
                    "Plano gratuito com cota por modelo; confira o AI Studio.", "Free tier with model-specific quota; check AI Studio."),
                new Preset("Groq", "groq", "https://api.groq.com/openai/v1/chat/completions", "openai/gpt-oss-120b",
                    "Cota gratuita por minuto e por dia; consulte os limites atuais.", "Free per-minute and daily quota; check current limits."),
                new Preset("Cloudflare Workers AI", "cloudflare", "https://api.cloudflare.com/client/v4/accounts/${CLOUDFLARE_ACCOUNT_ID}/ai/v1/chat/completions", "@cf/zai-org/glm-4.7-flash",
                    "Também exige a variável CLOUDFLARE_ACCOUNT_ID. O catálogo pode não ser liberado pela chave de inferência.", "Also requires CLOUDFLARE_ACCOUNT_ID. The inference key may not be allowed to list the catalog."),
                new Preset("Z.ai (GLM)", "zai", "https://api.z.ai/api/paas/v4/chat/completions", "glm-4.7-flash",
                    "Consulte quais modelos estão marcados como Free na sua conta.", "Check which models are marked Free in your account."),
                new Preset("Cohere", "cohere", "https://api.cohere.com/compatibility/v1/chat/completions", "command-a",
                    "Conta trial com limites próprios; consulte os termos do provedor.", "Trial account with its own limits; check the provider terms."),
                new Preset("Nvidia NIM", "nvidia", "https://integrate.api.nvidia.com/v1/chat/completions", "nvidia/nemotron-3.5-lightning-30b-a3b",
                    "Disponibilidade e créditos dependem da conta Nvidia.", "Availability and credits depend on the Nvidia account."),
                new Preset("OpenRouter", "openrouter", "https://openrouter.ai/api/v1/chat/completions", "nvidia/nemotron-3.5-lightning:free",
                    "Modelos :free possuem limites diários que podem mudar.", ":free models have daily limits that may change."),
                new Preset("Kilo", "kilo", "https://api.kilo.ai/api/openrouter/v1/chat/completions", "nvidia/nemotron-3.5-lightning:free",
                    "Usa o login do Kilo existente no PC.", "Uses the existing Kilo login on this PC.", false, true),
                new Preset("Fortytwo", "fortytwo", "https://api.fortytwo.network/v1/chat/completions", "deepseek/deepseek-v4.1-flash-1017:free",
                    "Modelos :free; pode ser mais lento.", ":free models; it may be slower."),
                new Preset("Pollinations", "pollinations", "https://text.pollinations.ai/openai", "openai-fast",
                    "Sem chave; respeite o limite e os termos do serviço.", "No key; respect the service limit and terms.", true, false),
                new Preset("Local (Ollama)", "local", "http://127.0.0.1:11434/v1/chat/completions", "qwen3:4b",
                    "Execução local; requer Ollama e o modelo instalado.", "Local execution; requires Ollama and the model installed.", true, false)
            };
        }

        private void AddRow(TableLayoutPanel table, int row, string label, Control field, string tip)
        {
            Label l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 8, 0) };
            tips.SetToolTip(l, tip); tips.SetToolTip(field, tip);
            table.Controls.Add(l, 0, row); field.Dock = DockStyle.Fill; field.Margin = new Padding(0, 6, 0, 4); table.Controls.Add(field, 1, row);
        }

        private void UpdateExistingKeyInfo(Provider p)
        {
            if (p.KeySource == "kilo") lblKeyInfo.Text = I18n.T("key_kilo_login");
            else if (string.IsNullOrEmpty(p.KeySource)) lblKeyInfo.Text = I18n.T("key_not_needed");
            else if (!string.IsNullOrEmpty(ApiProbe.LerChave(p.KeySource))) lblKeyInfo.Text = I18n.T("key_saved_env", EnvLabel(p.KeySource));
            else lblKeyInfo.Text = I18n.T("key_missing_source", EnvLabel(p.KeySource));
        }

        private static string EnvLabel(string source)
        {
            return source != null && source.StartsWith("env:") ? source.Substring(4) : source;
        }

        private void PresetChanged(object sender, EventArgs e)
        {
            if (loading) return;
            Preset p = cboPreset.SelectedItem as Preset;
            if (p == null || string.IsNullOrEmpty(p.Id)) { lblPresetInfo.Text = ""; return; }
            txtId.Text = p.Id; txtModel.Text = p.Model; txtUrl.Text = p.Url; lblPresetInfo.Text = p.Description; lblTest.Text = "";
            bool gemini = p.Id == "gemini";
            chkImages.Checked = gemini; chkAudio.Checked = gemini; chkVideo.Checked = gemini; chkPdf.Checked = gemini;
            chkTools.Checked = p.Id != "" && !p.NoKey;
            if (p.KiloLogin) lblKeyInfo.Text = I18n.T("key_kilo_login");
            else if (p.NoKey) lblKeyInfo.Text = I18n.T("key_not_needed");
            else lblKeyInfo.Text = I18n.T("key_paste_env", ApiProbe.EnvNamePara(p.Id));
        }

        private Provider BuildProvider()
        {
            Provider p = new Provider { Id = txtId.Text.Trim(), Model = txtModel.Text.Trim(), BaseUrl = txtUrl.Text.Trim() };
            p.SupportsImages = chkImages.Checked; p.SupportsAudio = chkAudio.Checked;
            p.SupportsVideo = chkVideo.Checked; p.SupportsPdf = chkPdf.Checked;
            p.SupportsTools = chkTools.Checked;
            Preset preset = cboPreset.SelectedItem as Preset;
            string typed = txtKey.Text.Trim();
            ChaveNova = "";
            if (preset != null && preset.Id == p.Id && preset.KiloLogin || p.Id == "kilo") p.KeySource = "kilo";
            else if (preset != null && preset.Id == p.Id && preset.NoKey || p.Id == "pollinations" || p.Id == "local") p.KeySource = "";
            else if (!string.IsNullOrEmpty(typed))
            {
                p.KeySource = "env:" + ApiProbe.EnvNamePara(p.Id); ChaveNova = typed;
            }
            else if (!string.IsNullOrEmpty(originalKeySource)) p.KeySource = originalKeySource;
            else p.KeySource = "env:" + ApiProbe.EnvNamePara(p.Id);
            return p;
        }

        private bool ValidateProvider(Provider p)
        {
            if (p.Id.Length == 0) { Warn(I18n.T("invalid_id_empty")); return false; }
            if (!System.Text.RegularExpressions.Regex.IsMatch(p.Id, "^[a-z0-9_-]+$")) { Warn(I18n.T("invalid_id_chars")); return false; }
            if (p.Model.Length == 0) { Warn(I18n.T("invalid_model")); return false; }
            if (!p.BaseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !p.BaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) { Warn(I18n.T("invalid_url")); return false; }
            if (p.KeySource.StartsWith("env:") && string.IsNullOrEmpty(ApiProbe.LerChave(p.KeySource)) && string.IsNullOrEmpty(ChaveNova)) { Warn(I18n.T("invalid_key")); return false; }
            return true;
        }

        private void Warn(string text) { Diagnostics.Record("provider_form", "validation", text); UiMessageBox.Show(this, text, I18n.T("missing_info"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        private void Confirm()
        {
            Provider p = BuildProvider();
            if (!ValidateProvider(p)) return;
            Resultado = p; DialogResult = DialogResult.OK; Close();
        }

        private string PrepareProcessKey(Provider p, out string previous)
        {
            previous = null;
            if (!p.KeySource.StartsWith("env:") || string.IsNullOrEmpty(ChaveNova)) return "";
            string name = p.KeySource.Substring(4);
            previous = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process);
            Environment.SetEnvironmentVariable(name, ChaveNova, EnvironmentVariableTarget.Process);
            return name;
        }

        private static void RestoreProcessKey(string name, string previous)
        {
            if (!string.IsNullOrEmpty(name)) Environment.SetEnvironmentVariable(name, previous, EnvironmentVariableTarget.Process);
        }

        private void BrowseModels()
        {
            Provider p = BuildProvider();
            if (string.IsNullOrEmpty(p.BaseUrl) || !p.BaseUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { Warn(I18n.T("need_url_models")); return; }
            string previous; string temporaryKey = PrepareProcessKey(p, out previous);
            btnModels.Enabled = false; btnTest.Enabled = false; lblTest.ForeColor = Ui.Muted; lblTest.Text = I18n.T("searching_models");
            Thread thread = new Thread(delegate()
            {
                ListaModelos list = new ListaModelos();
                try { list = Modelos.Listar(p, 45); }
                catch (Exception ex) { list.Erro = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message); }
                finally { RestoreProcessKey(temporaryKey, previous); }
                Diagnostics.Record("models", list.Itens.Count > 0 ? "catalog_ok" : "catalog_error", "name=" + p.Id + "; count=" + list.Itens.Count + "; cause=" + list.Erro);
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        btnModels.Enabled = true; btnTest.Enabled = true;
                        if (list.Itens.Count == 0) { lblTest.ForeColor = Ui.Error; lblTest.Text = I18n.T("list_failed", list.Erro); return; }
                        lblTest.ForeColor = Ui.Success;
                        lblTest.Text = I18n.T("models_found", list.Itens.Count, list.Local ? I18n.T("local_catalog") : "");
                        using (ModelPickerForm picker = new ModelPickerForm(list.Itens, p.Id, txtModel.Text.Trim()))
                        {
                            if (picker.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(picker.Escolhido))
                            {
                                txtModel.Text = picker.Escolhido;
                                chkImages.Checked = picker.EscolhidoImages;
                                chkAudio.Checked = picker.EscolhidoAudio;
                                chkVideo.Checked = picker.EscolhidoVideo;
                                chkPdf.Checked = picker.EscolhidoPdf;
                                chkTools.Checked = picker.EscolhidoTools;
                                lblTest.ForeColor = Ui.Success;
                                lblTest.Text = I18n.T("model_chosen_caps", picker.Escolhido, picker.EscolhidoCapText);
                            }
                        }
                    }));
                }
                catch { }
            });
            thread.IsBackground = true; thread.Start();
        }

        private void Test()
        {
            Provider p = BuildProvider();
            if (p.Id.Length == 0 || p.Model.Length == 0 || !p.BaseUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { Warn(I18n.T("need_fields_test")); return; }
            string previous; string temporaryKey = PrepareProcessKey(p, out previous);
            btnTest.Enabled = false; lblTest.ForeColor = Ui.Muted; lblTest.Text = I18n.T("testing");
            Thread thread = new Thread(delegate()
            {
                ResultadoTeste r = new ResultadoTeste();
                try { r = ApiProbe.Rodar(p, 60); }
                catch (Exception ex) { r.Mensagem = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message); r.Causa = r.Mensagem; }
                finally { RestoreProcessKey(temporaryKey, previous); }
                Diagnostics.ProviderResult(p.Id, p.Model, r.Ok, r.Codigo, r.Ms, r.Causa);
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        btnTest.Enabled = true; lblTest.ForeColor = r.Ok ? Ui.Success : Ui.Error;
                        lblTest.Text = I18n.T(r.Ok ? "test_pass" : "test_fail", r.Mensagem);
                    }));
                }
                catch { }
            });
            thread.IsBackground = true; thread.Start();
        }
    }

    public sealed class ModelPickerForm : Form
    {
        public string Escolhido = "";
        public bool EscolhidoImages;
        public bool EscolhidoAudio;
        public bool EscolhidoVideo;
        public bool EscolhidoPdf;
        public bool EscolhidoTools;
        public string EscolhidoCapText = "";
        private readonly List<ModelItem> all;
        private readonly TextBox txtSearch = Ui.TextBox(false);
        private readonly DataGridView grid = new DataGridView();
        private readonly Label info = new Label();
        private readonly Label detail = new Label();
        private readonly Button use = Ui.Button(I18n.T("use_this"), true, 110);

        public ModelPickerForm(List<ModelItem> items, string origin, string current)
        {
            all = items; Text = I18n.T("models_title", origin); Ui.SetIcon(this);
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(880, 590); MinimumSize = new Size(700, 460);
            Font = new Font("Segoe UI", 9F); BackColor = Ui.Background; Padding = new Padding(12);
            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Controls.Add(root);
            Panel top = new Panel { Dock = DockStyle.Fill };
            Label label = new Label { Text = I18n.T("search_model"), AutoSize = true, Location = new Point(0, 10) }; top.Controls.Add(label);
            txtSearch.Name = "txtModelSearch"; txtSearch.Location = new Point(112, 6); txtSearch.Width = 500; txtSearch.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            top.Controls.Add(txtSearch); root.Controls.Add(top, 0, 0);

            grid.Name = "gridModels"; grid.Dock = DockStyle.Fill; grid.ReadOnly = true;
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false; grid.MultiSelect = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoGenerateColumns = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.Font = new Font("Segoe UI", 9F);
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colModelId", HeaderText = I18n.T("col_model"), FillWeight = 34 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colModelName", HeaderText = I18n.T("model_col_name"), FillWeight = 24 });
            AddFlagColumn("colModelImages", I18n.T("model_col_images"), 9);
            AddFlagColumn("colModelAudio", I18n.T("model_col_audio"), 9);
            AddFlagColumn("colModelVideo", I18n.T("model_col_video"), 9);
            AddFlagColumn("colModelPdf", I18n.T("model_col_pdf"), 7);
            AddFlagColumn("colModelTools", I18n.T("model_col_tools"), 12);
            DataGridViewTextBoxColumn ctxCol = new DataGridViewTextBoxColumn { Name = "colModelContext", HeaderText = I18n.T("model_col_context"), FillWeight = 11 };
            ctxCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns.Add(ctxCol);
            root.Controls.Add(grid, 0, 1);

            detail.AutoSize = true; detail.MaximumSize = new Size(840, 0); detail.ForeColor = Ui.Muted;
            detail.Margin = new Padding(0, 8, 0, 2);
            root.Controls.Add(detail, 0, 2);
            info.AutoSize = true; info.ForeColor = Ui.Muted; info.Margin = new Padding(0, 2, 0, 2);
            root.Controls.Add(info, 0, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            root.Controls.Add(buttons, 0, 4); use.Name = "btnUseModel"; buttons.Controls.Add(use);
            Button cancel = Ui.Button(I18n.T("cancel"), false, 110); cancel.DialogResult = DialogResult.Cancel; buttons.Controls.Add(cancel);
            AcceptButton = use; CancelButton = cancel;
            txtSearch.TextChanged += delegate { Filter(); };
            grid.DoubleClick += delegate { Use(); };
            grid.SelectionChanged += delegate { ShowDetail(); };
            grid.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { Use(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            use.Click += delegate { Use(); };
            Filter();
            foreach (DataGridViewRow row in grid.Rows)
            {
                ModelItem m = row.Tag as ModelItem;
                if (m != null && string.Equals(m.Id, current, StringComparison.OrdinalIgnoreCase))
                {
                    grid.CurrentCell = row.Cells[0];
                    row.Selected = true;
                    break;
                }
            }
            ShowDetail();
            Ui.ApplyTheme(this);
            Shown += delegate { txtSearch.Focus(); };
        }

        private void AddFlagColumn(string name, string header, int weight)
        {
            DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight };
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns.Add(col);
        }

        private ModelItem SelectedItem()
        {
            if (grid.CurrentRow == null) return null;
            return grid.CurrentRow.Tag as ModelItem;
        }

        private void ShowDetail()
        {
            ModelItem m = SelectedItem();
            if (m == null) { detail.Text = I18n.T("model_no_selection"); detail.ForeColor = Ui.Muted; return; }
            string source = I18n.T(m.Estimated ? "model_caps_source_estimated" : "model_caps_source_api");
            detail.Text = I18n.T("model_caps_detail", m.Id, m.CapabilityList(), source);
            detail.ForeColor = m.Estimated ? Ui.Warning : Ui.Success;
        }

        private static bool Matches(ModelItem m, string query)
        {
            string hay = ((m.Id ?? "") + " " + (m.Name ?? "")).ToLowerInvariant();
            string[] tokens = query.ToLowerInvariant().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
                if (hay.IndexOf(token, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        private void AddModelRow(ModelItem m)
        {
            int idx = grid.Rows.Add(
                m.Id,
                string.IsNullOrEmpty(m.Name) ? "-" : m.Name,
                I18n.T(m.SupportsImages ? "model_yes" : "model_no"),
                I18n.T(m.SupportsAudio ? "model_yes" : "model_no"),
                I18n.T(m.SupportsVideo ? "model_yes" : "model_no"),
                I18n.T(m.SupportsPdf ? "model_yes" : "model_no"),
                I18n.T(m.SupportsTools ? "model_yes" : "model_no"),
                m.ContextText);
            grid.Rows[idx].Tag = m;
        }

        private void Filter()
        {
            string q = txtSearch.Text.Trim();
            grid.SuspendLayout();
            grid.Rows.Clear();
            foreach (ModelItem m in all)
                if (q.Length == 0 || Matches(m, q)) AddModelRow(m);
            grid.ResumeLayout();
            info.Text = I18n.T("models_count", grid.Rows.Count, all.Count);
            if (grid.Rows.Count > 0)
            {
                if (grid.CurrentRow == null) grid.CurrentCell = grid.Rows[0].Cells[0];
                if (grid.SelectedRows.Count == 0) grid.Rows[0].Selected = true;
            }
            ShowDetail();
        }

        private void Use()
        {
            ModelItem m = SelectedItem();
            if (m == null)
            {
                UiMessageBox.Show(this, I18n.T("model_no_selection"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Escolhido = m.Id;
            EscolhidoImages = m.SupportsImages;
            EscolhidoAudio = m.SupportsAudio;
            EscolhidoVideo = m.SupportsVideo;
            EscolhidoPdf = m.SupportsPdf;
            EscolhidoTools = m.SupportsTools;
            EscolhidoCapText = m.CapabilityList();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
