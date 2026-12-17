// Ciclo de vida do roteador fora do aplicativo: auto-start no Windows e saida sem abrir o app.
// Nada aqui altera router.ps1. O roteador iniciado pelo app roda sem dono e sem ociosidade.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ZentraManager
{
    public static class RouterAutomation
    {
        public const string StopScriptName = "ZENTRA - Parar tudo.bat";
        public const string StartupScriptName = "zentra-router.bat";
        public const string TaskName = "ZENTRA Router";
        public const string TaskScriptName = "router-task.ps1";

        public static string DesktopFolder()
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        public static string StartupFolder()
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        }

        public static string RouterScriptPath()
        {
            return Path.Combine(Path.GetDirectoryName(AppPaths.RouterExe), "router.ps1");
        }

        // Conteudo do atalho de auto-start. Usa a mesma configuracao e a mesma pasta de dados do app.
        public static string BuildStartupScript(int port)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("@echo off\r\n");
            sb.Append("powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"");
            sb.Append(RouterScriptPath()).Append("\" -Port ").Append(port);
            sb.Append(" -ConfigPath \"").Append(AppPaths.ProvidersFile).Append("\"");
            sb.Append(" -DataDir \"").Append(AppPaths.DataFolder).Append("\"");
            sb.Append(" -WatchPid 0 -IdleMinutes 0");
            if (AppSettings.Current != null && AppSettings.Current.LogsEnabled) sb.Append(" -EnableLogging");
            sb.Append("\r\n");
            return sb.ToString();
        }

        // Conteudo do "Parar tudo": encerra o PowerShell do router.ps1 da porta configurada e
        // pergunta se o auto-start tambem deve ser desativado.
        // Nota: netstat/taskkill por porta NAO serve aqui; o HttpListener escuta via HTTP.sys
        // e aparece como PID 4 (System). Por isso filtramos a linha de comando do router.ps1.
        public static string BuildStopScript(int port)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("@echo off\r\n");
            sb.Append("title ZENTRA - Parar tudo\r\n");
            sb.Append("echo Parando o roteador do ZENTRA Manager...\r\n");
            sb.Append("powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"");
            sb.Append("Get-CimInstance Win32_Process -Filter 'Name=''powershell.exe''' | ");
            sb.Append("Where-Object { $_.ProcessId -ne $PID -and $_.CommandLine -like '*router.ps1*' -and $_.CommandLine -like '*-Port ").Append(port).Append(" *' } | ");
            sb.Append("ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }");
            sb.Append("\"\r\n");
            sb.Append("echo Roteador parado.\r\n");
            sb.Append("echo.\r\n");
            sb.Append("set /p DESATIVAR=\"Desativar o auto-start tambem? (S/N): \"\r\n");
            sb.Append("if /i \"%DESATIVAR%\"==\"S\" (\r\n");
            sb.Append("    schtasks /Delete /TN \"").Append(TaskName).Append("\" /F >nul 2>&1\r\n");
            sb.Append("    if exist \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\").Append(StartupScriptName).Append("\" (\r\n");
            sb.Append("        del \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\").Append(StartupScriptName).Append("\"\r\n");
            sb.Append("        echo Auto-start desativado.\r\n");
            sb.Append("    )\r\n");
            sb.Append(")\r\n");
            sb.Append("pause\r\n");
            return sb.ToString();
        }

        public static string PowershellPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\WindowsPowerShell\v1.0\powershell.exe");
        }

        public static string TaskScriptPath()
        {
            return Path.Combine(AppPaths.StateFolder, TaskScriptName);
        }

        private static string PsSingleQuote(string value)
        {
            return "'" + (value ?? "").Replace("'", "''") + "'";
        }

        // Guardiao executado pela tarefa "ZENTRA Router". Fica vivo enquanto o roteador
        // roda; se /health falhar (crash ou kill externo), sobe o router.ps1 oculto com a
        // mesma configuracao do app. Motivo: "zentra-router.exe start" devolve codigo 0
        // logo apos subir o roteador, e o RestartOnFailure do Task Scheduler sozinho nao
        // reinicia a tarefa quando o router.ps1 e encerrado depois.
        public static string BuildTaskScript(int port)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# ZENTRA Manager API - guardiao da tarefa agendada \"ZENTRA Router\".\r\n");
            sb.Append("# Gerado automaticamente; nao editar. Mantem o roteador no ar.\r\n");
            sb.Append("$ErrorActionPreference = 'SilentlyContinue'\r\n");
            sb.Append("$ps = ").Append(PsSingleQuote(PowershellPath())).Append("\r\n");
            sb.Append("$script = ").Append(PsSingleQuote(RouterScriptPath())).Append("\r\n");
            sb.Append("$config = ").Append(PsSingleQuote(AppPaths.ProvidersFile)).Append("\r\n");
            sb.Append("$data = ").Append(PsSingleQuote(AppPaths.DataFolder)).Append("\r\n");
            sb.Append("$port = ").Append(port).Append("\r\n");
            sb.Append("$url = 'http://127.0.0.1:' + $port + '/health'\r\n");
            string logging = (AppSettings.Current != null && AppSettings.Current.LogsEnabled) ? " -EnableLogging" : "";
            sb.Append("$child = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"' + $script + '\" -Port ' + $port + ' -ConfigPath \"' + $config + '\" -DataDir \"' + $data + '\" -WatchPid 0 -IdleMinutes 0").Append(logging).Append("'\r\n");
            sb.Append("while ($true) {\r\n");
            sb.Append("    $ok = $false\r\n");
            sb.Append("    try { $r = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 2; $ok = ($r.StatusCode -eq 200) } catch { $ok = $false }\r\n");
            sb.Append("    if (-not $ok) {\r\n");
            sb.Append("        Start-Process -FilePath $ps -ArgumentList $child -WindowStyle Hidden\r\n");
            sb.Append("        Start-Sleep -Seconds 8\r\n");
            sb.Append("    }\r\n");
            sb.Append("    Start-Sleep -Seconds 7\r\n");
            sb.Append("}\r\n");
            return sb.ToString();
        }

        // XML da tarefa agendada "ZENTRA Router": dispara no logon e o Task Scheduler
        // tenta subir de novo a cada 1 min (ate 999 vezes) se o processo morrer.
        public static string BuildTaskXml(string wrapperScript, int port)
        {
            string powershell = PowershellPath();
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n");
            sb.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n");
            sb.Append("  <RegistrationInfo>\r\n");
            sb.Append("    <Description>ZENTRA Manager API - router auto-start and restart on failure</Description>\r\n");
            sb.Append("  </RegistrationInfo>\r\n");
            sb.Append("  <Triggers>\r\n");
            sb.Append("    <LogonTrigger>\r\n      <Enabled>true</Enabled>\r\n    </LogonTrigger>\r\n");
            sb.Append("  </Triggers>\r\n");
            sb.Append("  <Principals>\r\n    <Principal id=\"Author\">\r\n      <LogonType>InteractiveToken</LogonType>\r\n      <RunLevel>LeastPrivilege</RunLevel>\r\n    </Principal>\r\n  </Principals>\r\n");
            sb.Append("  <Settings>\r\n");
            sb.Append("    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n");
            sb.Append("    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n");
            sb.Append("    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n");
            sb.Append("    <AllowHardTerminate>true</AllowHardTerminate>\r\n");
            sb.Append("    <StartWhenAvailable>true</StartWhenAvailable>\r\n");
            sb.Append("    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n");
            sb.Append("    <IdleSettings>\r\n      <StopOnIdleEnd>false</StopOnIdleEnd>\r\n      <RestartOnIdle>false</RestartOnIdle>\r\n    </IdleSettings>\r\n");
            sb.Append("    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n");
            sb.Append("    <Enabled>true</Enabled>\r\n");
            sb.Append("    <Hidden>false</Hidden>\r\n");
            sb.Append("    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n");
            sb.Append("    <WakeToRun>false</WakeToRun>\r\n");
            sb.Append("    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n");
            sb.Append("    <Priority>7</Priority>\r\n");
            sb.Append("    <RestartOnFailure>\r\n      <Interval>PT1M</Interval>\r\n      <Count>999</Count>\r\n    </RestartOnFailure>\r\n");
            sb.Append("  </Settings>\r\n");
            sb.Append("  <Actions Context=\"Author\">\r\n");
            sb.Append("    <Exec>\r\n");
            sb.Append("      <Command>").Append(XmlEscape(powershell)).Append("</Command>\r\n");
            sb.Append("      <Arguments>-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"").Append(XmlEscape(wrapperScript)).Append("\"</Arguments>\r\n");
            sb.Append("    </Exec>\r\n");
            sb.Append("  </Actions>\r\n");
            sb.Append("</Task>\r\n");
            return sb.ToString();
        }

        public static string BuildTaskXml(int port)
        {
            return BuildTaskXml(TaskScriptPath(), port);
        }

        private static string XmlEscape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
        }

        // Cria (enabled=true) ou remove (enabled=false) a tarefa agendada do Windows.
        // Usa schtasks com XML temporario; o arquivo e apagado logo depois.
        public static string ApplyTask(bool enabled, int port)
        {
            try
            {
                if (enabled)
                {
                    Directory.CreateDirectory(AppPaths.StateFolder);
                    string wrapper = TaskScriptPath();
                    File.WriteAllText(wrapper, BuildTaskScript(port), new UTF8Encoding(true));
                    string temp = Path.Combine(Path.GetTempPath(), "zentra-router-task-" + Guid.NewGuid().ToString("N") + ".xml");
                    try
                    {
                        File.WriteAllText(temp, BuildTaskXml(wrapper, port), Encoding.Unicode);
                        string result;
                        int code = RunSchtasks("/Create /XML \"" + temp + "\" /TN \"" + TaskName + "\" /F", out result);
                        if (code == 0)
                        {
                            Diagnostics.Record("router", "task_created", "scheduled task " + TaskName + " registered (restart on failure)");
                            return "ok";
                        }
                        Diagnostics.Record("router", "task_create_error", "schtasks exit=" + code + "; " + result);
                        return Diagnostics.Sanitize(result);
                    }
                    finally { try { File.Delete(temp); } catch { } }
                }
                string removed;
                int removeCode = RunSchtasks("/Delete /TN \"" + TaskName + "\" /F", out removed);
                try { if (File.Exists(TaskScriptPath())) File.Delete(TaskScriptPath()); } catch { }
                if (removeCode == 0)
                {
                    Diagnostics.Record("router", "task_deleted", "scheduled task " + TaskName + " removed");
                    return "ok";
                }
                // Tarefa ausente nao e erro: o objetivo (nao existir) ja esta cumprido.
                Diagnostics.Record("router", "task_delete_skipped", "schtasks exit=" + removeCode + "; " + removed);
                return "ok";
            }
            catch (Exception ex)
            {
                Diagnostics.Record("router", "task_error", ex.GetType().Name + ": " + ex.Message);
                return Diagnostics.Sanitize(ex.Message);
            }
        }

        private static int RunSchtasks(string arguments, out string output)
        {
            ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(15000))
                {
                    try { p.Kill(); } catch { }
                    output = "schtasks timeout";
                    return -1;
                }
                output = (stdout + " " + stderr).Trim();
                return p.ExitCode;
            }
        }

        public static string Apply(bool enabled, int port)
        {
            return Apply(enabled, port, DesktopFolder(), StartupFolder());
        }

        // enabled: cria o .bat de auto-start e o "Parar tudo" (ou atualiza o conteudo).
        // disabled: remove apenas o auto-start; o "Parar tudo" fica na area de trabalho.
        public static string Apply(bool enabled, int port, string desktopDir, string startupDir)
        {
            try
            {
                string stopPath = Path.Combine(desktopDir, StopScriptName);
                string startupPath = Path.Combine(startupDir, StartupScriptName);
                if (enabled)
                {
                    Directory.CreateDirectory(desktopDir);
                    Directory.CreateDirectory(startupDir);
                    File.WriteAllText(startupPath, BuildStartupScript(port), Encoding.ASCII);
                    File.WriteAllText(stopPath, BuildStopScript(port), Encoding.ASCII);
                    Diagnostics.Record("router", "autostart_enabled", "startup script and stop script created");
                    return "ok";
                }
                if (File.Exists(startupPath)) File.Delete(startupPath);
                Diagnostics.Record("router", "autostart_disabled", "startup script removed; stop script kept");
                return "ok";
            }
            catch (Exception ex)
            {
                Diagnostics.Record("router", "autostart_error", ex.GetType().Name + ": " + ex.Message);
                return Diagnostics.Sanitize(ex.Message);
            }
        }
    }
}
