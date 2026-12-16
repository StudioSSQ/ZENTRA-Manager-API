// Diagnostico e reparo guiado da conexao local.
// O diagnostico nunca altera nada em disco. Os reparos so agem em configuracao,
// token e cliente de conversa do proprio usuario, sempre com copia .bak.
// Nunca encerra outro programa, nunca imprime token nem chave.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public sealed class RepairCheck
    {
        public string Id;
        public bool Ok;
        public string Text;
    }

    public sealed class ConnectionDiagnosis
    {
        public int Port;
        public List<RepairCheck> Checks = new List<RepairCheck>();
        public bool RouterRunning;
        public bool PortListening;
        public bool PortOccupiedByOther;
        public string PortOwnerName = "";
        public bool HealthOk;
        public bool TokenOk;
        public bool ChainOk;
        public bool HasChain;
        public bool HasKey;
        public bool ClientOk;
        public bool ClientStale;
        public bool ClientPresent;
        public int ClientPort;
        public string ClientReason = "";
        public bool KeepAlwaysOn;
        public int HttpStatus;
        public string HttpErro = "";
        public bool CanStartRouter;
        public bool CanChangePort;
        public bool CanRegenerateToken;
        public bool CanResyncClient;
        public bool CanEnableAlwaysOn;
    }

    // Consultas somente leitura ao sistema: porta, processo e linha de comando.
    public static class ConnectionProbe
    {
        public static bool IsPortListening(int port)
        {
            try
            {
                IPEndPoint[] list = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                foreach (IPEndPoint ep in list) if (ep.Port == port) return true;
            }
            catch { }
            return false;
        }

        // PID do processo que escuta na porta, via netstat (HTTP.sys nao mostra o dono real).
        public static int GetListeningPid(int port)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netstat.exe", "-ano");
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(4000);
                    foreach (string line in output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length < 5) continue;
                        if (!string.Equals(parts[0], "TCP", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!string.Equals(parts[3], "LISTENING", StringComparison.OrdinalIgnoreCase)) continue;
                        string local = parts[1];
                        int idx = local.LastIndexOf(':');
                        if (idx < 0) continue;
                        int pnum;
                        if (!int.TryParse(local.Substring(idx + 1), out pnum) || pnum != port) continue;
                        int pid;
                        if (int.TryParse(parts[4], out pid)) return pid;
                    }
                }
            }
            catch { }
            return 0;
        }

        public static string ProcessNameOf(int pid)
        {
            if (pid <= 0) return "";
            try { return Process.GetProcessById(pid).ProcessName + ".exe"; }
            catch { return ""; }
        }

        // PIDs do router.ps1 na porta (filtro pela linha de comando, nunca por nome generico).
        public static int[] RouterPids(int port, string dataDir)
        {
            List<int> list = new List<int>();
            try
            {
                string marker = "-Port " + port;
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='powershell.exe'"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        string cmd = "";
                        try { cmd = Convert.ToString(mo["CommandLine"]); } catch { }
                        if (string.IsNullOrEmpty(cmd)) continue;
                        if (cmd.IndexOf("router.ps1", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (cmd.IndexOf(marker, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!string.IsNullOrEmpty(dataDir) && cmd.IndexOf(dataDir, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        int pid = 0;
                        try { pid = Convert.ToInt32(mo["ProcessId"]); } catch { }
                        if (pid > 0) list.Add(pid);
                    }
                }
            }
            catch { }
            return list.ToArray();
        }

        public static void StopRouterPids(int port, string dataDir)
        {
            foreach (int pid in RouterPids(port, dataDir))
            {
                try { Process.GetProcessById(pid).Kill(); } catch { }
            }
        }

        public static int FindFreePort(int avoid)
        {
            for (int i = 0; i < 20; i++)
            {
                TcpListener l = new TcpListener(IPAddress.Loopback, 0);
                try
                {
                    l.Start();
                    int p = ((IPEndPoint)l.LocalEndpoint).Port;
                    l.Stop();
                    if (p != avoid) return p;
                }
                catch { try { l.Stop(); } catch { } }
            }
            return 0;
        }
    }

    public static class ConnectionDoctor
    {
        private static string ReadToken(string dataFolder)
        {
            try
            {
                string path = Path.Combine(Path.Combine(dataFolder, "state"), "router-token.txt");
                if (!File.Exists(path)) return "";
                string t = File.ReadAllText(path, Encoding.UTF8);
                t = System.Text.RegularExpressions.Regex.Replace(t, @"\s", "");
                return t.Length >= 32 ? t : "";
            }
            catch { return ""; }
        }

        private static string HttpGet(string url, string token, out int status)
        {
            status = 0;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET"; req.Proxy = null; req.Timeout = 2000; req.ReadWriteTimeout = 2000; req.KeepAlive = false;
                if (!string.IsNullOrEmpty(token)) req.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;
                HttpWebResponse resp = null;
                try { resp = (HttpWebResponse)req.GetResponse(); }
                catch (WebException ex) { resp = ex.Response as HttpWebResponse; }
                if (resp == null) return "";
                status = (int)resp.StatusCode;
                string body;
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) body = sr.ReadToEnd();
                resp.Close();
                return body;
            }
            catch { return ""; }
        }

        private static Dictionary<string, object> ParseJson(string text)
        {
            try { return new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>; }
            catch { return null; }
        }

        private static void Add(List<RepairCheck> checks, string id, bool ok, string text)
        {
            checks.Add(new RepairCheck { Id = id, Ok = ok, Text = text });
        }

        // Diagnostico completo. Somente leitura: nao grava arquivo, nao inicia nem para nada.
        public static ConnectionDiagnosis Diagnose(int port, string providersFile, string dataFolder, string clientPath)
        {
            ConnectionDiagnosis d = new ConnectionDiagnosis();
            d.Port = port;
            int[] pids = ConnectionProbe.RouterPids(port, dataFolder);
            d.RouterRunning = pids.Length > 0;
            d.PortListening = ConnectionProbe.IsPortListening(port);
            if (d.PortListening && !d.RouterRunning)
            {
                d.PortOccupiedByOther = true;
                int pid = ConnectionProbe.GetListeningPid(port);
                string name = ConnectionProbe.ProcessNameOf(pid);
                d.PortOwnerName = string.IsNullOrEmpty(name) ? I18n.T("repair_unknown_program") : name;
            }

            string token = ReadToken(dataFolder);
            string healthBody = HttpGet("http://127.0.0.1:" + port + "/health", "", out d.HttpStatus);
            int healthStatus = d.HttpStatus;
            Dictionary<string, object> health = ParseJson(healthBody);
            d.HealthOk = healthStatus == 200 && health != null && health.ContainsKey("engine") && Convert.ToString(health["engine"]) == "zentra-manager-router"
                && health.ContainsKey("porta") && Convert.ToInt32(health["porta"]) == port;

            d.TokenOk = token.Length >= 32;
            if (d.TokenOk && d.HealthOk)
            {
                int ts;
                string detail = HttpGet("http://127.0.0.1:" + port + "/health", token, out ts);
                Dictionary<string, object> dj = ParseJson(detail);
                if (ts != 200 || dj == null || !dj.ContainsKey("cadeia")) d.TokenOk = false;
            }

            ConfigStore cfg = null;
            try { cfg = ConfigStore.Carregar(providersFile); } catch { }
            d.HasChain = cfg != null && cfg.Cadeia.Count > 0;
            d.HasKey = false;
            if (cfg != null)
            {
                foreach (Provider p in cfg.Cadeia)
                {
                    if (!string.IsNullOrEmpty(p.Id) && !string.IsNullOrEmpty(ApiProbe.LerChave(p.KeySource))) { d.HasKey = true; break; }
                }
            }
            d.ChainOk = d.HasChain && d.HasKey;

            d.ClientReason = "missing";
            if (!string.IsNullOrEmpty(clientPath) && File.Exists(clientPath))
            {
                d.ClientPresent = true;
                int foundPort;
                d.ClientReason = ChatBridge.InspectClient(clientPath, port, out foundPort);
                d.ClientPort = foundPort;
                d.ClientOk = d.ClientReason == "ok";
                d.ClientStale = !d.ClientOk;
            }

            d.KeepAlwaysOn = AppSettings.Current.StartWithWindows && File.Exists(RouterAutomation.TaskScriptPath());

            d.HttpStatus = 0;
            string credential = token.Length >= 32 ? token : "local";
            string modelsBody = HttpGet("http://127.0.0.1:" + port + "/v1/models", credential, out d.HttpStatus);
            if (d.HttpStatus != 200)
            {
                Dictionary<string, object> ej = ParseJson(modelsBody);
                d.HttpErro = ej != null && ej.ContainsKey("erro") ? Convert.ToString(ej["erro"]) : "";
            }

            List<RepairCheck> checks = d.Checks;
            Add(checks, "router", d.RouterRunning, I18n.T(d.RouterRunning ? "check_router_running_ok" : "check_router_running_fail"));
            if (d.PortOccupiedByOther) Add(checks, "port", false, I18n.T("check_port_occupied", port, d.PortOwnerName));
            else Add(checks, "port", true, I18n.T("check_port_ok", port));
            Add(checks, "health", d.HealthOk, I18n.T(d.HealthOk ? "check_health_ok" : "check_health_fail"));
            Add(checks, "token", d.TokenOk, I18n.T(d.TokenOk ? "check_token_ok" : "check_token_bad"));
            if (!d.HasChain) Add(checks, "chain", false, I18n.T("check_chain_empty"));
            else if (!d.HasKey) Add(checks, "chain", false, I18n.T("check_chain_nokey"));
            else Add(checks, "chain", true, I18n.T("check_chain_ok"));
            if (!d.ClientPresent) Add(checks, "client", false, I18n.T("check_client_none"));
            else if (d.ClientOk) Add(checks, "client", true, I18n.T("check_client_ok"));
            else if (d.ClientReason == "wrong-port" && d.ClientPort > 0) Add(checks, "client", false, I18n.T("check_client_wrongport", d.ClientPort, port));
            else Add(checks, "client", false, I18n.T("check_client_stale"));
            Add(checks, "keep", d.KeepAlwaysOn, I18n.T(d.KeepAlwaysOn ? "check_keep_ok" : "check_keep_off"));
            if (!d.HealthOk) Add(checks, "http", false, I18n.T("check_http_unreachable"));
            else if (d.HttpStatus == 200) Add(checks, "http", true, I18n.T("check_http_ok"));
            else if (d.HttpStatus == 401) Add(checks, "http", false, I18n.T("check_http_401"));
            else if (d.HttpStatus == 403) Add(checks, "http", false, I18n.T("check_http_403"));
            else Add(checks, "http", false, I18n.T("check_http_other", d.HttpStatus));

            d.CanChangePort = d.PortOccupiedByOther;
            d.CanStartRouter = !d.RouterRunning && !d.PortListening;
            d.CanRegenerateToken = !d.TokenOk;
            d.CanResyncClient = d.ClientPresent && d.ClientStale;
            d.CanEnableAlwaysOn = !d.KeepAlwaysOn;
            return d;
        }
    }

    // Reparos seguros com confirmacao na interface. Guarda o estado anterior para desfazer.
    public sealed class ConnectionRepairer
    {
        public int Port;
        public string ClientPath;
        public string OpenCodePath;
        private readonly string backupRoot;
        private readonly Stack<KeyValuePair<string, Action>> undo = new Stack<KeyValuePair<string, Action>>();

        public ConnectionRepairer(int port, string clientPath, string openCodePath, string openCodeBackupRoot)
        {
            Port = port; ClientPath = clientPath; OpenCodePath = openCodePath; backupRoot = openCodeBackupRoot;
        }

        public bool CanUndo { get { return undo.Count > 0; } }

        private void PushUndo(string label, Action action)
        {
            undo.Push(new KeyValuePair<string, Action>(label, action));
        }

        public bool Undo()
        {
            if (undo.Count == 0) return false;
            KeyValuePair<string, Action> item = undo.Pop();
            try { item.Value(); return true; } catch { return false; }
        }

        private void WaitPortFree(int port)
        {
            for (int i = 0; i < 30; i++)
            {
                if (!ConnectionProbe.IsPortListening(port) && ConnectionProbe.RouterPids(port, AppPaths.DataFolder).Length == 0) return;
                System.Threading.Thread.Sleep(150);
            }
        }

        private void ResyncClientFiles(ConfigStore cfg)
        {
            if (!string.IsNullOrEmpty(ClientPath))
                ChatBridge.SincronizarEm(cfg, AppPaths.RouterExe, true, ClientPath, false);
            if (!string.IsNullOrEmpty(OpenCodePath) && File.Exists(OpenCodePath))
                OpenCodeSync.Sync(cfg, OpenCodePath, backupRoot, true);
        }

        public bool StartRouter()
        {
            BridgeResult r = ChatBridge.RouterCommand("start", Port);
            if (!r.Ok) return false;
            int startedPort = Port;
            PushUndo("undo_start", delegate
            {
                ConnectionProbe.StopRouterPids(startedPort, AppPaths.DataFolder);
            });
            Diagnostics.Record("repair", "router_started", "port=" + startedPort);
            return true;
        }

        // Troca para uma porta livre, atualiza a configuracao e o cliente. Nunca encerra o outro programa.
        public int ChangePortAndResync()
        {
            int newPort = ConnectionProbe.FindFreePort(Port);
            if (newPort <= 0) return 0;
            ConfigStore cfg;
            try { cfg = ConfigStore.Carregar(AppPaths.ProvidersFile); } catch { return 0; }
            int oldPort = cfg.Porta;
            if (File.Exists(AppPaths.ProvidersFile)) File.Copy(AppPaths.ProvidersFile, AppPaths.ProvidersFile + ".bak", true);
            cfg.Porta = newPort; cfg.Caminho = AppPaths.ProvidersFile; cfg.Salvar();
            ResyncClientFiles(cfg);
            PushUndo("undo_port", delegate
            {
                ConfigStore back = ConfigStore.Carregar(AppPaths.ProvidersFile);
                back.Porta = oldPort; back.Caminho = AppPaths.ProvidersFile; back.Salvar();
                ResyncClientFiles(back);
            });
            Port = newPort;
            Diagnostics.Record("repair", "port_changed", "old=" + oldPort + "; new=" + newPort);
            return newPort;
        }

        // Reinicia o roteador com token novo e atualiza o cliente. O token nunca e mostrado nem gravado em log.
        public bool RegenerateTokenAndResync()
        {
            string tokenFile = AppPaths.RouterTokenFile;
            int port = Port;
            bool had = File.Exists(tokenFile);
            string oldToken = "";
            if (had)
            {
                try
                {
                    oldToken = File.ReadAllText(tokenFile, Encoding.UTF8);
                    File.Copy(tokenFile, tokenFile + ".bak", true);
                }
                catch { }
            }
            ConnectionProbe.StopRouterPids(port, AppPaths.DataFolder);
            WaitPortFree(port);
            try { if (File.Exists(tokenFile)) File.Delete(tokenFile); } catch { return false; }
            BridgeResult r = ChatBridge.RouterCommand("start", port);
            if (!r.Ok) return false;
            ConfigStore cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
            ResyncClientFiles(cfg);
            PushUndo("undo_token", delegate
            {
                ConnectionProbe.StopRouterPids(port, AppPaths.DataFolder);
                WaitPortFree(port);
                if (had) AppSettings.AtomicWrite(tokenFile, oldToken);
                ChatBridge.RouterCommand("start", port);
                ResyncClientFiles(cfg);
            });
            Diagnostics.Record("repair", "token_regenerated", "port=" + port);
            return true;
        }

        public bool ForceResyncClient()
        {
            ConfigStore cfg = ConfigStore.Carregar(AppPaths.ProvidersFile);
            Dictionary<string, string> before = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(ClientPath) && File.Exists(ClientPath)) before[ClientPath] = File.ReadAllText(ClientPath, Encoding.UTF8);
            if (!string.IsNullOrEmpty(OpenCodePath) && File.Exists(OpenCodePath)) before[OpenCodePath] = File.ReadAllText(OpenCodePath, Encoding.UTF8);
            ResyncClientFiles(cfg);
            PushUndo("undo_resync", delegate
            {
                foreach (KeyValuePair<string, string> kv in before)
                {
                    try { AppSettings.AtomicWrite(kv.Key, kv.Value); } catch { }
                }
            });
            Diagnostics.Record("repair", "client_resynced", "port=" + cfg.Porta);
            return true;
        }

        public bool EnableAlwaysOn()
        {
            int port = Port;
            bool oldSetting = AppSettings.Current.StartWithWindows;
            RouterAutomation.Apply(true, port);
            RouterAutomation.ApplyTask(true, port);
            AppSettings.Current.StartWithWindows = true;
            AppSettings.Current.Save();
            PushUndo("undo_always", delegate
            {
                RouterAutomation.Apply(false, port);
                RouterAutomation.ApplyTask(false, port);
                AppSettings.Current.StartWithWindows = oldSetting;
                AppSettings.Current.Save();
            });
            Diagnostics.Record("repair", "always_on_enabled", "port=" + port);
            return true;
        }
    }
}
