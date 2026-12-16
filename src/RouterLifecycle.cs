// Ciclo de vida do roteador fora do aplicativo: auto-start no Windows e saida sem abrir o app.
// Nada aqui altera router.ps1. O roteador iniciado pelo app roda sem dono e sem ociosidade.
using System;
using System.IO;
using System.Text;

namespace ZentraManager
{
    public static class RouterAutomation
    {
        public const string StopScriptName = "ZENTRA - Parar tudo.bat";
        public const string StartupScriptName = "zentra-router.bat";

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
            sb.Append(" -WatchPid 0 -IdleMinutes 0\r\n");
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
            sb.Append("    if exist \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\").Append(StartupScriptName).Append("\" (\r\n");
            sb.Append("        del \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\").Append(StartupScriptName).Append("\"\r\n");
            sb.Append("        echo Auto-start desativado.\r\n");
            sb.Append("    )\r\n");
            sb.Append(")\r\n");
            sb.Append("pause\r\n");
            return sb.ToString();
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
