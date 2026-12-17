// Ponto de entrada, modos de verificacao e tratamento global de erros.
using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ZentraManager
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            AppSettings.Load();
            Ui.ApplySettingsTheme();
            if (args.Length >= 4 && args[0] == "--apply-update")
            {
                int pid; int.TryParse(args[2], out pid);
                return UpdateManager.ApplyFromCommandLine(args[1], pid, args[3]);
            }
            if (args.Length > 0 && args[0] == "--selftest") return SelfTests.Run();
            if (args.Length > 0 && args[0] == "--check") return CheckCurrent();
            if (args.Length > 0 && args[0] == "--test-all") return TestAllCurrent();
            if (args.Length >= 2 && args[0] == "--screenshot") return Screenshots.Run(args[1]);

            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                Diagnostics.Record("fatal", "ui_exception", e.Exception.GetType().Name + ": " + e.Exception.Message);
                try { UiMessageBox.Show(I18n.T("fatal_message", Diagnostics.Sanitize(e.Exception.Message)), I18n.T("fatal_title"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
                catch { try { MessageBox.Show(I18n.T("fatal_message", Diagnostics.Sanitize(e.Exception.Message)), I18n.T("fatal_title"), MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { } }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                Diagnostics.Record("fatal", "domain_exception", ex == null ? "unknown" : ex.GetType().Name + ": " + ex.Message);
            };

            try
            {
                AppPaths.EnsureDataFolders();
                if (!File.Exists(AppPaths.ProvidersFile)) ConfigStore.Carregar(AppPaths.ProvidersFile).Salvar();
                if (string.IsNullOrEmpty(Legal.Terms(Idioma.Portugues)) || string.IsNullOrEmpty(Legal.Terms(Idioma.Ingles)))
                {
                    MessageBox.Show(I18n.T("terms_missing"), I18n.T("terms_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 2;
                }
                if (!string.Equals(AppSettings.Current.TermsAcceptedVersion, AppInfo.TermosVersao, StringComparison.Ordinal))
                {
                    using (TermosForm terms = new TermosForm(false))
                    {
                        if (terms.ShowDialog() != DialogResult.OK) return 0;
                        if (terms.CreateDesktop) ShortcutManager.ApplyDesktop(true);
                        if (terms.PinTaskbar) ShortcutManager.ApplyTaskbar(true);
                    }
                }
                Diagnostics.Record("application", "started", "version=" + AppInfo.Versao + "; language=" + AppSettings.Current.Language);
                Application.Run(new MainForm());
                return 0;
            }
            catch (Exception ex)
            {
                Diagnostics.Record("fatal", "startup_exception", ex.GetType().Name + ": " + ex.Message);
                try { UiMessageBox.Show(I18n.T("fatal_message", Diagnostics.Sanitize(ex.Message)), I18n.T("fatal_title"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
                catch { try { MessageBox.Show(I18n.T("fatal_message", Diagnostics.Sanitize(ex.Message)), I18n.T("fatal_title"), MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { } }
                return 1;
            }
        }

        private static int CheckCurrent()
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                Directory.CreateDirectory(AppPaths.Root);
                ConfigStore a = ConfigStore.Carregar(AppPaths.ProvidersFile);
                sb.AppendLine("application=" + AppInfo.Nome + " version=" + AppInfo.Versao);
                sb.AppendLine("providers_exists=" + File.Exists(AppPaths.ProvidersFile));
                sb.AppendLine("port=" + a.Porta + " timeout=" + a.Timeout + "s");
                sb.AppendLine("chain=" + a.Cadeia.Count + " disabled=" + a.Desativados.Count + " cooldown_rules=" + a.CooldownOrdem.Count);
                foreach (Provider p in a.Cadeia)
                    sb.AppendLine(p.Id + " | model=" + p.Model + " | credential=" + (string.IsNullOrEmpty(ApiProbe.LerChave(p.KeySource)) ? "MISSING" : "configured"));
                string temp = Path.Combine(AppPaths.Root, "roundtrip-check.json");
                File.WriteAllText(temp, a.GerarJson(), new UTF8Encoding(false));
                ConfigStore b = ConfigStore.Carregar(temp);
                bool equal = a.Equivalent(b); File.Delete(temp);
                sb.AppendLine(equal ? "OK: exact roundtrip including disabled providers." : "FAIL: roundtrip differs.");
                File.WriteAllText(Path.Combine(AppPaths.Root, "verification.txt"), sb.ToString(), new UTF8Encoding(false));
                return equal ? 0 : 3;
            }
            catch (Exception ex)
            {
                sb.AppendLine("FAIL: " + Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message));
                File.WriteAllText(Path.Combine(AppPaths.Root, "verification.txt"), sb.ToString(), new UTF8Encoding(false));
                return 1;
            }
        }

        private static int TestAllCurrent()
        {
            StringBuilder sb = new StringBuilder(); bool all = true;
            try
            {
                ConfigStore cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
                foreach (Provider p in cfg.Cadeia)
                {
                    ResultadoTeste r = ApiProbe.Rodar(p, cfg.Timeout);
                    Diagnostics.ProviderResult(p.Id, p.Model, r.Ok, r.Codigo, r.Ms, r.Causa);
                    if (!r.Ok) all = false;
                    sb.AppendLine((r.Ok ? "[OK] " : "[FAIL] ") + p.Id + " | " + r.Mensagem);
                }
                File.WriteAllText(Path.Combine(AppPaths.Root, "provider-tests.txt"), sb.ToString(), new UTF8Encoding(false));
                return all ? 0 : 4;
            }
            catch (Exception ex)
            {
                sb.AppendLine("FAIL: " + Diagnostics.Sanitize(ex.Message));
                File.WriteAllText(Path.Combine(AppPaths.Root, "provider-tests.txt"), sb.ToString(), new UTF8Encoding(false));
                return 1;
            }
        }
    }
}
