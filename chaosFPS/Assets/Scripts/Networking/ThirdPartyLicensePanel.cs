using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChaosFPS.Networking
{
    [Serializable]
    public sealed class ThirdPartyLicenseCatalog
    {
        public string version;
        public ThirdPartyLicenseEntry[] entries;
    }

    [Serializable]
    public sealed class ThirdPartyLicenseEntry
    {
        public string title;
        public string author;
        public string license;
        public string category;
        public string source;
        public string description;
        public string[] texts;
    }

    // Opened from the lobby; the same Resources text files are exported with the build.
    public sealed class ThirdPartyLicensePanel : MonoBehaviour
    {
        private const string ResourceRoot = "ThirdPartyLicenses/";
        private const int PageSize = 5500;
        private static ThirdPartyLicensePanel instance;
        private Canvas canvas;
        private Text body;
        private Text heading;
        private Text pageLabel;
        private ScrollRect documentScroll;
        private RectTransform listContent;
        private Font font;
        private ThirdPartyLicenseCatalog catalog;
        private ThirdPartyLicenseEntry selected;
        private readonly List<string> pages = new List<string>();
        private string selectedDocument = "";
        private int page;
        private Button previous;
        private Button next;
        private Button sourceButton;

        public static bool IsOpen => instance != null && instance.canvas != null && instance.canvas.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() { instance = null; }

        public static void Open()
        {
            if (instance == null)
            {
                var holder = new GameObject("Third-party licenses");
                instance = holder.AddComponent<ThirdPartyLicensePanel>();
                DontDestroyOnLoad(holder);
                instance.Build();
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            instance.canvas.gameObject.SetActive(true);
        }

        private void Awake() { SceneManager.activeSceneChanged += OnSceneChanged; }
        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (instance == this) instance = null;
        }
        private void OnSceneChanged(Scene oldScene, Scene newScene) { Close(); }
        internal static bool HandledEscapeThisFrame => escapeFrame == Time.frameCount;
        private static int escapeFrame = -1;

        private void Update()
        {
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                escapeFrame = Time.frameCount;
                Close();
            }
        }
        private void Close() { if (canvas != null) canvas.gameObject.SetActive(false); }

        private void Build()
        {
            font = Resources.Load<Font>("BodyHud/IBMPlexSansKR-Medium") ?? GameUiFont.Default;
            var root = new GameObject("License canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Image backdrop = Box(root.transform, "Backdrop", new Color32(10, 15, 20, 255));
            Stretch(backdrop.rectTransform, 0, 0, 0, 0);
            RectTransform shell = Box(root.transform, "Panel", new Color32(23, 32, 40, 255)).rectTransform;
            Stretch(shell, 45, 45, 40, 40);
            Label(shell, "오픈소스 · 에셋 라이선스", 30, new Color32(92, 221, 211, 255), 28, 20, 1180, 52);
            Button close = MakeButton(shell, "닫기  [Esc]", Close);
            AnchorRight(close.GetComponent<RectTransform>(), 24, 22, 155, 46);
            Label(shell, "항목을 선택하면 출처와 라이선스 원문을 확인할 수 있어요.", 18,
                new Color32(171, 188, 195, 255), 28, 78, 1300, 30);

            ScrollRect listing = MakeScroll(shell, "Components", out listContent);
            RectTransform listRect = listing.GetComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0, 0);
            listRect.anchorMax = new Vector2(0, 1);
            listRect.offsetMin = new Vector2(24, 77);
            listRect.offsetMax = new Vector2(374, -128);
            heading = Label(shell, "", 24, Color.white, 400, 126, 950, 48);
            heading.rectTransform.anchorMax = Vector2.one;
            heading.rectTransform.offsetMax = new Vector2(-26, -126);
            heading.rectTransform.offsetMin = new Vector2(400, -174);
            documentScroll = MakeScroll(shell, "License document", out RectTransform content);
            Stretch(documentScroll.GetComponent<RectTransform>(), 400, 24, 186, 77);
            body = Label(content, "", 19, new Color32(227, 235, 237, 255), 14, 10, 900, 100);
            body.rectTransform.anchorMin = new Vector2(0, 1);
            body.rectTransform.anchorMax = new Vector2(1, 1);
            body.rectTransform.offsetMin = new Vector2(14, -100);
            body.rectTransform.offsetMax = new Vector2(-14, -10);
            body.supportRichText = false;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 10, 16);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            previous = MakeButton(shell, "이전 원문", () => ShowPage(page - 1));
            Bottom(previous.GetComponent<RectTransform>(), 400, 18, 125, 42);
            next = MakeButton(shell, "다음 원문", () => ShowPage(page + 1));
            Bottom(next.GetComponent<RectTransform>(), 535, 18, 125, 42);
            pageLabel = Label(shell, "", 17, Color.white, 0, 0, 150, 42);
            Bottom(pageLabel.rectTransform, 675, 18, 145, 42);
            Button copy = MakeButton(shell, "내용 복사", () => GUIUtility.systemCopyBuffer = selectedDocument);
            Bottom(copy.GetComponent<RectTransform>(), 830, 18, 140, 42);
            sourceButton = MakeButton(shell, "출처 열기", () =>
            {
                if (selected != null && Uri.TryCreate(selected.source, UriKind.Absolute, out var uri) &&
                    (uri.Scheme == "https" || uri.Scheme == "http")) Application.OpenURL(selected.source);
            });
            Bottom(sourceButton.GetComponent<RectTransform>(), 985, 18, 140, 42);

            TextAsset index = Resources.Load<TextAsset>(ResourceRoot + "catalog");
            if (index != null) catalog = JsonUtility.FromJson<ThirdPartyLicenseCatalog>(index.text);
            if (catalog == null || catalog.entries == null || catalog.entries.Length == 0)
            {
                heading.text = "라이선스 자료를 찾지 못했어요";
                selectedDocument = "배포본의 THIRD_PARTY_NOTICES.txt와 Licenses 폴더를 확인하세요.";
                AddPages(selectedDocument);
                ShowPage(0);
                return;
            }
            float y = 0;
            foreach (ThirdPartyLicenseEntry entry in catalog.entries)
            {
                ThirdPartyLicenseEntry captured = entry;
                Button button = MakeButton(listContent, entry.title + "\n" + entry.license, () => Select(captured));
                RectTransform rect = button.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0, 1);
                rect.anchorMax = new Vector2(1, 1);
                rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(7, -y - 7);
                rect.sizeDelta = new Vector2(-14, 82);
                button.GetComponentInChildren<Text>().fontSize = 16;
                y += 91;
            }
            listContent.sizeDelta = new Vector2(0, y + 14);
            Select(catalog.entries[0]);
        }

        private void Select(ThirdPartyLicenseEntry entry)
        {
            selected = entry;
            heading.text = entry.title;
            var text = new System.Text.StringBuilder();
            text.AppendLine(entry.category).AppendLine(entry.author).AppendLine(entry.license)
                .AppendLine(entry.source).AppendLine().AppendLine(entry.description);
            if (entry.texts != null)
                foreach (string path in entry.texts)
                {
                    TextAsset asset = Resources.Load<TextAsset>(ResourceRoot + path);
                    text.AppendLine().AppendLine("────────────────────").AppendLine(path).AppendLine();
                    text.AppendLine(asset != null ? asset.text : "원문 파일을 찾지 못했어요.");
                }
            selectedDocument = text.ToString();
            sourceButton.interactable = !string.IsNullOrEmpty(entry.source);
            AddPages(selectedDocument);
            ShowPage(0);
        }

        private void AddPages(string text)
        {
            pages.Clear();
            for (int start = 0; start < text.Length;)
            {
                int length = Mathf.Min(PageSize, text.Length - start);
                if (start + length < text.Length)
                {
                    int end = text.LastIndexOf('\n', start + length - 1, length);
                    if (end > start + length / 2) length = end - start + 1;
                    else if (length > 1 && char.IsHighSurrogate(text[start + length - 1])) length--;
                }
                pages.Add(text.Substring(start, length));
                start += length;
            }
            if (pages.Count == 0) pages.Add("");
        }

        private void ShowPage(int index)
        {
            page = Mathf.Clamp(index, 0, pages.Count - 1);
            body.text = pages[page];
            pageLabel.text = $"{page + 1} / {pages.Count}";
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages.Count;
            Canvas.ForceUpdateCanvases();
            documentScroll.verticalNormalizedPosition = 1;
        }

        private Image Box(Transform parent, string name, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.color = color;
            return image;
        }
        private Text Label(Transform parent, string value, int size, Color color, float x, float y, float width, float height)
        {
            var obj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            Text label = obj.GetComponent<Text>();
            label.text = value; label.font = font; label.fontSize = size; label.color = color;
            label.raycastTarget = false; label.supportRichText = false;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return label;
        }
        private Button MakeButton(Transform parent, string text, UnityEngine.Events.UnityAction action)
        {
            Image plate = Box(parent, text, new Color32(39, 59, 69, 255));
            Button button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.onClick.AddListener(action);
            var colors = button.colors; colors.highlightedColor = new Color32(147, 233, 221, 255);
            colors.disabledColor = new Color32(80, 88, 91, 255); button.colors = colors;
            Text label = Label(plate.transform, text, 18, Color.white, 0, 0, 100, 40);
            Stretch(label.rectTransform, 9, 9, 3, 3);
            label.alignment = TextAnchor.MiddleCenter;
            return button;
        }
        private ScrollRect MakeScroll(Transform parent, string name, out RectTransform content)
        {
            Image background = Box(parent, name, new Color32(15, 23, 29, 255));
            var scroll = background.gameObject.AddComponent<ScrollRect>();
            Image viewport = Box(background.transform, "Viewport", Color.white);
            Stretch(viewport.rectTransform, 0, 0, 0, 0);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var obj = new GameObject("Content", typeof(RectTransform));
            obj.transform.SetParent(viewport.transform, false);
            content = obj.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1); content.sizeDelta = Vector2.zero;
            scroll.viewport = viewport.rectTransform; scroll.content = content;
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35;
            return scroll;
        }
        private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        }
        private static void Bottom(RectTransform rect, float left, float bottom, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero; rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(left, bottom); rect.sizeDelta = new Vector2(width, height);
        }
        private static void AnchorRight(RectTransform rect, float right, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.one; rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-right, -top); rect.sizeDelta = new Vector2(width, height);
        }
    }
}
