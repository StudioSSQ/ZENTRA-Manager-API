// ZENTRA Manager API - nucleo de configuracao, caminhos, termos e diagnostico.
// C# 5 / .NET Framework 4. Nenhum segredo e persistido neste arquivo.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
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
[assembly: AssemblyVersion("1.0.0.7")]
[assembly: AssemblyFileVersion("1.0.0.7")]

namespace ZentraManager
{
    public static class AppInfo
    {
        public const string Nome = "ZENTRA Manager API";
        public const string Versao = "1.0.0.8";
        public const string TermosVersao = "2026-12-15";
        public const string Autor = "Studio SSQ";
        public const string Identificador = "ZENTRA API";
    }

    public enum Idioma { Portugues = 0, Ingles = 1 }
    public enum TemaApp { Escuro = 0, Claro = 1, Personalizado = 2 }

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
        // Escopo permitido para a atualizacao modificar o ZENTRA do usuario.
        // Programa/roteador e' sempre substituido; os demais sao opt-in e a tela
        // de Atualizacoes mostra o aviso e o que nunca e' alterado.
        public bool UpdateResetPreferences = false;
        public bool UpdateResetProviders = false;
        // Padrao: a atualizacao preserva tudo. O resync do OpenCode so acontece
        // quando o usuario liga o modo avancado e marca esse item.
        public bool UpdateResyncOpenCode = false;
        public string TermsAcceptedVersion = "";
        public string DataFolder = "";
        public bool DesktopShortcut = false;
        public bool TaskbarShortcut = false;
        public bool CloseRouterOnExit = false; // padrao: roteador tem vida propria e sobrevive ao fechamento do app
        public bool KeepInTray = false;         // opt-in: X minimiza para a bandeja em vez de fechar
        public bool StartWithWindows = false;   // opt-in: cria atalho de inicializacao na pasta Startup
        public TemaApp Theme = TemaApp.Escuro;  // padrao de fabrica: escuro, inclusive sem a chave no JSON
        public string ThemeCustomBackground = "#1E1E1E";
        public string ThemeCustomText = "#E6E6E6";
        public string ThemeCustomAccent = "#2563EB";
        public bool ShowTooltips = true; // dicas ao passar o mouse, ativado de fabrica

        // Experimentos (off por padrao; so aparecem na aba Experimento nas Configuracoes)
        public bool ExperimentalMode = false; // liga/desliga todos os experimentos
        public ChainProfileType ChainProfile = ChainProfileType.Quality; // perfil da cadeia
        public bool CompactMode = false; // grade compacta na tela principal

