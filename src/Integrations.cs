// Integracoes com aplicativos de conversa. Padrao de adapters para sincronizar
// a lista de modelos do ZENTRA no arquivo de configuracao de cada cliente.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public class IntegrationPlan
    {
        public string FilePath;
        public string PreviewText;      // diff legivel (linhas + e -)
        public string NewContent;       // conteudo final
        public string BackupPath;      // pasta de backup criada pelo Apply
        public bool HasErrors;
        public string ErrorMessage;
        public List<string> Warnings;
    }

    public interface IIntegrationAdapter
    {
        string Id { get; }
        string DisplayName { get; }
        bool IsDetected();
        IntegrationPlan BuildPlan(ConfigStore cfg, string configPath);
        void Apply(IntegrationPlan plan, string backupRoot);
        void Revert(string backupRoot);
    }

    // Adapter para o OpenCode (arquivo opencode.json).
    public class OpenCodeAdapter : IIntegrationAdapter
    {
        public string Id { get { return "opencode"; } }
        public string DisplayName { get { return "OpenCode"; } }

        public bool IsDetected()
        {
            string path = DefaultConfigPath();
            if (File.Exists(path)) return true;
            string dir = Path.GetDirectoryName(path);
            return !string.IsNullOrEmpty(dir) && Directory.Exists(dir);
        }

        public static string DefaultConfigPath()
        {
            string custom = Environment.GetEnvironmentVariable("ZENTRA_OPENCODE_CONFIG", EnvironmentVariableTarget.Process);
            if (!string.IsNullOrEmpty(custom)) return custom;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "opencode", "opencode.json");
        }

        public static string DefaultBackupRoot()
        {
            string custom = Environment.GetEnvironmentVariable("ZENTRA_BACKUP_ROOT", EnvironmentVariableTarget.Process);
            if (!string.IsNullOrEmpty(custom)) return custom;
            try
            {
                DirectoryInfo dir = new DirectoryInfo(AppPaths.BaseDir);
                for (int i = 0; i < 5 && dir != null; i++)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, "00_SECRETARIA")))
                        return Path.Combine(dir.FullName, "00_SECRETARIA", "Backups");
                    dir = dir.Parent;
                }
            }
            catch { }
            return Path.Combine(AppPaths.Root, "backups");
        }

        private static string Cap(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return char.ToUpperInvariant(value[0]) + value.Substring(1);
        }

        public IntegrationPlan BuildPlan(ConfigStore cfg, string configPath)
        {
            return BuildPlan(cfg, configPath, false);
        }

        public IntegrationPlan BuildPlan(ConfigStore cfg, string configPath, bool force)
        {
            IntegrationPlan plan = new IntegrationPlan();
            plan.FilePath = configPath;
            plan.Warnings = new List<string>();
            try
            {
                if (cfg == null || cfg.Cadeia == null || cfg.Cadeia.Count == 0)
                    throw new InvalidDataException("no providers configured");
                if (string.IsNullOrEmpty(configPath)) throw new ArgumentException("opencode path is empty");

                Dictionary<string, object> root = new Dictionary<string, object>();
                if (File.Exists(configPath))
                {
                    string raw = File.ReadAllText(configPath, Encoding.UTF8);
                    Dictionary<string, object> parsed;
                    try { parsed = new JavaScriptSerializer().DeserializeObject(raw) as Dictionary<string, object>; }
                    catch (Exception ex) { throw new InvalidDataException("invalid JSON: " + ex.Message); }
                    if (parsed == null) throw new InvalidDataException("invalid JSON: root must be an object");
                    root = parsed;
                }

                Dictionary<string, object> providerMap = root.ContainsKey("provider") ? root["provider"] as Dictionary<string, object> : null;
                if (providerMap == null) { providerMap = new Dictionary<string, object>(); root["provider"] = providerMap; }
                Dictionary<string, object> zentra = providerMap.ContainsKey("zentra") ? providerMap["zentra"] as Dictionary<string, object> : null;
                if (zentra == null) { zentra = new Dictionary<string, object>(); providerMap["zentra"] = zentra; }
                if (!zentra.ContainsKey("npm")) zentra["npm"] = "@ai-sdk/openai-compatible";
                if (!zentra.ContainsKey("name")) zentra["name"] = "ZENTRA Manager";
                Dictionary<string, object> options = zentra.ContainsKey("options") ? zentra["options"] as Dictionary<string, object> : null;
                if (options == null) { options = new Dictionary<string, object>(); zentra["options"] = options; }
                string expectedBaseUrl = "http://127.0.0.1:" + cfg.Porta + "/v1";
                if (force)
                {
                    options["baseURL"] = expectedBaseUrl;
                    string routerToken = AppPaths.ReadRouterToken();
                    options["apiKey"] = routerToken.Length > 0 ? routerToken : "local";
                }
                else
                {
                    if (!options.ContainsKey("baseURL")) options["baseURL"] = expectedBaseUrl;
                    if (!options.ContainsKey("apiKey")) options["apiKey"] = "local";
                }

                Dictionary<string, object> models = new Dictionary<string, object>();
                Dictionary<string, object> auto = new Dictionary<string, object>();
                auto["name"] = "Auto (roteador ZENTRA)";
                models["auto"] = auto;
                foreach (Provider p in cfg.Cadeia)
                {
                    if (p == null || string.IsNullOrWhiteSpace(p.Id)) continue;
                    Dictionary<string, object> entry = new Dictionary<string, object>();
                    entry["name"] = Cap(p.Id) + " (via ZENTRA)";
                    models[p.Id] = entry;
                }
                zentra["models"] = models;

                plan.NewContent = new JavaScriptSerializer().Serialize(root) + "\r\n";
                plan.HasErrors = false;
            }
            catch (Exception ex)
            {
                plan.HasErrors = true;
                plan.ErrorMessage = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message);
            }
            return plan;
        }

        public void Apply(IntegrationPlan plan, string backupRoot)
        {
            if (plan == null || plan.HasErrors) return;
            string configPath = plan.FilePath;
            try
            {
                if (File.Exists(configPath))
                {
                    string backupDir = Path.Combine(string.IsNullOrEmpty(backupRoot) ? AppPaths.Root : backupRoot,
                        "opencode_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                    Directory.CreateDirectory(backupDir);
                    File.Copy(configPath, Path.Combine(backupDir, "opencode.json"), true);
                    File.WriteAllText(Path.Combine(backupDir, "target.txt"), configPath, new UTF8Encoding(false));
                    plan.BackupPath = backupDir;
                }
                AppSettings.AtomicWrite(configPath, plan.NewContent);
            }
            catch (Exception ex)
            {
                plan.HasErrors = true;
                plan.ErrorMessage = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message);
            }
        }

        public void Revert(string backupRoot)
        {
            try
            {
                if (string.IsNullOrEmpty(backupRoot) || !Directory.Exists(backupRoot)) return;
                // Find the most recent backup directory
                string latest = null;
                DateTime latestTime = DateTime.MinValue;
                foreach (string dir in Directory.GetDirectories(backupRoot))
                {
                    string name = Path.GetFileName(dir);
                    if (!name.StartsWith("opencode_", StringComparison.OrdinalIgnoreCase)) continue;
                    DirectoryInfo di = new DirectoryInfo(dir);
                    if (di.CreationTimeUtc > latestTime)
                    {
                        latestTime = di.CreationTimeUtc;
                        latest = dir;
                    }
                }
                if (latest == null) return;
                string backupFile = Path.Combine(latest, "opencode.json");
                if (!File.Exists(backupFile)) return;
                string targetFile = Path.Combine(latest, "target.txt");
                if (!File.Exists(targetFile)) return;
                string configPath = File.ReadAllText(targetFile, Encoding.UTF8).Trim();
                if (string.IsNullOrEmpty(configPath)) return;
                string content = File.ReadAllText(backupFile, Encoding.UTF8);
                AppSettings.AtomicWrite(configPath, content);
            }
            catch { }
        }
    }
}
