using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace MateEngine.AI
{
    /// <summary>
    /// Chat history for the AI buddy. The file format stays the same as the old Ollama module
    /// (ZomeAI.json with {"chat":[...]} plus ZomeAI_prompt.txt) so existing conversations and
    /// the system prompt keep working after the provider switch.
    /// </summary>
    [Serializable]
    public class AiChatListWrapper
    {
        public List<AiChatMessage> chat;
    }

    public static class AiChat
    {
        public static List<AiChatMessage> History;
        private static int historyLimit = 8;
        private static readonly object SaveLock = new object();

        public static string PlayerName = "user";
        public static string AiName = "assistant";

        public static string HistoryPath
        {
            get { return Path.Combine(Application.persistentDataPath, "ZomeAI.json"); }
        }

        public static string PromptPath
        {
            get { return Path.Combine(Application.persistentDataPath, "ZomeAI_prompt.txt"); }
        }

        public static int HistoryLimit
        {
            get { return historyLimit; }
            set { historyLimit = Mathf.Max(2, value); }
        }

        public static void InitChat(int limit = 8, string systemPrompt = null)
        {
            if (History == null) History = new List<AiChatMessage>();
            else History.Clear();
            historyLimit = Mathf.Max(2, limit);
            if (!string.IsNullOrEmpty(systemPrompt)) SetSystemPrompt(systemPrompt);
        }

        public static bool HasSystemPrompt()
        {
            return History != null && History.Count > 0 && History[0].role == "system";
        }

        public static void SetSystemPrompt(string system)
        {
            if (History == null) History = new List<AiChatMessage>();
            if (HasSystemPrompt()) History[0] = new AiChatMessage("system", system);
            else History.Insert(0, new AiChatMessage("system", system));
        }

        public static string GetSystemPrompt()
        {
            return HasSystemPrompt() ? History[0].content : null;
        }

        public static void RemoveSystemPrompt()
        {
            if (HasSystemPrompt()) History.RemoveAt(0);
        }

        /// <summary>Messages to send to the API: the history, optionally capped to the last N entries.</summary>
        public static AiChatMessage[] MessagesForRequest(int maxMessages)
        {
            if (History == null) return new AiChatMessage[0];
            int start = 0;
            if (maxMessages > 0 && History.Count > maxMessages)
            {
                start = History.Count - maxMessages;
                if (HasSystemPrompt() && start > 0) start--;
            }
            List<AiChatMessage> messages = new List<AiChatMessage>(History.Count - start);
            for (int i = start; i < History.Count; i++)
                messages.Add(History[i]);
            return messages.ToArray();
        }

        /// <summary>Trim old turns while keeping the system prompt (when present).</summary>
        public static void TrimHistory()
        {
            if (History == null) return;
            bool system = HasSystemPrompt();
            int limit = historyLimit + (system ? 1 : 0);
            while (History.Count > limit)
                History.RemoveAt(system ? 1 : 0);
        }

        public static void AddPlayerMessage(string content)
        {
            if (History == null) History = new List<AiChatMessage>();
            History.Add(new AiChatMessage(PlayerName, content ?? string.Empty));
        }

        public static void AddAssistantMessage(string content)
        {
            if (History == null) History = new List<AiChatMessage>();
            History.Add(new AiChatMessage(AiName, content ?? string.Empty));
        }

        /// <summary>Remove a dangling player message (used when a request fails or is cancelled with no reply).</summary>
        public static void RemoveDanglingPlayerMessage()
        {
            if (History == null || History.Count == 0) return;
            int last = History.Count - 1;
            if (History[last].role == PlayerName) History.RemoveAt(last);
        }

        public static int LoadChatHistory(string fileName = null, int limit = 100)
        {
            if (string.IsNullOrEmpty(fileName)) fileName = HistoryPath;

            if (!File.Exists(fileName))
            {
                InitChat(limit);
                Debug.LogWarning("[AI] Chat history \"" + fileName + "\" does not exist; starting a new conversation");
                return 0;
            }

            AiChatListWrapper wrapper = null;
            try
            {
                string json = File.ReadAllText(fileName);
                wrapper = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<AiChatListWrapper>(json);
            }
            catch (Exception e)
            {
                Debug.LogError("[AI] Failed to parse chat history \"" + fileName + "\": " + e.Message);
            }

            if (wrapper == null || wrapper.chat == null)
            {
                Debug.LogWarning("[AI] Chat history \"" + fileName + "\" is empty/corrupt; starting a new conversation");
                InitChat(limit);
                return 0;
            }

            History = wrapper.chat;
            historyLimit = Mathf.Max(2, limit);

            bool system = HasSystemPrompt();
            int keep = historyLimit + (system ? 1 : 0);
            while (History.Count > keep) History.RemoveAt(system ? 1 : 0);

            return History.Count;
        }

        public static void SaveChatHistory(string fileName = null)
        {
            if (string.IsNullOrEmpty(fileName)) fileName = HistoryPath;
            if (History == null || History.Count == 0) return;
            WriteHistory(fileName, BuildHistoryJson());
        }

        public static void SaveChatHistoryAsync(string fileName = null)
        {
            if (string.IsNullOrEmpty(fileName)) fileName = HistoryPath;
            if (History == null || History.Count == 0) return;

            string json = BuildHistoryJson();
            string target = fileName;
            Task.Run(() =>
            {
                try { WriteHistory(target, json); }
                catch (Exception e) { Debug.LogWarning("[AI] Async history save failed: " + e.Message); }
            });
        }

        private static string BuildHistoryJson()
        {
            bool system = HasSystemPrompt();
            int first = system ? 1 : 0;
            return JsonUtility.ToJson(new AiChatListWrapper
            {
                chat = History.GetRange(first, History.Count - first)
            });
        }

        private static void WriteHistory(string fileName, string json)
        {
            lock (SaveLock)
            {
                string tempPath = fileName + ".tmp";
                File.WriteAllText(tempPath, json);
                try
                {
                    if (File.Exists(fileName)) File.Replace(tempPath, fileName, null);
                    else File.Move(tempPath, fileName);
                }
                catch
                {
                    File.Copy(tempPath, fileName, true);
                    File.Delete(tempPath);
                }
            }
        }
    }
}
