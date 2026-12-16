// Modo interno --screenshot <pasta>: gera capturas das janelas com o tema atual
// em pasta de dados temporaria (ZENTRA_HOME), sem tocar nos dados reais.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ZentraManager
{
    public static class Screenshots
    {
        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        private struct RECT { public int Left, Top, Right, Bottom; }

        public static int Run(string folder)
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Directory.CreateDirectory(folder);
                AppPaths.EnsureDataFolders();
                PrepareSampleConfig();
                Ui.ApplySettingsTheme();
                Capture(new MainForm(true), "01-main", folder, false);
                Capture(new SettingsForm(Sample()), "02-settings-appearance", folder, true);
                Provider existing = new Provider
                {
                    Id = "groq", BaseUrl = "https://api.groq.com/openai/v1/chat/completions",
                    Model = "openai/gpt-oss-120b", KeySource = "env:GROQ_API_KEY"
                };
                Capture(new ProviderForm(existing), "03-provider", folder, false);
                Capture(new ConnectionForm(Sample()), "04-connection", folder, false);
                Capture(new TermosForm(false), "05-terms", folder, false);
                Capture(new RepairForm(Sample()), "06-repair", folder, false);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine(AppInfo.Nome + " " + AppInfo.Versao + " - capturas das janelas");
                sb.AppendLine("Pares principais (minimo 4,5:1):");
                Ui.SetTheme(TemaApp.Escuro, "", "", "");
                AppendContrast(sb, "escuro");
                Ui.SetTheme(TemaApp.Claro, "", "", "");
                AppendContrast(sb, "claro");
                Ui.ApplySettingsTheme();
                sb.AppendLine("Arquivos: 01-main.png, 02-settings-appearance.png, 03-provider.png, 04-connection.png, 05-terms.png, 06-repair.png");
                File.WriteAllText(Path.Combine(folder, "theme-report.txt"), sb.ToString(), new UTF8Encoding(false));
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(Path.Combine(folder, "screenshot-error.txt"),
                        Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message), new UTF8Encoding(false));
                }
                catch { }
                return 1;
            }
        }

        private static ConfigStore Sample()
        {
            ConfigStore cfg = new ConfigStore();
            cfg.Porta = 1;
            cfg.Cadeia.Add(new Provider { Id = "groq", BaseUrl = "https://api.groq.com/openai/v1/chat/completions", Model = "openai/gpt-oss-120b", KeySource = "env:GROQ_API_KEY" });
            cfg.Cadeia.Add(new Provider { Id = "gemini", BaseUrl = "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions", Model = "gemini-3.8-flash", KeySource = "env:GEMINI_API_KEY" });
            cfg.Cadeia.Add(new Provider { Id = "local", BaseUrl = "http://127.0.0.1:11434/v1/chat/completions", Model = "qwen3:4b", KeySource = "" });
            return cfg;
        }

        private static void PrepareSampleConfig()
        {
            if (File.Exists(AppPaths.ProvidersFile)) return;
            ConfigStore cfg = Sample();
            cfg.Caminho = AppPaths.ProvidersFile;
            cfg.Salvar();
        }

        private static void Capture(Form form, string name, string folder, bool selectAppearance)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-4000, -4000);
            form.ShowInTaskbar = false;
            form.Show();
            Application.DoEvents();
            if (selectAppearance)
            {
                TabControl tabs = FindTabControl(form);
                if (tabs != null && tabs.TabPages.Count > 1)
                {
                    tabs.SelectedIndex = 1;
                    Application.DoEvents();
                }
            }
            Application.DoEvents();
            RECT rect;
            bool printed = false;
            if (GetWindowRect(form.Handle, out rect))
            {
                int w = Math.Max(1, rect.Right - rect.Left);
                int h = Math.Max(1, rect.Bottom - rect.Top);
                using (Bitmap bmp = new Bitmap(w, h))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        IntPtr hdc = g.GetHdc();
                        printed = PrintWindow(form.Handle, hdc, 2);
                        g.ReleaseHdc(hdc);
                    }
                    bmp.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
                }
            }
            if (!printed)
            {
                using (Bitmap bmp = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                    bmp.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
                }
            }
            form.Close();
            form.Dispose();
            Application.DoEvents();
        }

        private static TabControl FindTabControl(Control root)
        {
            TabControl tab = root as TabControl;
            if (tab != null) return tab;
            foreach (Control child in root.Controls)
            {
                TabControl found = FindTabControl(child);
                if (found != null) return found;
            }
            return null;
        }

        private static void AppendContrast(StringBuilder sb, string label)
        {
            sb.AppendLine("  " + label + ":");
            AppendPair(sb, "texto/fundo", Ui.Ink, Ui.Background);
            AppendPair(sb, "secundario/fundo", Ui.Muted, Ui.Background);
            AppendPair(sb, "texto/painel", Ui.Ink, Ui.Panel);
            AppendPair(sb, "texto/campo", Ui.Ink, Ui.Field);
            AppendPair(sb, "texto/destaque", Ui.OnAccent, Ui.Blue);
            AppendPair(sb, "sucesso/fundo", Ui.Success, Ui.Background);
            AppendPair(sb, "erro/fundo", Ui.Error, Ui.Background);
            AppendPair(sb, "aviso/fundo", Ui.Warning, Ui.Background);
            AppendPair(sb, "texto/selecao", Ui.Ink, Ui.Selection);
        }

        private static void AppendPair(StringBuilder sb, string name, Color a, Color b)
        {
            sb.AppendLine("    " + name + " = " + Ui.ContrastRatio(a, b).ToString("0.00") + ":1");
        }
    }
}
