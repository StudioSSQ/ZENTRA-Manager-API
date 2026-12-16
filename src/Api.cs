// Comunicacao com provedores: teste real e catalogo de modelos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public sealed class ResultadoTeste
    {
        public bool Ok;
        public int Codigo;
        public long Ms;
        public string Mensagem = "";
        public string Causa = "";
    }

    public static class ApiProbe
    {
        public static string EnvNamePara(string id)
        {
            string s = (id ?? "").ToUpperInvariant().Replace("-", "_").Replace(".", "_").Replace(" ", "_").Replace("/", "_");
            if (s.Length == 0) s = "PROVIDER";
            return "ZENTRA_" + s + "_KEY";
        }

        public static string ResolverUrl(string url)
        {
            if (url == null) return "";
            return Regex.Replace(url, @"\$\{([A-Z0-9_]+)\}", delegate(Match m)
            {
                string name = m.Groups[1].Value;
                string v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process);
                if (string.IsNullOrEmpty(v)) v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User);
                if (!string.IsNullOrEmpty(v) && Regex.IsMatch(name, "(?i)(KEY|TOKEN|SECRET|ACCOUNT_ID)")) Diagnostics.RememberSecret(v);
                return v ?? "";
            });
        }

        public static string LerChave(string keySource)
        {
            string value = "";
            if (string.IsNullOrEmpty(keySource)) return "";
            if (keySource == "kilo")
            {
                try
                {
                    string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\kilo\auth.json");
                    if (!File.Exists(p)) return "";
                    Dictionary<string, object> root = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(p, Encoding.UTF8)) as Dictionary<string, object>;
                    if (root == null || !root.ContainsKey("kilo")) return "";
                    Dictionary<string, object> kilo = root["kilo"] as Dictionary<string, object>;
                    if (kilo == null || !kilo.ContainsKey("access")) return "";
                    value = Convert.ToString(kilo["access"]);
                }
                catch { return ""; }
            }
            else if (keySource.StartsWith("env:", StringComparison.Ordinal))
            {
                string name = keySource.Substring(4);
                value = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process);
                if (string.IsNullOrEmpty(value)) value = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User);
            }
            Diagnostics.RememberSecret(value);
            return value ?? "";
        }

        private static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""); }

        public static ResultadoTeste Rodar(Provider p, int timeoutSeg)
        {
            ResultadoTeste r = new ResultadoTeste();
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                string url = ResolverUrl(p.BaseUrl);
                if (string.IsNullOrEmpty(url)) { r.Mensagem = I18n.T("empty_url"); r.Causa = r.Mensagem; return r; }
                if (url.IndexOf("${", StringComparison.Ordinal) >= 0 || url.IndexOf("}/", StringComparison.Ordinal) >= 0 && url.Contains("${"))
                {
                    r.Mensagem = I18n.T("unresolved_url"); r.Causa = r.Mensagem; return r;
                }

                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.ContentType = "application/json";
                req.Accept = "application/json";
                req.Proxy = null;
                req.Timeout = Math.Max(1, timeoutSeg) * 1000;
                req.ReadWriteTimeout = Math.Max(1, timeoutSeg) * 1000;
                req.ServicePoint.Expect100Continue = false;
                req.UserAgent = "ZENTRA-ManagerAPI/" + AppInfo.Versao;

                string key = LerChave(p.KeySource);
                if (!string.IsNullOrEmpty(key)) req.Headers.Add("Authorization", "Bearer " + key);
                if (p.Id == "openrouter" || p.Id == "kilo")
                {
                    req.Headers.Add("HTTP-Referer", "https://github.com/StudioSSQ");
                    req.Headers.Add("X-Title", AppInfo.Nome);
                }

                string body = "{\"model\":\"" + Esc(p.Model) + "\",\"messages\":[{\"role\":\"user\",\"content\":\"Reply with exactly: ok\"}],\"max_tokens\":16,\"stream\":false}";
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                req.ContentLength = bytes.Length;
                using (Stream s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    r.Codigo = (int)resp.StatusCode;
                    string text = ReadBody(resp);
                    sw.Stop(); r.Ms = sw.ElapsedMilliseconds;
                    r.Ok = r.Codigo >= 200 && r.Codigo < 300;
                    r.Mensagem = I18n.T("http_ms", r.Codigo, r.Ms) + (r.Ok ? " | " + FirstAnswer(text) : " | " + ErrorMessage(text));
                    r.Causa = r.Ok ? "" : ErrorMessage(text);
                    if (r.Codigo == 401 || r.Codigo == 403)
                        r.Mensagem = I18n.T("provider_key_invalid", r.Codigo) + " " + r.Mensagem;
                }
            }
            catch (WebException ex)
            {
                sw.Stop(); r.Ms = sw.ElapsedMilliseconds;
                HttpWebResponse error = ex.Response as HttpWebResponse;
                if (error != null)
                {
                    using (error)
                    {
                        r.Codigo = (int)error.StatusCode;
                        r.Causa = ErrorMessage(ReadBody(error));
                        r.Mensagem = I18n.T("http_ms", r.Codigo, r.Ms) + " | " + r.Causa;
                        if (r.Codigo == 401 || r.Codigo == 403)
                            r.Mensagem = I18n.T("provider_key_invalid", r.Codigo) + " " + r.Mensagem;
                    }
                }
                else
                {
                    r.Causa = ex.Status + ": " + ex.Message;
                    r.Mensagem = I18n.T("network_ms", r.Ms) + " | " + r.Causa;
                }
            }
            catch (Exception ex)
            {
                sw.Stop(); r.Ms = sw.ElapsedMilliseconds;
                r.Causa = ex.GetType().Name + ": " + ex.Message;
                r.Mensagem = r.Causa;
            }
            r.Mensagem = Diagnostics.Sanitize(r.Mensagem);
            r.Causa = Diagnostics.Sanitize(r.Causa);
            return r;
        }

        private static string ReadBody(WebResponse resp)
        {
            try
            {
                using (Stream st = resp.GetResponseStream())
                {
                    if (st == null) return "";
                    using (StreamReader sr = new StreamReader(st, Encoding.UTF8)) return sr.ReadToEnd();
                }
            }
            catch { return ""; }
        }

        private static string FirstAnswer(string json)
        {
            Match m = Regex.Match(json ?? "", "\"content\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (m.Success) return Diagnostics.Sanitize(m.Groups[1].Value.Replace("\\n", " ").Replace("\\\"", "\"").Trim());
            return "OK";
        }

        public static string ErrorMessage(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return "empty response";
            try
            {
                Dictionary<string, object> root = new JavaScriptSerializer().DeserializeObject(body) as Dictionary<string, object>;
                if (root != null)
                {
                    if (root.ContainsKey("error"))
                    {
                        Dictionary<string, object> err = root["error"] as Dictionary<string, object>;
                        if (err != null && err.ContainsKey("message")) return Diagnostics.Sanitize(Convert.ToString(err["message"]));
                        string simple = Convert.ToString(root["error"]);
                        if (!string.IsNullOrEmpty(simple)) return Diagnostics.Sanitize(simple);
                    }
                    if (root.ContainsKey("message")) return Diagnostics.Sanitize(Convert.ToString(root["message"]));
                }
            }
            catch { }
            string s = body.Replace("\r", " ").Replace("\n", " ").Trim();
            return Diagnostics.Sanitize(s.Length <= 500 ? s : s.Substring(0, 500) + "…");
        }
    }

    public sealed class ModelItem
    {
        public string Id = "";
        public string Nota = "";
        public ModelItem(string id, string nota) { Id = id; Nota = nota; }
        public override string ToString() { return string.IsNullOrEmpty(Nota) ? Id : Id + "   —   " + Nota; }
    }

    public sealed class ListaModelos
    {
        public List<ModelItem> Itens = new List<ModelItem>();
        public string Erro = "";
        public int Codigo;
        public bool Local;
    }

    public static class Modelos
    {
        private static readonly string[] CloudflareLocal = { "@cf/zai-org/glm-4.7-flash" };

        public static string UrlModelos(Provider p)
        {
            string url = ApiProbe.ResolverUrl(p.BaseUrl);
            if (string.IsNullOrEmpty(url)) return "";
            if (url.IndexOf("api.cloudflare.com", StringComparison.OrdinalIgnoreCase) >= 0)
                return Regex.Replace(url, @"/ai/v1/chat/completions.*$", "/ai/models/search?per_page=1000");
            if (url.IndexOf("text.pollinations.ai/openai", StringComparison.OrdinalIgnoreCase) >= 0)
                return "https://text.pollinations.ai/openai/models";
            if (url.IndexOf("/chat/completions", StringComparison.OrdinalIgnoreCase) >= 0)
                return Regex.Replace(url, @"/chat/completions.*$", "/models");
            if (url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) return url + "/models";
            return url;
        }

        private static bool Exclude(string id)
        {
            string s = id.ToLowerInvariant();
            return s.Contains("embedding") || s.Contains("-tts") || s.Contains("tts-") || s.Contains("imagen") ||
                s.Contains("veo") || s.Contains("whisper") || s.Contains("audio") || s.Contains("moderation") ||
                s.Contains("prompt-guard") || s.Contains("guard-2");
        }

        public static ListaModelos Listar(Provider p, int timeoutSeg)
        {
            ListaModelos r = new ListaModelos();
            string url = UrlModelos(p);
            if (string.IsNullOrEmpty(url)) { r.Erro = I18n.T("empty_url"); return r; }
            if (url.Contains("${")) { r.Erro = I18n.T("unresolved_url"); return r; }
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET"; req.Accept = "application/json"; req.Proxy = null;
                req.Timeout = timeoutSeg * 1000; req.ReadWriteTimeout = timeoutSeg * 1000;
                req.ServicePoint.Expect100Continue = false;
                req.UserAgent = "ZENTRA-ManagerAPI/" + AppInfo.Versao;
                string key = ApiProbe.LerChave(p.KeySource);
                if (!string.IsNullOrEmpty(key)) req.Headers.Add("Authorization", "Bearer " + key);
                if (p.Id == "openrouter" || p.Id == "kilo")
                {
                    req.Headers.Add("HTTP-Referer", "https://github.com/StudioSSQ");
                    req.Headers.Add("X-Title", AppInfo.Nome);
                }
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    r.Codigo = (int)resp.StatusCode;
                    Fill(r, ReadBody(resp));
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse error = ex.Response as HttpWebResponse;
                if (error != null)
                {
                    using (error)
                    {
                        r.Codigo = (int)error.StatusCode;
                        string body = ReadBody(error); Fill(r, body);
                        if (r.Itens.Count == 0) r.Erro = "HTTP " + r.Codigo + ": " + ApiProbe.ErrorMessage(body);
                    }
                }
                else r.Erro = ex.Status + ": " + ex.Message;
            }
            catch (Exception ex) { r.Erro = ex.GetType().Name + ": " + ex.Message; }

            if (r.Itens.Count == 0 && p.Id == "cloudflare")
            {
                foreach (string m in CloudflareLocal) r.Itens.Add(new ModelItem(m, "testado/tested"));
                r.Local = true;
            }
            r.Itens.Sort(delegate(ModelItem a, ModelItem b) { return string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase); });
            r.Erro = Diagnostics.Sanitize(r.Erro);
            return r;
        }

        private static void Fill(ListaModelos r, string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            Dictionary<string, object> root;
            try { root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; }
            catch { return; }
            if (root == null) return;
            object[] arr = null;
            if (root.ContainsKey("data")) arr = root["data"] as object[];
            else if (root.ContainsKey("models")) arr = root["models"] as object[];
            else if (root.ContainsKey("result")) arr = root["result"] as object[];
            if (arr == null) return;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                string id = d.ContainsKey("id") ? Convert.ToString(d["id"]) : (d.ContainsKey("name") ? Convert.ToString(d["name"]) : "");
                if (string.IsNullOrEmpty(id)) continue;
                if (id.StartsWith("models/", StringComparison.Ordinal)) id = id.Substring(7);
                if (Exclude(id) || !seen.Add(id)) continue;
                string note = id.IndexOf("free", StringComparison.OrdinalIgnoreCase) >= 0 ? (AppSettings.Current.Language == Idioma.Ingles ? "free" : "grátis") : "";
                r.Itens.Add(new ModelItem(id, note));
            }
        }

        private static string ReadBody(WebResponse resp)
        {
            try
            {
                using (Stream st = resp.GetResponseStream())
                {
                    if (st == null) return "";
                    using (StreamReader sr = new StreamReader(st, Encoding.UTF8)) return sr.ReadToEnd();
                }
            }
            catch { return ""; }
        }
    }
}
