// Atualizacoes: manifesto com versao + SHA-256, instalacao fora da pasta de dados.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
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
                Diagnostics.Record("update", "installed", "program files replaced; user data preserved");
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
