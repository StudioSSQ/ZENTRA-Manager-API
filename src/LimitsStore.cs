// Limites de contexto/saida por modelo, persistidos em limits.json.
// C# 5 / .NET Framework 4. Leitura e escrita atomicas.
// Valores ausentes ou invalidos caem no padrao do aplicativo (contexto 200000,
// saida 32768), nunca em "sem limite".
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace ZentraManager
{
    public sealed class ModelLimit
    {
        public int context;
        public int output;
    }

    public sealed class LimitsStoreData
    {
        public Dictionary<string, ModelLimit> models = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase);
    }

    public static class LimitsStore
    {
        public const int DefaultContext = 200000;
        public const int DefaultOutput = 32768;

        public static string FilePath
        {
            get { return Path.Combine(AppPaths.DataFolder, "limits.json"); }
        }

        // Converte qualquer valor <= 0 (ou ausente) no padrao efetivo.
        public static ModelLimit Resolve(ModelLimit stored)
        {
            ModelLimit ml = new ModelLimit();
            ml.context = stored != null && stored.context > 0 ? stored.context : DefaultContext;
            ml.output = stored != null && stored.output > 0 ? stored.output : DefaultOutput;
            return ml;
        }

        public static ModelLimit Resolve(int context, int output)
        {
            return Resolve(new ModelLimit { context = context, output = output });
        }

        // Limite efetivo de um modelo: o valor salvo em limits.json (normalizado)
        // ou, quando nao existe registro, o padrao do aplicativo.
        public static ModelLimit Effective(Dictionary<string, ModelLimit> models, string key)
        {
            ModelLimit stored = null;
            if (models != null && !string.IsNullOrEmpty(key)) models.TryGetValue(key, out stored);
            return Resolve(stored);
        }

        public static Dictionary<string, ModelLimit> Load()
        {
            Dictionary<string, ModelLimit> result = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(FilePath)) return result;
                string txt = File.ReadAllText(FilePath, System.Text.Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                LimitsStoreData data = ser.Deserialize<LimitsStoreData>(txt);
                if (data != null && data.models != null)
                {
                    foreach (KeyValuePair<string, ModelLimit> kv in data.models)
                    {
                        if (kv.Value == null) continue;
                        result[kv.Key] = Resolve(kv.Value);
                    }
                }
            }
            catch { }
            return result;
        }

        public static void Save(Dictionary<string, ModelLimit> models)
        {
            if (models == null) models = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase);
            LimitsStoreData data = new LimitsStoreData();
            data.models = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, ModelLimit> kv in models)
            {
                if (kv.Value == null) continue;
                data.models[kv.Key] = Resolve(kv.Value);
            }
            string json = new JavaScriptSerializer().Serialize(data);
            AppSettings.AtomicWrite(FilePath, json);
        }
    }
}
