using System.Collections.Generic;
using System.Text;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BerryAP.Ap
{
    /// <summary>
    /// The built-in text client. T (mod config "Chat / OpenKey") opens a chat box in a game or the
    /// shop; Enter sends what you typed to the server ("Say": the server runs anything starting with "!" as a command, like
    /// !hint), Esc closes. While it is open the day is paused like the Esc menu and the game's controls are off.
    /// Up / Down go through what you sent before; PageUp / PageDown or the mouse wheel scroll the log.
    ///
    /// The log has chat, server replies, hints, joins/leaves, goals, releases and collects, and the item messages that
    /// involve this player (other players' item sends are left out: they flood big multiworlds). Everything except item
    /// messages, joins/leaves and untyped server notices also pops up while the box is closed (mod config "Messages / ChatPopups", default bottom
    /// left; item messages have their own position, default top left).
    /// </summary>
    public static class ChatClient
    {
        private const int MaxLog = 300, MaxHistory = 50;
        private const float BoxWidth = 900f, LogHeight = 400f, InputHeight = 50f;

        private static readonly object Lock = new object();
        private static readonly List<string> Log = new List<string>();
        private static int _logVersion, _drawnVersion = -1, _scroll, _drawnScroll = -1;
        private static readonly List<string> History = new List<string>();
        private static int _historyIndex = -1;

        private static bool _open;
        private static int _activateIn = -1;   // frames until the input field takes focus (so the T isn't typed)
        private static int _enableInputIn = -1; // frames until the game's controls come back (so Esc/Enter don't leak)
        private static bool _wePaused, _weDisabledInput;

        private static GameObject _box;
        private static TMP_InputField _field;
        private static TextMeshProUGUI _logText;

        public static bool IsOpen => _open;

        // ---- messages (background thread) ----

        /// <summary>Hooked to the session's MessageLog after connecting.</summary>
        public static void OnServerMessage(LogMessage message)
        {
            bool popup;
            switch (message)
            {
                case TutorialLogMessage _:
                case TagsChangedLogMessage _:
                    return;
                case HintItemSendLogMessage _:
                    popup = true;
                    break;
                case ItemSendLogMessage send:
                    if (!send.IsSenderTheActivePlayer && !send.IsReceiverTheActivePlayer) return;
                    popup = false;  // shown top left by Notifications
                    break;
                case JoinLogMessage _:
                case LeaveLogMessage _:
                    popup = false;
                    break;
                case LogMessage plain when plain.GetType() == typeof(LogMessage):
                    // Untyped server notices (e.g. the compression warning on connect): log only.
                    popup = false;
                    break;
                default:
                    popup = true;  // chat, server chat, command results, countdown, goal, release, collect
                    break;
            }
            var text = Format(message);
            if (string.IsNullOrWhiteSpace(text)) return;
            lock (Lock)
            {
                Log.Add(text);
                if (Log.Count > MaxLog) Log.RemoveAt(0);
                _logVersion++;
            }
            if (popup) Notifications.ShowChat(text);
        }

        /// <summary>The message's parts in their server colors. Player-typed text can't inject rich-text tags.</summary>
        private static string Format(LogMessage message)
        {
            var sb = new StringBuilder();
            foreach (var part in message.Parts)
            {
                if (string.IsNullOrEmpty(part.Text)) continue;
                var c = part.Color;
                // <noparse> shows tags as typed; a "</noparse" inside the text is broken up so it can't end it early.
                var safe = System.Text.RegularExpressions.Regex.Replace(part.Text, "</noparse", "< /noparse",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                sb.Append($"<color=#{c.R:X2}{c.G:X2}{c.B:X2}><noparse>{safe}</noparse></color>");
            }
            return sb.ToString();
        }

        // ---- the box (main thread) ----

        public static void Tick()
        {
            if (_enableInputIn >= 0 && _enableInputIn-- == 0) RestoreInput();

            if (!_open)
            {
                var key = ModConfig.ChatKey?.Value ?? Key.None;
                if (key != Key.None && CanOpen() && Keyboard.current != null
                    && Keyboard.current[key].wasPressedThisFrame) Open();
                return;
            }
            if (!ApClient.Connected || GameManager.Singleton == null || InCutscene())
            {
                Close();
                return;
            }

            HoldGame();
            Reposition();
            if (_activateIn >= 0 && _activateIn-- == 0)
            {
                EventSystem.current?.SetSelectedGameObject(_field.gameObject);
                _field.text = "";
                _field.ActivateInputField();
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
                if (keyboard.upArrowKey.wasPressedThisFrame) StepHistory(+1);
                if (keyboard.downArrowKey.wasPressedThisFrame) StepHistory(-1);
                if (keyboard.pageUpKey.wasPressedThisFrame) _scroll += 5;
                if (keyboard.pageDownKey.wasPressedThisFrame) _scroll = Mathf.Max(0, _scroll - 5);
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0f) _scroll += 2;
                else if (wheel < 0f) _scroll = Mathf.Max(0, _scroll - 2);
            }
            // The field loses focus on a click elsewhere: take it back, the box is for typing.
            if (_activateIn < 0 && !_field.isFocused)
            {
                EventSystem.current?.SetSelectedGameObject(_field.gameObject);
                _field.ActivateInputField();
            }
            DrawLog();
        }

        private static bool InCutscene()
        {
            var gm = GameManager.Singleton;
            return gm.gameState == GameManager.GameState.Cutscene || gm.gameState == GameManager.GameState.Intro
                   || gm.hatchDoorEnvironment_IsActive || gm.belladonnaBuddyEnding_IsActive;
        }

        private static bool CanOpen()
        {
            var gm = GameManager.Singleton;
            var hud = HudManager.Singleton;
            if (!ApClient.Connected || gm == null || hud == null || InCutscene()) return false;
            if (gm.gameState != GameManager.GameState.Playing && gm.gameState != GameManager.GameState.RoundOverShop)
                return false;
            if (hud.activeUiGroup == HudManager.ActiveUiGroup.Paused) return false;  // typing in the settings menu
            var selected = EventSystem.current?.currentSelectedGameObject;
            return selected == null || selected.GetComponent<TMP_InputField>() == null;
        }

        private static void Open()
        {
            if (_box == null && !Build()) return;
            _open = true;
            _scroll = 0;
            _historyIndex = -1;
            _drawnVersion = -1;
            _enableInputIn = -1;
            _box.SetActive(true);
            _box.transform.SetAsLastSibling();
            Notifications.OnChatOpened();
            _activateIn = 1;  // next frame: the T that opened the box must not land in the field
            HoldGame();
        }

        private static void Close()
        {
            _open = false;
            _activateIn = -1;
            if (_box != null) _box.SetActive(false);
            if (_field != null)
            {
                _field.DeactivateInputField();
                _field.text = "";
            }
            if (EventSystem.current != null && _field != null
                && EventSystem.current.currentSelectedGameObject == _field.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            if (_wePaused)
            {
                _wePaused = false;
                var hud = HudManager.Singleton;
                bool gamePaused = hud != null && hud.activeUiGroup == HudManager.ActiveUiGroup.Paused;
                if (!gamePaused) Time.timeScale = 1f;
            }
            _enableInputIn = 1;  // next frame, so the Esc / Enter that closed the box doesn't also reach the game
        }

        /// <summary>Pause the day (like the Esc menu) and turn the game's controls off, every frame while open.</summary>
        private static void HoldGame()
        {
            var gm = GameManager.Singleton;
            if (gm != null && gm.gameState == GameManager.GameState.Playing)
            {
                Time.timeScale = 0f;
                _wePaused = true;
            }
            var input = InputManager.Singleton;
            if (input != null && input.inputActions != null && input.inputActions.PlayerActionMap.enabled)
            {
                input.inputActions.PlayerActionMap.Disable();
                _weDisabledInput = true;
            }
        }

        private static void RestoreInput()
        {
            if (!_weDisabledInput) return;
            _weDisabledInput = false;
            var input = InputManager.Singleton;
            if (input != null && input.inputActions != null) input.inputActions.PlayerActionMap.Enable();
        }

        private static void Send(string text)
        {
            text = text?.Trim();
            if (!string.IsNullOrEmpty(text) && ApClient.Connected)
            {
                try { ApClient.Session.Say(text); }
                catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Chat send failed: " + e.Message); }
                History.Remove(text);
                History.Insert(0, text);
                if (History.Count > MaxHistory) History.RemoveAt(History.Count - 1);
            }
            Close();
        }

        private static void StepHistory(int step)
        {
            if (History.Count == 0) return;
            _historyIndex = Mathf.Clamp(_historyIndex + step, -1, History.Count - 1);
            _field.text = _historyIndex < 0 ? "" : History[_historyIndex];
            _field.caretPosition = _field.text.Length;
        }

        /// <summary>The newest lines that fit, `_scroll` lines up from the end.</summary>
        private static void DrawLog()
        {
            List<string> lines;
            lock (Lock)
            {
                _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, Log.Count - 1));
                if (_drawnVersion == _logVersion && _drawnScroll == _scroll) return;
                _drawnVersion = _logVersion;
                _drawnScroll = _scroll;
                lines = new List<string>(Log);
            }
            float width = BoxWidth - 32f, height = LogHeight - 16f;
            var picked = new List<string>();
            for (int i = lines.Count - 1 - _scroll; i >= 0; i--)
            {
                picked.Insert(0, lines[i]);
                if (_logText.GetPreferredValues(string.Join("\n", picked), width, 0f).y > height)
                {
                    picked.RemoveAt(0);
                    break;
                }
            }
            _logText.text = picked.Count == 0
                ? "<color=#AAAAAA>Type a message, or a command like !hint. Enter sends, Esc closes.</color>"
                : string.Join("\n", picked);
        }

        private static bool Build()
        {
            if (UiKit.Font(UiKit.VcrFont) == null) return false;
            var root = UiKit.Overlay();
            var anchor = UiKit.Rect("AP Chat", root, Vector2.zero, new Vector2(BoxWidth, LogHeight + InputHeight + 8f));
            anchor.anchorMin = anchor.anchorMax = anchor.pivot = Vector2.zero;
            anchor.anchoredPosition = new Vector2(16f, Notifications.ChatBottom());
            _box = anchor.gameObject;

            var logPanel = UiKit.Panel(anchor, Vector2.zero, new Vector2(BoxWidth, LogHeight));
            logPanel.rectTransform.anchorMin = logPanel.rectTransform.anchorMax = logPanel.rectTransform.pivot = Vector2.zero;
            logPanel.rectTransform.anchoredPosition = new Vector2(0f, InputHeight + 8f);
            _logText = UiKit.Text(logPanel.transform, Vector2.zero, Vector2.zero, UiKit.VcrFont, 22f, Color.white,
                                  TextAlignmentOptions.BottomLeft, FontStyles.Normal);
            _logText.textWrappingMode = TextWrappingModes.Normal;
            var lrt = _logText.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(16f, 8f);
            lrt.offsetMax = new Vector2(-16f, -8f);

            var inputPanel = UiKit.Panel(anchor, Vector2.zero, new Vector2(BoxWidth, InputHeight), 0.97f);
            inputPanel.rectTransform.anchorMin = inputPanel.rectTransform.anchorMax = inputPanel.rectTransform.pivot = Vector2.zero;
            inputPanel.gameObject.SetActive(false);  // TMP_InputField wants its parts before it is enabled
            var area = UiKit.Rect("Text Area", inputPanel.transform, Vector2.zero, Vector2.zero);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(16f, 4f);
            area.offsetMax = new Vector2(-16f, -4f);
            area.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text = UiKit.Text(area, Vector2.zero, Vector2.zero, UiKit.VcrFont, 26f, Color.white,
                                  TextAlignmentOptions.Left, FontStyles.Normal);
            var placeholder = UiKit.Text(area, Vector2.zero, Vector2.zero, UiKit.VcrFont, 26f, new Color(1, 1, 1, 0.35f),
                                         TextAlignmentOptions.Left, FontStyles.Normal);
            foreach (var t in new[] { text, placeholder })
            {
                t.rectTransform.anchorMin = Vector2.zero;
                t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            }
            placeholder.text = "Say something, or !hint <item>";
            _field = inputPanel.gameObject.AddComponent<TMP_InputField>();
            _field.textViewport = area;
            _field.textComponent = text;
            _field.placeholder = placeholder;
            _field.fontAsset = text.font;
            _field.pointSize = 26f;
            _field.richText = false;
            _field.characterLimit = 500;
            _field.caretColor = Color.white;
            _field.customCaretColor = true;
            _field.selectionColor = new Color(1f, 0.78f, 0.33f, 0.5f);
            _field.onValidateInput = (s, i, c) => c == '\t' || c == '\n' || c == '\r' ? '\0' : c;
            _field.onSubmit.AddListener(Send);
            inputPanel.gameObject.SetActive(true);

            _box.SetActive(false);
            return true;
        }

        /// <summary>The chat box follows the ability buttons too (the UI Scale setting can change).</summary>
        public static void Reposition()
        {
            if (_box == null) return;
            ((RectTransform)_box.transform).anchoredPosition = new Vector2(16f, Notifications.ChatBottom());
        }
    }
}
