// Limites de contexto/saida por modelo, persistidos em limits.json.
// C# 5 / .NET Framework 4. Leitura e escrita atomicas.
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
        public static string FilePath
        {
            get { return Path.Combine(AppPaths.DataFolder, "limits.json"); }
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
                        result[kv.Key] = kv.Value;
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
                data.models[kv.Key] = kv.Value;
            }
            string json = new JavaScriptSerializer().Serialize(data);
            AppSettings.AtomicWrite(FilePath, json);
        }
    }
}
