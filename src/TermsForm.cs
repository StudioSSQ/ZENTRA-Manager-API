// Primeira execucao: idioma, termos/licenca e opcoes de instalacao.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ZentraManager
{
    public sealed class TermosForm : Form
    {
        public bool Accepted;
        public bool CreateDesktop;
        public bool PinTaskbar;

        private readonly bool reviewOnly;
        private readonly ComboBox cboLanguage = new ThemedComboBox();
        private readonly TextBox txtTerms = new TextBox();
        private readonly CheckBox chkAccept = new ThemedCheckBox();
        private readonly CheckBox chkDesktop = new ThemedCheckBox();
        private readonly CheckBox chkTaskbar = new ThemedCheckBox();
        private readonly Button btnAgree = new ThemedButton();
        private readonly Button btnExit = new ThemedButton();
        private readonly ToolTip tips = Ui.Tips();
        private readonly Label lblLanguage = new Label();
        private readonly Label lblSubtitle = new Label();
        private readonly Label lblSetup = new Label();
        private bool loading = true;

        public TermosForm(bool review)
        {
            reviewOnly = review;
            Ui.SetIcon(this);
            Font = new Font("Segoe UI", 9F);
            BackColor = Ui.Background;
            StartPosition = review ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            ClientSize = new Size(780, 640);
            MinimumSize = new Size(640, 520);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.ColumnCount = 1; root.RowCount = 5;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            Controls.Add(root);

            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Panel };
            root.Controls.Add(header, 0, 0);
            PictureBox logo = Ui.Logo(64); logo.Location = new Point(20, 18); header.Controls.Add(logo);
            Label title = new Label
            {
                Text = AppInfo.Nome + "  v" + AppInfo.Versao,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold), ForeColor = Ui.Ink,
                AutoSize = true, Location = new Point(102, 18)
            };
            header.Controls.Add(title);
            lblSubtitle.AutoSize = true; lblSubtitle.Location = new Point(104, 56); lblSubtitle.ForeColor = Ui.Muted;
            header.Controls.Add(lblSubtitle);
            lblLanguage.AutoSize = true; lblLanguage.Location = new Point(104, 84); lblLanguage.ForeColor = Ui.Muted;
            header.Controls.Add(lblLanguage);
            cboLanguage.Name = "cboLanguage"; cboLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
            cboLanguage.Items.AddRange(new object[] { "Português (Brasil)", "English" });
            cboLanguage.Width = 180; cboLanguage.Location = new Point(170, 80);
            header.Controls.Add(cboLanguage);

            txtTerms.Name = "txtTerms"; txtTerms.Dock = DockStyle.Fill; txtTerms.Multiline = true;
            txtTerms.ReadOnly = true; txtTerms.ScrollBars = ScrollBars.Vertical;
            txtTerms.BorderStyle = BorderStyle.FixedSingle; txtTerms.BackColor = Ui.Field; txtTerms.ForeColor = Ui.Ink;
            txtTerms.Font = new Font("Segoe UI", 9.5F); txtTerms.Margin = new Padding(16);
            root.Controls.Add(txtTerms, 0, 1);

            Panel options = new Panel { Dock = DockStyle.Top, Height = reviewOnly ? 0 : 88, Padding = new Padding(20, 4, 20, 0) };
            root.Controls.Add(options, 0, 2);
            lblSetup.AutoSize = true; lblSetup.Location = new Point(20, 6); lblSetup.ForeColor = Ui.Muted;
            options.Controls.Add(lblSetup);
            chkDesktop.Name = "chkDesktop"; chkDesktop.AutoSize = true; chkDesktop.Location = new Point(20, 30);
            options.Controls.Add(chkDesktop);
            chkTaskbar.Name = "chkTaskbar"; chkTaskbar.AutoSize = true; chkTaskbar.Location = new Point(20, 56);
            options.Controls.Add(chkTaskbar);

            Panel acceptPanel = new Panel { Dock = DockStyle.Top, Height = reviewOnly ? 0 : 34, Padding = new Padding(20, 0, 20, 0) };
            root.Controls.Add(acceptPanel, 0, 3);
            chkAccept.Name = "chkAccept"; chkAccept.AutoSize = true; chkAccept.Location = new Point(20, 6);
            acceptPanel.Controls.Add(chkAccept);

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false, Padding = new Padding(12, 6, 16, 4)
            };
            root.Controls.Add(buttons, 0, 4);
            btnAgree.Name = "btnAgree"; btnAgree.Width = 130; btnAgree.Height = 36;
            StylePrimary(btnAgree); buttons.Controls.Add(btnAgree);
            tips.SetToolTip(btnAgree, I18n.T("tip_agree_terms"));
            btnExit.Name = "btnExit"; btnExit.Width = 110; btnExit.Height = 36;
            StyleSecondary(btnExit); buttons.Controls.Add(btnExit);
            CancelButton = btnExit;

            cboLanguage.SelectedIndex = (int)AppSettings.Current.Language;
            ApplyLanguage();
            loading = false;
            cboLanguage.SelectedIndexChanged += delegate
            {
                if (loading) return;
                AppSettings.Current.Language = (Idioma)cboLanguage.SelectedIndex;
                AppSettings.Current.Save();
                ApplyLanguage();
            };
            chkAccept.CheckedChanged += delegate { btnAgree.Enabled = chkAccept.Checked; };
            btnAgree.Click += delegate
            {
                if (!chkAccept.Checked) return;
                Accepted = true; CreateDesktop = chkDesktop.Checked; PinTaskbar = chkTaskbar.Checked;
                AppSettings.Current.TermsAcceptedVersion = AppInfo.TermosVersao;
                AppSettings.Current.DesktopShortcut = CreateDesktop;
                AppSettings.Current.TaskbarShortcut = PinTaskbar;
                AppSettings.Current.Save();
                Diagnostics.Record("terms", "accepted", "version=" + AppInfo.TermosVersao + "; language=" + AppSettings.Current.Language);
                DialogResult = DialogResult.OK; Close();
            };
            btnExit.Click += delegate { Accepted = false; DialogResult = reviewOnly ? DialogResult.OK : DialogResult.Cancel; Close(); };
            Ui.ApplyTheme(this);
            Shown += delegate { cboLanguage.Focus(); };
        }

        private void ApplyLanguage()
        {
            Text = I18n.T("terms_title");
            lblSubtitle.Text = I18n.T("subtitle");
            lblLanguage.Text = I18n.T("language");
            txtTerms.Text = Legal.Terms((Idioma)cboLanguage.SelectedIndex).Replace("\r\n", "\n").Replace("\n", "\r\n");
            chkAccept.Text = I18n.T("accept_label");
            lblSetup.Text = I18n.T("setup_options");
            chkDesktop.Text = I18n.T("desktop_shortcut");
            chkTaskbar.Text = I18n.T("pin_taskbar");
            btnAgree.Text = reviewOnly ? I18n.T("close") : I18n.T("agree");
            btnExit.Text = reviewOnly ? I18n.T("close") : I18n.T("exit");
            btnExit.Visible = !reviewOnly;
            btnAgree.Enabled = reviewOnly || chkAccept.Checked;
            AcceptButton = reviewOnly ? btnAgree : null;
            if (reviewOnly)
            {
                btnAgree.DialogResult = DialogResult.None;
                btnAgree.Click -= ReviewClose;
                btnAgree.Click += ReviewClose;
            }
        }

        private void ReviewClose(object sender, EventArgs e) { DialogResult = DialogResult.OK; Close(); }

        private static void StylePrimary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat; b.BackColor = Ui.Blue; b.ForeColor = Ui.OnAccent; b.FlatAppearance.BorderColor = Ui.Blue;
        }
        private static void StyleSecondary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat; b.BackColor = Ui.Panel; b.ForeColor = Ui.Ink; b.FlatAppearance.BorderColor = Ui.Border;
        }
    }
}
