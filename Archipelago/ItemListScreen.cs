using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Hold Tab (the game's unused "Shop" input action, so rebinding and the controller's top button work too) to see
    /// every upgrade received, as "received / total in this seed" (slot_data item_totals), plus filler/trap counts and
    /// check progress. The shop shows multiworld checks, so this is where the player sees what they actually have.
    /// Layout: single items (x/1) first, then the rest, each alphabetical; only items in this seed.
    /// Some rows show their effect, e.g. "Berry Growth Speed (1.25x)". Colors: none received = grey; some = white with
    /// the effect in aqua; all = gold (the Buddy upgrade cost text) with the effect in green (the HUD growth speed).
    /// </summary>
    public static class ItemListScreen
    {
        private static readonly Color Partial = Color.white;
        private static readonly Color None = new Color(0.55f, 0.55f, 0.6f);
        private const string Aqua = "#00EEEE";  // AP filler color

        private struct Row { public string Name, Item; public int Have, Total, Offset; }

        // Display names; others drop "Progressive ".
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "Berry Blitz", "Ability - Berry Blitz" },
            { "Berry Fountain", "Ability - Berry Fountain" },
            { "Progressive Berry Growth", "Berry Growth Speed" },
            { "Progressive Hole Size", "Hole Max Level" },
        };

        // Effect by received count (index 0 = none received), and the item that must be owned to show it at 0.
        private static readonly Dictionary<string, string[]> Effects = new Dictionary<string, string[]>
        {
            { "Progressive Auto Pickup Range", new[] { "4.5", "5.5", "7.5", "10.5", "29.5" } },
            { "Progressive Berry Blitz Bonus Growth", new[] { "20x", "30x", "40x", "50x", "70x" } },
            { "Progressive Berry Blitz Duration", new[] { "5s", "6s", "7s", "8s", "9s", "12s" } },
            { "Progressive Berry Fountain Cooldown", new[] { "10:00", "8:48", "7:36", "6:24", "5:12", "4:00" } },
            { "Progressive Day Length", new[] { "60s", "70s", "80s", "90s", "110s", "130s", "150s", "170s", "200s", "infinite" } },
            { "Progressive Fast Ability Cooldowns", new[] { "1x", "1.5x", "2x", "2.5x", "3x" } },
            { "Progressive Golden Berry Chance", new[] { "2%", "3%", "4%", "5%", "15%" } },
            { "Progressive Golden Berry Multiplier", new[] { "5x", "8x", "11x", "14x", "17x", "22x" } },
            { "Progressive Hole Movement Range", new[] { "25", "50", "100", "150", "250", "350", "450", "550", "850", "infinite" } },
            { "Progressive Hole Movement Speed", new[] { "0.8", "1.15", "1.65", "2.3" } },
            { "Progressive Plant Upgrade", new[] { "Plant", "Bush", "Tree" } },
            { "Progressive Vacuum Capacity", new[] { "6", "12", "18", "24", "30", "36", "42", "48", "54", "60", "84" } },
        };
        private static readonly Dictionary<string, string> NeedsToShow = new Dictionary<string, string>
        {
            { "Progressive Auto Pickup Range", "Auto Pickup Coins" },
            { "Progressive Berry Blitz Bonus Growth", "Berry Blitz" },
            { "Progressive Berry Blitz Duration", "Berry Blitz" },
            { "Progressive Berry Fountain Cooldown", "Berry Fountain" },
        };
        // Levels you start with: the counter starts at 1 ("1/12", "1/20").
        private static readonly HashSet<string> StartsAtOne = new HashSet<string>
            { "Progressive Buddy Tier", "Progressive Hole Size" };

        private static List<Row> _rows = new List<Row>();
        private static int _filler, _traps;
        private static int _builtFromCount = -1;
        private static object _builtFromSlotData;

        private static bool Held()
        {
            if (!ApSaves.InMultiworld || GameManager.Singleton == null) return false;
            var input = InputManager.Singleton;
            return input != null && input.inputActions != null && input.inputActions.PlayerActionMap.Shop.IsPressed();
        }

        private static void Rebuild()
        {
            int count = ApClient.ReceivedCount;
            if (count == _builtFromCount && ReferenceEquals(_builtFromSlotData, ApClient.SlotData)) return;
            _builtFromCount = count;
            _dirty = true;
            _builtFromSlotData = ApClient.SlotData;

            var totals = new Dictionary<string, int>();
            if (ApClient.SlotData != null && ApClient.SlotData.TryGetValue("item_totals", out var raw)
                && raw is Newtonsoft.Json.Linq.JObject obj)
                foreach (var kv in obj) totals[kv.Key] = (int)kv.Value;

            var have = new Dictionary<string, int>();
            _filler = _traps = 0;
            for (int i = 0; i < count; i++)
            {
                var name = ApClient.GetReceived(i);
                if (Filler.Handles(name))
                {
                    if (name.EndsWith(" Trap")) _traps++; else _filler++;
                    continue;
                }
                have[name] = (have.TryGetValue(name, out var n) ? n : 0) + 1;
            }

            // Every upgrade in the seed (not yet received ones too, greyed), plus anything received beyond it.
            _have = have;
            _rows = totals.Keys.Union(have.Keys)
                .Select(name => new Row
                {
                    Item = name,
                    Name = Display(name),
                    Have = have.TryGetValue(name, out var h) ? h : 0,
                    Total = totals.TryGetValue(name, out var t) ? t : 0,
                    Offset = StartsAtOne.Contains(name) ? 1 : 0,
                })
                // Upgrades the seed has exactly one of come first, then the rest; each group A-Z. Sorted by the seed's
                // total only: extra copies from the server's /send must not move a row.
                .OrderBy(r => r.Total == 1 ? 0 : 1)
                .ThenBy(r => r.Name, System.StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static Dictionary<string, int> _have = new Dictionary<string, int>();

        private static string Display(string name) =>
            Names.TryGetValue(name, out var n) ? n : name.StartsWith("Progressive ") ? name.Substring(12) : name;

        /// <summary>The row's effect, e.g. "1.25x", or null when it shows none.</summary>
        private static string Effect(Row r)
        {
            if (r.Item == "Progressive Berry Growth")
                return (1f + 0.25f * r.Have).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "x";
            if (r.Item == "Progressive JUICED Multiplier")
            {
                // The game's own value (base 2 + JUICED_MultiplierValues), so it always matches the shop's text.
                var stats = PlayerStats.Singleton;
                return stats == null ? null
                    : stats.juiced_GrowthMultiplier.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x";
            }
            if (!Effects.TryGetValue(r.Item, out var values)) return null;
            if (r.Have == 0 && NeedsToShow.TryGetValue(r.Item, out var parent)
                && !(_have.TryGetValue(parent, out var p) && p > 0)) return null;
            return values[Mathf.Clamp(r.Have, 0, values.Length - 1)];
        }

        // ---- the game's own colors, read once from the HUD ----
        private static Color? _gold, _green;

        private static Color Gold()
        {
            if (_gold == null && HudManager.Singleton != null)
            {
                var text = HarmonyLib.Traverse.Create(HudManager.Singleton).Field("cultistsUpgradeCost_Display")
                    .GetValue<TMPro.TMP_Text>();
                if (text != null) _gold = text.color;
            }
            return _gold ?? UiKit.StarYellow;
        }

        private static Color Green()
        {
            if (_green == null)
                foreach (var t in Object.FindObjectsByType<UpdateCurrencyText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (t.isGrowthRate)
                    {
                        _green = HarmonyLib.Traverse.Create(t).Field("textColor_GrowthRate_Normal").GetValue<Color>();
                        break;
                    }
            return _green ?? new Color(0.36f, 0.89f, 0.36f);
        }

        // ---- drawing: the shop description bar's rounded black panel, VCR title, handwritten rows ----
        private static RectTransform _root;
        private static UnityEngine.UI.Image _bg;
        private static TMPro.TextMeshProUGUI _titleText, _checksText, _footer;
        private static readonly List<TMPro.TextMeshProUGUI> NameTexts = new List<TMPro.TextMeshProUGUI>();
        private static readonly List<TMPro.TextMeshProUGUI> Counts = new List<TMPro.TextMeshProUGUI>();
        private static bool _dirty = true;

        /// <summary>Called every frame: shown while the Shop action (Tab) is held.</summary>
        public static void Tick()
        {
            if (!Held())
            {
                if (_root != null) _root.gameObject.SetActive(false);
                return;
            }
            if (_root == null && !Build()) return;
            Rebuild();
            if (_dirty) Layout();
            var session = ApClient.Session;
            _checksText.text = session == null ? ""
                : $"Checks {session.Locations.AllLocationsChecked.Count} / {session.Locations.AllLocations.Count}";
            _root.gameObject.SetActive(true);
        }

        private static Color ColorOf(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.cyan;

        private static bool Build()
        {
            if (UiKit.Font(UiKit.HandFont) == null) return false;
            _root = UiKit.Rect("AP Item List", UiKit.Overlay(), Vector2.zero, Vector2.zero);
            _bg = UiKit.Panel(_root, Vector2.zero, new Vector2(400f, 300f));
            _titleText = UiKit.Text(_root, Vector2.zero, new Vector2(900f, 50f), UiKit.VcrFont, 44f, Color.white,
                                    TMPro.TextAlignmentOptions.Center);
            _titleText.text = "RECEIVED UPGRADES";
            _checksText = UiKit.Text(_root, Vector2.zero, new Vector2(900f, 30f), UiKit.HandFont, 26f, UiKit.OffWhite,
                                     TMPro.TextAlignmentOptions.Center);
            _footer = UiKit.Text(_root, Vector2.zero, new Vector2(900f, 30f), UiKit.HandFont, 24f, None,
                                 TMPro.TextAlignmentOptions.Center);
            NameTexts.Clear();
            Counts.Clear();
            _dirty = true;
            return true;
        }

        private static void Layout()
        {
            _dirty = false;
            const float rowH = 34f, colW = 460f, numW = 100f, gap = 40f, head = 112f, foot = 64f;
            int cols = _rows.Count > 12 ? 2 : 1;
            int perCol = Mathf.Max(1, cols == 2 ? Mathf.CeilToInt(_rows.Count / 2f) : _rows.Count);
            float w = cols * colW + (cols - 1) * gap + 70f;
            float h = head + perCol * rowH + foot;
            _bg.rectTransform.sizeDelta = new Vector2(w, h);
            float top = h / 2f;
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, top - 40f);
            _checksText.rectTransform.anchoredPosition = new Vector2(0f, top - 82f);
            _footer.rectTransform.anchoredPosition = new Vector2(0f, -h / 2f + 32f);
            _footer.text = $"Filler received: {_filler}     Traps received: {_traps}";

            int needed = Mathf.Max(1, _rows.Count);
            while (NameTexts.Count < needed)
            {
                var name = UiKit.Text(_root, Vector2.zero, new Vector2(colW - numW, rowH), UiKit.HandFont, 26f, Color.white,
                                      TMPro.TextAlignmentOptions.Left);
                name.enableAutoSizing = true;  // "Berry Fountain Cooldown (10:00)" must fit
                name.fontSizeMin = 16f;
                name.fontSizeMax = 26f;
                NameTexts.Add(name);
                Counts.Add(UiKit.Text(_root, Vector2.zero, new Vector2(numW, rowH), UiKit.HandFont, 26f, Color.white,
                                      TMPro.TextAlignmentOptions.Right));
            }
            for (int i = 0; i < NameTexts.Count; i++)
            {
                bool on = i < needed;
                NameTexts[i].gameObject.SetActive(on);
                Counts[i].gameObject.SetActive(on && _rows.Count > 0);
                if (!on) continue;
                // Two columns are filled row by row (left, right, left, ...), so the single upgrades (x/1, sorted
                // first) share the top rows.
                int col = cols == 2 ? i % 2 : 0, row = cols == 2 ? i / 2 : i;
                float x0 = -w / 2f + 35f + col * (colW + gap);
                float y = top - head - row * rowH - rowH / 2f;
                NameTexts[i].rectTransform.anchoredPosition = new Vector2(x0 + (colW - numW) / 2f, y);
                Counts[i].rectTransform.anchoredPosition = new Vector2(x0 + colW - numW / 2f, y);
                if (_rows.Count == 0)
                {
                    NameTexts[i].text = "Nothing received yet.";
                    NameTexts[i].color = None;
                    continue;
                }
                var r = _rows[i];
                bool done = r.Total > 0 && r.Have >= r.Total;
                var color = r.Have == 0 ? None : done ? Gold() : Partial;
                var effect = Effect(r);
                string effectColor = r.Have == 0 ? null
                    : "#" + ColorUtility.ToHtmlStringRGB(done ? Green() : ColorOf(Aqua));
                NameTexts[i].text = effect == null ? r.Name
                    : effectColor == null ? $"{r.Name} ({effect})" : $"{r.Name} <color={effectColor}>({effect})</color>";
                NameTexts[i].color = color;
                Counts[i].text = r.Total > 0 ? $"{r.Have + r.Offset}/{r.Total + r.Offset}" : r.Have.ToString();
                Counts[i].color = color;
            }
        }
    }
}