        public enum ChainProfileType { Fast = 0, Quality = 1, Economy = 2 }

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
                        if (d.ContainsKey("update_reset_preferences")) s.UpdateResetPreferences = Bool(d["update_reset_preferences"]);
                        if (d.ContainsKey("update_reset_providers")) s.UpdateResetProviders = Bool(d["update_reset_providers"]);
                        if (d.ContainsKey("update_resync_opencode")) s.UpdateResyncOpenCode = Bool(d["update_resync_opencode"]);
                        if (d.ContainsKey("terms_version")) s.TermsAcceptedVersion = Convert.ToString(d["terms_version"]);
                        if (d.ContainsKey("data_folder")) s.DataFolder = Convert.ToString(d["data_folder"]);
                        if (d.ContainsKey("desktop_shortcut")) s.DesktopShortcut = Bool(d["desktop_shortcut"]);
                        if (d.ContainsKey("taskbar_shortcut")) s.TaskbarShortcut = Bool(d["taskbar_shortcut"]);
                        if (d.ContainsKey("close_router_on_exit")) s.CloseRouterOnExit = Bool(d["close_router_on_exit"]);
                        if (d.ContainsKey("keep_in_tray")) s.KeepInTray = Bool(d["keep_in_tray"]);
                        if (d.ContainsKey("start_with_windows")) s.StartWithWindows = Bool(d["start_with_windows"]);
                        if (d.ContainsKey("theme"))
                        {
                            string theme = Convert.ToString(d["theme"]);
                            if (string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase)) s.Theme = TemaApp.Claro;
                            else if (string.Equals(theme, "custom", StringComparison.OrdinalIgnoreCase)) s.Theme = TemaApp.Personalizado;
                            else s.Theme = TemaApp.Escuro;
                        }
                        if (d.ContainsKey("theme_custom_background") && !string.IsNullOrWhiteSpace(Convert.ToString(d["theme_custom_background"]))) s.ThemeCustomBackground = Convert.ToString(d["theme_custom_background"]);
                        if (d.ContainsKey("theme_custom_text") && !string.IsNullOrWhiteSpace(Convert.ToString(d["theme_custom_text"]))) s.ThemeCustomText = Convert.ToString(d["theme_custom_text"]);
                        if (d.ContainsKey("theme_custom_accent") && !string.IsNullOrWhiteSpace(Convert.ToString(d["theme_custom_accent"]))) s.ThemeCustomAccent = Convert.ToString(d["theme_custom_accent"]);
                        if (d.ContainsKey("show_tooltips")) s.ShowTooltips = Bool(d["show_tooltips"]);
                        if (d.ContainsKey("experimental_mode")) s.ExperimentalMode = Bool(d["experimental_mode"]);
                        if (d.ContainsKey("chain_profile")) s.ChainProfile = (ChainProfileType)Convert.ToInt32(d["chain_profile"]);
                        if (d.ContainsKey("compact_mode")) s.CompactMode = Bool(d["compact_mode"]);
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
            d["update_reset_preferences"] = UpdateResetPreferences;
            d["update_reset_providers"] = UpdateResetProviders;
            d["update_resync_opencode"] = UpdateResyncOpenCode;
            d["terms_version"] = TermsAcceptedVersion ?? "";
            d["data_folder"] = string.IsNullOrWhiteSpace(DataFolder) ? AppPaths.DefaultDataFolder : DataFolder;
            d["desktop_shortcut"] = DesktopShortcut;
            d["taskbar_shortcut"] = TaskbarShortcut;
            d["close_router_on_exit"] = CloseRouterOnExit;
            d["keep_in_tray"] = KeepInTray;
            d["start_with_windows"] = StartWithWindows;
            d["theme"] = Theme == TemaApp.Claro ? "light" : Theme == TemaApp.Personalizado ? "custom" : "dark";
            d["theme_custom_background"] = string.IsNullOrWhiteSpace(ThemeCustomBackground) ? "#1E1E1E" : ThemeCustomBackground;
            d["theme_custom_text"] = string.IsNullOrWhiteSpace(ThemeCustomText) ? "#E6E6E6" : ThemeCustomText;
            d["theme_custom_accent"] = string.IsNullOrWhiteSpace(ThemeCustomAccent) ? "#2563EB" : ThemeCustomAccent;
            d["show_tooltips"] = ShowTooltips;
            d["experimental_mode"] = ExperimentalMode;
            d["chain_profile"] = (int)ChainProfile;
            d["compact_mode"] = CompactMode;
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

    // Paleta da interface: escura (padrao), clara e personalizada.
    public static partial class Ui
    {
        private static Color cInk = Color.FromArgb(230, 230, 230);
        private static Color cMuted = Color.FromArgb(166, 173, 187);
        private static Color cBlue = Color.FromArgb(37, 99, 235);
        private static Color cOnAccent = Color.FromArgb(245, 248, 255);
        private static Color cBorder = Color.FromArgb(60, 63, 70);
        private static Color cBackground = Color.FromArgb(30, 30, 30);
        private static Color cPanel = Color.FromArgb(37, 37, 38);
        private static Color cField = Color.FromArgb(45, 45, 48);
        private static Color cLink = Color.FromArgb(138, 180, 248);
        private static Color cSuccess = Color.FromArgb(74, 222, 128);
        private static Color cError = Color.FromArgb(248, 113, 113);
        private static Color cWarning = Color.FromArgb(242, 184, 75);
        private static Color cSelection = Color.FromArgb(38, 79, 120);
        private static Color cAltRow = Color.FromArgb(35, 35, 37);
        private static Color cGridHeader = Color.FromArgb(42, 42, 44);
        private static Color cGridLine = Color.FromArgb(51, 54, 60);
        private static bool darkMode = true;

        public static Color Ink { get { return cInk; } }
        public static Color Muted { get { return cMuted; } }
        public static Color Blue { get { return cBlue; } }
        public static Color OnAccent { get { return cOnAccent; } }
        public static Color Border { get { return cBorder; } }
        public static Color Background { get { return cBackground; } }
        public static Color Panel { get { return cPanel; } }
        public static Color Field { get { return cField; } }
        public static Color Link { get { return cLink; } }
        public static Color Success { get { return cSuccess; } }
        public static Color Error { get { return cError; } }
        public static Color Warning { get { return cWarning; } }
        public static Color Selection { get { return cSelection; } }
        public static Color AltRow { get { return cAltRow; } }
        public static Color GridHeader { get { return cGridHeader; } }
        public static Color GridLine { get { return cGridLine; } }
        public static bool DarkMode { get { return darkMode; } }

        public const string DefaultCustomBackground = "#1E1E1E";
        public const string DefaultCustomText = "#E6E6E6";
        public const string DefaultCustomAccent = "#2563EB";

        public static void ApplySettingsTheme()
        {
            AppSettings s = AppSettings.Current ?? new AppSettings();
            SetTheme(s.Theme, s.ThemeCustomBackground, s.ThemeCustomText, s.ThemeCustomAccent);
        }

        public static void SetTheme(TemaApp theme, string bgHex, string textHex, string accentHex)
        {
            if (theme == TemaApp.Claro) { SetLight(); return; }
            if (theme == TemaApp.Personalizado)
            {
                Color bg, ink, accent;
                if (!TryParseHex(bgHex, out bg)) bg = ParseFallback(DefaultCustomBackground);
                if (!TryParseHex(textHex, out ink)) ink = ParseFallback(DefaultCustomText);
                if (!TryParseHex(accentHex, out accent)) accent = ParseFallback(DefaultCustomAccent);
                darkMode = RelativeLuminance(bg) < 0.30;
                cBackground = bg; cInk = ink; cBlue = accent;
                cPanel = Mix(bg, Color.FromArgb(255, 255, 255), darkMode ? 0.06 : 0.55);
                cField = Mix(bg, Color.FromArgb(255, 255, 255), darkMode ? 0.11 : 0.65);
                cMuted = Mix(ink, bg, 0.36);
                cBorder = Mix(bg, ink, darkMode ? 0.20 : 0.18);
                cOnAccent = TextOnAccent(accent);
                cSuccess = darkMode ? Color.FromArgb(74, 222, 128) : Color.FromArgb(27, 127, 59);
                cError = darkMode ? Color.FromArgb(248, 113, 113) : Color.FromArgb(180, 35, 24);
                cWarning = darkMode ? Color.FromArgb(242, 184, 75) : Color.FromArgb(122, 79, 0);
                cLink = darkMode ? Color.FromArgb(138, 180, 248) : accent;
                cSelection = Mix(accent, bg, darkMode ? 0.55 : 0.80);
                cAltRow = Mix(cPanel, bg, 0.5);
                cGridHeader = Mix(cPanel, ink, 0.04);
                cGridLine = Mix(cPanel, ink, darkMode ? 0.16 : 0.10);
                return;
            }
            SetDark();
        }

        private static void SetDark()
        {
            darkMode = true;
            cBackground = Color.FromArgb(30, 30, 30);
            cPanel = Color.FromArgb(37, 37, 38);
            cField = Color.FromArgb(45, 45, 48);
            cInk = Color.FromArgb(230, 230, 230);
            cMuted = Color.FromArgb(166, 173, 187);
            cBlue = Color.FromArgb(37, 99, 235);
            cOnAccent = Color.FromArgb(245, 248, 255);
            cLink = Color.FromArgb(138, 180, 248);
            cBorder = Color.FromArgb(60, 63, 70);
            cSuccess = Color.FromArgb(74, 222, 128);
            cError = Color.FromArgb(248, 113, 113);
            cWarning = Color.FromArgb(242, 184, 75);
            cSelection = Color.FromArgb(38, 79, 120);
            cAltRow = Color.FromArgb(35, 35, 37);
            cGridHeader = Color.FromArgb(42, 42, 44);
            cGridLine = Color.FromArgb(51, 54, 60);
        }

        private static void SetLight()
        {
            darkMode = false;
            cBackground = Color.FromArgb(246, 247, 249);
            cPanel = Color.FromArgb(252, 252, 253);
            cField = Color.FromArgb(253, 253, 254);
            cInk = Color.FromArgb(28, 32, 38);
            cMuted = Color.FromArgb(91, 100, 114);
            cBlue = Color.FromArgb(37, 99, 235);
            cOnAccent = Color.FromArgb(245, 248, 255);
            cLink = Color.FromArgb(37, 99, 235);
            cBorder = Color.FromArgb(205, 210, 220);
            cSuccess = Color.FromArgb(27, 127, 59);
            cError = Color.FromArgb(180, 35, 24);
            cWarning = Color.FromArgb(122, 79, 0);
            cSelection = Color.FromArgb(226, 236, 254);
            cAltRow = Color.FromArgb(243, 245, 248);
            cGridHeader = Color.FromArgb(248, 249, 251);
            cGridLine = Color.FromArgb(232, 235, 240);
        }

        private static Color ParseFallback(string hex)
        {
            Color c;
            return TryParseHex(hex, out c) ? c : Color.FromArgb(30, 30, 30);
        }

        public static bool TryParseHex(string value, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrEmpty(value)) return false;
            string s = value.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length != 6) return false;
            int r, g, b;
            NumberStyles style = NumberStyles.HexNumber;
            CultureInfo culture = CultureInfo.InvariantCulture;
            if (!int.TryParse(s.Substring(0, 2), style, culture, out r)) return false;
            if (!int.TryParse(s.Substring(2, 2), style, culture, out g)) return false;
            if (!int.TryParse(s.Substring(4, 2), style, culture, out b)) return false;
            color = Color.FromArgb(r, g, b);
            return true;
        }

        public static string ToHex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static Color Mix(Color a, Color b, double ratioB)
        {
            if (ratioB < 0) ratioB = 0;
            if (ratioB > 1) ratioB = 1;
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * ratioB),
                (int)Math.Round(a.G + (b.G - a.G) * ratioB),
                (int)Math.Round(a.B + (b.B - a.B) * ratioB));
        }

        private static double Channel(int value)
        {
            double c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        public static double RelativeLuminance(Color c)
        {
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        public static double ContrastRatio(Color a, Color b)
        {
            double la = RelativeLuminance(a);
            double lb = RelativeLuminance(b);
            double hi = Math.Max(la, lb);
            double lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        public static Color TextOnAccent(Color accent)
        {
            Color light = Color.FromArgb(245, 248, 255);
            Color dark = Color.FromArgb(20, 24, 30);
            return ContrastRatio(light, accent) >= ContrastRatio(dark, accent) ? light : dark;
        }

        public static Button Button(string text, bool primary, int width)
        {
            Button b = new ThemedButton();
            b.Text = text;
            b.Width = width;
            b.Height = 31;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = primary ? Blue : Panel;
            b.ForeColor = primary ? OnAccent : Ink;
            b.FlatAppearance.BorderColor = primary ? Blue : Border;
            b.Margin = new Padding(6, 4, 0, 4);
            return b;
        }

        public static TextBox TextBox(bool password)
        {
            TextBox t = new TextBox();
            t.BorderStyle = BorderStyle.FixedSingle;
            t.UseSystemPasswordChar = password;
            t.BackColor = Field;
            t.ForeColor = Ink;
            return t;
        }

        public static ToolTip Tips()
        {
            ToolTip tip = new ToolTip();
            tip.Active = AppSettings.Current == null || AppSettings.Current.ShowTooltips;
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
