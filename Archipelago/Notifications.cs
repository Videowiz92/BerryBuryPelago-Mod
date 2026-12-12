using System.Collections.Generic;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// In-game popups. Item messages (found / sent / received, worded like other Archipelago clients),
    /// filler/trap effects and game notices go to mod config "Messages / ItemPopups" (default top left); chat, hints and
    /// other server messages (ChatClient) to "Messages / ChatPopups" (default bottom left). Each corner is one stack, so
    /// the same corner for both combines them. The newest row sits at the corner. Bottom left stays above the Berry
    /// Blitz / Berry Fountain cooldown buttons. Thread-safe: server messages arrive on a background thread.
    /// </summary>
    public static class Notifications
    {
        public static readonly Color ItemColor = new Color(0.75f, 0.9f, 1f);
        public static readonly Color FillerColor = new Color(0.8f, 1f, 0.75f);
        public static readonly Color TrapColor = new Color(1f, 0.6f, 0.55f);

        private const float Seconds = 6f, TrapSeconds = 10f, ChatSeconds = 8f;

        private static readonly MessageStack[] Stacks =
        {
            new MessageStack("AP Popups Top Left", top: true, right: false),
            new MessageStack("AP Popups Bottom Left", top: false, right: false),
            new MessageStack("AP Popups Top Right", top: true, right: true),
            new MessageStack("AP Popups Bottom Right", top: false, right: true),
        };

        private static MessageStack StackAt(PopupPosition position) =>
            position == PopupPosition.Off ? null : Stacks[(int)position];

        /// <summary>Items, filler/traps and game notices.</summary>
        public static void Show(string text, Color color) =>
            StackAt(ModConfig.ItemPopups?.Value ?? PopupPosition.TopLeft)
                ?.Add(text, color, color == TrapColor ? TrapSeconds : Seconds, chat: false);

        /// <summary>Chat, hints and server messages (already colored rich text). Not while the chat box is open: the
        /// box shows them already.</summary>
        public static void ShowChat(string text)
        {
            if (ChatClient.IsOpen) return;
            StackAt(ModConfig.ChatPopups?.Value ?? PopupPosition.BottomLeft)?.Add(text, Color.white, ChatSeconds, chat: true);
        }

        /// <summary>The chat box opened: its log shows the chat popups, so drop them.</summary>
        public static void OnChatOpened()
        {
            foreach (var stack in Stacks) stack.RemoveChat();
        }

        /// <summary>Hooked to the session's MessageLog after connecting: the item messages for the top-left stack.</summary>
        public static void OnServerMessage(LogMessage message)
        {
            if (!(message is ItemSendLogMessage send) || message is HintItemSendLogMessage) return;
            bool fromMe = send.IsSenderTheActivePlayer, toMe = send.IsReceiverTheActivePlayer;
            // Item colored by type, other players in pale yellow (same colors as the shop and prop texts).
            var item = $"<color={Scouting.ColorOf(send.Item.Flags)}>{send.Item.ItemName}</color>";
            var where = send.Item.LocationName;
            string Who(string name) => $"<color={Scouting.PlayerColor}>{name}</color>";
            if (fromMe && toMe) Show($"You found your {item} ({where})", Color.white);
            else if (fromMe) Show($"You sent {item} to {Who(send.Receiver.Name)}", Color.white);
            else if (toMe) Show($"Received {item} from {Who(send.Sender.Name)}", Color.white);
        }

        /// <summary>Called every frame.</summary>
        public static void Tick()
        {
            if (UiKit.Font(UiKit.HandFont) == null) return;
            // The chat box sits bottom left: that corner's popups wait while it is open.
            Stacks[(int)PopupPosition.TopLeft].Tick(16f, false);
            Stacks[(int)PopupPosition.BottomLeft].Tick(ChatBottom(), ChatClient.IsOpen);
            Stacks[(int)PopupPosition.TopRight].Tick(TopRightEdge(), false);
            Stacks[(int)PopupPosition.BottomRight].Tick(16f, false);
        }

        // ---- keeping stacks clear of the game's HUD. Bottom left: measured from the ability buttons once a second.
        // Top right: a fixed height, because the JUICED / BLITZ bars move around and never measured the same twice ----

        /// <summary>Top of the top-right stack at 1080 high and UI Scale 100%: the BLITZ bar (the lowest top-right HUD
        /// line) ends at about 240 on a 1920x1080 screen, plus a 12 px gap.</summary>
        private const float TopRightAt1080 = 252f;
        private static float _chatBottom = 16f, _topRight = 16f, _nextMeasure;
        private static bool _measured;
        private static readonly string[] ReadyFrames = { "berryBlitz_ReadyToUse_Image", "bigHole_ReadyToUse_Image" };

        private static readonly string[] AbilityButtons = { "berryBlitz_UI_Parent", "bigHole_UI_Parent" };

        /// <summary>Bottom edge for the bottom-left stack and the chat box (overlay units, 1080 high): just above the
        /// HUD's Berry Blitz / Berry Fountain buttons. Outside a game: 16.</summary>
        public static float ChatBottom()
        {
            Measure();
            return _chatBottom;
        }

        /// <summary>Top edge for the top-right stack: just below the Money / Star Orb / growth lines and the BLITZ bar.</summary>
        private static float TopRightEdge()
        {
            Measure();
            return _topRight;
        }

        private static void Measure()
        {
            if (Time.unscaledTime < _nextMeasure) return;
            _nextMeasure = Time.unscaledTime + 1f;
            var hud = HudManager.Singleton;
            // Paused (settings screen, chat box): keep the last edges, the menu can move them.
            if (hud != null && Time.timeScale == 0f && _measured) return;
            float bottomLeft = 16f, topRight = 16f;
            if (hud != null)
            {
                float toUnits = 1080f / Mathf.Max(1, Screen.height);
                var t = HarmonyLib.Traverse.Create(hud);
                // The white "ready" frame around an ability button is left out: the stack lines up with the button
                // as it looks on cooldown.
                var skip = new HashSet<Transform>();
                foreach (var name in ReadyFrames)
                {
                    var frame = t.Field(name).GetValue<GameObject>();
                    if (frame != null) skip.Add(frame.transform);
                }
                foreach (var name in AbilityButtons)
                    if (ScreenRect(t.Field(name).GetValue<GameObject>(), skip, out var r, out var low, out _) && r.xMax < Screen.width * 0.5f)
                    {
                        float edge = r.yMax * toUnits + 12f;
                        if (edge > bottomLeft) bottomLeft = edge;
                    }
                // UI Scale shrinks the HUD around the pivot of the game's `hudScale_Object`, not around the top of the
                // screen, so the fixed height is scaled around that point too.
                topRight = TopRightAt1080;
                var scaler = t.Field("hudScale_Object").GetValue<GameObject>();
                if (scaler != null)
                {
                    float s = scaler.transform.localScale.y;
                    var canvas = scaler.GetComponentInParent<Canvas>(true);
                    var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                    float pivotTop = (Screen.height - RectTransformUtility.WorldToScreenPoint(cam, scaler.transform.position).y) * toUnits;
                    topRight = pivotTop + (TopRightAt1080 - pivotTop) * s;
                }
                _measured = true;
            }
            else _measured = false;
            bottomLeft = Mathf.Min(bottomLeft, 600f);
            topRight = Mathf.Min(topRight, 600f);
            if (Mathf.Abs(bottomLeft - _chatBottom) > 1f || Mathf.Abs(topRight - _topRight) > 1f)
                Plugin.Log($"[AP] Popup edges: bottom left {bottomLeft:0}, top right {topRight:0} (screen {Screen.width}x{Screen.height})");
            _chatBottom = bottomLeft;
            _topRight = topRight;
        }

        /// <summary>The screen-pixel rectangle around the images and texts of an object, also while the object itself is
        /// hidden (so popups don't jump when a bar appears). Children that are switched off inside it, and the parts
        /// under `skip`, are left out. `top` / `bottom` name the highest / lowest part.</summary>
        private static bool ScreenRect(GameObject go, HashSet<Transform> skip, out Rect rect, out string top, out string bottom)
        {
            rect = default;
            top = bottom = "-";
            if (go == null) return false;
            var canvas = go.GetComponentInParent<Canvas>(true);
            var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            foreach (var graphic in go.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                if (!graphic.enabled || graphic.color.a < 0.01f || !ShownInside(graphic.transform, go.transform, skip)) continue;
                graphic.rectTransform.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var p = RectTransformUtility.WorldToScreenPoint(cam, corner);
                    xMin = Mathf.Min(xMin, p.x);
                    xMax = Mathf.Max(xMax, p.x);
                    if (p.y < yMin) { yMin = p.y; bottom = go.name + "/" + graphic.name; }
                    if (p.y > yMax) { yMax = p.y; top = go.name + "/" + graphic.name; }
                }
            }
            if (xMin > xMax) return false;
            rect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

        /// <summary>True if every object from `t` up to (not including) `root` is switched on and not in `skip`.</summary>
        private static bool ShownInside(Transform t, Transform root, HashSet<Transform> skip)
        {
            for (; t != null && t != root; t = t.parent)
                if (!t.gameObject.activeSelf || skip.Contains(t)) return false;
            return true;
        }

        /// <summary>One stack of rounded black rows on the mod's overlay (the shop bar's panel + the handwritten font).</summary>
        private class MessageStack
        {
            private const int MaxShown = 6;
            private const float RowHeight = 46f, RowGap = 6f;

            private class Entry
            {
                public string Text;
                public Color Color;
                public float Until = -1f;  // set when first drawn
                public float Duration;
                public bool Chat;
            }

            private readonly string _name;
            private readonly bool _top, _right;
            private readonly object _lock = new object();
            private readonly List<Entry> _entries = new List<Entry>();
            private readonly List<UnityEngine.UI.Image> _panels = new List<UnityEngine.UI.Image>();
            private readonly List<TMPro.TextMeshProUGUI> _texts = new List<TMPro.TextMeshProUGUI>();
            private RectTransform _stack;

            public MessageStack(string name, bool top, bool right)
            {
                _name = name;
                _top = top;
                _right = right;
            }

            public void Add(string text, Color color, float duration, bool chat)
            {
                lock (_lock)
                {
                    _entries.Add(new Entry { Text = text, Color = color, Duration = duration, Chat = chat });
                    if (_entries.Count > 50) _entries.RemoveAt(0);
                }
            }

            public void RemoveChat()
            {
                lock (_lock) _entries.RemoveAll(e => e.Chat);
            }

            /// <summary>Newest row at the corner; `edge` = distance from the top or bottom of the screen. While
            /// hidden, waiting rows keep waiting (their time starts when they are first drawn).</summary>
            public void Tick(float edge, bool hidden)
            {
                var shown = new List<Entry>();
                lock (_lock)
                {
                    float now = Time.unscaledTime;
                    _entries.RemoveAll(e => e.Until >= 0f && e.Until < now);
                    if (!hidden)
                    {
                        shown = _entries.GetRange(0, Mathf.Min(MaxShown, _entries.Count));
                        foreach (var e in shown) if (e.Until < 0f) e.Until = now + e.Duration;
                    }
                }
                var pivot = new Vector2(_right ? 1f : 0f, _top ? 1f : 0f);
                if (_stack == null)
                {
                    _stack = UiKit.Rect(_name, UiKit.Overlay(), Vector2.zero, Vector2.zero);
                    _stack.anchorMin = _stack.anchorMax = _stack.pivot = pivot;
                    _panels.Clear();
                    _texts.Clear();
                }
                _stack.anchoredPosition = new Vector2(_right ? -16f : 16f, _top ? -edge : edge);
                while (_panels.Count < MaxShown)
                {
                    var panel = UiKit.Panel(_stack, Vector2.zero, new Vector2(100f, RowHeight));
                    panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = panel.rectTransform.pivot = pivot;
                    var text = UiKit.Text(panel.transform, Vector2.zero, Vector2.zero, UiKit.HandFont, 28f, Color.white,
                                          TMPro.TextAlignmentOptions.Left);
                    var rt = text.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = new Vector2(16f, 2f);
                    rt.offsetMax = new Vector2(-16f, -2f);
                    _panels.Add(panel);
                    _texts.Add(text);
                }

                // Rows end before the middle of the screen (the HUD's hole level text sits top centre); longer messages
                // wrap onto more lines.
                float maxWidth = Mathf.Clamp(((RectTransform)UiKit.Overlay()).rect.width / 2f - 160f, 400f, 1150f);
                float offset = 0f;
                for (int row = 0; row < MaxShown; row++)
                {
                    int i = shown.Count - 1 - row;  // row 0 = newest, at the corner
                    bool on = i >= 0;
                    _panels[row].gameObject.SetActive(on);
                    if (!on) continue;
                    var text = _texts[row];
                    if (text.text != shown[i].Text) text.text = shown[i].Text;
                    text.color = shown[i].Color;
                    float oneLine = text.GetPreferredValues(shown[i].Text, 5000f, RowHeight).x + 34f;
                    float width = Mathf.Min(oneLine, maxWidth), height = RowHeight;
                    if (oneLine > maxWidth)
                    {
                        text.textWrappingMode = TMPro.TextWrappingModes.Normal;
                        height = Mathf.Max(RowHeight, text.GetPreferredValues(shown[i].Text, maxWidth - 32f, 0f).y + 14f);
                    }
                    else text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    _panels[row].rectTransform.sizeDelta = new Vector2(width, height);
                    _panels[row].rectTransform.anchoredPosition = new Vector2(0f, _top ? -offset : offset);
                    offset += height + RowGap;
                }
            }
        }
    }
}
