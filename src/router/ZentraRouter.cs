// zentra-router.exe - lancador/guarda do roteador de provedores.
//
// Por que existe: o Goose chama este executavel como "auth.command". Ele e um
// binario de janela (winexe), ou seja, nao abre CMD, PowerShell nem console na
// tela do usuario. Faz tres coisas:
//
//   auth (padrao) - garante que o roteador esteja no ar, espera ficar saudavel
//                   e devolve a chave ("local") no stdout, que e o que o Goose
//                   le como credencial. Se o roteador ja estiver no ar, isso
//                   leva menos de 50 ms.
//   start         - sobe o roteador sem devolver chave.
//   stop          - derruba roteador e supervisor.
//   status        - imprime "no ar" ou "parado".
//
// Ciclo de vida: ao subir o roteador, descobre qual e o processo raiz do Goose
// subindo a cadeia de pais e passa esse PID em -WatchPid. O roteador se encerra
// quando esse processo sumir. Resultado: nada de processo permanente; quando o
// Goose fecha, o roteador morre em ate 1 segundo.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;

internal static class ZentraRouter
{
    private static int Port = 8765;
    private static string ConfigPath = "";
    private static string DataDir = "";
    private static bool LogsEnabled = false;
    private const string Key = "local";
    private static readonly string Dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);

    // ---------------------------------------------------------------------
    // Criacao do processo do roteador.
    //
    // Nao usamos Process.Start: o filho herdaria os handles do Goose e o
    // Goose ficaria esperando o fim de um stdout que nunca fecha (foi assim
    // que o auth estourou 30s). Aqui o filho nasce com stdin/stdout/stderr
    // apontando para NUL e fora do Job do Goose.
    // ---------------------------------------------------------------------
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ_WRITE = 0x00000003;
    private const uint OPEN_EXISTING = 3;
    private const uint CREATE_NO_WINDOW = 0x08000000;
    private const uint CREATE_BREAKAWAY_FROM_JOB = 0x01000000;
    private const uint STARTF_USESTDHANDLES = 0x00000100;
    private const uint ERROR_ACCESS_DENIED = 5;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFOEX
    {
        public STARTUPINFO StartupInfo;
        public IntPtr lpAttributeList;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inherit,
        uint flags, IntPtr env, string cwd, ref STARTUPINFOEX si, out PROCESS_INFORMATION pi);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(IntPtr lista, int qtd, int flags, ref IntPtr tamanho);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(IntPtr lista, uint flags, IntPtr atributo,
        IntPtr valor, IntPtr tamanho, IntPtr anterior, IntPtr retorno);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsProcessInJob(IntPtr processo, IntPtr job, out bool estaNoJob);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern void DeleteProcThreadAttributeList(IntPtr lista);

    [StructLayout(LayoutKind.Sequential)]
    private struct SECURITY_ATTRIBUTES
    {
        public int nLength;
        public IntPtr lpSecurityDescriptor;
        public int bInheritHandle;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFile(string name, uint access, uint share, ref SECURITY_ATTRIBUTES sa,
        uint disposition, uint flags, IntPtr tmpl);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr h);

    // "NUL" precisa ser HERDAVEL: e isso que permite ao CreateProcess trocar
    // os canos do Goose pelos do dispositivo nulo no processo filho.
    private static IntPtr OpenNul()
    {
        SECURITY_ATTRIBUTES sa = new SECURITY_ATTRIBUTES();
        sa.nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES));
        sa.bInheritHandle = 1;
        IntPtr h = CreateFile("NUL", GENERIC_WRITE | 0x80000000, FILE_SHARE_READ_WRITE, ref sa, OPEN_EXISTING, 0, IntPtr.Zero);
        if (h == IntPtr.Zero || h == new IntPtr(-1)) { return IntPtr.Zero; }
        return h;
    }


    private static void Log(string linha)
    {
        if (!LogsEnabled) return;
        try
        {
            string pasta = Path.Combine(DataDir, "logs");
            Directory.CreateDirectory(pasta);
            string caminho = Path.Combine(pasta, "zentra-router-events.log");
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home)) linha = linha.Replace(home, "<user>");
            string texto = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + linha + Environment.NewLine;
            File.AppendAllText(caminho, texto, new UTF8Encoding(false));
        }
        catch { }
    }

    private static void Out(string texto)
    {
        try
        {
            Stream saida = Console.OpenStandardOutput();
            byte[] bytes = Encoding.UTF8.GetBytes(texto);
            saida.Write(bytes, 0, bytes.Length);
            saida.Flush();
        }
        catch { }
    }

    private static bool Healthy(int timeoutMs)
    {
        try
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + Port + "/health");
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.Proxy = null;
            req.KeepAlive = false;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                if ((int)resp.StatusCode != 200) return false;
                using (System.IO.StreamReader reader = new System.IO.StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = reader.ReadToEnd();
                    Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                    return d != null && d.ContainsKey("engine") && Convert.ToString(d["engine"]) == "zentra-manager-router" &&
                        d.ContainsKey("porta") && Convert.ToInt32(d["porta"]) == Port;
                }
            }
        }
        catch { return false; }
    }

    private static ManagementObject Processo(int pid)
    {
        ManagementObject mo = new ManagementObject("Win32_Process.Handle='" + pid + "'");
        mo.Get();
        return mo;
    }

    private static int ParentOf(int pid)
    {
        try
        {
            using (ManagementObject mo = Processo(pid))
            {
                object o = mo["ParentProcessId"];
                return (o == null) ? 0 : Convert.ToInt32(o);
            }
        }
        catch { return 0; }
    }

    private static string CommandLineOf(int pid)
    {
        try
        {
            using (ManagementObject mo = Processo(pid))
            {
                object o = mo["CommandLine"];
                return (o == null) ? null : o.ToString();
            }
        }
        catch { return null; }
    }

    private static string NameOf(int pid)
    {
        try { return Process.GetProcessById(pid).ProcessName; }
        catch { return null; }
    }

    // Sobe a cadeia de pais e devolve o processo Goose mais alto (o app em si,
    // nao o filho de CLI que chamou o auth). 0 = nao achou.
    private static int FindOwnerPid()
    {
        int atual = Process.GetCurrentProcess().Id;
        int dono = 0;
        for (int i = 0; i < 12; i++)
        {
            int pai = ParentOf(atual);
            if (pai <= 0) { break; }
            string nome = NameOf(pai);
            if (nome == null) { break; }
            if (nome.StartsWith("goose", StringComparison.OrdinalIgnoreCase))
            {
                dono = pai;
            }
            else if (dono != 0)
            {
                break;
            }
            atual = pai;
        }
        return dono;
    }

    private static bool StartViaWmi(string cmd)
    {
        try
        {
            ManagementScope escopo = new ManagementScope(@"\\.\root\cimv2");
            escopo.Connect();

            ManagementClass cls = new ManagementClass(escopo, new ManagementPath("Win32_Process"), null);
            ManagementBaseObject entrada = cls.GetMethodParameters("Create");
            if (entrada == null) { Log("ERRO WMI: sem parametros de Create"); return false; }
            entrada["CommandLine"] = cmd;
            entrada["CurrentDirectory"] = Dir;

            try
            {
                ManagementClass clsStartup = new ManagementClass(escopo, new ManagementPath("Win32_ProcessStartup"), null);
                clsStartup.Get();
                ManagementBaseObject startup = clsStartup.CreateInstance();
                startup["ShowWindow"] = 0; // SW_HIDE
                entrada["StartupInfo"] = startup;
            }
            catch (Exception e)
            {
                Log("AVISO WMI: sem StartupInfo (" + e.Message + "); segue oculto pelo -WindowStyle");
            }

            ManagementBaseObject saida = cls.InvokeMethod("Create", entrada, null);
            if (saida == null) { Log("ERRO WMI: Create nao devolveu resultado"); return false; }

            uint codigo = Convert.ToUInt32(saida["ReturnValue"]);
            if (codigo != 0)
            {
                Log("ERRO WMI: Win32_Process.Create retornou " + codigo);
                return false;
            }
            Log("START ok PID=" + saida["ProcessId"] + " (via WMI: fora do Job, sem canos herdados)");
            return true;
        }
        catch (Exception e)
        {
            Log("ERRO WMI: " + e.GetType().Name + ": " + e.Message);
            return false;
        }
    }

    private static bool StartRouter(int watchPid, bool standalone)
    {
        string script = Path.Combine(Dir, "router.ps1");
        if (!File.Exists(script)) { Log("ERRO router.ps1 ausente em " + Dir); return false; }

        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string ps = Path.Combine(windows, @"System32\WindowsPowerShell\v1.0\powershell.exe");
        // standalone (modo start, chamado pelo app): sem dono e sem tempo ocioso,
        // o roteador continua no ar mesmo depois que o app fecha.
        // auth (chamado pelo Goose): continua morrendo junto com o dono ou apos 60 min ociosos.
        int ociosidade = standalone ? 0 : ((watchPid > 0) ? 0 : 60);

        string logging = LogsEnabled ? " -EnableLogging" : "";
        string cmd = string.Format(
            "\"{0}\" -NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{1}\" -Port {2} -ConfigPath \"{3}\" -DataDir \"{4}\" -WatchPid {5} -IdleMinutes {6}{7}",
            ps, script, Port, ConfigPath, DataDir, watchPid, ociosidade, logging);

        // Dentro de um Job do Windows, filho criado por CreateProcess continua no
        // Job e quem espera o Job (o Goose) nunca ve o comando terminar. O WMI cria
        // o processo a partir de outro servico, fora do Job e sem herdar canos.
        bool noJob;
        IsProcessInJob(GetCurrentProcess(), IntPtr.Zero, out noJob);
        if (noJob)
        {
            Log("DETECCAO processo do auth esta em um Job do Windows; usando WMI");
            if (StartViaWmi(cmd)) { return true; }
            Log("AVISO WMI falhou; tentando CreateProcess");
        }

        IntPtr nul = OpenNul();
        if (nul == IntPtr.Zero) { Log("ERRO ao abrir NUL para isolar os canos"); return false; }

        // Lista explicita de handles: o filho herda APENAS o NUL.
        // Sem isso o Windows duplica todos os handles herdaveis do Goose
        // (inclusive o cano de stdout) e o Goose nunca ve o fim da saida.
        const int PROC_THREAD_ATTRIBUTE_HANDLE_LIST = 0x00020002;
        const uint EXTENDED_STARTUPINFO_PRESENT = 0x00010000;

        STARTUPINFOEX si = new STARTUPINFOEX();
        si.StartupInfo.cb = Marshal.SizeOf(typeof(STARTUPINFOEX));
        si.StartupInfo.dwFlags = (int)STARTF_USESTDHANDLES;
        si.StartupInfo.hStdInput = nul;
        si.StartupInfo.hStdOutput = nul;
        si.StartupInfo.hStdError = nul;

        IntPtr tamanho = IntPtr.Zero;
        InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref tamanho);
        IntPtr lista = Marshal.AllocHGlobal(tamanho);
        IntPtr handles = Marshal.AllocHGlobal(IntPtr.Size);
        bool listaOk = false;
        try
        {
            if (!InitializeProcThreadAttributeList(lista, 1, 0, ref tamanho))
            {
                Log("ERRO InitializeProcThreadAttributeList: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                return false;
            }
            listaOk = true;
            Marshal.WriteIntPtr(handles, nul);
            if (!UpdateProcThreadAttribute(lista, 0, (IntPtr)PROC_THREAD_ATTRIBUTE_HANDLE_LIST,
                    handles, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero))
            {
                Log("ERRO UpdateProcThreadAttribute: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                return false;
            }
            si.lpAttributeList = lista;

            PROCESS_INFORMATION pi;
            uint flags = EXTENDED_STARTUPINFO_PRESENT | CREATE_NO_WINDOW | CREATE_BREAKAWAY_FROM_JOB;
            bool ok = CreateProcess(ps, cmd, IntPtr.Zero, IntPtr.Zero, true, flags, IntPtr.Zero, Dir, ref si, out pi);
            if (!ok && Marshal.GetLastWin32Error() == ERROR_ACCESS_DENIED)
            {
                // o Job do Goose nao permite sair; tenta sem o breakaway
                flags = EXTENDED_STARTUPINFO_PRESENT | CREATE_NO_WINDOW;
                ok = CreateProcess(ps, cmd, IntPtr.Zero, IntPtr.Zero, true, flags, IntPtr.Zero, Dir, ref si, out pi);
            }
            if (!ok)
            {
                Log("ERRO CreateProcess falhou: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                return false;
            }
            CloseHandle(pi.hProcess);
            CloseHandle(pi.hThread);
            Log(string.Format("START ok PID={0} dono={1} ocioso={2}min (heranca=apenas NUL, sem janela)", pi.dwProcessId, watchPid, ociosidade));
            return true;
        }
        finally
        {
            if (listaOk) { DeleteProcThreadAttributeList(lista); }
            Marshal.FreeHGlobal(handles);
            Marshal.FreeHGlobal(lista);
            CloseHandle(nul);
        }
    }

    private static bool IsRouterProcess(string cmd)
    {
        if (cmd == null) { return false; }
        // Somente quem foi iniciado por este lancador: -File "<pasta>\router.ps1"
        // (isso evita casar com um shell de diagnostico que apenas cita o nome)
        if (cmd.IndexOf("-File", StringComparison.OrdinalIgnoreCase) < 0) { return false; }
        string script = Path.Combine(Dir, "router.ps1");
        string supervisor = Path.Combine(Dir, "router-supervisor.ps1");
        if (cmd.IndexOf(script, StringComparison.OrdinalIgnoreCase) >= 0) { return true; }
        if (cmd.IndexOf(supervisor, StringComparison.OrdinalIgnoreCase) >= 0) { return true; }
        return false;
    }

    private static int StopRouter()
    {
        int mortos = 0;
        try
        {
            foreach (Process p in Process.GetProcessesByName("powershell"))
            {
                if (p.Id == Process.GetCurrentProcess().Id) { continue; }
                if (!IsRouterProcess(CommandLineOf(p.Id))) { continue; }
                try { p.Kill(); mortos++; } catch { }
            }
        }
        catch { }
        Log("STOP: " + mortos + " processo(s) encerrado(s)");
        return mortos;
    }

    private static void Initialize(string[] args)
    {
        string root = Environment.GetEnvironmentVariable("ZENTRA_HOME", EnvironmentVariableTarget.Process);
        if (string.IsNullOrEmpty(root)) root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZENTRA Manager API");
        DataDir = Path.Combine(root, "data");
        try
        {
            string settings = Path.Combine(root, "settings.json");
            if (File.Exists(settings))
            {
                Dictionary<string, object> d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(settings, Encoding.UTF8)) as Dictionary<string, object>;
                if (d != null)
                {
                    if (d.ContainsKey("data_folder") && !string.IsNullOrEmpty(Convert.ToString(d["data_folder"]))) DataDir = Convert.ToString(d["data_folder"]);
                    if (d.ContainsKey("logs_enabled")) LogsEnabled = Convert.ToString(d["logs_enabled"]).Equals("true", StringComparison.OrdinalIgnoreCase);
                }
            }
        }
        catch { }
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--port") int.TryParse(args[i + 1], out Port);
            else if (args[i] == "--config") ConfigPath = args[i + 1];
            else if (args[i] == "--data-dir") DataDir = args[i + 1];
        }
        if (Port <= 0 || Port > 65535) Port = 8765;
        DataDir = Path.GetFullPath(DataDir);
        if (string.IsNullOrEmpty(ConfigPath)) ConfigPath = Path.Combine(DataDir, "providers.json");
        ConfigPath = Path.GetFullPath(ConfigPath);
        Directory.CreateDirectory(DataDir);
    }

    private static int Main(string[] args)
    {
        Initialize(args);
        string modo = (args.Length > 0) ? args[0].ToLowerInvariant() : "auth";

        if (modo == "stop")
        {
            int n = StopRouter();
            Out("parado (" + n + ")\n");
            return 0;
        }

        if (modo == "status")
        {
            bool noAr = Healthy(1500);
            Out(noAr ? "no ar\n" : "parado\n");
            return 0;
        }

        if (Healthy(1200))
        {
            Log("HEALTH ok (ja estava no ar)");
            if (modo == "auth") { Out(Key + "\n"); }
            return 0;
        }

        bool standalone = (modo == "start");
        int dono = standalone ? 0 : FindOwnerPid();
        Log(string.Format("{0} dono={1} standalone={2} roteador=fora-do-ar", modo.ToUpperInvariant(), dono, standalone));
        StartRouter(dono, standalone);

        for (int i = 0; i < 60; i++)
        {
            System.Threading.Thread.Sleep(250);
            if (Healthy(800))
            {
                Log("HEALTH ok apos " + ((i + 1) * 250) + "ms");
                if (modo == "auth") { Out(Key + "\n"); }
                return 0;
            }
        }

        Log("AVISO roteador nao respondeu em 15s; devolvendo a chave mesmo assim");
        if (modo == "auth") { Out(Key + "\n"); }
        return 0;
    }
}
