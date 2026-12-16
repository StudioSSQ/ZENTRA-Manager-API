// ZENTRA Manager API - nucleo de configuracao, caminhos, termos e diagnostico.
// C# 5 / .NET Framework 4. Nenhum segredo e persistido neste arquivo.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("ZENTRA Manager API")]
[assembly: AssemblyDescription("Gerenciador de provedores de IA para aplicativos de conversa")]
[assembly: AssemblyProduct("ZENTRA Manager API")]
[assembly: AssemblyCompany("Studio SSQ")]
[assembly: AssemblyCopyright("Copyright (C) 2026 Studio SSQ - GPLv3")]
[assembly: AssemblyVersion("1.0.0.2")]
[assembly: AssemblyFileVersion("1.0.0.2")]

namespace ZentraManager
{
    public static class AppInfo
    {
        public const string Nome = "ZENTRA Manager API";
        public const string Versao = "1.0.0.2";
        public const string TermosVersao = "2026-12-13";
        public const string Autor = "Studio SSQ";
        public const string Identificador = "ZENTRA API";
    }

    public enum Idioma { Portugues = 0, Ingles = 1 }

    public static class AppPaths
    {
        public static string BaseDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar); }
        }

        public static string Root
        {
            get
            {
                string teste = Environment.GetEnvironmentVariable("ZENTRA_HOME", EnvironmentVariableTarget.Process);
                if (!string.IsNullOrEmpty(teste)) return Path.GetFullPath(teste);
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZENTRA Manager API");
            }
        }

        public static string SettingsFile { get { return Path.Combine(Root, "settings.json"); } }
        public static string DefaultDataFolder { get { return Path.Combine(Root, "data"); } }

        public static string DataFolder
        {
            get
            {
                string p = AppSettings.Current == null ? "" : AppSettings.Current.DataFolder;
                if (string.IsNullOrWhiteSpace(p)) p = DefaultDataFolder;
                p = Environment.ExpandEnvironmentVariables(p);
                return Path.GetFullPath(p);
            }
        }

        public static string ProvidersFile { get { return Path.Combine(DataFolder, "providers.json"); } }
        public static string LogsFolder { get { return Path.Combine(DataFolder, "logs"); } }
        public static string StateFolder { get { return Path.Combine(DataFolder, "state"); } }
        public static string RouterTokenFile { get { return Path.Combine(StateFolder, "router-token.txt"); } }
        public static string UpdateConfigFile { get { return Path.Combine(BaseDir, "update.json"); } }
        public static string RouterExe { get { return Path.Combine(BaseDir, "router", "zentra-router.exe"); } }
        public static string LogoFile { get { return Path.Combine(BaseDir, "assets", "logo.png"); } }
        public static string IconFile { get { return Path.Combine(BaseDir, "assets", "zentra.ico"); } }

        public static void EnsureDataFolders()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(DataFolder);
            Directory.CreateDirectory(LogsFolder);
            Directory.CreateDirectory(StateFolder);
        }

        // Le o token local do roteador sem cache e sem gravar em log.
        // Mesma regra do router-common.ps1: remove espacos e exige 32 caracteres ou mais.
        // Retorna string vazia quando o arquivo nao existe ou o conteudo e invalido.
        public static string ReadRouterToken()
        {
            try
            {
                string path = RouterTokenFile;
                if (!File.Exists(path)) return "";
                string token = File.ReadAllText(path, Encoding.UTF8);
                token = Regex.Replace(token, @"\s", "");
                if (token.Length < 32) return "";
                return token;
            }
            catch
            {
                return "";
            }
        }
    }

    public sealed class AppSettings
    {
        public static AppSettings Current = new AppSettings();

        public Idioma Language = Idioma.Portugues;
        public bool LogsEnabled = false; // padrao de fabrica obrigatorio: desligado
        public bool AutoUpdate = true;
        public string TermsAcceptedVersion = "";
        public string DataFolder = "";
        public bool DesktopShortcut = false;
        public bool TaskbarShortcut = false;
        public bool CloseRouterOnExit = false; // padrao: roteador tem vida propria e sobrevive ao fechamento do app
        public bool KeepInTray = false;         // opt-in: X minimiza para a bandeja em vez de fechar
        public bool StartWithWindows = false;   // opt-in: cria atalho de inicializacao na pasta Startup

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                {
                    string txt = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
                    Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(txt) as Dictionary<string, object>;
                    if (d != null)
                    {
                        if (d.ContainsKey("language"))
                            s.Language = string.Equals(Convert.ToString(d["language"]), "en", StringComparison.OrdinalIgnoreCase) ? Idioma.Ingles : Idioma.Portugues;
                        if (d.ContainsKey("logs_enabled"))
                            s.LogsEnabled = Convert.ToString(d["logs_enabled"]).Equals("true", StringComparison.OrdinalIgnoreCase);
                        if (d.ContainsKey("auto_update"))
                            s.AutoUpdate = !Convert.ToString(d["auto_update"]).Equals("false", StringComparison.OrdinalIgnoreCase);
                        if (d.ContainsKey("terms_version")) s.TermsAcceptedVersion = Convert.ToString(d["terms_version"]);
                        if (d.ContainsKey("data_folder")) s.DataFolder = Convert.ToString(d["data_folder"]);
                        if (d.ContainsKey("desktop_shortcut")) s.DesktopShortcut = Bool(d["desktop_shortcut"]);
                        if (d.ContainsKey("taskbar_shortcut")) s.TaskbarShortcut = Bool(d["taskbar_shortcut"]);
                        if (d.ContainsKey("close_router_on_exit")) s.CloseRouterOnExit = Bool(d["close_router_on_exit"]);
                        if (d.ContainsKey("keep_in_tray")) s.KeepInTray = Bool(d["keep_in_tray"]);
                        if (d.ContainsKey("start_with_windows")) s.StartWithWindows = Bool(d["start_with_windows"]);
                    }
                }
            }
            catch (Exception ex)
            {
                // Em caso de configuracao corrompida, volta aos padroes seguros e registra apenas na memoria.
                s = new AppSettings();
                Current = s;
                Diagnostics.Record("settings", "load_failed", ex.GetType().Name + ": " + ex.Message);
                return s;
            }
            Current = s;
            return s;
        }

        private static bool Bool(object o)
        {
            return o != null && Convert.ToString(o).Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public void Save()
        {
            Current = this;
            Directory.CreateDirectory(AppPaths.Root);
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["language"] = Language == Idioma.Ingles ? "en" : "pt-BR";
            d["logs_enabled"] = LogsEnabled;
            d["auto_update"] = AutoUpdate;
            d["terms_version"] = TermsAcceptedVersion ?? "";
            d["data_folder"] = string.IsNullOrWhiteSpace(DataFolder) ? AppPaths.DefaultDataFolder : DataFolder;
            d["desktop_shortcut"] = DesktopShortcut;
            d["taskbar_shortcut"] = TaskbarShortcut;
            d["close_router_on_exit"] = CloseRouterOnExit;
            d["keep_in_tray"] = KeepInTray;
            d["start_with_windows"] = StartWithWindows;
            string json = new JavaScriptSerializer().Serialize(d);
            AtomicWrite(AppPaths.SettingsFile, json);
        }

        public static void AtomicWrite(string path, string contents)
        {
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, contents, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                string bak = path + ".previous";
                try { File.Replace(tmp, path, bak); }
                catch { File.Copy(tmp, path, true); File.Delete(tmp); }
            }
            else File.Move(tmp, path);
        }
    }

    public static class Legal
    {
        public static string Terms(Idioma language)
        {
            string file = Path.Combine(AppPaths.BaseDir, "terms");
            file = Path.Combine(file, language == Idioma.Ingles ? "terms.en.txt" : "terms.pt.txt");
            if (!File.Exists(file)) return "";
            try { return File.ReadAllText(file, Encoding.UTF8); }
            catch { return ""; }
        }
    }

    // Regra XYZ de diagnostico:
    // X = o que aconteceu e em qual regiao; Y = por que falhou (nome/codigo/causa);
    // Z = zero dado sensivel. O texto passa por Sanitize antes de memoria, tela ou arquivo.
    public static class Diagnostics
    {
        private static readonly object Gate = new object();
        private static readonly List<string> RecentItems = new List<string>();
        private static readonly HashSet<string> Secrets = new HashSet<string>(StringComparer.Ordinal);

        public static bool Enabled { get { return AppSettings.Current != null && AppSettings.Current.LogsEnabled; } }

        public static string CurrentLogFile
        {
            get { return Path.Combine(AppPaths.LogsFolder, "manager-" + DateTime.Now.ToString("yyyyMMdd") + ".log"); }
        }

        public static string Recent
        {
            get { lock (Gate) return string.Join(Environment.NewLine, RecentItems.ToArray()); }
        }

        public static void ClearRecent() { lock (Gate) RecentItems.Clear(); }

        public static void RememberSecret(string value)
        {
            if (!string.IsNullOrEmpty(value) && value.Trim().Length >= 4)
            {
                lock (Gate) Secrets.Add(value.Trim());
            }
        }

        public static string Sanitize(string text)
        {
            if (text == null) return "";
            string s = text.Replace("\0", " ").Replace("\r", " ").Replace("\n", " ").Trim();
            lock (Gate)
            {
                foreach (string secret in Secrets)
                {
                    if (!string.IsNullOrEmpty(secret)) s = s.Replace(secret, "[REDACTED]");
                }
            }

            // Segredos do ambiente, inclusive IDs de conta usados dentro de URLs.
            try
            {
                foreach (EnvironmentVariableTarget target in new[] { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User })
                {
                    foreach (DictionaryEntry item in Environment.GetEnvironmentVariables(target))
                    {
                        string name = Convert.ToString(item.Key);
                        string value = Convert.ToString(item.Value);
                        if (string.IsNullOrEmpty(value) || value.Length < 6) continue;
                        if (Regex.IsMatch(name, "(?i)(KEY|TOKEN|SECRET|PASSWORD|ACCOUNT_ID)")) s = s.Replace(value, "[REDACTED]");
                    }
                }
            }
            catch { }

            s = Regex.Replace(s, @"(?i)\bBearer\s+[^\s,;""]+", "Bearer [REDACTED]");
            s = Regex.Replace(s, @"(?i)(api[_-]?key|access[_-]?token|refresh[_-]?token|token|secret|password|authorization)\s*([:=])\s*(\\?""[^""]*\\?""|[^\s,;}]+)", "$1$2[REDACTED]");
            s = Regex.Replace(s, @"(?i)([?&](?:key|api_key|token|access_token|secret)=)[^&\s]+", "$1[REDACTED]");
            s = Regex.Replace(s, @"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b", "[REDACTED-JWT]");
            s = Regex.Replace(s, @"\b(?:sk|rk|pk)-[A-Za-z0-9_-]{8,}\b", "[REDACTED-KEY]");
            s = Regex.Replace(s, @"(?<=accounts/)[0-9a-fA-F]{16,}(?=/)" , "[REDACTED-ACCOUNT]");
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(home)) s = Regex.Replace(s, Regex.Escape(home), "<user>", RegexOptions.IgnoreCase);
            }
            catch { }
            if (s.Length > 900) s = s.Substring(0, 900) + "…";
            return s;
        }

        public static void Record(string area, string action, string detail)
        {
            string safeArea = Sanitize(area);
            string safeAction = Sanitize(action);
            string safeDetail = Sanitize(detail);
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + safeArea + "] " + safeAction +
                (string.IsNullOrEmpty(safeDetail) ? "" : " | " + safeDetail);
            lock (Gate)
            {
                RecentItems.Add(line);
                while (RecentItems.Count > 500) RecentItems.RemoveAt(0);
            }
            if (!Enabled) return;
            lock (Gate)
            {
                try
                {
                    AppPaths.EnsureDataFolders();
                    string file = CurrentLogFile;
                    if (File.Exists(file) && new FileInfo(file).Length > 1024 * 1024)
                    {
                        try { File.Copy(file, file + ".old", true); File.Delete(file); } catch { }
                    }
                    File.AppendAllText(file, line + Environment.NewLine, new UTF8Encoding(false));
                }
                catch { } // log nunca derruba o aplicativo
            }
        }

        public static void ProviderResult(string providerId, string model, bool ok, int code, long ms, string detail)
        {
            Record("provider", ok ? "test_ok" : "test_error",
                "name=" + providerId + "; model=" + model + "; http=" + (code == 0 ? "network" : code.ToString()) +
                "; ms=" + ms + (ok ? "" : "; cause=" + detail));
        }

        public static void ConnectionResult(string client, bool ok, string detail)
        {
            Record("connection", ok ? "connect_ok" : "connect_error", "name=" + client + "; cause=" + detail);
        }

        public static string BuildReport(ConfigStore cfg)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(AppInfo.Nome + " - diagnostic report / relatorio de diagnostico");
            sb.AppendLine("Version: " + AppInfo.Versao);
            sb.AppendLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("OS: " + Sanitize(Environment.OSVersion.VersionString));
            sb.AppendLine("Language: " + (AppSettings.Current.Language == Idioma.Ingles ? "en" : "pt-BR"));
            sb.AppendLine("Disk logs: " + (Enabled ? "enabled" : "disabled"));
            sb.AppendLine();
            sb.AppendLine("Providers (no URLs containing account IDs and no credentials):");
            if (cfg != null)
            {
                foreach (Provider p in cfg.Cadeia)
                {
                    sb.AppendLine("- " + Sanitize(p.Id) + " | model=" + Sanitize(p.Model) + " | host=" + SafeHost(p.BaseUrl) +
                        " | credential=" + (string.IsNullOrEmpty(ApiProbe.LerChave(p.KeySource)) ? "missing" : "configured"));
                }
            }
            sb.AppendLine();
            sb.AppendLine("Events (sanitized):");
            sb.AppendLine(Recent);
            return sb.ToString();
        }

        public static string SafeHost(string url)
        {
            try
            {
                string resolved = ApiProbe.ResolverUrl(url);
                Uri u;
                return Uri.TryCreate(resolved, UriKind.Absolute, out u) ? u.Host : "invalid-url";
            }
            catch { return "invalid-url"; }
        }
    }

    public static class Ui
    {
        public static readonly Color Ink = Color.FromArgb(28, 32, 38);
        public static readonly Color Muted = Color.FromArgb(100, 108, 120);
        public static readonly Color Blue = Color.FromArgb(37, 99, 235);
        public static readonly Color Border = Color.FromArgb(205, 210, 220);
        public static readonly Color Background = Color.FromArgb(246, 247, 249);

        public static Button Button(string text, bool primary, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Width = width;
            b.Height = 31;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = primary ? Blue : Color.White;
            b.ForeColor = primary ? Color.White : Ink;
            b.FlatAppearance.BorderColor = primary ? Blue : Border;
            b.Margin = new Padding(6, 4, 0, 4);
            return b;
        }

        public static TextBox TextBox(bool password)
        {
            TextBox t = new TextBox();
            t.BorderStyle = BorderStyle.FixedSingle;
            t.UseSystemPasswordChar = password;
            return t;
        }

        public static ToolTip Tips()
        {
            ToolTip tip = new ToolTip();
            tip.AutoPopDelay = 20000;
            tip.InitialDelay = 350;
            tip.ReshowDelay = 100;
            tip.ShowAlways = true;
            return tip;
        }

        public static void SetIcon(Form form)
        {
            try { if (File.Exists(AppPaths.IconFile)) form.Icon = new Icon(AppPaths.IconFile); } catch { }
        }

        public static PictureBox Logo(int size)
        {
            PictureBox p = new PictureBox();
            p.Size = new Size(size, size);
            p.SizeMode = PictureBoxSizeMode.Zoom;
            p.BackColor = Color.Transparent;
            try { if (File.Exists(AppPaths.LogoFile)) p.Image = Image.FromFile(AppPaths.LogoFile); } catch { }
            return p;
        }
    }
}
