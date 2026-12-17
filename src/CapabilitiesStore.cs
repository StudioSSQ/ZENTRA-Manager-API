// Capacidades de entrada/ferramentas por modelo, persistidas em capabilities.json.
// C# 5 / .NET Framework 4. Leitura e escrita atomicas.
// Quando o modelo ainda nao tem registro explicito, as capacidades sao detectadas
// automaticamente pelo nome (mesmas heuristicas do catalogo de modelos) e tambem
// aproveitam os campos legados supports_* gravados em providers.json.
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public sealed class ModelCapabilities
    {
        public bool images;
        public bool audio;
        public bool video;
        public bool pdf;
        public bool tools;

        public ModelCapabilities Copy()
        {
            return new ModelCapabilities
            {
                images = images, audio = audio, video = video, pdf = pdf, tools = tools
            };
        }

        public bool HasAnyInput()
        {
            return images || audio || video || pdf;
        }

        public bool HasAny()
        {
            return images || audio || video || pdf || tools;
        }
    }

    public sealed class CapabilitiesStoreData
    {
        public Dictionary<string, ModelCapabilities> models = new Dictionary<string, ModelCapabilities>(StringComparer.OrdinalIgnoreCase);
    }

    public static class CapabilitiesStore
    {
        public static string FilePath
        {
            get { return Path.Combine(AppPaths.DataFolder, "capabilities.json"); }
        }

        public static ModelCapabilities Normalize(ModelCapabilities c)
        {
            return c == null ? new ModelCapabilities() : c.Copy();
        }

        public static ModelCapabilities FromProvider(Provider p)
        {
            if (p == null) return new ModelCapabilities();
            return new ModelCapabilities
            {
                images = p.SupportsImages,
                audio = p.SupportsAudio,
                video = p.SupportsVideo,
                pdf = p.SupportsPdf,
                tools = p.SupportsTools
            };
        }

        public static void ApplyToProvider(ModelCapabilities c, Provider p)
        {
            if (p == null || c == null) return;
            p.SupportsImages = c.images;
            p.SupportsAudio = c.audio;
            p.SupportsVideo = c.video;
            p.SupportsPdf = c.pdf;
            p.SupportsTools = c.tools;
        }

        // Deteccao automatica pelo nome do modelo (heuristica compartilhada com o catalogo).
        public static ModelCapabilities AutoDetect(string modelId, string fallbackId)
        {
            string key = !string.IsNullOrWhiteSpace(modelId) ? modelId : (fallbackId ?? "");
            ModelItem item = Modelos.DetectCapabilities(key);
            return new ModelCapabilities
            {
                images = item.SupportsImages,
                audio = item.SupportsAudio,
                video = item.SupportsVideo,
                pdf = item.SupportsPdf,
                tools = item.SupportsTools
            };
        }

        // Valor efetivo: registro salvo para o modelo (ou id alternativo), senao
        // deteccao automatica combinada com os campos legados do provedor.
        public static ModelCapabilities Effective(Dictionary<string, ModelCapabilities> models, string key, string fallbackKey, ModelCapabilities legacy)
        {
            ModelCapabilities stored = null;
            if (models != null)
            {
                if (!string.IsNullOrEmpty(key)) models.TryGetValue(key, out stored);
                if (stored == null && !string.IsNullOrEmpty(fallbackKey)) models.TryGetValue(fallbackKey, out stored);
            }
            if (stored != null) return stored.Copy();

            ModelCapabilities detected = AutoDetect(key, fallbackKey);
            if (legacy != null)
            {
                if (legacy.images) detected.images = true;
                if (legacy.audio) detected.audio = true;
                if (legacy.video) detected.video = true;
                if (legacy.pdf) detected.pdf = true;
                if (legacy.tools) detected.tools = true;
            }
            return detected;
        }

        public static ModelCapabilities Effective(Dictionary<string, ModelCapabilities> models, string key, string fallbackKey)
        {
            return Effective(models, key, fallbackKey, null);
        }

        public static ModelCapabilities EffectiveForProvider(Dictionary<string, ModelCapabilities> models, Provider p)
        {
            if (p == null) return new ModelCapabilities();
            // O store e' por modelo; o id do provedor fica como chave alternativa
            // para modelos antigos ou aliases com o mesmo nome do provedor.
            return Effective(models, p.Model, p.Id, FromProvider(p));
        }

        public static ModelCapabilities EffectiveForProvider(Provider p)
        {
            if (p == null) return new ModelCapabilities();
            return EffectiveForProvider(Load(), p);
        }

        // Atualiza os campos supports_* de provedores (cadeia e desativados) com o
        // valor efetivo do store, mantendo o providers.json coerente para o roteador.
        public static void ApplyToConfig(ConfigStore cfg)
        {
            ApplyToConfig(cfg, null);
        }

        public static void ApplyToConfig(ConfigStore cfg, Dictionary<string, ModelCapabilities> models)
        {
            if (cfg == null) return;
            if (models == null) models = Load();
            if (cfg.Cadeia != null)
                foreach (Provider p in cfg.Cadeia)
                    if (p != null) ApplyToProvider(EffectiveForProvider(models, p), p);
            if (cfg.Desativados != null)
                foreach (Provider p in cfg.Desativados)
                    if (p != null) ApplyToProvider(EffectiveForProvider(models, p), p);
        }

        public static Dictionary<string, ModelCapabilities> Load()
        {
            Dictionary<string, ModelCapabilities> result = new Dictionary<string, ModelCapabilities>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(FilePath)) return result;
                string txt = File.ReadAllText(FilePath, System.Text.Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                CapabilitiesStoreData data = ser.Deserialize<CapabilitiesStoreData>(txt);
                if (data != null && data.models != null)
                {
                    foreach (KeyValuePair<string, ModelCapabilities> kv in data.models)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                        result[kv.Key] = Normalize(kv.Value);
                    }
                }
            }
            catch { }
            return result;
        }

        public static void Save(Dictionary<string, ModelCapabilities> models)
        {
            if (models == null) models = new Dictionary<string, ModelCapabilities>(StringComparer.OrdinalIgnoreCase);
            CapabilitiesStoreData data = new CapabilitiesStoreData();
            data.models = new Dictionary<string, ModelCapabilities>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, ModelCapabilities> kv in models)
            {
                if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value == null) continue;
                data.models[kv.Key] = Normalize(kv.Value);
            }
            string json = new JavaScriptSerializer().Serialize(data);
            AppSettings.AtomicWrite(FilePath, json);
        }
    }
}
