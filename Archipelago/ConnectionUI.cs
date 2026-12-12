using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BerryAP.Ap
{
    /// <summary>
    /// The connect panel, built from the game's own UI parts (UiKit): a black box like the main
    /// menu's, VCR font, white buttons with the game's button sounds. Shown only on the main menu's own screen (not on the
    /// save, settings, credits or language screens, nor in a game). Tab / Enter move to the next
    /// field (Shift+Tab back); Enter in the password field connects. The fields are BepInEx config entries, so they are remembered between launches (and editable with
    /// BepInEx.ConfigurationManager).
    /// </summary>
    public class ConnectionUI
    {
        private static readonly Color Green = new Color32(0x14, 0xE2, 0x43, 0xFF);   // HUD growth-rate green
        private static readonly Color Red = new Color32(0xFF, 0x69, 0x4C, 0xFF);     // HUD dropped-money red
        private static readonly Color Grey = new Color(0.7f, 0.7f, 0.7f);
        private static readonly Color FieldColor = new Color32(0x22, 0x22, 0x22, 0xFF);

        private readonly ConfigEntry<string> _host, _slot, _password;
        private static string _notice = "";
        private int _focusNext = -1;  // field to focus next frame (after the input field has handled its Enter)

        // The main menu's buttons are 400 wide (left edge x = -200) and 15 apart; the panel sits the same 15 to their
        // left and runs from the top of PLAY to the bottom of QUIT (the menu canvas is 1920x1080 like ours).
        private const float PanelX = -200f - 15f - 250f;

        private GameObject _canvas, _panel;
        private TMP_InputField _hostField, _slotField, _passwordField;
        private TextMeshProUGUI _status, _noticeText, _info;
        private Button _connect, _disconnect;
        private TextMeshProUGUI _connectLabel;

        /// <summary>Show a message in the panel, e.g. "connect first".</summary>
        public static void ShowNotice(string text)
        {
            _notice = text;
        }

        public ConnectionUI(ConfigFile config)
        {
            _host = config.Bind("Connection", "Host", "localhost:38281", "Archipelago server address and port");
            _slot = config.Bind("Connection", "Slot", "", "Your slot (player) name");
            _password = config.Bind("Connection", "Password", "", "Room password (leave empty if none)");
        }

        public void Tick()
        {
            if (_canvas == null && !Build()) return;
            if (ApClient.Connected) _notice = "";
            var menu = MainMenuManager.Singleton;
            bool visible = menu != null && GameManager.Singleton == null
                           && menu.mainMenuState == MainMenuManager.MainMenuState.Main;
            if (_panel.activeSelf != visible) _panel.SetActive(visible);
            if (!visible)
            {
                _focusNext = -1;
                return;
            }
            KeepPanelOnScreen();
            HandleFieldKeys();

            _status.text = ApClient.Status;
            _status.color = ApClient.Connected ? Green : ApClient.Connecting ? UiKit.StarYellow : Red;
            _noticeText.text = _notice;
            _info.text = ApClient.Connected
                ? $"Items received: {ApClient.ReceivedCount}   applied to this save: {ItemApplier.AppliedCount}" : "";
            _connect.interactable = !ApClient.Connecting;
            _connectLabel.text = ApClient.Connected ? "RECONNECT" : "CONNECT";
            _disconnect.interactable = ApClient.Connected;
        }

        /// <summary>
        /// Left of the main menu buttons (x = PanelX); on narrower screens (4:3, 5:4) the overlay is narrower
        /// than 1920, so keep the panel inside the visible left edge.
        /// </summary>
        private void KeepPanelOnScreen()
        {
            var rt = (RectTransform)_panel.transform;
            float halfWidth = ((RectTransform)UiKit.Overlay()).rect.width / 2f;
            float x = Mathf.Max(PanelX, -halfWidth + rt.sizeDelta.x / 2f + 20f);
            if (Mathf.Abs(rt.anchoredPosition.x - x) > 0.5f) rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        private bool Build()
        {
            if (UiKit.Font(UiKit.VcrFont) == null) return false;  // the game hasn't loaded its UI yet

            var root = UiKit.Overlay();
            var full = UiKit.Rect("AP Connection", root, Vector2.zero, Vector2.zero);
            full.anchorMin = Vector2.zero;  // fill the screen, so the corner text can anchor to the top left
            full.anchorMax = Vector2.one;
            _canvas = full.gameObject;
            root = _canvas.transform;

            // Left of the main menu's button column (which sits at x = 0, 400 wide).
            _panel = UiKit.Image(root, new Vector2(PanelX, -245), new Vector2(500, 455), null, Color.black).gameObject;
            _panel.name = "AP Connect Panel";
            var p = _panel.transform;

            UiKit.Text(p, new Vector2(0, 192), new Vector2(480, 50), UiKit.VcrFont, 46, Color.white,
                       TextAlignmentOptions.Center).text = "ARCHIPELAGO";

            _hostField = Field(p, 125, "SERVER", _host.Value, false);
            _slotField = Field(p, 42, "SLOT", _slot.Value, false);
            _passwordField = Field(p, -41, "PASSWORD", _password.Value, true);

            _connect = WhiteButton(p, new Vector2(-110, -110), new Vector2(210, 54), "CONNECT", 30, Connect,
                                   out _connectLabel);
            _disconnect = WhiteButton(p, new Vector2(110, -110), new Vector2(210, 54), "DISCONNECT", 30,
                                      ApClient.Disconnect, out _);

            _status = UiKit.Text(p, new Vector2(0, -157), new Vector2(470, 30), UiKit.VcrFont, 22, Color.white,
                                 TextAlignmentOptions.Center);
            _status.textWrappingMode = TextWrappingModes.Normal;
            _noticeText = UiKit.Text(p, new Vector2(0, -187), new Vector2(470, 30), UiKit.VcrFont, 20, UiKit.StarYellow,
                                     TextAlignmentOptions.Center);
            _info = UiKit.Text(p, new Vector2(0, -187), new Vector2(470, 26), UiKit.VcrFont, 17, Grey,
                               TextAlignmentOptions.Center);

            var fields = new[] { _hostField, _slotField, _passwordField };
            for (int i = 0; i < fields.Length; i++)
            {
                int next = i + 1;
                // Enter: next field, or connect from the password field (focused a frame later, see HandleFieldKeys).
                fields[i].onSubmit.AddListener(_ =>
                {
                    if (next < fields.Length) _focusNext = next;
                    else Connect();
                });
            }
            Plugin.Log("[AP] Connection panel built");
            return true;
        }

        private void Connect()
        {
            if (ApClient.Connecting) return;
            _host.Value = _hostField.text.Trim();
            _slot.Value = _slotField.text.Trim();
            _password.Value = _passwordField.text;
            ApClient.Connect(_host.Value, _slot.Value, _password.Value);
        }

        /// <summary>Tab / Shift+Tab move between the fields; Enter's move (set in onSubmit) happens here a frame later,
        /// after the field has finished its own Enter handling.</summary>
        private void HandleFieldKeys()
        {
            var fields = new[] { _hostField, _slotField, _passwordField };
            if (_focusNext >= 0)
            {
                Focus(fields[_focusNext]);
                _focusNext = -1;
                return;
            }
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || !keyboard.tabKey.wasPressedThisFrame) return;
            int current = System.Array.FindIndex(fields, f => f.isFocused);
            if (current < 0) return;
            bool back = keyboard.shiftKey.isPressed;
            Focus(fields[(current + (back ? fields.Length - 1 : 1)) % fields.Length]);
        }

        private static void Focus(TMP_InputField field)
        {
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        }

        /// <summary>Label + text field (TextMeshPro input in the game's font).</summary>
        private static TMP_InputField Field(Transform parent, float y, string label, string value, bool password)
        {
            UiKit.Text(parent, new Vector2(0, y + 26), new Vector2(440, 28), UiKit.VcrFont, 24, Color.white,
                       TextAlignmentOptions.Left).text = label;

            var bg = UiKit.Image(parent, new Vector2(0, y - 14), new Vector2(440, 46), null, FieldColor);
            bg.gameObject.SetActive(false);  // TMP_InputField wants its parts before it is enabled
            var area = UiKit.Rect("Text Area", bg.transform, Vector2.zero, new Vector2(420, 40));
            area.gameObject.AddComponent<RectMask2D>();
            var text = UiKit.Text(area, Vector2.zero, new Vector2(420, 40), UiKit.VcrFont, 28, Color.white,
                                  TextAlignmentOptions.Left, FontStyles.Normal);
            var placeholder = UiKit.Text(area, Vector2.zero, new Vector2(420, 40), UiKit.VcrFont, 28,
                                         new Color(1, 1, 1, 0.3f), TextAlignmentOptions.Left, FontStyles.Normal);
            placeholder.text = password ? "(none)" : "";

            var field = bg.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.fontAsset = text.font;
            field.pointSize = 28;
            field.caretColor = Color.white;
            field.customCaretColor = true;
            field.selectionColor = new Color(1f, 0.78f, 0.33f, 0.5f);
            field.targetGraphic = bg;
            if (password)
            {
                field.contentType = TMP_InputField.ContentType.Password;
                field.asteriskChar = '*';
            }
            field.onValidateInput = (text, index, c) => c == '\t' || c == '\n' || c == '\r' ? '\0' : c;  // Tab/Enter move
            field.text = value;
            bg.gameObject.SetActive(true);
            return field;
        }

        /// <summary>A white button with black VCR text (like the shop's "WAKE UP>>").</summary>
        private static Button WhiteButton(Transform parent, Vector2 pos, Vector2 size, string label, float fontSize,
                                          UnityEngine.Events.UnityAction onClick, out TextMeshProUGUI text)
        {
            var img = UiKit.Image(parent, pos, size, null, Color.white);
            var button = UiKit.Button(img, onClick);
            text = UiKit.Text(img.transform, Vector2.zero, size, UiKit.VcrFont, fontSize, Color.black,
                              TextAlignmentOptions.Center);
            text.text = label;
            return button;
        }

    }
}
