using System;
using UnityEngine;
using System.Collections.Generic;
using MateEngine.AI;
using UnityEngine.UI;
using System.Collections;
using System.IO;
using System.Linq;
using System.Collections.Concurrent;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LLMUnitySamples;
using TMPro;

public class ChatOllama : MonoBehaviour
{
    [Header("Containers")]
    public Transform chatContainer;         
    public Transform inputContainer;        

    [Header("Colors & Font")]
    public Color playerColor = new Color32(81, 164, 81, 255);
    public Color aiColor = new Color32(29, 29, 73, 255);
    public Color fontColor = Color.white;
    public Font font;
    public int fontSize = 16;

    [Header("Bubble Layout")]
    public int bubbleWidth = 600;
    public float textPadding = 10f;
    public float bubbleSpacing = 10f;
    public float bottomPadding = 10f;       
    public Sprite sprite;
    public Sprite roundedSprite16;
    public Sprite roundedSprite32;
    public Sprite roundedSprite64;

    [Header("Input Settings")]
    public string inputPlaceholder = "Message me";

    [Header("Streaming Audio")]
    public AudioSource streamAudioSource;

    [Header("Bubble Materials")]
    public Material playerMaterial;         
    public Material aiMaterial;             
    [Header("Text Materials")]
    public Material playerTextMaterial;      
    public Material aiTextMaterial;        
    [Header("Scroll")]
    public ScrollRect scrollRect;           
    public bool autoScrollOnNewMessage = true;     
    public bool respectUserScroll = true;            

    [Header("History")]
    [Min(0)] public int maxMessages = 100;           
    public bool trimOnlyWhenAtBottom = true;       
    public bool enableOffscreenTrim = false;        

    [Header("Font Colors (per side)")]
    public Color playerFontColor = Color.white;
    public Color aiFontColor = Color.white;

    [Header("Rounded Sprite Radius")]
    [Range(0, 64)]
    public int cornerRadius = 16; 
    
    private bool layoutDirty;

    private InputBubble inputBubble;
    private List<Bubble> chatBubbles = new List<Bubble>();
    private bool blockInput = true;
    private BubbleUI playerUI, aiUI;
    private bool warmUpDone = false;
    private int lastBubbleOutsideFOV = -1;

    private Animator avatarAnimator;
    private Animator lastAvatarAnimator;
    private static readonly int isTalkingHash = Animator.StringToHash("isTalking");

    private TMP_Text aiBubbleText;
    private MarkdownTextAutoConverter markdowner;

    private ConcurrentQueue<string> tokenQueue = new ConcurrentQueue<string>();
    
    private volatile bool requestFinished = false;
    private CancellationTokenSource chatCts;
    private bool wasAppFocused;
    private bool suppressAutoScroll;

    void Start()
    {
        avatarAnimator = GetComponent<Animator>();
        markdowner = FindFirstObjectByType<MarkdownTextAutoConverter>();

        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        // Build TextMeshPro font (LXGW WenKai) + emoji sprite asset before any bubble is created.
        ChatTmpAssets.Initialize(font);
        if (cornerRadius <= 16) sprite = roundedSprite16;
        else if (cornerRadius <= 32) sprite = roundedSprite32;
        else sprite = roundedSprite64;

        playerUI = new BubbleUI
        {
            sprite = sprite,
            font = font,
            fontSize = fontSize,
            fontColor = playerFontColor,
            bubbleColor = playerColor,
            bottomPosition = 0,
            leftPosition = 0,
            textPadding = textPadding,
            bubbleOffset = bubbleSpacing,
            bubbleWidth = bubbleWidth,
            bubbleHeight = -1
        };

        aiUI = new BubbleUI
        {
            sprite = sprite,
            font = font,
            fontSize = fontSize,
            fontColor = aiFontColor,
            bubbleColor = aiColor,
            bottomPosition = 0,
            leftPosition = 1,
            textPadding = textPadding,
            bubbleOffset = bubbleSpacing,
            bubbleWidth = bubbleWidth,
            bubbleHeight = -1
        };

        Transform inputParent = inputContainer != null ? inputContainer : chatContainer;

        ResolveScrollSetup();

        inputBubble = new InputBubble(inputParent, playerUI, "InputBubble", "Loading...", InputBubble.MinLines);
        inputBubble.AddSubmitListener(onInputFieldSubmit);
        inputBubble.AddValueChangedListener(onValueChanged);
        inputBubble.AddHeightChangedListener(OnInputBoxResized);
        inputBubble.setInteractable(false);

        FitScrollViewToInput();
        ShowLoadedMessages();
        FindAvatarSmart();
        WarmUpCallback();
        AiChat.AiName = "assistant";
        AiChat.PlayerName = "user";
    }

