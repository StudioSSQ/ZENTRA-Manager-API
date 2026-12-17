// Comunicacao com provedores: teste real e catalogo de modelos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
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
        public string Name = "";
        public bool SupportsImages;
        public bool SupportsAudio;
        public bool SupportsVideo;
        public bool SupportsPdf;
        public bool SupportsTools;
        public bool Estimated;
        public int ContextLength;
        public int OutputLength;
        public ModelItem(string id, string nota) { Id = id; Nota = nota; Name = ""; }
        public string CapabilityList()
        {
            List<string> parts = new List<string>();
            parts.Add(I18n.T("cap_text"));
            if (SupportsImages) parts.Add(I18n.T("cap_image"));
            if (SupportsAudio) parts.Add(I18n.T("cap_audio"));
            if (SupportsVideo) parts.Add(I18n.T("cap_video"));
            if (SupportsPdf) parts.Add(I18n.T("cap_pdf"));
            if (SupportsTools) parts.Add(I18n.T("cap_tools"));
            return string.Join(", ", parts.ToArray());
        }
        public string ContextText { get { return ContextLength > 0 ? ContextLength.ToString("N0") : "-"; } }
        public override string ToString() { return string.IsNullOrEmpty(Nota) ? Id : Id + "   -   " + Nota; }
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
        private static readonly string[] ImageTokens = { "vision", "gemini", "gpt-4o", "gpt-4.1", "gpt-4.5", "gpt-5", "o1-", "o3-", "o4-", "claude", "llava", "pixtral", "qwen2-vl", "qwen2.5-vl", "qwen3-vl", "-vl", "vl-", "internvl", "minicpm-v", "phi-3.5-vision", "phi-4-multimodal", "gemma-3", "gemma3", "glm-4v", "glm-4.1v", "glm-4.5v", "glm-4.6v", "grok-2-vision", "grok-4", "mistral-small-3.1", "mistral-medium-3", "mistral-large-2", "molmo", "aya-vision", "deepseek-vl", "kimi-vl", "ernie-4.5-vl", "llama-3.2-11b-vision", "llama-3.2-90b-vision", "llama-4", "cogvlm", "idefics", "smolvlm", "granite-vision" };
        private static readonly string[] AudioTokens = { "gemini", "audio", "omni", "realtime" };
        private static readonly string[] VideoTokens = { "gemini", "qwen2.5-vl", "qwen3-vl", "internvl", "video" };
        private static readonly string[] PdfTokens = { "gemini", "claude", "gpt-4o", "gpt-4.1", "gpt-4.5", "gpt-5", "pdf", "mistral-ocr" };
        private static readonly string[] ToolTokens = { "gpt-", "gemini", "claude", "llama-3", "llama-4", "qwen", "mistral", "mixtral", "deepseek", "glm", "grok", "nemotron", "command-", "phi-", "gemma", "gpt-oss", "minimax", "ernie", "step-", "kimi", "hermes", "yi-", "codestral", "devstral", "sonar", "magistral", "granite", "ministral", "cogito", "seed-", "hunyuan" };

        public static string UrlModelos(Provider p)
        {
            string url = ApiProbe.ResolverUrl(p.BaseUrl);
            if (string.IsNullOrEmpty(url)) return "";
            if (url.IndexOf("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase) >= 0)
                return "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000";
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
            return s.Contains("embedding") || s.Contains("embed") || s.Contains("-tts") || s.Contains("tts-") || s.Contains("imagen") ||
                s.Contains("veo") || s.Contains("whisper") || s.Contains("audio") || s.Contains("moderation") ||
                s.Contains("prompt-guard") || s.Contains("guard-2") || s.Contains("rerank") || s.Contains("speech") ||
                s.Contains("transcribe") || s.Contains("realtime") || s.Contains("dall-e") || s.Contains("sora") ||
                s.Contains("flux") || s.Contains("stable-diffusion") || s.Contains("image-generation") || s.Contains("lyria") ||
                s.Contains("aqa");
        }

        public static ListaModelos Listar(Provider p, int timeoutSeg)
        {
            ListaModelos r = new ListaModelos();
            string url = UrlModelos(p);
            if (string.IsNullOrEmpty(url)) { r.Erro = I18n.T("empty_url"); return r; }
            if (url.Contains("${")) { r.Erro = I18n.T("unresolved_url"); return r; }
            string key = ApiProbe.LerChave(p.KeySource);
            int attempts = 0;
            while (true)
            {
                attempts++;
                r = new ListaModelos();
                bool retry = false;
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET"; req.Accept = "application/json"; req.Proxy = null;
                    req.Timeout = Math.Max(5, timeoutSeg) * 1000; req.ReadWriteTimeout = Math.Max(5, timeoutSeg) * 1000;
                    req.ServicePoint.Expect100Continue = false;
                    req.UserAgent = "ZENTRA-ManagerAPI/" + AppInfo.Versao;
                    if (!string.IsNullOrEmpty(key))
                    {
                        bool geminiNative = url.IndexOf("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            url.IndexOf("/v1beta/models", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (geminiNative) req.Headers.Add("x-goog-api-key", key);
                        else req.Headers.Add("Authorization", "Bearer " + key);
                    }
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
                    else
                    {
                        r.Erro = ex.Status + ": " + ex.Message;
                        if (attempts < 2) retry = true;
                    }
                }
                catch (Exception ex) { r.Erro = ex.GetType().Name + ": " + ex.Message; }
                if (!retry) break;
                Thread.Sleep(350);
            }

            if (r.Itens.Count == 0 && p.Id == "cloudflare")
            {
                foreach (string m in CloudflareLocal)
                {
                    ModelItem local = new ModelItem(m, "testado/tested");
                    ApplyHeuristics(local);
                    local.Estimated = true;
                    r.Itens.Add(local);
                }
                r.Local = true;
            }
            r.Itens.Sort(delegate(ModelItem a, ModelItem b) { return string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase); });
            if (r.Itens.Count == 0 && (r.Codigo == 401 || r.Codigo == 403) && !string.IsNullOrEmpty(r.Erro))
                r.Erro = I18n.T("provider_key_invalid", r.Codigo) + " " + r.Erro;
            r.Erro = Diagnostics.Sanitize(r.Erro);
            return r;
        }

        // Metodo publico para o autoteste validar a leitura do catalogo sem rede.
        public static ListaModelos ParseCatalog(string json)
        {
            ListaModelos r = new ListaModelos();
            Fill(r, json);
            r.Itens.Sort(delegate(ModelItem a, ModelItem b) { return string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase); });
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
                if (!SupportsGenerate(d)) continue;
                bool hasId = d.ContainsKey("id");
                string rawId = hasId ? Convert.ToString(d["id"]) : (d.ContainsKey("name") ? Convert.ToString(d["name"]) : "");
                if (string.IsNullOrEmpty(rawId)) continue;
                string id = rawId;
                if (id.StartsWith("models/", StringComparison.Ordinal)) id = id.Substring(7);
                if (Exclude(id) || !seen.Add(id)) continue;
                string friendly = "";
                if (d.ContainsKey("displayName")) friendly = Convert.ToString(d["displayName"]);
                else if (d.ContainsKey("display_name")) friendly = Convert.ToString(d["display_name"]);
                else if (hasId && d.ContainsKey("name"))
                {
                    string n = Convert.ToString(d["name"]);
                    if (!string.IsNullOrEmpty(n) && !n.StartsWith("models/", StringComparison.Ordinal) && !string.Equals(n, id, StringComparison.OrdinalIgnoreCase)) friendly = n;
                }
                ModelItem item = new ModelItem(id, "");
                item.Name = friendly ?? "";
                ReadCapabilities(d, item);
                if (id.IndexOf("free", StringComparison.OrdinalIgnoreCase) >= 0)
                    item.Nota = AppSettings.Current.Language == Idioma.Ingles ? "free" : "grátis";
                r.Itens.Add(item);
            }
        }

        private static bool SupportsGenerate(Dictionary<string, object> d)
        {
            object[] methods = d.ContainsKey("supportedGenerationMethods") ? d["supportedGenerationMethods"] as object[] : null;
            if (methods == null || methods.Length == 0) return true;
            foreach (object m in methods)
                if (string.Equals(Convert.ToString(m), "generateContent", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static Dictionary<string, object> Sub(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key)) return null;
            return d[key] as Dictionary<string, object>;
        }

        private static object[] Arr(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key)) return null;
            return d[key] as object[];
        }

        private static bool TryBool(Dictionary<string, object> d, string key, out bool value)
        {
            value = false;
            if (d == null || !d.ContainsKey(key) || d[key] == null) return false;
            object o = d[key];
            if (o is bool) { value = (bool)o; return true; }
            string s = Convert.ToString(o).Trim();
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1") { value = true; return true; }
            if (s.Equals("false", StringComparison.OrdinalIgnoreCase) || s == "0") { value = false; return true; }
            return false;
        }

        private static int IntField(Dictionary<string, object> d, params string[] keys)
        {
            if (d == null) return 0;
            foreach (string key in keys)
            {
                if (!d.ContainsKey(key) || d[key] == null) continue;
                int n;
                if (int.TryParse(Convert.ToString(d[key]), out n) && n > 0) return n;
            }
            return 0;
        }

        private static void ReadModalitiesArray(object[] arr, ref bool images, ref bool audio, ref bool video, ref bool pdf)
        {
            if (arr == null) return;
            foreach (object o in arr)
            {
                string t = (Convert.ToString(o) ?? "").Trim().ToLowerInvariant();
                if (t == "image" || t == "images" || t == "vision") images = true;
                else if (t == "audio") audio = true;
                else if (t == "video") video = true;
                else if (t == "pdf" || t == "file" || t == "files" || t == "document") pdf = true;
            }
        }

        private static void ReadModalityString(string text, ref bool images, ref bool audio, ref bool video, ref bool pdf)
        {
            if (string.IsNullOrEmpty(text)) return;
            string left = text;
            int arrow = left.IndexOf("->", StringComparison.Ordinal);
            if (arrow >= 0) left = left.Substring(0, arrow);
            foreach (string raw in left.Split('+'))
            {
                string t = raw.Trim().ToLowerInvariant();
                if (t == "image" || t == "images") images = true;
                else if (t == "audio") audio = true;
                else if (t == "video") video = true;
                else if (t == "pdf" || t == "file" || t == "files") pdf = true;
            }
        }

        private static bool ContainsAny(string s, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
                if (s.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static void ApplyHeuristics(ModelItem item)
        {
            string s = (item.Id ?? "").ToLowerInvariant();
            item.SupportsImages = ContainsAny(s, ImageTokens);
            item.SupportsAudio = ContainsAny(s, AudioTokens);
            item.SupportsVideo = ContainsAny(s, VideoTokens);
            item.SupportsPdf = ContainsAny(s, PdfTokens);
            item.SupportsTools = ContainsAny(s, ToolTokens);
        }

        // Deteccao automatica sem rede usada pelas capacidades por modelo do aplicativo
        // e como fallback do roteador quando capabilities.json ainda nao tem o modelo.
        public static ModelItem DetectCapabilities(string modelId)
        {
            ModelItem item = new ModelItem(modelId ?? "", "");
            ApplyHeuristics(item);
            item.Estimated = true;
            return item;
        }

        private static void ReadCapabilities(Dictionary<string, object> d, ModelItem item)
        {
            bool images = false, audio = false, video = false, pdf = false, tools = false;
            bool knownImages = false, knownAudio = false, knownVideo = false, knownPdf = false, knownTools = false;

            Dictionary<string, object> arch = Sub(d, "architecture");
            if (arch != null)
            {
                object[] inMods = Arr(arch, "input_modalities");
                if (inMods != null)
                {
                    ReadModalitiesArray(inMods, ref images, ref audio, ref video, ref pdf);
                    knownImages = knownAudio = knownVideo = knownPdf = true;
                }
                if (arch.ContainsKey("modality"))
                {
                    ReadModalityString(Convert.ToString(arch["modality"]), ref images, ref audio, ref video, ref pdf);
                    knownImages = knownAudio = knownVideo = knownPdf = true;
                }
            }

            if (d.ContainsKey("modalities"))
            {
                Dictionary<string, object> mod = d["modalities"] as Dictionary<string, object>;
                if (mod != null)
                {
                    object[] inMods = Arr(mod, "input");
                    if (inMods == null) inMods = Arr(mod, "input_modalities");
                    if (inMods != null)
                    {
                        ReadModalitiesArray(inMods, ref images, ref audio, ref video, ref pdf);
                        knownImages = knownAudio = knownVideo = knownPdf = true;
                    }
                }
                else
                {
                    object[] modArr = d["modalities"] as object[];
                    if (modArr != null)
                    {
                        ReadModalitiesArray(modArr, ref images, ref audio, ref video, ref pdf);
                        knownImages = knownAudio = knownVideo = knownPdf = true;
                    }
                }
            }

            object[] rootIn = Arr(d, "input_modalities");
            if (rootIn != null)
            {
                ReadModalitiesArray(rootIn, ref images, ref audio, ref video, ref pdf);
                knownImages = knownAudio = knownVideo = knownPdf = true;
            }

            if (d.ContainsKey("capabilities"))
            {
                Dictionary<string, object> caps = d["capabilities"] as Dictionary<string, object>;
                if (caps != null)
                {
                    bool b;
                    if (TryBool(caps, "vision", out b) || TryBool(caps, "image_input", out b) || TryBool(caps, "images", out b) || TryBool(caps, "image", out b))
                    { images = images || b; knownImages = true; }
                    if (TryBool(caps, "audio_input", out b) || TryBool(caps, "audio", out b))
                    { audio = audio || b; knownAudio = true; }
                    if (TryBool(caps, "video_input", out b) || TryBool(caps, "video", out b))
                    { video = video || b; knownVideo = true; }
                    if (TryBool(caps, "pdf_input", out b) || TryBool(caps, "pdf", out b) || TryBool(caps, "file_input", out b))
                    { pdf = pdf || b; knownPdf = true; }
                    if (TryBool(caps, "tools", out b) || TryBool(caps, "function_calling", out b) || TryBool(caps, "tool_calling", out b) || TryBool(caps, "tool_use", out b))
                    { tools = tools || b; knownTools = true; }
                }
                else
                {
                    object[] capArr = d["capabilities"] as object[];
                    if (capArr != null)
                    {
                        foreach (object o in capArr)
                        {
                            string t = (Convert.ToString(o) ?? "").Trim().ToLowerInvariant();
                            if (t == "vision" || t == "image" || t == "image_input") { images = true; knownImages = true; }
                            else if (t == "audio" || t == "audio_input") { audio = true; knownAudio = true; }
                            else if (t == "video" || t == "video_input") { video = true; knownVideo = true; }
                            else if (t == "pdf" || t == "file" || t == "pdf_input") { pdf = true; knownPdf = true; }
                            else if (t == "tools" || t == "tool_call" || t == "function_calling" || t == "tool_use") { tools = true; knownTools = true; }
                        }
                    }
                }
            }

            bool bv;
            if (TryBool(d, "supports_vision", out bv) || TryBool(d, "vision", out bv) || TryBool(d, "supports_images", out bv) || TryBool(d, "image_input", out bv))
            { images = images || bv; knownImages = true; }
            if (TryBool(d, "supports_audio", out bv) || TryBool(d, "audio_input", out bv))
            { audio = audio || bv; knownAudio = true; }
            if (TryBool(d, "supports_video", out bv) || TryBool(d, "video_input", out bv))
            { video = video || bv; knownVideo = true; }
            if (TryBool(d, "supports_pdf", out bv) || TryBool(d, "pdf_input", out bv))
            { pdf = pdf || bv; knownPdf = true; }
            if (TryBool(d, "supports_tools", out bv) || TryBool(d, "tool_call", out bv) || TryBool(d, "supports_functions", out bv) || TryBool(d, "function_calling", out bv))
            { tools = tools || bv; knownTools = true; }

            object[] paramsArr = Arr(d, "supported_parameters");
            if (paramsArr != null)
            {
                knownTools = true;
                foreach (object o in paramsArr)
                    if (string.Equals(Convert.ToString(o), "tools", StringComparison.OrdinalIgnoreCase)) { tools = true; break; }
            }

            int ctx = IntField(d, "context_length", "context_window", "max_context_length", "max_input_tokens", "inputTokenLimit", "contextWindow", "context");
            int outTok = IntField(d, "outputTokenLimit", "max_output_tokens", "max_completion_tokens", "output_length");
            Dictionary<string, object> top = Sub(d, "top_provider");
            if (top != null)
            {
                if (ctx <= 0) ctx = IntField(top, "context_length");
                if (outTok <= 0) outTok = IntField(top, "max_completion_tokens");
            }
            Dictionary<string, object> limits = Sub(d, "limits");
            if (limits != null)
            {
                if (ctx <= 0) ctx = IntField(limits, "context", "max_input_tokens");
                if (outTok <= 0) outTok = IntField(limits, "output", "max_output_tokens");
            }
            item.ContextLength = ctx;
            item.OutputLength = outTok;

            ModelItem heuristic = new ModelItem(item.Id, "");
            ApplyHeuristics(heuristic);
            item.SupportsImages = knownImages ? images : heuristic.SupportsImages;
            item.SupportsAudio = knownAudio ? audio : heuristic.SupportsAudio;
            item.SupportsVideo = knownVideo ? video : heuristic.SupportsVideo;
            item.SupportsPdf = knownPdf ? pdf : heuristic.SupportsPdf;
            item.SupportsTools = knownTools ? tools : heuristic.SupportsTools;
            item.Estimated = !(knownImages && knownAudio && knownVideo && knownPdf && knownTools);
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
