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
            return Path.Combine(AppPaths.Root, "backups", "integrations");
        }

        private static void ApplyLimit(Dictionary<string, object> entry, string key, Dictionary<string, ModelLimit> limits)
        {
            if (entry == null || limits == null || string.IsNullOrEmpty(key)) return;
            ModelLimit ml;
            if (!limits.TryGetValue(key, out ml) || ml == null) return;
            if (ml.context <= 0 && ml.output <= 0) return;
            Dictionary<string, object> lim = new Dictionary<string, object>();
            if (ml.context > 0) lim["context"] = ml.context;
            if (ml.output > 0) lim["output"] = ml.output;
            entry["limit"] = lim;
        }

        // Capacidades do modelo no formato do opencode.json (schema oficial):
        //   modalities.input  -> tipos aceitos ("text", "image")
        //   attachment        -> aceita anexo/imagem na interface
        //   tool_call         -> aceita chamadas de ferramenta
        // Sem isso o OpenCode assume provedor customizado como somente texto e
        // recusa a imagem antes de qualquer requisicao sair da maquina.
        private static void ApplyCapabilities(Dictionary<string, object> entry, bool images, bool tools)
        {
            if (entry == null) return;
            Dictionary<string, object> mod = new Dictionary<string, object>();
            mod["input"] = images ? new string[] { "text", "image" } : new string[] { "text" };
            mod["output"] = new string[] { "text" };
            entry["modalities"] = mod;
            entry["attachment"] = images;
            if (tools) entry["tool_call"] = true;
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
                }
                else
                {
                    if (!options.ContainsKey("baseURL")) options["baseURL"] = expectedBaseUrl;
                }
                // apiKey sempre reflete o token atual do roteador (ou 'local' como fallback).
                string routerToken = AppPaths.ReadRouterToken();
                options["apiKey"] = routerToken.Length > 0 ? routerToken : "local";

                Dictionary<string, ModelLimit> limits = null;
                try { limits = LimitsStore.Load(); } catch { limits = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase); }
                if (limits == null) limits = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase);

                Dictionary<string, object> models = new Dictionary<string, object>();
                bool anyImages = false;
                bool anyTools = false;
                foreach (Provider p in cfg.Cadeia)
                {
                    if (p == null) continue;
                    if (p.SupportsImages) anyImages = true;
                    if (p.SupportsTools) anyTools = true;
                }
                Dictionary<string, object> auto = new Dictionary<string, object>();
                auto["name"] = "Auto (roteador ZENTRA)";
                ApplyLimit(auto, "auto", limits);
                ApplyCapabilities(auto, anyImages, anyTools);
                models["auto"] = auto;
                foreach (Provider p in cfg.Cadeia)
                {
                    if (p == null || string.IsNullOrWhiteSpace(p.Id)) continue;
                    Dictionary<string, object> entry = new Dictionary<string, object>();
                    entry["name"] = Cap(p.Id) + " (via ZENTRA)";
                    ApplyLimit(entry, p.Id, limits);
                    ApplyCapabilities(entry, p.SupportsImages, p.SupportsTools);
                    if (!entry.ContainsKey("limit") && !string.IsNullOrWhiteSpace(p.Model) && limits.ContainsKey(p.Model))
                    {
                        ModelLimit ml = limits[p.Model];
                        if (ml != null && (ml.context > 0 || ml.output > 0))
                        {
                            Dictionary<string, object> lim = new Dictionary<string, object>();
                            if (ml.context > 0) lim["context"] = ml.context;
                            if (ml.output > 0) lim["output"] = ml.output;
                            entry["limit"] = lim;
                        }
                    }
                    models[p.Id] = entry;
                }
                zentra["models"] = models;

                plan.NewContent = new JavaScriptSerializer().Serialize(root) + "\r\n";
                plan.PreviewText = plan.NewContent;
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
                    string baseRoot = string.IsNullOrEmpty(backupRoot) ? Path.Combine(AppPaths.Root, "backups", "integrations") : backupRoot;
                    string backupDir = Path.Combine(baseRoot, "opencode", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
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
                string searchRoot = Path.Combine(string.IsNullOrEmpty(backupRoot) ? Path.Combine(AppPaths.Root, "backups", "integrations") : backupRoot, "opencode");
                if (!Directory.Exists(searchRoot)) return;
                // Find the most recent backup directory
                string latest = null;
                DateTime latestTime = DateTime.MinValue;
                foreach (string dir in Directory.GetDirectories(searchRoot))
                {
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

    // Adapter para o Goose (arquivo custom_router.json do cliente).
    public class GooseAdapter : IIntegrationAdapter
    {
        public string Id { get { return "goose"; } }
        public string DisplayName { get { return "Goose"; } }

        public bool IsDetected()
        {
            try
            {
                if (ChatBridge.GooseExists()) return true;
                if (File.Exists(DefaultConfigPath())) return true;
                string cfg = Path.Combine(ChatBridge.GooseConfigFolder(), "config.yaml");
                if (File.Exists(cfg)) return true;
                string dir = Path.GetDirectoryName(DefaultConfigPath());
                return !string.IsNullOrEmpty(dir) && Directory.Exists(dir);
            }
            catch { return false; }
        }

        public static string DefaultConfigPath()
        {
            return ChatBridge.GooseProviderFile();
        }

        public static string DefaultBackupRoot()
        {
            string custom = Environment.GetEnvironmentVariable("ZENTRA_BACKUP_ROOT", EnvironmentVariableTarget.Process);
            if (!string.IsNullOrEmpty(custom)) return custom;
            return Path.Combine(AppPaths.Root, "backups", "integrations");
        }

        public IntegrationPlan BuildPlan(ConfigStore cfg, string configPath)
        {
            IntegrationPlan plan = new IntegrationPlan();
            plan.Warnings = new List<string>();
            try
            {
                if (cfg == null || cfg.Cadeia == null || cfg.Cadeia.Count == 0)
                    throw new InvalidDataException("no providers configured");
                if (!File.Exists(AppPaths.RouterExe)) throw new FileNotFoundException("router launcher not found");
                string path = string.IsNullOrEmpty(configPath) ? DefaultConfigPath() : configPath;
                plan.FilePath = path;
                string json = ChatBridge.Gerar(cfg, AppPaths.RouterExe);
                plan.NewContent = json;
                string current = "";
                if (File.Exists(path)) current = File.ReadAllText(path, Encoding.UTF8);
                plan.PreviewText = plan.NewContent;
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
                    string baseRoot = string.IsNullOrEmpty(backupRoot) ? Path.Combine(AppPaths.Root, "backups", "integrations") : backupRoot;
                    string backupDir = Path.Combine(baseRoot, "goose", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                    Directory.CreateDirectory(backupDir);
                    File.Copy(configPath, Path.Combine(backupDir, "custom_router.json"), true);
                    File.WriteAllText(Path.Combine(backupDir, "target.txt"), configPath, new UTF8Encoding(false));
                    plan.BackupPath = backupDir;
                }
                else
                {
                    string folder = Path.GetDirectoryName(configPath);
                    if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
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
                string baseRoot = string.IsNullOrEmpty(backupRoot) ? Path.Combine(AppPaths.Root, "backups", "integrations") : backupRoot;
                string searchRoot = Path.Combine(baseRoot, "goose");
                if (!Directory.Exists(searchRoot)) return;
                string latest = null;
                DateTime latestTime = DateTime.MinValue;
                foreach (string dir in Directory.GetDirectories(searchRoot))
                {
                    DirectoryInfo di = new DirectoryInfo(dir);
                    if (di.CreationTimeUtc > latestTime)
                    {
                        latestTime = di.CreationTimeUtc;
                        latest = dir;
                    }
                }
                if (latest == null) return;
                string backupFile = Path.Combine(latest, "custom_router.json");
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
