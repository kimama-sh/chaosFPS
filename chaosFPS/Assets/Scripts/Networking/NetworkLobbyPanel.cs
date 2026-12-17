using System.Globalization;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

namespace ChaosFPS.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkLobbyPanel : MonoBehaviour
    {
        [SerializeField] private NetworkManager manager;

        private static readonly Color Shell = new Color32(18, 25, 30, 255);
        private static readonly Color Surface = new Color32(30, 40, 47, 255);
        private static readonly Color Ink = new Color32(237, 243, 240, 255);
        private static readonly Color Muted = new Color32(161, 179, 181, 255);
        private static readonly Color Mint = new Color32(135, 232, 172, 255);
        private static readonly Color Amber = new Color32(234, 189, 117, 255);

        private static NetworkLobbyPanel activePanel;

        private Canvas canvas;
        private RectTransform panel;
        private Font font;
        private InputField addressField;
        private InputField portField;
        private Text connectionState;
        private Text feedback;
        private Text disconnectLabel;
        private Image statusDot;
        private Button disconnect;
        private Button host;
        private Button client;
        private NetworkManagerMode previousMode;

        public static bool IsActive => activePanel != null;

        public static bool IsTyping =>
            IsActive &&
            (activePanel.addressField.isFocused ||
             activePanel.portField.isFocused);

        public static bool BlocksAim(Vector2 pointer) =>
            MatchRoundHud.BlocksAim(pointer) ||
            (IsActive && RectTransformUtility.RectangleContainsScreenPoint(activePanel.panel, pointer));

        private void Awake()
        {
            if (manager == null)
                manager = NetworkManager.singleton;

            font = GameUiFont.Default;
            BuildPanel();
        }

        private void OnEnable()
        {
            activePanel = this;

            if (canvas != null)
                canvas.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (activePanel == this)
                activePanel = null;

            if (canvas != null)
                canvas.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (manager == null)
                manager = NetworkManager.singleton;
            if (manager == null)
                return;

            NetworkManagerMode mode = manager.mode;
            if (canvas != null)
                canvas.enabled = !ThirdPartyLicensePanel.IsOpen;
            bool offline = mode == NetworkManagerMode.Offline;
            bool connecting =
                mode == NetworkManagerMode.ClientOnly &&
                !NetworkClient.isConnected;

            if (mode != previousMode)
            {
                feedback.text = offline ? "Session closed" : "";

                previousMode = mode;
            }

            statusDot.color = offline
                ? Muted
                : connecting
                    ? Amber
                    : Mint;

            connectionState.text =
                mode == NetworkManagerMode.Host
                    ? "HOST ONLINE"
                    : connecting
                        ? "CONNECTING"
                        : NetworkClient.isConnected
                            ? "CLIENT ONLINE"
                            : "OFFLINE";

            connectionState.color = statusDot.color;

            addressField.interactable = offline;
            portField.interactable =
                offline && manager.transport is PortTransport;

            host.gameObject.SetActive(offline);
            client.gameObject.SetActive(offline);
            disconnect.gameObject.SetActive(!offline);
            disconnect.interactable = !offline;
            disconnectLabel.text =
                connecting ? "Cancel connection" : "Disconnect";
        }

        private void StartConnection(bool asHost)
        {
            if (manager == null ||
                manager.mode != NetworkManagerMode.Offline)
                return;

            string address = addressField.text.Trim();

            if (!asHost && address.Length == 0)
            {
                feedback.text = "Enter a server address";
                return;
            }

            if (manager.transport is PortTransport transport)
            {
                if (!ushort.TryParse(
                        portField.text,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out ushort port) ||
                    port == 0)
                {
                    feedback.text = "Use a port from 1 to 65535";
                    return;
                }

                transport.Port = port;
            }

            feedback.text = "";

            if (asHost)
            {
                manager.StartHost();
            }
            else
            {
                manager.networkAddress = address;
                manager.StartClient();
            }
        }

        private void StopConnection()
        {
            if (manager == null)
                return;

            switch (manager.mode)
            {
                case NetworkManagerMode.Host:
                    manager.StopHost();
                    break;

                case NetworkManagerMode.ClientOnly:
                    manager.StopClient();
                    break;

                case NetworkManagerMode.ServerOnly:
                    manager.StopServer();
                    break;
            }
        }

        private void BuildPanel()
        {
            var holder = new GameObject(
                "Network Lobby Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster)
            );

            holder.transform.SetParent(transform, false);

            canvas = holder.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;

            CanvasScaler scaler = holder.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            RectTransform canvasRect =
                (RectTransform)holder.transform;

            BuildBackground(canvasRect);
            Image connectionPanel = Plate(canvasRect, "Connection panel", 0, 0, 548, 116, Shell);
            ApplyArtwork(connectionPanel, LobbyArtwork.PanelSprite);
            panel = connectionPanel.rectTransform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(-48f, 26f);

            statusDot = Plate(panel, "Connection indicator", 335, 23, 9, 9, Muted);
            connectionState = Label(panel, "OFFLINE", 352, 12, 170, 30, 19, Muted, true);
            Label(panel, "SERVER ADDRESS", 20, 15, 198, 25, 18, Ink, true);
            Label(panel, "PORT", 232, 15, 80, 25, 18, Ink, true);
            addressField = Field("Server address", 20, 45, 198,
                manager != null ? manager.networkAddress : "127.0.0.1", false);
            portField = Field("Port", 232, 45, 82,
                manager != null && manager.transport is PortTransport transport
                    ? transport.Port.ToString(CultureInfo.InvariantCulture)
                    : "7777", true);

            host = SmallButton(panel, "HOST", 334, 45, 91, 36, () => StartConnection(true), Surface);
            client = SmallButton(panel, "CLIENT", 435, 45, 91, 36, () => StartConnection(false), Surface);
            disconnect = SmallButton(panel, "DISCONNECT", 334, 45, 192, 36, StopConnection, Surface);
            disconnectLabel = disconnect.GetComponentInChildren<Text>();
            disconnect.gameObject.SetActive(false);
            feedback = Label(panel, "", 20, 88, 506, 20, 16, Amber, false);
        }

        private static void BuildBackground(RectTransform canvasRect)
        {
            Texture2D texture = Resources.Load<Texture2D>("Lobby/LobbyBackground");
            if (texture != null)
            {
                RectTransform background = Rect(canvasRect, "Lobby background", 0, 0, 0, 0);
                Stretch(background);
                var backdrop = background.gameObject.AddComponent<RawImage>();
                backdrop.texture = texture;
                backdrop.raycastTarget = false;
                var aspect = background.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectRatio = (float)texture.width / texture.height;
                aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }

            Image shade = Plate(canvasRect, "Background shade", 0, 0, 0, 0, new Color(0f, 0f, 0f, 0.56f));
            Stretch(shade.rectTransform);
            shade.raycastTarget = false;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private InputField Field(
            string name,
            float x,
            float y,
            float width,
            string value,
            bool numeric)
        {
            Image frame = Plate(panel, name, x, y, width, 36, Color.clear);

            Image fill = Plate(
                frame.rectTransform,
                "Input fill",
                1,
                1,
                width - 2,
                34,
                new Color32(42, 43, 44, 255)
            );

            Text text = Label(
                frame.rectTransform,
                "",
                10,
                3,
                width - 20,
                32,
                21,
                Ink
            );

            text.horizontalOverflow = HorizontalWrapMode.Wrap;

            InputField field =
                frame.gameObject.AddComponent<InputField>();

            field.targetGraphic = fill;
            field.textComponent = text;
            field.lineType = InputField.LineType.SingleLine;
            field.contentType = numeric
                ? InputField.ContentType.IntegerNumber
                : InputField.ContentType.Standard;
            field.characterLimit = numeric ? 5 : 128;
            field.colors = ButtonColors();
            field.text = value;

            return field;
        }

        private Button SmallButton(
            RectTransform parent,
            string title,
            float x,
            float y,
            float width,
            float height,
            UnityEngine.Events.UnityAction action,
            Color color)
        {
            Image fill = Plate(
                parent,
                title,
                x,
                y,
                width,
                height,
                color
            );
            ApplyArtwork(fill, LobbyArtwork.ConnectionButtonSprite);

            Label(
                fill.rectTransform,
                title,
                4,
                0,
                width - 8,
                height,
                19,
                Ink,
                true,
                TextAnchor.MiddleCenter
            );

            return Bind(fill.gameObject, fill, action);
        }

        private static void ApplyArtwork(Image image, Sprite artwork)
        {
            if (artwork == null)
                return;

            image.sprite = artwork;
            image.type = artwork.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
        }

        private static Button Bind(
            GameObject hostObject,
            Graphic target,
            UnityEngine.Events.UnityAction action)
        {
            Button button = hostObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.None
            };
            button.colors = ButtonColors();
            button.onClick.AddListener(action);

            return button;
        }

        private static ColorBlock ButtonColors()
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white;
            colors.highlightedColor =
                new Color32(219, 237, 229, 255);
            colors.pressedColor =
                new Color32(179, 220, 195, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor =
                new Color32(170, 177, 180, 255);
            colors.fadeDuration = 0.08f;

            return colors;
        }

        private Text Label(
            RectTransform parent,
            string value,
            float x,
            float y,
            float width,
            float height,
            int size,
            Color color,
            bool bold = false,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text label = Rect(
                    parent,
                    value,
                    x,
                    y,
                    width,
                    height
                )
                .gameObject
                .AddComponent<Text>();

            label.raycastTarget = false;
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.fontStyle = bold
                ? FontStyle.Bold
                : FontStyle.Normal;
            label.alignment = alignment;
            label.text = value;

            return label;
        }

        private static Image Plate(
            RectTransform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            Color color)
        {
            Image image = Rect(
                    parent,
                    name,
                    x,
                    y,
                    width,
                    height
                )
                .gameObject
                .AddComponent<Image>();

            image.color = color;
            return image;
        }

        private static RectTransform Rect(
            RectTransform parent,
            string name,
            float x,
            float y,
            float width,
            float height)
        {
            var rect = (RectTransform)new GameObject(
                name,
                typeof(RectTransform)
            ).transform;

            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);

            return rect;
        }

    }
}
