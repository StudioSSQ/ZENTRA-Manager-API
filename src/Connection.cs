// Conexao com clientes de conversa e atalhos opcionais do Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public sealed class BridgeResult
    {
        public bool Ok;
        public bool Changed;
        public string Message = "";
    }

    public static class ChatBridge
    {
        public static string GooseConfigFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Block\goose\config");
        }

        public static string GooseProviderFolder() { return Path.Combine(GooseConfigFolder(), "custom_providers"); }
        public static string GooseProviderFile() { return Path.Combine(GooseProviderFolder(), "custom_router.json"); }
        public static bool GooseExists() { return Directory.Exists(GooseConfigFolder()); }

        private static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""); }

        public static string Gerar(ConfigStore cfg, string routerExe)
        {
            List<string> models = new List<string>();
            models.Add("{ \"name\": \"auto\", \"context_limit\": 131072, \"input_token_cost\": 0, \"output_token_cost\": 0 }");
            foreach (Provider p in cfg.Cadeia) models.Add("{ \"name\": \"" + Esc(p.Id) + "\", \"context_limit\": 131072 }");
            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n");
            sb.Append("  \"name\": \"custom_router\",\r\n");
            sb.Append("  \"engine\": \"openai\",\r\n");
            sb.Append("  \"display_name\": \"" + AppInfo.Identificador + "\",\r\n");
            sb.Append("  \"description\": \"Local router managed by ZENTRA Manager API. Switches providers automatically when one is unavailable.\",\r\n");
            sb.Append("  \"api_key_env\": \"\",\r\n");
            sb.Append("  \"base_url\": \"http://127.0.0.1:").Append(cfg.Porta).Append("/v1/chat/completions\",\r\n");
            sb.Append("  \"models\": [\r\n");
            for (int i = 0; i < models.Count; i++)
            {
                sb.Append("    ").Append(models[i]);
                if (i < models.Count - 1) sb.Append(",");
                sb.Append("\r\n");
            }
            sb.Append("  ],\r\n");
            sb.Append("  \"requires_auth\": true,\r\n");
            sb.Append("  \"auth\": {\r\n");
            sb.Append("    \"command\": \"").Append(Esc(routerExe)).Append("\",\r\n");
            sb.Append("    \"args\": [\"auth\", \"--port\", \"").Append(cfg.Porta).Append("\", \"--config\", \"").Append(Esc(AppPaths.ProvidersFile)).Append("\", \"--data-dir\", \"").Append(Esc(AppPaths.DataFolder)).Append("\"],\r\n");
            sb.Append("    \"refresh_interval\": 120,\r\n");
            sb.Append("    \"timeout_seconds\": 30\r\n");
            sb.Append("  },\r\n");
            sb.Append("  \"supports_streaming\": true,\r\n");
            sb.Append("  \"timeout_seconds\": 300,\r\n");
            sb.Append("  \"preserves_thinking\": false,\r\n");
            sb.Append("  \"dynamic_models\": false\r\n");
            sb.Append("}\r\n");
            return sb.ToString();
        }

        public static BridgeResult Sincronizar(ConfigStore cfg, string routerExe, bool force)
        {
            return SincronizarEm(cfg, routerExe, force, GooseProviderFile(), true);
        }

        // Sincroniza para um arquivo de cliente explicito (usado pelo reparo e pelos testes).
        public static BridgeResult SincronizarEm(ConfigStore cfg, string routerExe, bool force, string path, bool requireClientFolder)
        {
            BridgeResult result = new BridgeResult();
            try
            {
                if (cfg == null || cfg.Cadeia == null || cfg.Cadeia.Count == 0) throw new InvalidDataException("no providers configured; synchronization blocked to preserve existing aliases");
                if (requireClientFolder && !GooseExists()) throw new DirectoryNotFoundException("compatible client configuration not found");
                if (!File.Exists(routerExe)) throw new FileNotFoundException("router launcher not found");
                string json = Gerar(cfg, routerExe);
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                if (File.Exists(path))
                {
                    string current = File.ReadAllText(path, Encoding.UTF8);
                    if (!force && current.Trim() == json.Trim())
                    {
                        result.Ok = true; result.Message = AppInfo.Identificador + " already connected";
                        return result;
                    }
                    File.Copy(path, path + ".bak", true);
                }
                AppSettings.AtomicWrite(path, json);
                result.Ok = true; result.Changed = true; result.Message = AppInfo.Identificador + " connected";
                Diagnostics.ConnectionResult("compatible-client", true, "ZENTRA API provider synchronized");
                return result;
            }
            catch (Exception ex)
            {
                result.Ok = false; result.Message = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message);
                Diagnostics.ConnectionResult("compatible-client", false, result.Message);
                return result;
            }
        }

        public static bool Conectado(int expectedPort)
        {
            int foundPort;
            return InspectClient(GooseProviderFile(), expectedPort, out foundPort) == "ok";
        }

        // Confere o arquivo do cliente. Reason: ok, missing, invalid ou wrong-port.
        public static string InspectClient(string path, int expectedPort, out int foundPort)
        {
            foundPort = 0;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "missing";
                Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null || !d.ContainsKey("display_name") || Convert.ToString(d["display_name"]) != AppInfo.Identificador) return "invalid";
                if (!d.ContainsKey("auth")) return "invalid";
                Dictionary<string, object> auth = d["auth"] as Dictionary<string, object>;
                if (auth == null || !auth.ContainsKey("command")) return "invalid";
                string expected = Path.GetFullPath(AppPaths.RouterExe);
                string actual = Convert.ToString(auth["command"]);
                string fullActual;
                try { fullActual = Path.GetFullPath(actual); } catch { return "invalid"; }
                if (!string.Equals(expected, fullActual, StringComparison.OrdinalIgnoreCase)) return "invalid";
                if (!d.ContainsKey("base_url")) return "invalid";
                string baseUrl = Convert.ToString(d["base_url"]);
                Uri u;
                if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out u) || !string.Equals(u.Scheme, "http", StringComparison.OrdinalIgnoreCase) || u.Host != "127.0.0.1") return "invalid";
                if (!u.AbsolutePath.EndsWith("/v1/chat/completions", StringComparison.OrdinalIgnoreCase)) return "invalid";
                foundPort = u.Port;
                if (u.Port != expectedPort) return "wrong-port";
                object[] args = auth.ContainsKey("args") ? auth["args"] as object[] : null;
                if (args == null) return "invalid";
                string joined = string.Join("|", args);
                if (!joined.Contains(AppPaths.ProvidersFile) || !joined.Contains(AppPaths.DataFolder)) return "invalid";
                return "ok";
            }
            catch { return "invalid"; }
        }

        public static string OpenAiDetails(int port)
        {
            return "Base URL: http://127.0.0.1:" + port + "/v1\r\nModel: auto\r\nAPI key: local";
        }

        public static bool Healthy(int port, int timeoutMs)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/health");
                req.Method = "GET"; req.Proxy = null; req.Timeout = timeoutMs; req.ReadWriteTimeout = timeoutMs;
                string token = AppPaths.ReadRouterToken();
                if (!string.IsNullOrEmpty(token)) req.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse()) return (int)resp.StatusCode == 200;
            }
            catch { return false; }
        }

        public static BridgeResult RouterCommand(string command, int port)
        {
            BridgeResult r = new BridgeResult();
            try
            {
                if (!File.Exists(AppPaths.RouterExe)) throw new FileNotFoundException("router launcher not found");
                string arguments = command + " --port " + port + " --config \"" + AppPaths.ProvidersFile + "\" --data-dir \"" + AppPaths.DataFolder + "\"";
                ProcessStartInfo psi = new ProcessStartInfo(AppPaths.RouterExe, arguments);
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi)) p.WaitForExit(15000);
                if (command == "start")
                {
                    for (int i = 0; i < 40 && !Healthy(port, 500); i++) System.Threading.Thread.Sleep(250);
                    r.Ok = Healthy(port, 1200);
                }
                else r.Ok = true;
                r.Message = r.Ok ? command + " ok" : "router did not become healthy";
            }
            catch (Exception ex) { r.Message = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message); }
            Diagnostics.Record("router", command, r.Ok ? "ok" : r.Message);
            return r;
        }
    }

    public sealed class OpenCodeSyncResult
    {
        public bool Ok;
        public int Count;
        public string Message = "";
        public string BackupPath = "";
    }

    // Atualiza somente o mapa "models" do opencode.json, preservando o resto do arquivo.
    // Nunca registra apiKey, token ou o conteudo do arquivo em log.
    public static class OpenCodeSync
    {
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

        public static OpenCodeSyncResult Sync(ConfigStore cfg, string configPath, string backupRoot)
        {
            return Sync(cfg, configPath, backupRoot, false);
        }

        // force=true reescreve somente baseURL e apiKey do provedor zentra; outros provedores nao sao tocados.
        public static OpenCodeSyncResult Sync(ConfigStore cfg, string configPath, string backupRoot, bool force)
        {
            OpenCodeSyncResult result = new OpenCodeSyncResult();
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

                string json = new JavaScriptSerializer().Serialize(root) + "\r\n";

                if (File.Exists(configPath))
                {
                    string backupDir = Path.Combine(string.IsNullOrEmpty(backupRoot) ? AppPaths.Root : backupRoot,
                        "opencode_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                    Directory.CreateDirectory(backupDir);
                    File.Copy(configPath, Path.Combine(backupDir, "opencode.json"), true);
                    result.BackupPath = backupDir;
                }

                AppSettings.AtomicWrite(configPath, json);
                result.Ok = true; result.Count = models.Count;
                result.Message = "updated " + models.Count + " models";
                return result;
            }
            catch (Exception ex)
            {
                result.Ok = false;
                result.Message = Diagnostics.Sanitize(ex.GetType().Name + ": " + ex.Message);
                return result;
            }
        }
    }

    public static class ShortcutManager
    {
        private static string DesktopLink()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppInfo.Nome + ".lnk");
        }

        public static string ApplyDesktop(bool enabled)
        {
            string linkPath = DesktopLink();
            try
            {
                if (!enabled)
                {
                    if (File.Exists(linkPath))
                    {
                        string target = ReadTarget(linkPath);
                        if (string.Equals(target, Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase)) File.Delete(linkPath);
                    }
                    Diagnostics.Record("shortcut", "desktop_disabled", "ok");
                    return I18n.T("shortcut_desktop_off");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(linkPath));
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic link = shell.CreateShortcut(linkPath);
                link.TargetPath = Assembly.GetExecutingAssembly().Location;
                link.WorkingDirectory = AppPaths.BaseDir;
                link.Description = AppInfo.Nome;
                if (File.Exists(AppPaths.IconFile)) link.IconLocation = AppPaths.IconFile + ",0";
                link.Save();
                Diagnostics.Record("shortcut", "desktop_enabled", "ok");
                return I18n.T("shortcut_desktop_ok");
            }
            catch (Exception ex)
            {
                Diagnostics.Record("shortcut", "desktop_error", ex.GetType().Name + ": " + ex.Message);
                return Diagnostics.Sanitize(ex.Message);
            }
        }

        private static string ReadTarget(string path)
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic link = shell.CreateShortcut(path);
                return Convert.ToString(link.TargetPath);
            }
            catch { return ""; }
        }

        public static string ApplyTaskbar(bool enabled)
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder = shell.Namespace(AppPaths.BaseDir);
                dynamic item = folder.ParseName(Path.GetFileName(Assembly.GetExecutingAssembly().Location));
                dynamic verbs = item.Verbs();
                string wanted = enabled ? "pin" : "unpin";
                for (int i = 0; i < verbs.Count; i++)
                {
                    dynamic verb = verbs.Item(i);
                    string name = Convert.ToString(verb.Name).Replace("&", "");
                    bool match = enabled
                        ? (name.IndexOf("Pin to taskbar", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Fixar na barra de tarefas", StringComparison.OrdinalIgnoreCase) >= 0)
                        : (name.IndexOf("Unpin from taskbar", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Desafixar da barra de tarefas", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (match && name.IndexOf(wanted == "pin" ? "taskbar" : "taskbar", StringComparison.OrdinalIgnoreCase) >= 0 || match)
                    {
                        verb.DoIt();
                        Diagnostics.Record("shortcut", enabled ? "taskbar_pin_requested" : "taskbar_unpin_requested", name);
                        return I18n.T("shortcut_taskbar_ok");
                    }
                }
                Diagnostics.Record("shortcut", "taskbar_unavailable", "Windows did not expose the expected verb");
                return I18n.T("shortcut_taskbar_failed");
            }
            catch (Exception ex)
            {
                Diagnostics.Record("shortcut", "taskbar_error", ex.GetType().Name + ": " + ex.Message);
                return I18n.T("shortcut_taskbar_failed") + " " + Diagnostics.Sanitize(ex.Message);
            }
        }
    }
}
