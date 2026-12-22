using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Image = UnityEngine.UI.Image;

namespace LLMUnitySamples
{
    /// <summary>Marks TMP text objects created for chat bubbles so the markdown converter only touches chat.</summary>
    public class ChatBubbleTextTag : MonoBehaviour { }

    struct BubbleUI
    {
        public Sprite sprite;
        public Font font;
        public int fontSize;
        public Color fontColor;
        public Color bubbleColor;
        public float bottomPosition;
        public float leftPosition;
        public float textPadding;
        public float bubbleOffset;
        public float bubbleWidth;
        public float bubbleHeight;
    }

    public class RectTransformResizeHandler : MonoBehaviour
    {
        System.Action callback;

        public void SetCallBack(System.Action callback)
        {
            this.callback = callback;
        }

        void OnRectTransformDimensionsChange()
        {
            callback?.Invoke();
        }
    }

    class Bubble
    {
        public GameObject bubbleObject;
        protected GameObject imageObject;
        protected GameObject textObject;
        protected TMP_Text textComponent;
        public BubbleUI bubbleUI;

        public Bubble(Transform parent, BubbleUI ui, string name, string message)
        {
            bubbleUI = ui;
            bubbleObject = CreateBubbleRoot(parent, name, true);
            imageObject = CreateImageObject(bubbleObject.transform, "Image");
            textObject = CreateTextObject(bubbleObject.transform, "Text", message);
            textComponent = textObject.GetComponent<TMP_Text>();
            SetBubblePosition(bubbleObject.GetComponent<RectTransform>(), imageObject.GetComponent<RectTransform>(), bubbleUI);
        }

        /// <summary>Input bubble: the image is created, the typing field is built by <see cref="InputBubble"/>.</summary>
        protected Bubble(Transform parent, BubbleUI ui, string name)
        {
            bubbleUI = ui;
            bubbleObject = CreateBubbleRoot(parent, name, false);
            imageObject = CreateImageObject(bubbleObject.transform, "Image");
            SetBubblePosition(bubbleObject.GetComponent<RectTransform>(), imageObject.GetComponent<RectTransform>(), bubbleUI);
        }

        public void SyncParentRectTransform(RectTransform rectTransform)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }

        protected GameObject CreateBubbleRoot(Transform parent, string name, bool withText)
        {
            // A plain container keeps the bubble image and text in the same canvas as the rest of
            // the UI. The old per-bubble Canvas + overrideSorting made every bubble ignore the
            // ScrollRect's RectMask2D (text rendered outside the chat viewport and on top of the
            // input box) and fought with the other UI layers for sorting order.
            GameObject root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);

            if (withText)
            {
                // The TMP text child owns the preferred height; the layout group forwards it to the
                // container and the fitter resizes the container. The image is ignored by layout.
                VerticalLayoutGroup layout = root.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(0, 0, 0, 0);
                layout.spacing = 0f;
                layout.childAlignment = TextAnchor.UpperLeft;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                layout.reverseArrangement = false;

                ContentSizeFitter fitter = root.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = bubbleUI.bubbleWidth == -1 ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = bubbleUI.bubbleHeight == -1 ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            }