    void ResolveScrollSetup()
    {
        if (scrollRect == null && chatContainer != null)
            scrollRect = chatContainer.GetComponentInParent<ScrollRect>();
        if (scrollRect == null) return;

        if (chatContainer != null)
        {
            // Bubble layout is driven manually by UpdateBubblePositions; a layout group or
            // content fitter on the content would overwrite those positions and heights.
            VerticalLayoutGroup vlg = chatContainer.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) vlg.enabled = false;
            ContentSizeFitter csf = chatContainer.GetComponent<ContentSizeFitter>();
            if (csf != null) csf.enabled = false;

            RectTransform content = chatContainer.GetComponent<RectTransform>();
            if (content != null)
            {
                // Anchor the content at the top so messages grow downwards and reading history
                // does not shift while the AI reply streams in.
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = new Vector2(1f, 1f);
                content.pivot = new Vector2(0f, 1f);
                content.anchoredPosition = Vector2.zero;
                content.sizeDelta = new Vector2(0f, content.sizeDelta.y);
            }
        }

        // ScrollRect handles wheel events itself. The old ScrollHelper polled pointer-over
        // state and applied a second scroll, which fought the ScrollRect and the input layer.
        ScrollHelper helper = scrollRect.GetComponent<ScrollHelper>();
        if (helper != null) helper.enabled = false;

        scrollRect.inertia = true;
        scrollRect.decelerationRate = 0.135f;
        scrollRect.scrollSensitivity = 60f;
        scrollRect.movementType = ScrollRect.MovementType.Elastic;

