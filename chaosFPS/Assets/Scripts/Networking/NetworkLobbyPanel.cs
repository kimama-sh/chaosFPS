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
        private static readonly Color Stroke = new Color32(53, 69, 77, 255);
        private static readonly Color Ink = new Color32(237, 243, 240, 255);
        private static readonly Color Muted = new Color32(161, 179, 181, 255);
        private static readonly Color Mint = new Color32(135, 232, 172, 255);
        private static readonly Color ActiveSurface = new Color32(33, 70, 53, 255);
        private static readonly Color Amber = new Color32(234, 189, 117, 255);

        private static NetworkLobbyPanel activePanel;

        private Canvas canvas;
        private RectTransform panel;
        private RectTransform reopen;
        private Font font;
        private InputField addressField;
        private InputField portField;
        private Text connectionState;
        private Text feedback;
        private Text disconnectLabel;
        private Image statusDot;
        private Button disconnect;
        private Card host;
        private Card client;
        private NetworkManagerMode previousMode;

        public static bool IsActive => activePanel != null;

        public static bool IsTyping =>
            IsActive &&
            (activePanel.addressField.isFocused ||
             activePanel.portField.isFocused);

        public static bool BlocksAim(Vector2 pointer) =>
            IsActive &&
            RectTransformUtility.RectangleContainsScreenPoint(
                activePanel.panel.gameObject.activeSelf
                    ? activePanel.panel
                    : activePanel.reopen,
                pointer
            );

        private void Awake()
        {
            if (manager == null)
                manager = NetworkManager.singleton;

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            bool offline = mode == NetworkManagerMode.Offline;
            bool connecting =
                mode == NetworkManagerMode.ClientOnly &&
                !NetworkClient.isConnected;

            if (mode != previousMode)
            {
                feedback.text = offline ? "Session closed" : "";

                if (offline)
                    SetOpen(true);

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

            host.Set(
                offline,
                mode == NetworkManagerMode.Host,
                "Create session"
            );

            client.Set(
                offline,
                mode == NetworkManagerMode.ClientOnly &&
                NetworkClient.isConnected,
                connecting ? "Connecting..." : "Join session"
            );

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

        private void SetOpen(bool open)
        {
            if (!open)
            {
                addressField.DeactivateInputField();
                portField.DeactivateInputField();
            }

            panel.gameObject.SetActive(open);
            reopen.gameObject.SetActive(!open);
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

            // 기존 487px 높이에서 역할 UI를 제거해 패널을 축소한다.
            panel = Plate(
                canvasRect,
                "Network Lobby",
                0,
                0,
                536,
                350,
                Shell
            ).rectTransform;

            PinRight(panel, 32, 29);

            Plate(panel, "Left rail", 0, 0, 4, 350, Mint);
            Plate(panel, "Header divider", 22, 66, 492, 1, Stroke);

            Label(panel, "LOBBY", 23, 17, 220, 36, 31, Ink, true);

            statusDot = Plate(
                panel,
                "Connection indicator",
                372,
                33,
                8,
                8,
                Muted
            );

            connectionState = Label(
                panel,
                "OFFLINE",
                391,
                24,
                122,
                26,
                16,
                Muted,
                true
            );

            host = MakeCard(
                "HOST",
                22,
                83,
                240,
                72,
                () => StartConnection(true)
            );

            client = MakeCard(
                "CLIENT",
                274,
                83,
                240,
                72,
                () => StartConnection(false)
            );

            Label(
                panel,
                "SERVER ADDRESS",
                23,
                168,
                360,
                16,
                12,
                Muted,
                true
            );

            Label(
                panel,
                "PORT",
                396,
                168,
                116,
                16,
                12,
                Muted,
                true
            );

            addressField = Field(
                "Server address",
                22,
                188,
                360,
                manager != null
                    ? manager.networkAddress
                    : "127.0.0.1",
                false
            );

            portField = Field(
                "Port",
                396,
                188,
                118,
                manager != null &&
                manager.transport is PortTransport transport
                    ? transport.Port.ToString(
                        CultureInfo.InvariantCulture
                    )
                    : "7777",
                true
            );

            Plate(panel, "Footer divider", 22, 240, 492, 1, Stroke);

            feedback = Label(
                panel,
                "",
                22,
                244,
                492,
                20,
                13,
                Amber,
                false,
                TextAnchor.MiddleCenter
            );

            disconnect = SmallButton(
                panel,
                "Disconnect",
                371,
                270,
                143,
                32,
                StopConnection,
                Surface
            );

            disconnectLabel = disconnect.GetComponentInChildren<Text>();

            SmallButton(
                panel,
                "×   Close panel",
                22,
                315,
                492,
                24,
                () => SetOpen(false),
                Shell
            );

            reopen = (RectTransform)SmallButton(
                canvasRect,
                "Lobby",
                0,
                0,
                102,
                41,
                () => SetOpen(true),
                Shell
            ).transform;

            PinRight(reopen, 32, 29);
            SetOpen(true);
        }

        private Card MakeCard(
            string title,
            float x,
            float y,
            float width,
            float height,
            UnityEngine.Events.UnityAction action)
        {
            Image frame = Plate(
                panel,
                title,
                x,
                y,
                width,
                height,
                Stroke
            );

            Image fill = Plate(
                frame.rectTransform,
                "Fill",
                1,
                1,
                width - 2,
                height - 2,
                Surface
            );

            Image stripe = Plate(
                frame.rectTransform,
                "Selection rail",
                1,
                1,
                4,
                height - 2,
                Stroke
            );

            Button button = Bind(frame.gameObject, fill, action);

            Text heading = Label(
                frame.rectTransform,
                title,
                17,
                8,
                width - 34,
                32,
                23,
                Ink,
                true
            );

            Text caption = Label(
                frame.rectTransform,
                "",
                17,
                43,
                width - 34,
                17,
                13,
                Muted,
                true
            );

            return new Card(button, stripe, heading, caption);
        }

        private InputField Field(
            string name,
            float x,
            float y,
            float width,
            string value,
            bool numeric)
        {
            Image frame = Plate(panel, name, x, y, width, 38, Stroke);

            Image fill = Plate(
                frame.rectTransform,
                "Input fill",
                1,
                1,
                width - 2,
                36,
                Surface
            );

            Text text = Label(
                frame.rectTransform,
                "",
                10,
                3,
                width - 20,
                32,
                16,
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

            Label(
                fill.rectTransform,
                title,
                4,
                0,
                width - 8,
                height,
                14,
                Ink,
                true,
                TextAnchor.MiddleCenter
            );

            return Bind(fill.gameObject, fill, action);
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

        private static void PinRight(
            RectTransform rect,
            float x,
            float y)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-x, -y);
        }

        private sealed class Card
        {
            private readonly Button button;
            private readonly Image stripe;
            private readonly Text heading;
            private readonly Text caption;

            public Card(
                Button button,
                Image stripe,
                Text heading,
                Text caption)
            {
                this.button = button;
                this.stripe = stripe;
                this.heading = heading;
                this.caption = caption;
            }

            public void Set(
                bool enabled,
                bool selected,
                string status)
            {
                button.interactable = enabled;
                button.targetGraphic.color =
                    selected ? ActiveSurface : Surface;
                stripe.color = selected ? Mint : Stroke;
                heading.color = selected
                    ? Mint
                    : enabled
                        ? Ink
                        : Muted;
                caption.color = selected ? Mint : Muted;
                caption.text = status;
            }
        }
    }
}
