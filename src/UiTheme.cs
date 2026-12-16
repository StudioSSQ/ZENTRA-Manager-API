// Tema visual: aplica a paleta atual aos controles, barra de titulo escura,
// rolagem escura, abas/combos/listas desenhados e dialogo proprio no lugar de MessageBox.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ZentraManager
{
    public static partial class Ui
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        public static void ApplyWindow(Form form)
        {
            if (form == null) return;
            form.BackColor = Background;
            form.ForeColor = Ink;
            form.HandleCreated -= ControlHandleCreated;
            form.HandleCreated += ControlHandleCreated;
            if (form.IsHandleCreated) ApplyNative(form);
        }

        private static void ControlHandleCreated(object sender, EventArgs e)
        {
            ApplyNative(sender as Control);
        }

        private static void ApplyNative(Control control)
        {
            if (control == null || !control.IsHandleCreated) return;
            try
            {
                if (control is Form)
                {
                    int value = DarkMode ? 1 : 0;
                    int result = DwmSetWindowAttribute(control.Handle, 20, ref value, sizeof(int));
                    if (result != 0) DwmSetWindowAttribute(control.Handle, 19, ref value, sizeof(int));
                }
                else
                {
                    SetWindowTheme(control.Handle, DarkMode ? "DarkMode_Explorer" : "Explorer", null);
                }
            }
            catch { }
        }

        public static void ApplyTheme(Control root)
        {
            if (root == null) return;
            StyleControl(root);
            foreach (Control child in root.Controls) ApplyTheme(child);
        }

        private static bool IsDefaultFore(Color color)
        {
            return color == SystemColors.ControlText || color == Color.Black || color == Color.White;
        }

        private static void StyleControl(Control c)
        {
            if (c is Form) { ApplyWindow((Form)c); return; }
            if (c is ThemedTabControl) { c.BackColor = Background; c.ForeColor = Ink; return; }
            if (c is TabControl) { c.BackColor = Background; c.ForeColor = Ink; return; }
            if (c is TabPage) { c.BackColor = Panel; c.ForeColor = Ink; return; }
            if (c is DataGridView) { StyleGrid((DataGridView)c); return; }
            if (c is RichTextBox) { StyleTextBoxBase((TextBoxBase)c); return; }
            if (c is TextBoxBase) { StyleTextBoxBase((TextBoxBase)c); return; }
            if (c is ComboBox) { StyleCombo((ComboBox)c); return; }
            if (c is ListBox) { StyleList((ListBox)c); return; }
            if (c is Button) { StyleButton((Button)c); return; }
            if (c is Label) { c.BackColor = Color.Transparent; if (IsDefaultFore(c.ForeColor)) c.ForeColor = Ink; return; }
            if (c is CheckBox || c is RadioButton) { c.BackColor = Color.Transparent; c.ForeColor = Ink; return; }
            if (c is GroupBox) { c.BackColor = Background; c.ForeColor = Ink; return; }
            if (c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel)
            {
                if (c.BackColor == SystemColors.Control || c.BackColor == Color.White) c.BackColor = Background;
                c.ForeColor = Ink;
                return;
            }
            if (c is PictureBox) return;
            if (IsDefaultFore(c.ForeColor)) c.ForeColor = Ink;
            if (c.BackColor == SystemColors.Control || c.BackColor == Color.White) c.BackColor = Background;
        }

        private static void StyleButton(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            string tag = b.Tag as string;
            if (tag == "swatch")
            {
                b.FlatAppearance.BorderColor = Border;
                return;
            }
            bool primary = b.BackColor == Blue;
            b.FlatAppearance.BorderColor = primary ? Blue : Border;
            b.BackColor = primary ? Blue : Panel;
            b.ForeColor = primary ? OnAccent : Ink;
            b.FlatAppearance.MouseOverBackColor = primary ? Mix(Blue, Color.White, 0.12) : Mix(Panel, Ink, 0.10);
            b.FlatAppearance.MouseDownBackColor = primary ? Mix(Blue, Color.Black, 0.15) : Mix(Panel, Ink, 0.18);
        }

        private static void StyleTextBoxBase(TextBoxBase tb)
        {
            tb.BackColor = Field;
            tb.ForeColor = Ink;
            if (tb.BorderStyle != BorderStyle.None) tb.BorderStyle = BorderStyle.FixedSingle;
            tb.HandleCreated -= ControlHandleCreated;
            tb.HandleCreated += ControlHandleCreated;
            if (tb.IsHandleCreated) ApplyNative(tb);
        }

        private static void StyleCombo(ComboBox cb)
        {
            cb.FlatStyle = FlatStyle.Flat;
            cb.BackColor = Field;
            cb.ForeColor = Ink;
            if (cb.DropDownStyle == ComboBoxStyle.DropDownList)
            {
                if (cb.ItemHeight < 18) cb.ItemHeight = 20;
                cb.DrawMode = DrawMode.OwnerDrawFixed;
                cb.DrawItem -= ComboDrawItem;
                cb.DrawItem += ComboDrawItem;
            }
            cb.HandleCreated -= ControlHandleCreated;
            cb.HandleCreated += ControlHandleCreated;
            if (cb.IsHandleCreated) ApplyNative(cb);
        }

        private static void ComboDrawItem(object sender, DrawItemEventArgs e)
        {
            ComboBox cb = sender as ComboBox;
            if (cb == null || e.Index < 0 || e.Index >= cb.Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected
                && (e.State & DrawItemState.ComboBoxEdit) != DrawItemState.ComboBoxEdit;
            Color bg = selected ? Selection : Field;
            using (SolidBrush brush = new SolidBrush(bg)) e.Graphics.FillRectangle(brush, e.Bounds);
            string text = Convert.ToString(cb.Items[e.Index]);
            TextRenderer.DrawText(e.Graphics, text, cb.Font, e.Bounds, Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static void StyleList(ListBox list)
        {
            list.BackColor = Field;
            list.ForeColor = Ink;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.DrawItem -= ListDrawItem;
            list.DrawItem += ListDrawItem;
            list.HandleCreated -= ControlHandleCreated;
            list.HandleCreated += ControlHandleCreated;
            if (list.IsHandleCreated) ApplyNative(list);
        }

        private static void ListDrawItem(object sender, DrawItemEventArgs e)
        {
            ListBox list = sender as ListBox;
            if (list == null || e.Index < 0 || e.Index >= list.Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Selection : Field;
            using (SolidBrush brush = new SolidBrush(bg)) e.Graphics.FillRectangle(brush, e.Bounds);
            string text = Convert.ToString(list.Items[e.Index]);
            TextRenderer.DrawText(e.Graphics, text, list.Font, e.Bounds, Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static void StyleGrid(DataGridView grid)
        {
            grid.BorderStyle = BorderStyle.None;
            grid.BackgroundColor = Panel;
            grid.GridColor = GridLine;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = GridHeader;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = GridHeader;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Muted;
            grid.DefaultCellStyle.BackColor = Panel;
            grid.DefaultCellStyle.ForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = Selection;
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor = AltRow;
            grid.AlternatingRowsDefaultCellStyle.ForeColor = Ink;
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Selection;
            grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = Ink;
            grid.RowHeadersDefaultCellStyle.BackColor = Panel;
            grid.RowHeadersDefaultCellStyle.ForeColor = Ink;
            grid.HandleCreated -= ControlHandleCreated;
            grid.HandleCreated += ControlHandleCreated;
            if (grid.IsHandleCreated) ApplyNative(grid);
        }

        public static void StyleMenu(ContextMenuStrip menu)
        {
            if (menu == null) return;
            menu.Renderer = new ThemedMenuRenderer();
            menu.BackColor = Panel;
            menu.ForeColor = Ink;
        }
    }

    public sealed class ThemedTabControl : TabControl
    {
        public ThemedTabControl()
        {
            DrawMode = TabDrawMode.OwnerDrawFixed;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void WndProc(ref Message m)
        {
            // Suprime a borda nativa (clara) do TabControl; a borda escura e desenhada em OnPaint.
            if (m.Msg == 0x0085) { m.Result = IntPtr.Zero; return; }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush bg = new SolidBrush(Ui.Background)) g.FillRectangle(bg, ClientRectangle);
            for (int i = 0; i < TabPages.Count; i++)
            {
                Rectangle rect = GetTabRect(i);
                bool selected = i == SelectedIndex;
                Color tabBg = selected ? Ui.Panel : Ui.Background;
                using (SolidBrush brush = new SolidBrush(tabBg)) g.FillRectangle(brush, rect);
                if (selected)
                {
                    using (SolidBrush accent = new SolidBrush(Ui.Blue))
                        g.FillRectangle(accent, new Rectangle(rect.X + 8, rect.Bottom - 3, rect.Width - 16, 2));
                }
                Rectangle textRect = new Rectangle(rect.X + 4, rect.Y + 2, rect.Width - 8, rect.Height - 6);
                TextRenderer.DrawText(g, TabPages[i].Text, Font, textRect, selected ? Ui.Ink : Ui.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            Rectangle page = DisplayRectangle;
            if (page.Width > 0 && page.Height > 0)
            {
                using (Pen pen = new Pen(Ui.Border)) g.DrawRectangle(pen, page.X - 2, page.Y - 2, page.Width + 3, page.Height + 3);
            }
        }
    }

    // Caixa de selecao desenhada no tema (o glifo nativo fica claro).
    public sealed class ThemedCheckBox : CheckBox
    {
        public ThemedCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size baseSize = base.GetPreferredSize(proposedSize);
            return new Size(baseSize.Width + 4, Math.Max(18, baseSize.Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = BackColor;
            if (bg == Color.Transparent && Parent != null) bg = Parent.BackColor;
            using (SolidBrush back = new SolidBrush(bg)) g.FillRectangle(back, ClientRectangle);
            int box = 15;
            Rectangle boxRect = new Rectangle(0, (Height - box) / 2, box, box);
            Color fill = Checked ? Ui.Blue : Ui.Field;
            Color border = Checked ? Ui.Blue : Ui.Border;
            using (SolidBrush brush = new SolidBrush(fill)) g.FillRectangle(brush, boxRect);
            using (Pen pen = new Pen(border)) g.DrawRectangle(pen, boxRect.X, boxRect.Y, boxRect.Width - 1, boxRect.Height - 1);
            if (Checked)
            {
                using (Pen mark = new Pen(Ui.OnAccent, 2f))
                {
                    mark.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    mark.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    g.DrawLines(mark, new Point[]
                    {
                        new Point(boxRect.X + 3, boxRect.Y + 7),
                        new Point(boxRect.X + 6, boxRect.Y + 10),
                        new Point(boxRect.X + 11, boxRect.Y + 4)
                    });
                }
            }
            int textX = box + 6;
            Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, Width - textX), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Ui.Ink : Ui.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
    }

    // Grupo desenhado no tema (a borda nativa fica clara).
    public sealed class ThemedGroupBox : GroupBox
    {
        public ThemedGroupBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush back = new SolidBrush(BackColor)) g.FillRectangle(back, ClientRectangle);
            int top = 8;
            using (Pen pen = new Pen(Ui.Border)) g.DrawRectangle(pen, 0, top, Width - 1, Height - top - 1);
            Size textSize = TextRenderer.MeasureText(Text, Font);
            int textWidth = Math.Min(textSize.Width + 4, Math.Max(0, Width - 12));
            using (SolidBrush back = new SolidBrush(BackColor)) g.FillRectangle(back, new Rectangle(8, 0, textWidth, textSize.Height + 2));
            TextRenderer.DrawText(g, Text, Font, new Point(10, 0), Ui.Ink);
        }
    }

    // Caixa de selecao com seta desenhada no tema (o botao nativo fica claro).
    public sealed class ThemedComboBox : ComboBox
    {
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F && DropDownStyle == ComboBoxStyle.DropDownList)
            {
                try
                {
                    using (Graphics g = Graphics.FromHwnd(Handle))
                    {
                        Rectangle area = ClientRectangle;
                        Rectangle button = new Rectangle(area.Right - 22, 1, 21, area.Height - 2);
                        using (SolidBrush brush = new SolidBrush(Ui.Field)) g.FillRectangle(brush, button);
                        using (Pen border = new Pen(Ui.Border)) g.DrawRectangle(border, area.X, area.Y, area.Width - 1, area.Height - 1);
                        int cx = button.X + button.Width / 2;
                        int cy = button.Y + button.Height / 2;
                        using (Pen arrow = new Pen(Ui.Muted, 1.6f))
                        {
                            arrow.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                            arrow.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                            g.DrawLines(arrow, new Point[]
                            {
                                new Point(cx - 4, cy - 2),
                                new Point(cx, cy + 2),
                                new Point(cx + 4, cy - 2)
                            });
                        }
                    }
                }
                catch { }
            }
        }
    }

    public sealed class ThemedColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Ui.Panel; } }
        public override Color MenuBorder { get { return Ui.Border; } }
        public override Color MenuItemBorder { get { return Ui.Selection; } }
        public override Color MenuItemSelected { get { return Ui.Selection; } }
        public override Color MenuItemSelectedGradientBegin { get { return Ui.Selection; } }
        public override Color MenuItemSelectedGradientEnd { get { return Ui.Selection; } }
        public override Color ImageMarginGradientBegin { get { return Ui.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return Ui.Panel; } }
        public override Color ImageMarginGradientEnd { get { return Ui.Panel; } }
        public override Color SeparatorDark { get { return Ui.Border; } }
        public override Color SeparatorLight { get { return Ui.Border; } }
    }

    public sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        public ThemedMenuRenderer() : base(new ThemedColorTable()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Ui.Ink;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Ui.Ink;
            base.OnRenderArrow(e);
        }
    }

    // Botao desenhado no tema: nao depende do estilo visual do Windows nem do estado modal.
    public sealed class ThemedButton : Button
    {
        private bool hover;
        private bool pressed;

        public ThemedButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color back = BackColor;
            bool primary = back == Ui.Blue;
            Color fill = back;
            if (pressed) fill = primary ? Ui.Mix(back, Color.Black, 0.15) : Ui.Mix(back, Ui.Ink, 0.18);
            else if (hover && Enabled) fill = primary ? Ui.Mix(back, Color.White, 0.12) : Ui.Mix(back, Ui.Ink, 0.10);
            using (SolidBrush brush = new SolidBrush(fill)) g.FillRectangle(brush, ClientRectangle);
            Color borderColor = primary ? Ui.Blue : Ui.Border;
            using (Pen pen = new Pen(borderColor)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            Color textColor = Enabled ? ForeColor : Ui.Muted;
            Rectangle textRect = new Rectangle(4, 0, Math.Max(1, Width - 8), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
            {
                ControlPaint.DrawFocusRectangle(g, new Rectangle(4, 4, Math.Max(1, Width - 9), Math.Max(1, Height - 9)), textColor, fill);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnBackColorChanged(EventArgs e) { Invalidate(); base.OnBackColorChanged(e); }
    }

    // Dialogo proprio com o tema atual. Substitui MessageBox nas telas comuns.
    public static class UiMessageBox
    {
        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return Show(null, text, caption, buttons, icon);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            using (Form form = new Form())
            {
                form.Text = caption ?? "";
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;
                form.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                form.Font = new Font("Segoe UI", 9F);
                form.BackColor = Ui.Background;
                form.ForeColor = Ui.Ink;
                Icon sysIcon = SystemIcons.Information;
                if (icon == MessageBoxIcon.Warning) sysIcon = SystemIcons.Warning;
                else if (icon == MessageBoxIcon.Error) sysIcon = SystemIcons.Error;
                else if (icon == MessageBoxIcon.Question) sysIcon = SystemIcons.Question;
                PictureBox picture = new PictureBox();
                picture.Size = new Size(32, 32);
                picture.Location = new Point(16, 16);
                picture.BackColor = Color.Transparent;
                picture.SizeMode = PictureBoxSizeMode.Zoom;
                try { picture.Image = sysIcon.ToBitmap(); } catch { }
                form.Controls.Add(picture);
                Label label = new Label();
                label.Text = text ?? "";
                label.AutoSize = true;
                label.MaximumSize = new Size(384, 0);
                label.Location = new Point(60, 16);
                label.ForeColor = Ui.Ink;
                label.BackColor = Color.Transparent;
                Size preferred = label.PreferredSize;
                form.Controls.Add(label);
                int textHeight = Math.Max(34, preferred.Height);
                form.ClientSize = new Size(460, 16 + textHeight + 18 + 46);
                FlowLayoutPanel buttonsPanel = new FlowLayoutPanel();
                buttonsPanel.Dock = DockStyle.Bottom;
                buttonsPanel.Height = 46;
                buttonsPanel.FlowDirection = FlowDirection.RightToLeft;
                buttonsPanel.WrapContents = false;
                buttonsPanel.Padding = new Padding(12, 6, 14, 6);
                buttonsPanel.BackColor = Ui.Background;
                form.Controls.Add(buttonsPanel);
                string okText = I18n.T("ok");
                string cancelText = I18n.T("cancel");
                string yesText = I18n.T("yes");
                string noText = I18n.T("no");
                Button accept;
                if (buttons == MessageBoxButtons.YesNo)
                {
                    Button no = Ui.Button(noText, false, 100);
                    no.Name = "btnUiNo"; no.DialogResult = DialogResult.No;
                    no.Margin = new Padding(6, 2, 0, 2);
                    buttonsPanel.Controls.Add(no);
                    accept = Ui.Button(yesText, true, 100);
                    accept.Name = "btnUiYes"; accept.DialogResult = DialogResult.Yes;
                    accept.Margin = new Padding(6, 2, 0, 2);
                    buttonsPanel.Controls.Add(accept);
                    form.AcceptButton = accept;
                    form.CancelButton = no;
                }
                else if (buttons == MessageBoxButtons.OKCancel)
                {
                    Button cancel = Ui.Button(cancelText, false, 100);
                    cancel.Name = "btnUiCancel"; cancel.DialogResult = DialogResult.Cancel;
                    cancel.Margin = new Padding(6, 2, 0, 2);
                    buttonsPanel.Controls.Add(cancel);
                    accept = Ui.Button(okText, true, 100);
                    accept.Name = "btnUiOk"; accept.DialogResult = DialogResult.OK;
                    accept.Margin = new Padding(6, 2, 0, 2);
                    buttonsPanel.Controls.Add(accept);
                    form.AcceptButton = accept;
                    form.CancelButton = cancel;
                }
                else
                {
                    accept = Ui.Button(okText, true, 100);
                    accept.Name = "btnUiOk"; accept.DialogResult = DialogResult.OK;
                    accept.Margin = new Padding(6, 2, 0, 2);
                    buttonsPanel.Controls.Add(accept);
                    form.AcceptButton = accept;
                    form.CancelButton = accept;
                }
                Ui.SetIcon(form);
                Ui.ApplyTheme(form);
                form.Shown += delegate { accept.Focus(); };
                return owner == null ? form.ShowDialog() : form.ShowDialog(owner);
            }
        }
    }
}