        if (scrollRect.viewport != null)
        {
            RectTransform viewport = scrollRect.viewport;
            Vector2 size = viewport.sizeDelta;
            size.x = 0f;
            viewport.sizeDelta = size;
        }
    }

    void FitScrollViewToInput()
    {
        if (scrollRect == null || inputBubble == null) return;

        RectTransform scrollRt = scrollRect.transform as RectTransform;
        RectTransform parentRt = scrollRt != null ? scrollRt.parent as RectTransform : null;
        RectTransform inputOuter = inputBubble.GetOuterRectTransform();
        if (scrollRt == null || parentRt == null || inputOuter == null) return;

        Canvas.ForceUpdateCanvases();

        Vector3[] corners = new Vector3[4];
        inputOuter.GetWorldCorners(corners);
        float inputTop = parentRt.InverseTransformPoint(corners[1]).y;

        // Keep the current top edge and stop the viewport just above the input bubble so
        // history can never scroll behind the input box.
        float topEdge = scrollRt.anchoredPosition.y + scrollRt.sizeDelta.y * 0.5f;
        const float gap = 8f;
        float bottomEdge = inputTop - gap;
        if (topEdge - bottomEdge < 80f) return;

        scrollRt.anchoredPosition = new Vector2(scrollRt.anchoredPosition.x, (topEdge + bottomEdge) * 0.5f);
        scrollRt.sizeDelta = new Vector2(scrollRt.sizeDelta.x, topEdge - bottomEdge);
    }

    void OnInputBoxResized()
    {
        if (scrollRect == null) return;

        // Keep the same message in view while the input box grows/shrinks: a reader at the
        // bottom stays at the bottom, a reader scrolled up keeps the same top offset.
        bool wasAtBottom = IsAtBottom();
        RectTransform content = scrollRect.content;
        float topOffset = content != null ? Mathf.Max(0f, content.anchoredPosition.y) : 0f;

        FitScrollViewToInput();
        Canvas.ForceUpdateCanvases();

        scrollRect.StopMovement();
        if (wasAtBottom)
        {
            scrollRect.verticalNormalizedPosition = 0f;
        }
        else if (content != null)
        {
            RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            float hidden = content.rect.height - viewport.rect.height;
            scrollRect.verticalNormalizedPosition = hidden > 1f ? Mathf.Clamp01(1f - topOffset / hidden) : 0f;
        }
    }

    void OnEnable()
    {
        layoutDirty = true;
        wasAppFocused = Application.isFocused;
    }

    void FindAvatarSmart()
    {
        Animator found = null;
        var loader = FindFirstObjectByType<VRMLoader>();
        if (loader != null)
        {
            var current = loader.GetCurrentModel();
            if (current != null) found = current.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a && a.gameObject.activeInHierarchy);
        }
        if (found == null)
        {
            var modelParent = GameObject.Find("Model");
            if (modelParent != null) found = modelParent.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a && a.gameObject.activeInHierarchy);
        }
        if (found == null)
        {
            var all = GameObject.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            found = all.FirstOrDefault(a => a && a.isActiveAndEnabled);
        }
        if (found != avatarAnimator)
        {
            avatarAnimator = found;
            lastAvatarAnimator = avatarAnimator;
        }
    }

    void RefreshAvatarIfChanged()
    {
        if (avatarAnimator == null || lastAvatarAnimator == null || avatarAnimator != lastAvatarAnimator)
        {
            FindAvatarSmart();
        }
    }

    private void MarkLayoutDirty()
    {
        layoutDirty = true;
    }

    void OnDisable()
    {
        if (streamAudioSource != null && streamAudioSource.isPlaying)
        {
            streamAudioSource.Stop();
            streamAudioSource.volume = 1f; 
        }
        if (avatarAnimator != null) avatarAnimator.SetBool(isTalkingHash, false);
    }

    Bubble AddBubble(string message, bool isPlayerMessage)
    {
        // User text is literal: escape '<' so "<b>hello</b>" does not render as formatted HTML
        // (and disappears from the visible message). AI messages keep TMP/markdown formatting.
        string displayMessage = isPlayerMessage
            ? MarkdownTextAutoConverter.EscapeRichText(message)
            : message;
        Bubble bubble = new Bubble(chatContainer, isPlayerMessage ? playerUI : aiUI, isPlayerMessage ? "PlayerBubble" : "AIBubble", displayMessage);
        chatBubbles.Add(bubble);
        bubble.OnResize(MarkLayoutDirty);

        var image = bubble.GetRectTransform().GetComponentInChildren<Image>(true);
        if (image != null)
        {
            image.material = isPlayerMessage ? playerMaterial : aiMaterial;
        }
        // Legacy text materials (PlayerText/AiText) are not used: bubbles now render through TMP.

        if (!suppressAutoScroll && autoScrollOnNewMessage && (!respectUserScroll || IsAtBottom()))
        {
            StartCoroutine(ScrollToBottomNextFrame());
        }

        TrimHistoryIfNeeded();

        return bubble;
    }

    void TrimHistoryIfNeeded()
    {
        if (maxMessages <= 0) return;

        if (chatBubbles.Count > maxMessages)
        {
            if (!trimOnlyWhenAtBottom || IsAtBottom())
            {
                int removeCount = chatBubbles.Count - maxMessages;
                for (int i = 0; i < removeCount; i++)
                {
                    chatBubbles[i].Destroy();
                }
                chatBubbles.RemoveRange(0, removeCount);
                UpdateBubblePositions();
            }
        }
    }

    bool IsAtBottom(float tolerancePixels = 24f)
    {
        if (scrollRect == null || scrollRect.content == null) return true;
        RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
        float hidden = scrollRect.content.rect.height - viewport.rect.height;
        if (hidden <= 1f) return true;
        return scrollRect.verticalNormalizedPosition * hidden <= tolerancePixels;
    }

    void ShowLoadedMessages()
    {
        int start = 0;
        int total = AiChat.LoadChatHistory();
        if (maxMessages > 0)
            start = Mathf.Max(0, total - maxMessages);

        suppressAutoScroll = true;
        try
        {
            for (int i = start; i < total; i++)
            {
                var message = AiChat.History[i];
                if (message.role == "system") continue; // never render the system prompt as a bubble
                AddBubble(message.content, message.role != "assistant");
            }
        }
        finally
        {
            suppressAutoScroll = false;
        }

        // A corrupt or missing history file must not leave History null (chat could not send).
        if (AiChat.History == null) AiChat.InitChat();
        StartCoroutine(ScrollToBottomNextFrame());
    }

    /// <summary>Clear the in-memory history and the visible message bubbles (used by Delete History).</summary>
    public void ClearChatHistory()
    {
        AiChat.InitChat();
        if (chatContainer != null)
        {
            for (int i = chatContainer.childCount - 1; i >= 0; i--)
            {
                Transform child = chatContainer.GetChild(i);
                if (child == null) continue;
                if (child.name == "PlayerBubble" || child.name == "AIBubble" ||
                    child.GetComponent<ChatBubbleTextTag>() != null)
                    Destroy(child.gameObject);
            }
        }
        Debug.Log("[ChatOllama] Chat history cleared.");
    }

    void onInputFieldSubmit(string newText)
    {
        inputBubble.ActivateInputField();
        if (blockInput || newText.Trim() == "" || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            StartCoroutine(BlockInteraction());
            return;
        }
        blockInput = true;
        chatCts?.Dispose();
        chatCts = new CancellationTokenSource();
        var token = chatCts.Token;

        string message = inputBubble.GetText().Replace("\v", "\n");

        AddBubble(message, true);
        Bubble aiBubble = AddBubble("...", false);
        aiBubbleText = aiBubble.GetTextComponent();
        
        while (tokenQueue.TryDequeue(out _)) {}
        requestFinished = false;

        // Read the prompt defensively: a missing/unreadable file used to abort this method and
        // leave blockInput stuck at true, which disabled the chat until restart.
        string systemPrompt = null;
        try
        {
            if (File.Exists(AiChat.PromptPath)) systemPrompt = File.ReadAllText(AiChat.PromptPath);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Chat] could not read system prompt: " + e.Message);
        }
        if (!string.IsNullOrEmpty(systemPrompt)) AiChat.SetSystemPrompt(systemPrompt);
        AiChat.AddPlayerMessage(message);

        _ = StreamChat(message, token);
        
        inputBubble.SetText("");
    }

    async Task StreamChat(string message, CancellationToken token)
    {
        var reply = new StringBuilder();
        try
        {
            await AiClient.ChatStream(AiChat.MessagesForRequest(0), msg =>
            {
                reply.Append(msg);
                tokenQueue.Enqueue(msg);
            }, null, token);
            AiChat.AddAssistantMessage(reply.ToString());
            AiChat.TrimHistory();
        }
        catch (OperationCanceledException)
        {
            Debug.Log("[Chat] generation cancelled by user");
            // Keep whatever has already streamed in as a normal (partial) assistant turn,
            // matching the old Ollama client; only drop the lone user message otherwise.
            if (reply.Length > 0)
            {
                AiChat.AddAssistantMessage(reply.ToString());
                AiChat.TrimHistory();
            }
            else
            {
                AiChat.RemoveDanglingPlayerMessage();
            }
            if (aiBubbleText != null)
            {
                var pending = new StringBuilder();
                while (tokenQueue.TryDequeue(out string chunk)) pending.Append(chunk);
                if (pending.Length > 0 && markdowner != null)
                    markdowner.AppendText(aiBubbleText, pending.ToString());
                if (aiBubbleText.text == "...") aiBubbleText.text = "（已停止）";
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[Chat] ChatStream failed: " + e);
            AiChat.RemoveDanglingPlayerMessage();
            if (aiBubbleText != null)
                aiBubbleText.text = "⚠ 连接失败，请检查 AI 服务（Magpie）";
        }
        finally
        {
            requestFinished = true;
        }
    }

    private IEnumerator FadeOutStreamAudio(float duration = 0.5f)
    {
        float startVolume = streamAudioSource.volume;

        while (streamAudioSource.volume > 0f)
        {
            streamAudioSource.volume -= startVolume * Time.deltaTime / duration;
            yield return null;
        }

        streamAudioSource.Stop();
        streamAudioSource.volume = startVolume; 
    }

    public void WarmUpCallback()
    {
        warmUpDone = true;
        inputBubble.SetPlaceHolderText(inputPlaceholder);
        AllowInput();
    }

    public void AllowInput()
    {
        blockInput = false;
        inputBubble.setInteractable(true);
        inputBubble.ReActivateInputField();
    }

    public void CancelRequests()
    {
        if (chatCts != null && !chatCts.IsCancellationRequested)
            chatCts.Cancel();
    }

    IEnumerator<string> BlockInteraction()
    {
        inputBubble.setInteractable(false);
        yield return null;
        inputBubble.setInteractable(true);
        inputBubble.MoveTextEnd();
    }

    void onValueChanged(string newText)
    {
        if (Input.GetKey(KeyCode.Return))
        {
            if (inputBubble.GetText().Trim() == "")
                inputBubble.SetText("");
        }
    }

    public void UpdateBubblePositions()
    {
        // Track the outer bottom edge of each bubble; the text container is inset by
        // textPadding on every side, so the container's Y must be offset accordingly.
        float contentHeight = bottomPadding;
        for (int i = chatBubbles.Count - 1; i >= 0; i--)
        {
            contentHeight += chatBubbles[i].GetSize().y + bubbleSpacing;
        }
        if (chatBubbles.Count > 0) contentHeight -= bubbleSpacing;
        contentHeight += bottomPadding;

        var contentRect = chatContainer.GetComponent<RectTransform>();
        contentRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);

        float outerBottom = bottomPadding;
        for (int i = chatBubbles.Count - 1; i >= 0; i--)
        {
            Bubble bubble = chatBubbles[i];
            RectTransform childRect = bubble.GetRectTransform();
            childRect.anchoredPosition = new Vector2(childRect.anchoredPosition.x, outerBottom + textPadding);

            if (enableOffscreenTrim)
            {
                if (outerBottom > contentHeight && lastBubbleOutsideFOV == -1)
                {
                    lastBubbleOutsideFOV = i;
                }
            }

            outerBottom += bubble.GetSize().y + bubbleSpacing;
        }
    }

    void Update()
    {
        RefreshAvatarIfChanged();

        // Refocus the input when the app regains focus, instead of stealing focus every frame
        // while the user is interacting with another in-app control (e.g. the settings page).
        bool appFocused = Application.isFocused;
        if (warmUpDone && appFocused && !wasAppFocused && !blockInput)
        {
            inputBubble.ActivateInputField();
        }
        wasAppFocused = appFocused;

        // Escape stops a stalled stream so the chat cannot stay locked forever.
        if (blockInput && Input.GetKeyDown(KeyCode.Escape))
            CancelRequests();

        if (enableOffscreenTrim && lastBubbleOutsideFOV != -1)
        {
            for (int i = 0; i <= lastBubbleOutsideFOV; i++)
            {
                chatBubbles[i].Destroy();
            }
            chatBubbles.RemoveRange(0, lastBubbleOutsideFOV + 1);
            lastBubbleOutsideFOV = -1;
            UpdateBubblePositions();
        }

        if (requestFinished)
        {
            requestFinished = false;
            if (avatarAnimator != null) avatarAnimator.SetBool(isTalkingHash, false);
            if (streamAudioSource != null && streamAudioSource.isPlaying)
                StartCoroutine(FadeOutStreamAudio());
            AllowInput();
            AiChat.SaveChatHistoryAsync();
            layoutDirty = true;
        }

        if (!tokenQueue.IsEmpty)
        {
            // Parse once per frame instead of once per token: ParseMarkdown runs several regexes
            // over the whole accumulated reply, so per-token reparsing was O(n^2) during streaming.
            var batch = new StringBuilder();
            while (tokenQueue.TryDequeue(out string token)) batch.Append(token);

            if (batch.Length > 0 && aiBubbleText != null && markdowner != null)
            {
                markdowner.AppendText(aiBubbleText, batch.ToString());
                layoutDirty = true;

                if (streamAudioSource != null && !streamAudioSource.isPlaying)
                    streamAudioSource.Play();
                if (avatarAnimator != null) avatarAnimator.SetBool(isTalkingHash, true);
            }
        }
    }

    public void ExitGame()
    {
        Debug.Log("Exit button clicked");
        Application.Quit();
    }

    IEnumerator ScrollToBottomNextFrame()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
        {
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }

    bool onValidateWarning = true;
    void OnValidate()
    {
        if (cornerRadius <= 16) sprite = roundedSprite16;
        else if (cornerRadius <= 32) sprite = roundedSprite32;
        else sprite = roundedSprite64;
    }

    void LateUpdate()
    {
        if (!layoutDirty) return;
        layoutDirty = false;

        // Decide before resizing the content: a growing streamed bubble must not make an
        // already-scrolled-up user look like they are at the bottom.
        bool stickToBottom = autoScrollOnNewMessage && (!respectUserScroll || IsAtBottom());

        Canvas.ForceUpdateCanvases();
        UpdateBubblePositions();

        if (stickToBottom && scrollRect != null)
        {
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }
}
