// Janela "Reparar conexao": mostra o diagnostico em linguagem simples e oferece
// reparos seguros, cada um com confirmacao antes de agir.
using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ZentraManager
{
    public sealed class RepairForm : Form
    {
        private readonly ConfigStore cfg;
        private readonly ConnectionRepairer repairer;
        private ConnectionDiagnosis diag;
        private readonly TextBox listChecks = new TextBox();
        private readonly FlowLayoutPanel actionsPanel = new FlowLayoutPanel();
        private readonly Label lblMessage = new Label();
        private readonly Label lblNext = new Label();
        private readonly Button btnUndo = Ui.Button(I18n.T("repair_undo"), false, 190);

        public RepairForm(ConfigStore config)
        {
            cfg = config;
            string clientPath = ChatBridge.GooseExists() ? ChatBridge.GooseProviderFile() : "";
            string opencode = OpenCodeSync.DefaultConfigPath();
            repairer = new ConnectionRepairer(cfg.Porta, clientPath, File.Exists(opencode) ? opencode : "", OpenCodeSync.DefaultBackupRoot());

            Text = I18n.T("repair_title"); Ui.SetIcon(this);
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(720, 560); MinimumSize = new Size(620, 480);
            Font = new Font("Segoe UI", 9F); BackColor = Ui.Background; Padding = new Padding(14);

            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            Controls.Add(root);

            Label intro = new Label { Text = I18n.T("repair_intro"), AutoSize = true, MaximumSize = new Size(660, 0), ForeColor = Ui.Muted, Margin = new Padding(0, 0, 0, 10) };
            root.Controls.Add(intro, 0, 0);

            listChecks.Name = "txtRepairChecks"; listChecks.Dock = DockStyle.Fill; listChecks.ReadOnly = true; listChecks.Multiline = true;
            listChecks.BorderStyle = BorderStyle.FixedSingle; listChecks.BackColor = Ui.Field; listChecks.ForeColor = Ui.Ink;
            listChecks.WordWrap = true; listChecks.Font = new Font("Segoe UI", 9F); listChecks.ScrollBars = ScrollBars.Vertical;
            root.Controls.Add(listChecks, 0, 1);

            actionsPanel.Dock = DockStyle.Top; actionsPanel.AutoSize = true; actionsPanel.WrapContents = true; actionsPanel.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight; actionsPanel.Margin = new Padding(0, 8, 0, 4);
            root.Controls.Add(actionsPanel, 0, 2);

            TableLayoutPanel messages = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 2 };
            lblMessage.AutoSize = true; lblMessage.MaximumSize = new Size(660, 0); lblMessage.ForeColor = Ui.Success; lblMessage.Margin = new Padding(0, 2, 0, 2);
            lblNext.AutoSize = true; lblNext.MaximumSize = new Size(660, 0); lblNext.ForeColor = Ui.Muted; lblNext.Margin = new Padding(0, 2, 0, 2);
            messages.Controls.Add(lblMessage, 0, 0); messages.Controls.Add(lblNext, 0, 1);
            root.Controls.Add(messages, 0, 3);

            FlowLayoutPanel bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft, WrapContents = false };
            root.Controls.Add(bottom, 0, 4);
            Button close = Ui.Button(I18n.T("close"), false, 100); close.DialogResult = DialogResult.OK; bottom.Controls.Add(close);
            btnUndo.Name = "btnRepairUndo"; btnUndo.Enabled = false; bottom.Controls.Add(btnUndo);
            Button recheck = Ui.Button(I18n.T("repair_recheck"), false, 150); recheck.Name = "btnRepairRecheck"; bottom.Controls.Add(recheck);
            AcceptButton = recheck; CancelButton = close;

            recheck.Click += delegate { lblMessage.Text = ""; RefreshDiagnosis(); };
            btnUndo.Click += delegate
            {
                bool ok = repairer.Undo();
                lblMessage.ForeColor = ok ? Ui.Success : Ui.Error;
                lblMessage.Text = I18n.T(ok ? "repair_undo_ok" : "repair_failed", "");
                RefreshDiagnosis();
            };
            Load += delegate { RefreshDiagnosis(); };
            Ui.ApplyTheme(this);
        }

        private bool Confirm(string key, params object[] args)
        {
            return UiMessageBox.Show(this, I18n.T(key, args), I18n.T("repair_confirmation_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        private void RefreshDiagnosis()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                diag = ConnectionDoctor.Diagnose(cfg.Porta, AppPaths.ProvidersFile, AppPaths.DataFolder, repairer.ClientPath);
                repairer.Port = cfg.Porta;
                listChecks.Text = "";
                StringBuilder lines = new StringBuilder();
                foreach (RepairCheck c in diag.Checks)
                    lines.AppendLine((c.Ok ? "\u2714 " : "\u2716 ") + c.Text).AppendLine();
                listChecks.Text = lines.ToString();
                listChecks.SelectionStart = 0; listChecks.SelectionLength = 0;
                listChecks.ScrollToCaret();
                BuildActions();
                btnUndo.Enabled = repairer.CanUndo;
                lblNext.Text = (!diag.ChainOk || (diag.HealthOk && diag.HttpStatus != 200)) ? I18n.T("repair_limits") + " " + I18n.T("repair_step_next") : I18n.T("repair_limits");
            }
            finally { Cursor = Cursors.Default; }
        }

        private void BuildActions()
        {
            actionsPanel.Controls.Clear();
            if (diag.CanStartRouter)
            {
                int port = diag.Port;
                Button b = Ui.Button(I18n.T("repair_act_start"), true, 220);
                b.Name = "btnRepairStart";
                b.Click += delegate
                {
                    if (!Confirm("repair_act_start_confirm", port)) return;
                    Cursor = Cursors.WaitCursor;
                    bool ok;
                    try { ok = repairer.StartRouter(); } finally { Cursor = Cursors.Default; }
                    lblMessage.ForeColor = ok ? Ui.Success : Ui.Error;
                    lblMessage.Text = I18n.T(ok ? "repair_done_start" : "repair_failed", "");
                    RefreshDiagnosis();
                };
                actionsPanel.Controls.Add(b);
            }
            if (diag.CanRegenerateToken)
            {
                Button b = Ui.Button(I18n.T("repair_act_token"), true, 360);
                b.Name = "btnRepairToken";
                b.Click += delegate
                {
                    if (!Confirm("repair_act_token_confirm")) return;
                    Cursor = Cursors.WaitCursor;
                    bool ok;
                    try { ok = repairer.RegenerateTokenAndResync(); } finally { Cursor = Cursors.Default; }
                    lblMessage.ForeColor = ok ? Ui.Success : Ui.Error;
                    lblMessage.Text = I18n.T(ok ? "repair_done_token" : "repair_failed", "");
                    RefreshDiagnosis();
                };
                actionsPanel.Controls.Add(b);
            }
            if (diag.CanResyncClient)
            {
                Button b = Ui.Button(I18n.T("repair_act_resync"), true, 260);
                b.Name = "btnRepairResync";
                b.Click += delegate
                {
                    if (!Confirm("repair_act_resync_confirm")) return;
                    bool ok = repairer.ForceResyncClient();
                    lblMessage.ForeColor = ok ? Ui.Success : Ui.Error;
                    lblMessage.Text = I18n.T(ok ? "repair_done_resync" : "repair_failed", "");
                    RefreshDiagnosis();
                };
                actionsPanel.Controls.Add(b);
            }
            if (diag.CanEnableAlwaysOn)
            {
                Button b = Ui.Button(I18n.T("repair_act_always"), false, 270);
                b.Name = "btnRepairAlways";
                b.Click += delegate
                {
                    if (!Confirm("repair_act_always_confirm")) return;
                    Cursor = Cursors.WaitCursor;
                    bool ok;
                    try { ok = repairer.EnableAlwaysOn(); } finally { Cursor = Cursors.Default; }
                    lblMessage.ForeColor = ok ? Ui.Success : Ui.Error;
                    lblMessage.Text = I18n.T(ok ? "repair_done_always" : "repair_failed", "");
                    RefreshDiagnosis();
                };
                actionsPanel.Controls.Add(b);
            }
            // Trocar de porta e a ultima opcao: avisa que outros programas com a porta antiga deixam de conectar.
            if (diag.CanChangePort)
            {
                int freePort = ConnectionProbe.FindFreePort(diag.Port);
                int occupied = diag.Port;
                if (freePort > 0)
                {
                    Button b = Ui.Button(I18n.T("repair_act_changeport", freePort), false, 340);
                    b.Name = "btnRepairChangePort";
                    b.Click += delegate
                    {
                        if (!Confirm("repair_act_changeport_confirm", freePort, occupied)) return;
                        int np = repairer.ChangePortAndResync();
                        if (np > 0)
                        {
                            cfg.Porta = np;
                            lblMessage.ForeColor = Ui.Success;
                            lblMessage.Text = I18n.T("repair_done_changeport", np);
                        }
                        else { lblMessage.ForeColor = Ui.Error; lblMessage.Text = I18n.T("repair_failed", ""); }
                        RefreshDiagnosis();
                    };
                    actionsPanel.Controls.Add(b);
                }
            }
            if (diag.Checks.Count > 0 && !diag.CanChangePort && !diag.CanStartRouter && !diag.CanRegenerateToken && !diag.CanResyncClient)
            {
                Label none = new Label { Text = diag.CanEnableAlwaysOn ? I18n.T("repair_limits") : I18n.T("repair_nothing_to_fix"), AutoSize = true, ForeColor = Ui.Muted, MaximumSize = new Size(640, 0) };
                actionsPanel.Controls.Add(none);
            }
        }
    }
}
