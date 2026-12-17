// Atualizacoes: manifesto com versao + SHA-256, instalacao fora da pasta de dados.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public sealed class UpdateInfo
    {
        public string Version = "";
        public string Url = "";
        public string Sha256 = "";
        public string Notes = "";
    }

    public sealed class UpdateResult
    {
        public bool Configured;
        public bool NewVersion;
        public bool Ok;
        public string Message = "";
        public UpdateInfo Info;
        public string StagingFolder = "";
    }

    public static class UpdateManager
    {
        public static string ManifestUrl()
        {
            try
            {
                if (!File.Exists(AppPaths.UpdateConfigFile)) return "";
                Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(AppPaths.UpdateConfigFile)) as Dictionary<string, object>;
                if (d == null || !d.ContainsKey("manifest_url")) return "";
                return Convert.ToString(d["manifest_url"]).Trim();
            }
            catch { return ""; }
        }

        private static bool AllowedUrl(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            if (u.Scheme == Uri.UriSchemeHttps) return true;
            return u.Scheme == Uri.UriSchemeHttp && (u.Host == "127.0.0.1" || u.Host == "localhost");
        }

        public static int CompareVersions(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(a, out va) || !Version.TryParse(b, out vb)) throw new InvalidDataException("invalid version");
            return va.CompareTo(vb);
        }

        public static UpdateResult Check()
        {
            UpdateResult r = new UpdateResult();
            try
            {
                string manifest = ManifestUrl();
                if (string.IsNullOrEmpty(manifest)) { r.Message = I18n.T("update_not_configured"); return r; }
                r.Configured = true;
                if (!AllowedUrl(manifest)) throw new InvalidDataException("manifest URL must use HTTPS");
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(manifest);
                req.Method = "GET"; req.Proxy = null; req.Timeout = 15000; req.ReadWriteTimeout = 15000;
                req.UserAgent = "ZENTRA-ManagerAPI/" + AppInfo.Versao;
                string json;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream())) json = sr.ReadToEnd();
                Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (d == null) throw new InvalidDataException("invalid manifest");
                UpdateInfo info = new UpdateInfo();
                info.Version = d.ContainsKey("version") ? Convert.ToString(d["version"]) : "";
                info.Url = d.ContainsKey("url") ? Convert.ToString(d["url"]) : "";
                info.Sha256 = d.ContainsKey("sha256") ? Convert.ToString(d["sha256"]).ToLowerInvariant() : "";
                info.Notes = d.ContainsKey("notes") ? Convert.ToString(d["notes"]) : "";
                if (!Regex.IsMatch(info.Version, @"^\d+\.\d+\.\d+\.\d+$")) throw new InvalidDataException("invalid version in manifest");
                if (!AllowedUrl(info.Url)) throw new InvalidDataException("package URL must use HTTPS");
                if (!Regex.IsMatch(info.Sha256, @"^[0-9a-f]{64}$")) throw new InvalidDataException("SHA-256 missing or invalid");
                r.Info = info;
                r.NewVersion = CompareVersions(info.Version, AppInfo.Versao) > 0;
                r.Ok = true;
                r.Message = r.NewVersion ? I18n.T("update_found", info.Version) : I18n.T("update_latest", AppInfo.Versao);
            }
            catch (Exception ex)
            {
                r.Ok = false; r.Message = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message);
                Diagnostics.Record("update", "check_error", r.Message);
            }
            return r;
        }

        public static UpdateResult Download(UpdateInfo info)
        {
            UpdateResult r = new UpdateResult { Ok = false, Configured = true, NewVersion = true, Info = info };
            try
            {
                if (info == null || !AllowedUrl(info.Url) || !Regex.IsMatch(info.Sha256 ?? "", @"^[0-9a-f]{64}$")) throw new InvalidDataException("unsafe package description");
                string folder = Path.Combine(AppPaths.Root, "updates");
                folder = Path.Combine(folder, info.Version);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.CreateDirectory(folder);
                string zip = Path.Combine(folder, "package.zip");
                using (WebClient client = new WebClient())
                {
                    client.Proxy = null;
                    client.Headers.Add("User-Agent", "ZENTRA-ManagerAPI/" + AppInfo.Versao);
                    client.DownloadFile(info.Url, zip);
                }
                string actual = Sha256(zip);
                if (!string.Equals(actual, info.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA-256 does not match");
                string staging = Path.Combine(folder, "files");
                Directory.CreateDirectory(staging);
                ExtractSafe(zip, staging);
                string exe = Path.Combine(staging, "ZentraManagerAPI.exe");
                if (!File.Exists(exe)) throw new InvalidDataException("package does not contain ZentraManagerAPI.exe");
                FileVersionInfo vi = FileVersionInfo.GetVersionInfo(exe);
                if (CompareVersions(vi.FileVersion, info.Version) != 0) throw new InvalidDataException("executable version does not match manifest");
                r.Ok = true; r.StagingFolder = staging; r.Message = I18n.T("update_ready");
                Diagnostics.Record("update", "package_verified", "version=" + info.Version + "; sha256=" + actual);
            }
            catch (Exception ex)
            {
                r.Message = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message);
                Diagnostics.Record("update", "download_error", r.Message);
            }
            return r;
        }

        public static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        public static void ExtractSafe(string zipPath, string destination)
        {
            string root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string target = Path.GetFullPath(Path.Combine(root, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("unsafe ZIP entry");
                    string relative = target.Substring(root.Length);
                    string first = relative.Split(Path.DirectorySeparatorChar)[0];
                    if (string.Equals(first, "data", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(first, "logs", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(first, "state", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(Path.GetFileName(target), "providers.json", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Path.GetFileName(target), "settings.json", StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                }
            }
        }

        // Ponto unico da copia: usado pelo atualizador e pelo autoteste.
        public static void ApplyFiles(string staging, string targetDir)
        {
            string sourceRoot = Path.GetFullPath(staging).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string targetRoot = Path.GetFullPath(targetDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!Directory.Exists(sourceRoot)) throw new DirectoryNotFoundException("staging folder missing");
            foreach (string source in Directory.GetFiles(sourceRoot, "*", SearchOption.AllDirectories))
            {
                string relative = source.Substring(sourceRoot.Length);
                string[] parts = relative.Split(Path.DirectorySeparatorChar);
                if (parts.Length == 0) continue;
                if (string.Equals(parts[0], "data", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(parts[0], "logs", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(parts[0], "state", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(parts[0], "updates", StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileName(source);
                if (string.Equals(name, "providers.json", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "settings.json", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".log", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.GetFullPath(Path.Combine(targetRoot, relative));
                if (!target.StartsWith(targetRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("unsafe target path");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(source, target, true);
            }
        }

        // Texto de confirmacao mostrado antes de instalar: lista o que sera
        // alterado (conforme a tabela de escopo salva em settings.json) e o que
        // sera preservado, para o usuario decidir com o aviso na frente.
        public static string BuildConfirmText(string version)
        {
            AppSettings s = AppSettings.Current ?? new AppSettings();
            StringBuilder changed = new StringBuilder();
            changed.AppendLine("- " + I18n.T("updates_scope_program") + ": " + I18n.T("updates_scope_program_effect"));
            if (s.UpdateResetPreferences) changed.AppendLine("- " + I18n.T("updates_scope_prefs") + ": " + I18n.T("updates_scope_prefs_effect"));
            if (s.UpdateResetProviders) changed.AppendLine("- " + I18n.T("updates_scope_providers") + ": " + I18n.T("updates_scope_providers_effect"));
            if (s.UpdateResyncOpenCode) changed.AppendLine("- " + I18n.T("updates_scope_opencode") + ": " + I18n.T("updates_scope_opencode_effect"));
            StringBuilder kept = new StringBuilder();
            if (!s.UpdateResetPreferences) kept.AppendLine("- " + I18n.T("updates_scope_prefs") + ": " + I18n.T("updates_scope_keep"));
            if (!s.UpdateResetProviders) kept.AppendLine("- " + I18n.T("updates_scope_providers") + ": " + I18n.T("updates_scope_keep"));
            if (!s.UpdateResyncOpenCode) kept.AppendLine("- " + I18n.T("updates_scope_opencode") + ": " + I18n.T("updates_scope_keep"));
            kept.AppendLine("- " + I18n.T("updates_never_list"));
            return I18n.T("updates_confirm_body", version, changed.ToString().TrimEnd(), kept.ToString().TrimEnd());
        }

        // Restaura as preferencias de fabrica preservando pasta de dados e termos
        // aceitos; sempre copia settings.json para .bak-<data> antes.
        public static string ApplyPreferencesReset()
        {
            string backup = "";
            try
            {
                string settingsPath = AppPaths.SettingsFile;
                if (File.Exists(settingsPath))
                {
                    backup = settingsPath + ".bak-" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    File.Copy(settingsPath, backup, true);
                }
            }
            catch (Exception ex) { Diagnostics.Record("update", "prefs_backup_error", ex.GetType().Name); }
            AppSettings current = AppSettings.Current ?? new AppSettings();
            AppSettings reset = new AppSettings();
            reset.TermsAcceptedVersion = current.TermsAcceptedVersion ?? "";
            reset.DataFolder = current.DataFolder ?? "";
            reset.Save();
            Diagnostics.Record("update", "preferences_reset", backup.Length > 0 ? "backup_created" : "no_file");
            return backup;
        }

        // Restaura provedores/cadeias vazios de fabrica; chaves ficam no Windows.
        // Copia providers.json para .bak-<data> antes de escrever.
        public static string ApplyProvidersReset()
        {
            string path = AppPaths.ProvidersFile;
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            string backup = "";
            if (File.Exists(path))
            {
                try
                {
                    backup = path + ".bak-" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    File.Copy(path, backup, true);
                }
                catch (Exception ex)
                {
                    Diagnostics.Record("update", "providers_backup_error", ex.GetType().Name);
                    backup = "";
                }
            }
            ConfigStore factory = ConfigStore.CreateDefault(path);
            factory.Salvar();
            Diagnostics.Record("update", "providers_reset", backup.Length > 0 ? "backup_created" : "no_file");
            return backup;
        }

        // Reaplica a secao do ZENTRA no opencode.json com as capacidades atuais.
        // O adapter preserva o resto do arquivo e cria backup antes de escrever.
        public static bool ResyncOpenCode()
        {
            try
            {
                string config = OpenCodeAdapter.DefaultConfigPath();
                if (!File.Exists(config))
                {
                    Diagnostics.Record("update", "opencode_resync_skipped", "file_missing");
                    return false;
                }
                ConfigStore cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
                if (cfg == null || cfg.Cadeia.Count == 0)
                {
                    Diagnostics.Record("update", "opencode_resync_skipped", "no_providers");
                    return false;
                }
                OpenCodeAdapter adapter = new OpenCodeAdapter();
                IntegrationPlan plan = adapter.BuildPlan(cfg, config);
                if (plan.HasErrors)
                {
                    Diagnostics.Record("update", "opencode_resync_failed", plan.ErrorMessage);
                    return false;
                }
                adapter.Apply(plan, OpenCodeAdapter.DefaultBackupRoot());
                if (plan.HasErrors)
                {
                    Diagnostics.Record("update", "opencode_resync_failed", plan.ErrorMessage);
                    return false;
                }
                Diagnostics.Record("update", "opencode_resynced", "models=" + (cfg.Cadeia.Count + 1));
                return true;
            }
            catch (Exception ex)
            {
                Diagnostics.Record("update", "opencode_resync_error", ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        // Executado pelo novo executavel logo apos substituir os arquivos do
        // programa, usando o escopo salvo pelo usuario na aba Atualizacoes.
        public static void RunPostUpdateActions()
        {
            AppSettings s = AppSettings.Current;
            if (s == null) return;
            if (s.UpdateResetProviders)
            {
                int oldPort = 8765;
                try
                {
                    ConfigStore old = ConfigStore.Carregar(AppPaths.ProvidersFile);
                    if (old != null) oldPort = old.Porta;
                }
                catch { }
                ApplyProvidersReset();
                try { ChatBridge.RouterCommand("stop", oldPort); }
                catch (Exception ex) { Diagnostics.Record("update", "router_stop_error", ex.GetType().Name); }
            }
            if (s.UpdateResetPreferences) ApplyPreferencesReset();
            if (s.UpdateResyncOpenCode) ResyncOpenCode();
        }

        // Atualizacao silenciosa so troca programa/roteador. Se o usuario marcou
        // algum escopo destrutivo (restaurar preferencias ou provedores), o app
        // nao instala sozinho: deixa para a aba Atualizacoes, com confirmacao.
        public static bool HasDestructiveScope()
        {
            AppSettings s = AppSettings.Current;
            return s != null && (s.UpdateResetPreferences || s.UpdateResetProviders);
        }

        public static void StartApplyAndRestart(string staging)
        {
            string updater = Path.Combine(staging, "ZentraManagerAPI.exe");
            string args = "--apply-update \"" + AppPaths.BaseDir + "\" " + Process.GetCurrentProcess().Id + " \"" + staging + "\"";
            ProcessStartInfo psi = new ProcessStartInfo(updater, args);
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(psi);
        }

        public static int ApplyFromCommandLine(string targetDir, int oldPid, string staging)
        {
            try
            {
                if (oldPid > 0)
                {
                    try
                    {
                        Process old = Process.GetProcessById(oldPid);
                        if (!old.WaitForExit(60000)) throw new TimeoutException("previous process did not close");
                    }
                    catch (ArgumentException) { }
                }
                ApplyFiles(staging, targetDir);
                try { RunPostUpdateActions(); }
                catch (Exception ex) { Diagnostics.Record("update", "post_actions_error", ex.GetType().Name + ": " + ex.Message); }
                Diagnostics.Record("update", "installed", "program files replaced; user data handled by update scope");
                string exe = Path.Combine(targetDir, "ZentraManagerAPI.exe");
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.WorkingDirectory = targetDir; psi.UseShellExecute = false;
                Process.Start(psi);
                return 0;
            }
            catch (Exception ex)
            {
                Diagnostics.Record("update", "apply_error", ex.GetType().Name + ": " + ex.Message);
                return 1;
            }
        }
    }
}
