// Modelo e persistencia de providers.json. Chaves reais nunca entram no JSON.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public sealed class Provider
    {
        public string Id = "";
        public string BaseUrl = "";
        public string Model = "";
        public string KeySource = "";
        // Capacidades declaradas do provedor. O roteador usa SupportsImages para
        // decidir quem pode receber uma requisicao com imagem; a tela de provedores
        // mostra as duas na coluna "Capacidades". Nada e' adivinhado em tempo de
        // execucao: o valor gravado aqui e' o que vale.
        public bool SupportsImages = false;
        public bool SupportsAudio = false;
        public bool SupportsVideo = false;
        public bool SupportsPdf = false;
        public bool SupportsTools = false;

        public bool HasAnyInput()
        {
            return SupportsImages || SupportsAudio || SupportsVideo || SupportsPdf;
        }

        public Provider Copy()
        {
            return new Provider
            {
                Id = Id, BaseUrl = BaseUrl, Model = Model, KeySource = KeySource,
                SupportsImages = SupportsImages, SupportsAudio = SupportsAudio, SupportsVideo = SupportsVideo,
                SupportsPdf = SupportsPdf, SupportsTools = SupportsTools
            };
        }

        // Padrao aplicado somente quando o provedor antigo ainda nao tem o campo
        // gravado no providers.json. Conservador de proposito: so o Gemini entra
        // como multimodal; os demais ficam texto ate o usuario marcar na tela.
        public static bool DefaultImages(string id)
        {
            return string.Equals(id, "gemini", StringComparison.OrdinalIgnoreCase);
        }
    }

    public sealed class Preset
    {
        public string Name;
        public string Id;
        public string Url;
        public string Model;
        public string DescriptionPt;
        public string DescriptionEn;
        public bool NoKey;
        public bool KiloLogin;

        public Preset(string name, string id, string url, string model, string pt, string en)
            : this(name, id, url, model, pt, en, false, false) { }

        public Preset(string name, string id, string url, string model, string pt, string en, bool noKey, bool kilo)
        {
            Name = name; Id = id; Url = url; Model = model; DescriptionPt = pt; DescriptionEn = en;
            NoKey = noKey; KiloLogin = kilo;
        }

        public string Description { get { return AppSettings.Current.Language == Idioma.Ingles ? DescriptionEn : DescriptionPt; } }
        public override string ToString() { return Name; }
    }

    public sealed class ConfigStore
    {
        public string Caminho = "";
        public int Porta = 8765;
        public int Timeout = 180;
        public List<Provider> Cadeia = new List<Provider>();
        public List<Provider> Desativados = new List<Provider>();
        public List<string> CooldownOrdem = new List<string>();
        public List<int> CooldownValor = new List<int>();
        // Cadeias nomeadas por especialidade: "code" -> [groq, kilo], "music" -> [...].
        // O cliente pede model: "code" e o roteador usa somente essa lista, na ordem.
        public Dictionary<string, List<string>> Cadeias = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        // Modo orquestrador (opt-in): quando ativo, o roteador escolhe primeiro
        // um provedor especializado na capacidade pedida (imagem, ferramentas,
        // cadeia nomeada) e, se ele falhar/esgotar, tenta outro provedor que
        // sirva antes de desistir. Desligado, a ordem classica e mantida.
        public bool OrchestratorEnabled = false;

        private static string Txt(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key]);
        }

        private static bool Bool(Dictionary<string, object> d, string key, bool fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToBoolean(d[key]); } catch { return fallback; }
        }

        private static List<Provider> ReadProviders(object raw)
        {
            List<Provider> list = new List<Provider>();
            object[] arr = raw as object[];
            if (arr == null) return list;
            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                string id = Txt(d, "id");
                list.Add(new Provider
                {
                    Id = id,
                    BaseUrl = Txt(d, "base_url"),
                    Model = Txt(d, "model"),
                    KeySource = Txt(d, "key_source"),
                    SupportsImages = Bool(d, "supports_images", Provider.DefaultImages(id)),
                    SupportsAudio = Bool(d, "supports_audio", false),
                    SupportsVideo = Bool(d, "supports_video", false),
                    SupportsPdf = Bool(d, "supports_pdf", false),
                    SupportsTools = Bool(d, "supports_tools", false)
                });
            }
            return list;
        }

        private static Dictionary<string, List<string>> ReadChains(object raw)
        {
            Dictionary<string, List<string>> map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, object> obj = raw as Dictionary<string, object>;
            if (obj == null) return map;
            foreach (KeyValuePair<string, object> kv in obj)
            {
                string name = (kv.Key ?? "").Trim().ToLowerInvariant();
                object[] arr = kv.Value as object[];
                if (name.Length == 0 || arr == null) continue;
                List<string> ids = new List<string>();
                foreach (object item in arr)
                {
                    if (item == null) continue;
                    string id = Convert.ToString(item).Trim();
                    if (id.Length > 0 && !ids.Contains(id)) ids.Add(id);
                }
                if (ids.Count > 0) map[name] = ids;
            }
            return map;
        }

        // Carrega de forma tolerante a falhas: se o JSON estiver corrompido, tenta
        // a copia .previous gerada por AtomicWrite, guarda o arquivo invalido como
        // .corrupt-<data> (nunca apaga o original) e, em ultimo caso, devolve uma
        // configuracao padrao para o aplicativo ainda abrir. Registra o motivo em
        // Diagnostics (em memoria; em disco so com logs ligados).
        public static ConfigStore CreateDefault(string path)
        {
            ConfigStore c = new ConfigStore();
            c.Caminho = path;
            c.DefaultCooldowns();
            return c;
        }

        public static ConfigStore Carregar(string path)
        {
            if (!File.Exists(path)) return CreateDefault(path);
            try { return CarregarArquivo(path); }
            catch (Exception ex)
            {
                Diagnostics.Record("config", "load_failed", ex.GetType().Name + ": " + ex.Message);
                try
                {
                    string corrupt = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    File.Copy(path, corrupt, true);
                    Diagnostics.Record("config", "corrupt_backed_up", Path.GetFileName(corrupt));
                }
                catch (Exception ex3)
                {
                    Diagnostics.Record("config", "corrupt_backup_failed", ex3.GetType().Name);
                }
                string previous = path + ".previous";
                if (File.Exists(previous))
                {
                    try
                    {
                        ConfigStore recovered = CarregarArquivo(previous);
                        recovered.Caminho = path;
                        Diagnostics.Record("config", "recovered_from_previous", "providers.json");
                        return recovered;
                    }
                    catch (Exception ex2)
                    {
                        Diagnostics.Record("config", "previous_failed", ex2.GetType().Name + ": " + ex2.Message);
                    }
                }
                ConfigStore safe = CreateDefault(path);
                return safe;
            }
        }

        private static ConfigStore CarregarArquivo(string path)
        {
            ConfigStore c = new ConfigStore();
            c.Caminho = path;
            c.DefaultCooldowns();
            string text = File.ReadAllText(path, Encoding.UTF8);
            Dictionary<string, object> root = new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>;
            if (root == null) throw new InvalidDataException("providers.json root must be an object");
            if (root.ContainsKey("port")) c.Porta = Convert.ToInt32(root["port"]);
            if (root.ContainsKey("request_timeout_seconds")) c.Timeout = Convert.ToInt32(root["request_timeout_seconds"]);
            if (root.ContainsKey("chain")) c.Cadeia = ReadProviders(root["chain"]);
            if (root.ContainsKey("disabled")) c.Desativados = ReadProviders(root["disabled"]);
            if (root.ContainsKey("chains")) c.Cadeias = ReadChains(root["chains"]);
            c.OrchestratorEnabled = Bool(root, "orchestrator_enabled", false);
            if (root.ContainsKey("cooldown_seconds"))
            {
                Dictionary<string, object> cd = root["cooldown_seconds"] as Dictionary<string, object>;
                if (cd != null)
                {
                    c.CooldownOrdem.Clear(); c.CooldownValor.Clear();
                    foreach (KeyValuePair<string, object> kv in cd)
                    {
                        c.CooldownOrdem.Add(kv.Key);
                        c.CooldownValor.Add(Convert.ToInt32(kv.Value));
                    }
                }
            }
            return c;
        }

        private void DefaultCooldowns()
        {
            string[] keys = { "429", "401", "402", "403", "400", "404", "5xx", "timeout", "network" };
            int[] values = { 300, 3600, 3600, 3600, 600, 600, 120, 120, 120 };
            for (int i = 0; i < keys.Length; i++) { CooldownOrdem.Add(keys[i]); CooldownValor.Add(values[i]); }
        }

        private static string Esc(string s)
        {
            if (s == null) return "";
            StringBuilder b = new StringBuilder();
            foreach (char ch in s)
            {
                if (ch == '\\') b.Append("\\\\");
                else if (ch == '"') b.Append("\\\"");
                else if (ch == '\n') b.Append("\\n");
                else if (ch == '\r') b.Append("\\r");
                else if (ch == '\t') b.Append("\\t");
                else if (ch < 32) b.Append("\\u").Append(((int)ch).ToString("x4"));
                else b.Append(ch);
            }
            return b.ToString();
        }

        private static void WriteList(StringBuilder sb, string name, List<Provider> list, bool comma)
        {
            sb.Append("  \"").Append(name).Append("\": [");
            if (list.Count == 0) sb.Append("]").Append(comma ? "," : "").Append("\r\n");
            else
            {
                sb.Append("\r\n");
                for (int i = 0; i < list.Count; i++)
                {
                    Provider p = list[i];
                    sb.Append("    { \"id\": \"").Append(Esc(p.Id)).Append("\", ");
                    sb.Append("\"base_url\": \"").Append(Esc(p.BaseUrl)).Append("\", ");
                    sb.Append("\"model\": \"").Append(Esc(p.Model)).Append("\", ");
                    sb.Append("\"key_source\": \"").Append(Esc(p.KeySource)).Append("\", ");
                    sb.Append("\"supports_images\": ").Append(p.SupportsImages ? "true" : "false").Append(", ");
                    sb.Append("\"supports_audio\": ").Append(p.SupportsAudio ? "true" : "false").Append(", ");
                    sb.Append("\"supports_video\": ").Append(p.SupportsVideo ? "true" : "false").Append(", ");
                    sb.Append("\"supports_pdf\": ").Append(p.SupportsPdf ? "true" : "false").Append(", ");
                    sb.Append("\"supports_tools\": ").Append(p.SupportsTools ? "true" : "false").Append(" }");
                    if (i < list.Count - 1) sb.Append(",");
                    sb.Append("\r\n");
                }
                sb.Append("  ]").Append(comma ? "," : "").Append("\r\n");
            }
        }

        private static void WriteChains(StringBuilder sb, Dictionary<string, List<string>> map, bool comma)
        {
            sb.Append("  \"chains\": {");
            if (map == null || map.Count == 0) sb.Append("}").Append(comma ? "," : "").Append("\r\n");
            else
            {
                List<string> names = new List<string>(map.Keys);
                names.Sort(StringComparer.OrdinalIgnoreCase);
                sb.Append("\r\n");
                for (int i = 0; i < names.Count; i++)
                {
                    List<string> ids = map[names[i]];
                    sb.Append("    \"").Append(Esc(names[i])).Append("\": [");
                    for (int j = 0; j < ids.Count; j++)
                    {
                        if (j > 0) sb.Append(", ");
                        sb.Append("\"").Append(Esc(ids[j])).Append("\"");
                    }
                    sb.Append("]");
                    if (i < names.Count - 1) sb.Append(",");
                    sb.Append("\r\n");
                }
                sb.Append("  }").Append(comma ? "," : "").Append("\r\n");
            }
        }

        public string GerarJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n");
            sb.Append("  \"port\": ").Append(Porta).Append(",\r\n");
            WriteList(sb, "chain", Cadeia, true);
            WriteList(sb, "disabled", Desativados, true);
            WriteChains(sb, Cadeias, true);
            sb.Append("  \"orchestrator_enabled\": ").Append(OrchestratorEnabled ? "true" : "false").Append(",\r\n");
            sb.Append("  \"cooldown_seconds\": {\r\n");
            for (int i = 0; i < CooldownOrdem.Count; i++)
            {
                sb.Append("    \"").Append(Esc(CooldownOrdem[i])).Append("\": ").Append(CooldownValor[i]);
                if (i < CooldownOrdem.Count - 1) sb.Append(",");
                sb.Append("\r\n");
            }
            sb.Append("  },\r\n");
            sb.Append("  \"request_timeout_seconds\": ").Append(Timeout).Append("\r\n");
            sb.Append("}\r\n");
            return sb.ToString();
        }

        public void Salvar()
        {
            if (string.IsNullOrEmpty(Caminho)) throw new InvalidOperationException("providers path is empty");
            AppSettings.AtomicWrite(Caminho, GerarJson());
        }

        public bool Equivalent(ConfigStore other)
        {
            if (other == null || Porta != other.Porta || Timeout != other.Timeout) return false;
            if (OrchestratorEnabled != other.OrchestratorEnabled) return false;
            if (!SameProviders(Cadeia, other.Cadeia) || !SameProviders(Desativados, other.Desativados)) return false;
            if (CooldownOrdem.Count != other.CooldownOrdem.Count || CooldownValor.Count != other.CooldownValor.Count) return false;
            for (int i = 0; i < CooldownOrdem.Count; i++)
                if (CooldownOrdem[i] != other.CooldownOrdem[i] || CooldownValor[i] != other.CooldownValor[i]) return false;
            if (!SameChains(Cadeias, other.Cadeias)) return false;
            return true;
        }

        private static bool SameChains(Dictionary<string, List<string>> a, Dictionary<string, List<string>> b)
        {
            if (a == null) a = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (b == null) b = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (a.Count != b.Count) return false;
            foreach (KeyValuePair<string, List<string>> kv in a)
            {
                List<string> other;
                if (!b.TryGetValue(kv.Key, out other)) return false;
                if (other == null || other.Count != kv.Value.Count) return false;
                for (int i = 0; i < kv.Value.Count; i++)
                    if (!string.Equals(kv.Value[i], other[i], StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        private static bool SameProviders(List<Provider> a, List<Provider> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].Id != b[i].Id || a[i].BaseUrl != b[i].BaseUrl || a[i].Model != b[i].Model || a[i].KeySource != b[i].KeySource
                    || a[i].SupportsImages != b[i].SupportsImages || a[i].SupportsAudio != b[i].SupportsAudio
                    || a[i].SupportsVideo != b[i].SupportsVideo || a[i].SupportsPdf != b[i].SupportsPdf
                    || a[i].SupportsTools != b[i].SupportsTools) return false;
            return true;
        }
    }
}
