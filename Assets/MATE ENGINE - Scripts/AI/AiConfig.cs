using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MateEngine.AI
{
    /// <summary>
    /// The AI provider settings Mate Engine reads at runtime: the OpenAI-compatible base URL,
    /// key and model. Stored in ai.json next to ZomeAI.json so the Magpie agent plugin can read
    /// and write the same file (baseUrl, apiKey, model) without Mate Engine knowing about Magpie.
    /// </summary>
    public sealed class AiConfig
    {
        public const string FileName = "ai.json";
        public const string DefaultBaseUrl = "http://127.0.0.1:3425/v1";
        // Magpie's gateway token names the agent ("magpie-<id>"), so requests are attributed to
        // the "mateengine" agent row even before the Magpie plugin writes this file.
        public const string DefaultApiKey = "magpie-mateengine";
        public const string DefaultModel = "";

        public string baseUrl = DefaultBaseUrl;
        public string apiKey = DefaultApiKey;
        public string model = DefaultModel;

        private static readonly object FileLock = new object();

        public static string ConfigPath
        {
            get { return Path.Combine(Application.persistentDataPath, FileName); }
        }

        /// <summary>Read ai.json. A missing file is created with defaults; a legacy Ollama model
        /// from settings.json is migrated once so existing users keep their chat model.</summary>
        public static AiConfig Load()
        {
            AiConfig config = new AiConfig();
            string path = ConfigPath;
            bool exists = false;
            try
            {
                exists = File.Exists(path);
                if (exists)
                {
                    string json = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        JObject obj = JObject.Parse(json);
                        config.baseUrl = StringField(obj, "baseUrl", DefaultBaseUrl);
                        config.apiKey = StringField(obj, "apiKey", DefaultApiKey);
                        config.model = ModelField(obj);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AI] Failed to read " + path + ", using defaults: " + e.Message);
            }

            if (!exists)
            {
                config.model = ReadLegacyModel();
                config.Save();
            }

            config.baseUrl = NormalizeBaseUrl(config.baseUrl);
            if (config.model == null) config.model = DefaultModel;
            return config;
        }

        /// <summary>Persist the given model id, keeping baseUrl/apiKey and any extra keys in the file.</summary>
        public static void SetModel(string model)
        {
            AiConfig config = Load();
            string wanted = (model ?? string.Empty).Trim();
            if (config.model == wanted) return;
            config.model = wanted;
            config.Save();
        }

        /// <summary>Write this config to ai.json, preserving keys that are not ours.</summary>
        public void Save()
        {
            try
            {
                string path = ConfigPath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                lock (FileLock)
                {
                    JObject obj = null;
                    if (File.Exists(path))
                    {
                        try { obj = JObject.Parse(File.ReadAllText(path)); }
                        catch { obj = null; }
                    }
                    if (obj == null) obj = new JObject();

                    obj["baseUrl"] = baseUrl ?? DefaultBaseUrl;
                    obj["apiKey"] = apiKey ?? DefaultApiKey;
                    obj["model"] = model ?? DefaultModel;

                    string json = obj.ToString(Formatting.Indented);
                    string tempPath = path + ".tmp";
                    File.WriteAllText(tempPath, json);
                    try
                    {
                        if (File.Exists(path)) File.Replace(tempPath, path, null);
                        else File.Move(tempPath, path);
                    }
                    catch
                    {
                        File.Copy(tempPath, path, true);
                        File.Delete(tempPath);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AI] Failed to save ai.json: " + e.Message);
            }
        }

        /// <summary>Strip a trailing slash and add /v1 when the user only gave the gateway origin.</summary>
        public static string NormalizeBaseUrl(string url)
        {
            url = (url ?? string.Empty).Trim();
            if (url.Length == 0) return DefaultBaseUrl;
            if (url.IndexOf("://", StringComparison.Ordinal) < 0) url = "http://" + url;
            url = url.TrimEnd('/');

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                Debug.LogWarning("[AI] Invalid baseUrl '" + url + "', using " + DefaultBaseUrl);
                return DefaultBaseUrl;
            }

            string path = uri.AbsolutePath;
            if (string.IsNullOrEmpty(path) || path == "/") url += "/v1";
            return url;
        }

        private static string StringField(JObject obj, string name, string fallback)
        {
            JToken token = obj[name];
            if (token == null || token.Type == JTokenType.Null) return fallback;
            string value = token.Type == JTokenType.String ? (string)token : token.ToString();
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        private static string ModelField(JObject obj)
        {
            JToken token = obj["model"];
            if (token == null || token.Type == JTokenType.Null) return DefaultModel;
            if (token.Type == JTokenType.String) return ((string)token ?? string.Empty).Trim();
            // Tolerate {"id": "..."} in case another tool wrote the model as an object.
            JObject model = token as JObject;
            if (model != null) return StringField(model, "id", StringField(model, "name", DefaultModel)).Trim();
            return DefaultModel;
        }

        private static string ReadLegacyModel()
        {
            try
            {
                string legacyPath = Path.Combine(Application.persistentDataPath, "settings.json");
                if (!File.Exists(legacyPath)) return DefaultModel;
                JObject obj = JObject.Parse(File.ReadAllText(legacyPath));
                return StringField(obj, "ollamaModel", DefaultModel).Trim();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AI] Could not read legacy Ollama model: " + e.Message);
                return DefaultModel;
            }
        }
    }
}