            return root;
        }

        protected GameObject CreateTextObject(Transform parent, string name, string message)
        {
            // TextMeshPro handles CJK + emoji sprites. No Canvas here: staying in the parent canvas
            // preserves the RectMask2D clip and the natural hierarchy order (image before text).
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(ChatBubbleTextTag));
            textObject.transform.SetParent(parent, false);
            TextMeshProUGUI textContent = textObject.GetComponent<TextMeshProUGUI>();
            SyncParentRectTransform(textContent.rectTransform);

            if (ChatTmpAssets.FontAsset != null)
                textContent.font = ChatTmpAssets.FontAsset;
            if (ChatTmpAssets.EmojiAsset != null)
                textContent.spriteAsset = ChatTmpAssets.EmojiAsset;

            textContent.fontSize = bubbleUI.fontSize;
            textContent.color = bubbleUI.fontColor;
            textContent.richText = true;
            textContent.raycastTarget = false;
            textContent.overflowMode = TextOverflowModes.Overflow;
            textContent.alignment = TextAlignmentOptions.TopLeft;
            textContent.margin = Vector4.zero;

            // Add text
            textContent.text = MarkdownTextAutoConverter.SanitizeForTmpText(message);
            return textObject;
        }

        protected GameObject CreateImageObject(Transform parent, string name)
        {
            GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(parent, false);
            RectTransform imageRectTransform = imageObject.GetComponent<RectTransform>();
            Image bubbleImage = imageObject.GetComponent<Image>();

            bubbleImage.type = Image.Type.Sliced;
            bubbleImage.sprite = bubbleUI.sprite;
            bubbleImage.color = bubbleUI.bubbleColor;
            bubbleImage.raycastTarget = false;

            // Let the bubble's layout group size/position the text child without touching the image.
            LayoutElement layoutElement = imageObject.AddComponent<LayoutElement>();
            layoutElement.ignoreLayout = true;

            return imageObject;
        }

        void SetBubblePosition(RectTransform bubbleRectTransform, RectTransform imageRectTransform, BubbleUI bubbleUI)
        {
            // Set the position of the new bubble at the bottom
            bubbleRectTransform.pivot = new Vector2(bubbleUI.leftPosition, bubbleUI.bottomPosition);
            bubbleRectTransform.anchorMin = new Vector2(bubbleUI.leftPosition, bubbleUI.bottomPosition);
            bubbleRectTransform.anchorMax = new Vector2(bubbleUI.leftPosition, bubbleUI.bottomPosition);
            bubbleRectTransform.localScale = Vector3.one;
            Vector2 anchoredPosition = new Vector2(bubbleUI.bubbleOffset + bubbleUI.textPadding, bubbleUI.bubbleOffset + bubbleUI.textPadding);
            if (bubbleUI.leftPosition == 1) anchoredPosition.x *= -1;
            if (bubbleUI.bottomPosition == 1) anchoredPosition.y *= -1;
            bubbleRectTransform.anchoredPosition = anchoredPosition;

            float width = bubbleUI.bubbleWidth == -1 ? bubbleRectTransform.sizeDelta.x : bubbleUI.bubbleWidth;
            float height = bubbleUI.bubbleHeight == -1 ? bubbleRectTransform.sizeDelta.y : bubbleUI.bubbleHeight;
            bubbleRectTransform.sizeDelta = new Vector2(width - 2 * bubbleUI.textPadding, height - 2 * bubbleUI.textPadding);
            SyncParentRectTransform(imageRectTransform);
            imageRectTransform.offsetMin = new Vector2(-bubbleUI.textPadding, -bubbleUI.textPadding);
            imageRectTransform.offsetMax = new Vector2(bubbleUI.textPadding, bubbleUI.textPadding);
        }

        public void OnResize(System.Action callback)
        {
            RectTransformResizeHandler resizeHandler = bubbleObject.AddComponent<RectTransformResizeHandler>();
            resizeHandler.SetCallBack(callback);
            // The container height follows the text child through the layout group; watch the text
            // rect as well so streaming updates re-flow the chat list promptly.
            if (textObject != null && textObject != bubbleObject)
            {
                RectTransformResizeHandler textResizeHandler = textObject.AddComponent<RectTransformResizeHandler>();
                textResizeHandler.SetCallBack(callback);
            }
        }

        public RectTransform GetRectTransform()
        {
            return bubbleObject.GetComponent<RectTransform>();
        }

        public RectTransform GetOuterRectTransform()
        {
            return imageObject.GetComponent<RectTransform>();
        }

        public Vector2 GetSize()
        {
            return bubbleObject.GetComponent<RectTransform>().sizeDelta + imageObject.GetComponent<RectTransform>().sizeDelta;
        }

        public TMP_Text GetTextComponent()
        {
            return textComponent;
        }

        public string GetText()
        {
            return textComponent != null ? textComponent.text : "";
        }

        public void SetText(string text)
        {
            if (textComponent != null) textComponent.text = text;
        }

        public void Destroy()
        {
            UnityEngine.Object.Destroy(bubbleObject);
        }
    }

    class InputBubble : Bubble
    {
        public const int MinLines = 2;
        public const int MaxLines = 6;

        protected GameObject inputFieldObject;
        protected TMP_InputField inputField;
        protected GameObject placeholderObject;
        protected TMP_Text inputText;
        protected RectTransform textViewport;
        protected float linePixelHeight;
        protected int currentLineCount;
        protected UnityEngine.Events.UnityAction heightChanged;

        public InputBubble(Transform parent, BubbleUI ui, string name, string message, int lineHeight = MinLines) :
            base(parent, ui, name)
        {
            RectTransform bubbleRectTransform = bubbleObject.GetComponent<RectTransform>();

            // Start at two lines; the box grows one line at a time as typed text wraps
            // (see UpdateInputHeight). Use the font's real line height so each extra line
            // adds exactly one line of space, with a small slack for descenders.
            linePixelHeight = ComputeLinePixelHeight(ui.fontSize);
            currentLineCount = Mathf.Clamp(lineHeight, MinLines, MaxLines);
            float contentHeight = linePixelHeight * currentLineCount;
            float textWidth = ui.bubbleWidth == -1 ? bubbleRectTransform.sizeDelta.x : ui.bubbleWidth - 2 * ui.textPadding;
            bubbleRectTransform.sizeDelta = new Vector2(textWidth, contentHeight);

            // Build the TMP_InputField hierarchy like the standard prefab:
            // bubbleObject > InputField > Text Area (viewport) > Text / Placeholder
            inputFieldObject = new GameObject("InputField", typeof(RectTransform), typeof(TMP_InputField));
            inputFieldObject.SetActive(false);
            inputFieldObject.transform.SetParent(bubbleObject.transform, false);
            // TMP_InputField only receives pointer clicks through a raycast-target Graphic on the
            // input object, so add an invisible hit area (the visible bubble comes from imageObject).
            Image hitArea = inputFieldObject.AddComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            hitArea.raycastTarget = true;
            RectTransform inputFieldRect = inputFieldObject.GetComponent<RectTransform>();
            SyncParentRectTransform(inputFieldRect);

            GameObject viewportObject = new GameObject("Text Area", typeof(RectTransform));
            viewportObject.transform.SetParent(inputFieldObject.transform, false);
            textViewport = viewportObject.GetComponent<RectTransform>();
            SyncParentRectTransform(textViewport);
            // Clip typed text to the four-line input area instead of letting it spill over bubbles.
            viewportObject.AddComponent<RectMask2D>();

            GameObject fieldTextObject = CreateTextObject(viewportObject.transform, "Text", "");
            inputText = fieldTextObject.GetComponent<TMP_Text>();
            RectTransform textRect = inputText.rectTransform;
            SyncParentRectTransform(textRect);
            inputText.alignment = TextAlignmentOptions.TopLeft;
            inputText.color = bubbleUI.fontColor;
            inputText.text = "";

            placeholderObject = CreateTextObject(viewportObject.transform, "Placeholder", message);
            RectTransform placeholderRect = placeholderObject.GetComponent<RectTransform>();
            SyncParentRectTransform(placeholderRect);
            TMP_Text placeholderText = placeholderObject.GetComponent<TMP_Text>();
            Color phColor = bubbleUI.fontColor;
            phColor.a = 0.5f;
            placeholderText.color = phColor;
            placeholderText.raycastTarget = false;

            inputField = inputFieldObject.GetComponent<TMP_InputField>();
            inputField.textViewport = textViewport;
            inputField.textComponent = inputText;
            inputField.placeholder = placeholderText;
            inputField.lineType = TMP_InputField.LineType.MultiLineSubmit;
            inputField.shouldHideMobileInput = false;
            inputField.shouldActivateOnSelect = true;
            inputField.interactable = true;
            inputField.customCaretColor = true;
            inputField.caretColor = bubbleUI.fontColor;
            inputField.selectionColor = new Color(bubbleUI.fontColor.r, bubbleUI.fontColor.g, bubbleUI.fontColor.b, 0.35f);
            inputField.onValueChanged.AddListener(UpdateInputHeight);

            inputFieldObject.SetActive(true);
        }

        float ComputeLinePixelHeight(int fontSize)
        {
            TMP_FontAsset chatFont = ChatTmpAssets.FontAsset;
            if (chatFont != null)
            {
                var face = chatFont.faceInfo;
                if (face.pointSize > 0f && face.lineHeight > 0f)
                {
                    float scale = face.scale > 0f ? face.scale : 1f;
                    return face.lineHeight * (fontSize / face.pointSize) * scale + 2f;
                }
            }
            return fontSize * 1.4f;
        }

        void UpdateInputHeight(string _)
        {
            if (inputText == null) return;
            // TMP_InputField fires onValueChanged right after UpdateLabel; force the mesh
            // update here so wrapped line count is current and the box grows in the same
            // frame instead of flickering one frame late.
            inputText.ForceMeshUpdate();
            TMP_TextInfo info = inputText.textInfo;
            int lines = info != null ? info.lineCount : MinLines;
            lines = Mathf.Clamp(lines, MinLines, MaxLines);
            if (lines == currentLineCount) return;

            currentLineCount = lines;
            RectTransform bubbleRect = bubbleObject.GetComponent<RectTransform>();
            bubbleRect.sizeDelta = new Vector2(bubbleRect.sizeDelta.x, linePixelHeight * lines);
            heightChanged?.Invoke();
        }

        public void AddHeightChangedListener(UnityEngine.Events.UnityAction listener)
        {
            heightChanged += listener;
        }

        public void FixCaretSorting()
        {
            // TMP_InputField manages its own caret object; nothing to re-parent.
        }

        public void AddSubmitListener(UnityEngine.Events.UnityAction<string> onInputFieldSubmit)
        {
            inputField.onSubmit.AddListener(onInputFieldSubmit);
        }

        public void AddValueChangedListener(UnityEngine.Events.UnityAction<string> onValueChanged)
        {
            inputField.onValueChanged.AddListener(onValueChanged);
        }

        public new string GetText()
        {
            return inputField.text;
        }

        public new void SetText(string text)
        {
            inputField.text = text;
            MoveTextEnd();
        }

        public void SetPlaceHolderText(string text)
        {
            TMP_Text ph = placeholderObject.GetComponent<TMP_Text>();
            if (ph != null) ph.text = text;
        }

        public bool inputFocused()
        {
            return inputField.isFocused;
        }

        public void MoveTextEnd()
        {
            inputField.MoveTextEnd(true);
        }

        public void setInteractable(bool interactable)
        {
            inputField.interactable = interactable;
        }

        public void SetSelectionColorAlpha(float alpha)
        {
            Color color = inputField.selectionColor;
            color.a = alpha;
            inputField.selectionColor = color;
        }

        public void ActivateInputField()
        {
            inputField.ActivateInputField();
            FixCaretSorting();
        }

        public void ReActivateInputField()
        {
            inputField.DeactivateInputField();
            inputField.Select();
            inputField.ActivateInputField();
        }
    }
}
