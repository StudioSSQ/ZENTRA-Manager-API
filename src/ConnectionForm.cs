// Janela de conexao automatica e conexao universal OpenAI.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ZentraManager
{
    public sealed class ConnectionForm : Form
    {
        private readonly ConfigStore cfg;
        private readonly Label status = new Label();
        private readonly TextBox details = new TextBox();
        private readonly ToolTip tips = Ui.Tips();

        public ConnectionForm(ConfigStore config)
        {
            cfg = config; Text = I18n.T("connection_title"); Ui.SetIcon(this);
            StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(650, 510); MinimumSize = new Size(580, 460);
            Font = new Font("Segoe UI", 9F); BackColor = Ui.Background; Padding = new Padding(16);
            TableLayoutPanel root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); Controls.Add(root);
            Label intro = new Label { Text = I18n.T("connection_intro"), AutoSize = true, MaximumSize = new Size(590, 0), ForeColor = Ui.Muted };
            root.Controls.Add(intro, 0, 0);

            int row = 1;
            if (ChatBridge.GooseExists())
            {
                GroupBox auto = new ThemedGroupBox { Text = I18n.T("goose_auto"), Dock = DockStyle.Top, Height = 82, Padding = new Padding(12) };
                Button connect = Ui.Button(I18n.T("connect_selected"), true, 210); connect.Name = "btnConnectAuto";
                connect.Location = new Point(12, 28); auto.Controls.Add(connect); root.Controls.Add(auto, 0, row);
                tips.SetToolTip(connect, I18n.T("tip_connect_auto"));
                row++;
                connect.Click += delegate
                {
                    BridgeResult r = ChatBridge.Sincronizar(cfg, AppPaths.RouterExe, true);
                    status.ForeColor = r.Ok ? Ui.Success : Ui.Error;
                    status.Text = r.Ok ? I18n.T("connect_success") : I18n.T("connect_failure", r.Message);
                };
            }
            else
            {
                Label noClient = new Label { Text = I18n.T("no_client_detected"), AutoSize = true, ForeColor = Ui.Muted, MaximumSize = new Size(590, 0) };
                root.Controls.Add(noClient, 0, row);
                row++;
                Label noClientHelp = new Label { Text = I18n.T("no_client_help"), AutoSize = true, ForeColor = Ui.Muted, MaximumSize = new Size(590, 0), Margin = new Padding(0, 4, 0, 14) };
                root.Controls.Add(noClientHelp, 0, row);
                row++;
            }

            GroupBox generic = new ThemedGroupBox { Text = I18n.T("generic_openai"), Dock = DockStyle.Top, Height = 92, Padding = new Padding(12) };
            root.Controls.Add(generic, 0, row);
            row++;
            Button start = Ui.Button(I18n.T("start_router"), false, 150); start.Name = "btnStartRouter"; start.Location = new Point(12, 28); generic.Controls.Add(start);
            tips.SetToolTip(start, I18n.T("tip_start_router"));
            Button copy = Ui.Button(I18n.T("copy_details"), false, 195); copy.Name = "btnCopyConnection"; copy.Location = new Point(175, 28); generic.Controls.Add(copy);
            tips.SetToolTip(copy, I18n.T("tip_copy_connection"));
            details.Name = "txtConnectionDetails"; details.Multiline = true; details.ReadOnly = true; details.ScrollBars = ScrollBars.Vertical;
            details.Dock = DockStyle.Fill; details.Font = new Font("Consolas", 9F); details.Text = I18n.T("openai_details", cfg.Porta).Replace("\r\n", "\n").Replace("\n", "\r\n");
            root.Controls.Add(details, 0, row);
            row++;
            FlowLayoutPanel bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            root.Controls.Add(bottom, 0, row);
            Button close = Ui.Button(I18n.T("close"), false, 100); close.DialogResult = DialogResult.OK; bottom.Controls.Add(close);
            status.Dock = DockStyle.Fill; status.AutoSize = false; status.MaximumSize = new Size(0, 0); bottom.Controls.Add(status);

            start.Click += delegate
            {
                BridgeResult r = ChatBridge.RouterCommand("start", cfg.Porta);
                status.ForeColor = r.Ok ? Ui.Success : Ui.Error;
                status.Text = r.Ok ? I18n.T("router_started", cfg.Porta) : I18n.T("connect_failure", r.Message);
            };
            copy.Click += delegate
            {
                try { Clipboard.SetText(ChatBridge.OpenAiDetails(cfg.Porta)); status.ForeColor = Ui.Muted; status.Text = I18n.T("copied"); }
                catch (Exception ex) { status.Text = Diagnostics.Sanitize(ex.Message); }
            };
            CancelButton = close;
            Ui.ApplyTheme(this);
        }
    }
}
