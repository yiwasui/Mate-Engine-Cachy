using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace MateEngine.AI
{
    [Serializable]
    public struct AiChatMessage
    {
        public string role;
        public string content;

        public AiChatMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }

    /// <summary>OpenAI-compatible chat clients over the user's configured gateway (Magpie by default).</summary>
    public static class AiClient
    {
        public sealed class AiRequestException : Exception
        {
            public AiRequestException(string message) : base(message) { }
        }

        private sealed class SseDownloadHandler : DownloadHandlerScript
        {
            private readonly Action<string> onToken;
            private readonly List<byte> pending = new List<byte>(256);
            private readonly StringBuilder errorText = new StringBuilder();
            private bool finished;

            public string ErrorText { get { return errorText.ToString(); } }
            public bool Finished { get { return finished; } }

            public SseDownloadHandler(Action<string> onToken) : base(new byte[4096])
            {
                this.onToken = onToken;
            }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (data == null || dataLength <= 0) return true;
                for (int i = 0; i < dataLength; i++)
                {
                    byte b = data[i];
                    if (b == (byte)'\n')
                    {
                        HandleLine();
                    }
                    else if (b != (byte)'\r')
                    {
                        pending.Add(b);
                    }
                }
                return true;
            }

            private void HandleLine()
            {
                if (pending.Count == 0) return;
                string line = Encoding.UTF8.GetString(pending.ToArray());
                pending.Clear();
                if (line.StartsWith(":")) return;
                if (line.StartsWith("{") || (line.StartsWith("data:") == false && line.StartsWith("event:") == false))
                {
                    // Non-SSE body (usually an error payload): keep it for the failure message.
                    if (errorText.Length < 4096) errorText.Append(line);
                    return;
                }
                if (!line.StartsWith("data:")) return;
                string payload = line.Substring(5).Trim();
                if (payload.Length == 0) return;
                if (payload == "[DONE]")
                {
                    finished = true;
                    return;
                }
                try
                {
                    JObject obj = JObject.Parse(payload);
                    JToken error = obj["error"];
                    if (error != null && error.Type != JTokenType.Null)
                    {
                        if (errorText.Length < 4096) errorText.Append(error.ToString(Formatting.None));
                        return;
                    }
                    JArray choices = obj["choices"] as JArray;
                    if (choices == null || choices.Count == 0) return;
                    JObject delta = choices[0]["delta"] as JObject;
                    if (delta == null) return;
                    JToken content = delta["content"];
                    if (content != null && content.Type == JTokenType.String)
                    {
                        string text = (string)content;
                        if (!string.IsNullOrEmpty(text)) onToken?.Invoke(text);
                    }
                }
                catch (Exception)
                {
                    // A malformed chunk is ignored rather than ending the whole stream.
                }
            }

            protected override void CompleteContent()
            {
                HandleLine();
            }
        }

        /// <summary>Stream a chat completion, calling onToken for every content chunk.</summary>
        public static async Task ChatStream(AiChatMessage[] messages, Action<string> onToken,
            string model, CancellationToken cancellationToken = default)
        {
            AiConfig config = AiConfig.Load();
            string useModel = string.IsNullOrEmpty(model) ? config.model : model;
            if (string.IsNullOrEmpty(useModel))
                throw new AiRequestException("No AI model is selected. Pick one in Settings, or set model in ai.json.");

            string url = config.baseUrl.TrimEnd('/') + "/chat/completions";
            string body = BuildRequestBody(useModel, messages, true);

            using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.uploadHandler.contentType = "application/json";
                SseDownloadHandler handler = new SseDownloadHandler(onToken);
                request.downloadHandler = handler;
                request.SetRequestHeader("Accept", "text/event-stream");
                if (!string.IsNullOrEmpty(config.apiKey))
                    request.SetRequestHeader("Authorization", "Bearer " + config.apiKey);

                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                using (cancellationToken.Register(() =>
                {
                    if (request != null && !request.isDone)
                    {
                        try { request.Abort(); } catch { }
                    }
                }))
                {
                    while (!operation.isDone)
                    {
                        // The gateway can send [DONE] and keep the SSE connection open; the
                        // answer is complete at that point, so stop waiting for it to close.
                        if (handler.Finished) break;
                        cancellationToken.ThrowIfCancellationRequested();
                        await Task.Yield();
                    }
                }

                if (cancellationToken.IsCancellationRequested)
                    throw new OperationCanceledException("AI request cancelled", cancellationToken);

                if (handler.Finished)
                {
                    try { request.Abort(); } catch { }
                    return;
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    string detail = request.error;
                    if (string.IsNullOrEmpty(detail)) detail = "HTTP " + request.responseCode;
                    string bodyText = handler.ErrorText;
                    if (string.IsNullOrEmpty(bodyText) && request.downloadHandler != null)
                        bodyText = request.downloadHandler.text;
                    if (!string.IsNullOrEmpty(bodyText))
                        detail += ": " + Truncate(bodyText.Trim(), 300);
                    throw new AiRequestException("AI request failed (" + url + "): " + detail);
                }
            }
        }

        /// <summary>Non-streaming chat completion used for tests and short prompts; returns the full answer.</summary>
        public static async Task<string> Chat(AiChatMessage[] messages, string model = null)
        {
            AiConfig config = AiConfig.Load();
            string useModel = string.IsNullOrEmpty(model) ? config.model : model;
            if (string.IsNullOrEmpty(useModel))
                throw new AiRequestException("No AI model is selected. Pick one in Settings, or set model in ai.json.");

            string url = config.baseUrl.TrimEnd('/') + "/chat/completions";
            string body = BuildRequestBody(useModel, messages, false);

            using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.uploadHandler.contentType = "application/json";
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Accept", "application/json");
                if (!string.IsNullOrEmpty(config.apiKey))
                    request.SetRequestHeader("Authorization", "Bearer " + config.apiKey);

                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (!operation.isDone) await Task.Yield();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    string detail = request.error;
                    if (string.IsNullOrEmpty(detail)) detail = "HTTP " + request.responseCode;
                    string bodyText = request.downloadHandler != null ? request.downloadHandler.text : null;
                    if (!string.IsNullOrEmpty(bodyText))
                        detail += ": " + Truncate(bodyText.Trim(), 300);
                    throw new AiRequestException("AI request failed (" + url + "): " + detail);
                }

                return ParseCompletionText(request.downloadHandler.text);
            }
        }

        /// <summary>Model ids offered by the configured gateway, with display labels when provided.</summary>
        public static async Task<List<KeyValuePair<string, string>>> ListModels()
        {
            AiConfig config = AiConfig.Load();
            string url = config.baseUrl.TrimEnd('/') + "/models";
            List<KeyValuePair<string, string>> result = new List<KeyValuePair<string, string>>();

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.SetRequestHeader("Accept", "application/json");
                if (!string.IsNullOrEmpty(config.apiKey))
                    request.SetRequestHeader("Authorization", "Bearer " + config.apiKey);

                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (!operation.isDone) await Task.Yield();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    string detail = request.error;
                    if (string.IsNullOrEmpty(detail)) detail = "HTTP " + request.responseCode;
                    throw new AiRequestException("Could not list AI models (" + url + "): " + detail);
                }

                try
                {
                    JObject obj = JObject.Parse(request.downloadHandler.text);
                    JArray data = obj["data"] as JArray;
                    if (data != null)
                    {
                        foreach (JToken item in data)
                        {
                            JObject entry = item as JObject;
                            if (entry == null) continue;
                            JToken id = entry["id"];
                            if (id == null || id.Type != JTokenType.String) continue;
                            string value = (string)id;
                            if (string.IsNullOrEmpty(value)) continue;
                            string label = value;
                            JToken display = entry["display_name"];
                            if (display != null && display.Type == JTokenType.String && !string.IsNullOrEmpty((string)display))
                                label = (string)display;
                            else
                            {
                                JToken magpie = entry["magpie_label"];
                                if (magpie != null && magpie.Type == JTokenType.String && !string.IsNullOrEmpty((string)magpie))
                                    label = (string)magpie;
                            }
                            result.Add(new KeyValuePair<string, string>(value, label));
                        }
                    }
                }
                catch (Exception e)
                {
                    throw new AiRequestException("Could not read the AI model list: " + e.Message);
                }
            }

            return result;
        }

        private static string BuildRequestBody(string model, AiChatMessage[] messages, bool stream)
        {
            JObject root = new JObject();
            root["model"] = model;
            root["stream"] = stream;
            JArray arr = new JArray();
            if (messages != null)
            {
                foreach (AiChatMessage m in messages)
                {
                    if (m.content == null) continue;
                    JObject item = new JObject();
                    item["role"] = string.IsNullOrEmpty(m.role) ? "user" : m.role;
                    item["content"] = m.content;
                    arr.Add(item);
                }
            }
            root["messages"] = arr;
            return root.ToString(Formatting.None);
        }

        private static string ParseCompletionText(string json)
        {
            try
            {
                JObject obj = JObject.Parse(json);
                JArray choices = obj["choices"] as JArray;
                if (choices == null || choices.Count == 0) return string.Empty;
                JObject message = choices[0]["message"] as JObject;
                if (message == null) return string.Empty;
                JToken content = message["content"];
                return content != null && content.Type == JTokenType.String ? (string)content : string.Empty;
            }
            catch (Exception e)
            {
                throw new AiRequestException("Could not read the AI response: " + e.Message);
            }
        }

        private static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= max) return text;
            return text.Substring(0, max) + "…";
        }
    }
}
