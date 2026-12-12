using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BerryAP.Ap
{
    /// <summary>
    /// Shop pages 2..N: the same shop tree again, every slot a new check, at that page's price. Shop N opens
    /// after the (N-1)-th Rewind. Location IDs: 5000 + (N-2)*100 + slot (slot 1..87 = the Shop 1 location ID).
    /// The page shown only changes the check buttons' bought state and price on screen; the game's save always sees
    /// Shop 1 (the shop is switched back to Shop 1 before the day starts). Pages 2+ purchases are kept in
    /// shop_pages.txt next to the save, and the server's checked locations. The page you were on comes back when the
    /// shop opens again, also after quitting (shop_last_page.txt).
    /// </summary>
    public static class ShopPages
    {
        public static int Current { get; private set; } = 1;

        public static int Count => Mathf.Clamp((int)ApClient.SlotInt("shop_pages", 1), 1, 35);

        /// <summary>
        /// A vanilla price on a page: x (page / pages) x (1 + pages^2 %), rounded up; 1 page = vanilla.
        /// Same sum as the apworld's data.page_price.
        /// </summary>
        public static int PagePrice(long price, int page)
        {
            long pages = Count;
            if (pages <= 1) return (int)price;
            long result = (price * page * (100 + pages * pages) + 100 * pages - 1) / (100 * pages);
            return (int)System.Math.Min(int.MaxValue, result);
        }

        /// <summary>The slot that must be bought before this one on the shown page, or null if it can be bought.</summary>
        public static UpgradeTreeButton ChainBlocker(UpgradeTreeButton button)
        {
            foreach (var need in button.preReqUpgrades)
                if (need != null && !need.isUnlocked) return need;
            return null;
        }

        public static bool ChainLocked(UpgradeTreeButton button) => ChainBlocker(button) != null;

        /// <summary>Pages open so far: Shop N needs N-1 Rewinds.</summary>
        public static int Open => PlayerStats.Singleton == null ? 1
            : Mathf.Min(Count, 1 + PlayerStats.Singleton.rewind_TimesUsed);

        public static long LocationFor(long shop1Location, int page) =>
            page <= 1 ? shop1Location : 5000 + (page - 2) * 100 + shop1Location;

        public static long LocationFor(long shop1Location) => LocationFor(shop1Location, Current);

        // Shop 1 bought state while another page is shown.
        private static readonly Dictionary<UpgradeTreeButton, bool> Shop1State = new Dictionary<UpgradeTreeButton, bool>();
        private static readonly Dictionary<UpgradeTreeButton, Color> ImageColor = new Dictionary<UpgradeTreeButton, Color>();
        private static Color? _defaultImageColor;
        private static readonly HashSet<long> Bought = new HashSet<long>();  // pages 2+ only

        public static void OnSceneStart()
        {
            Current = 1;
            Patches.RewindFlagPatch.Rewinding = false;
            Shop1State.Clear();
            ImageColor.Clear();
            LoadBought();
            LoadLastPage();
            _shopFrames = 0;
        }

        // ---- the page you were on, shown again when the shop opens ----
        private static int _lastPage = 1;
        private static int _shopFrames;  // frames since the shop opened

        /// <summary>Called just before the shop closes (ShopCloseResetPagePatch), before it switches back to Shop 1.</summary>
        public static void RememberPage()
        {
            if (_lastPage == Current) return;
            _lastPage = Current;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LastPagePath));
                File.WriteAllText(LastPagePath, _lastPage.ToString());
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not save shop_last_page.txt: " + e.Message); }
        }

        private static string LastPagePath =>
            Path.Combine(Application.persistentDataPath, ApSaves.SubFolder(), "shop_last_page.txt");

        private static void LoadLastPage()
        {
            _lastPage = 1;
            try
            {
                if (File.Exists(LastPagePath) && int.TryParse(File.ReadAllText(LastPagePath).Trim(), out var page))
                    _lastPage = Mathf.Max(1, page);
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not read shop_last_page.txt: " + e.Message); }
        }

        /// <summary>A few frames after the shop opens (the game sets the slots up first), go back to the last page.</summary>
        private static void RestoreLastPage(GameManager gm)
        {
            if (gm.gameState != GameManager.GameState.RoundOverShop)
            {
                _shopFrames = 0;
                return;
            }
            if (++_shopFrames == 3 && _lastPage > 1 && Current == 1 && ApSaves.InMultiworld)
                Show(_lastPage);  // clamped to the pages open so far
        }

        public static bool IsBought(long locationId) => Bought.Contains(locationId) || PropChecks.IsChecked(locationId);

        public static void RecordPurchase(long locationId)
        {
            if (locationId < 5000) return;
            Bought.Add(locationId);
            SaveBought();
        }

        /// <summary>Shop 1 bought state, also while another page is shown.</summary>
        public static bool Shop1Bought(UpgradeTreeButton button) =>
            Current != 1 && Shop1State.TryGetValue(button, out var b) ? b : button.isUnlocked;

        public static IEnumerable<long> BoughtOnOtherPages => Bought;

        public static void Show(int page)
        {
            if (!ShopLines.EnsureBuilt()) return;
            page = Mathf.Clamp(page, 1, Open);
            if (page == Current) return;
            var all = ShopLines.All.ToList();
            foreach (var kv in all) RememberImageColor(kv.Key);
            if (Current == 1)
                foreach (var kv in all) Shop1State[kv.Key] = kv.Key.isUnlocked;

            Current = page;
            foreach (var kv in all)
            {
                var button = kv.Key;
                bool bought = page == 1 ? Shop1State.TryGetValue(button, out var b) && b : IsBought(LocationFor(kv.Value));
                if (bought) ShopChecks.MarkBought(button);
                else MarkNotBought(button);
                button.CalculateCurrentPrice();  // PagePricePatch
            }
            if (page == 1) Shop1State.Clear();
            UpgradeTreeManager.Singleton.UpdateAllUpgradeTreeTiles();
            Plugin.Log($"[AP] Showing Shop {page}");
        }

        private static void RememberImageColor(UpgradeTreeButton button)
        {
            var image = button.GetComponent<Image>();
            if (image == null || button.isUnlocked || ImageColor.ContainsKey(button)) return;
            ImageColor[button] = image.color;
            if (_defaultImageColor == null) _defaultImageColor = image.color;
        }

        private static void MarkNotBought(UpgradeTreeButton button)
        {
            button.isUnlocked = false;
            var image = button.GetComponent<Image>();
            if (image == null) return;
            if (ImageColor.TryGetValue(button, out var c)) image.color = c;
            else if (_defaultImageColor != null) image.color = _defaultImageColor.Value;
            // The backer color is set by UpdateAllUpgradeTreeTiles (ChangeVisualsBasedOnAffordability).
        }

        /// <summary>PageUp / PageDown switch pages (IMGUI key events: the game uses the new Input System).</summary>
        public static void OnGUI()
        {
            var gm = GameManager.Singleton;
            if (gm == null || gm.gameState != GameManager.GameState.RoundOverShop || Count <= 1) return;
            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.PageUp || e.keyCode == KeyCode.PageDown))
            {
                Show(Current + (e.keyCode == KeyCode.PageDown ? 1 : -1));
                e.Use();
            }
        }

        // ---- page selector, in the left end of the shop's black description bar ----
        private static RectTransform _selector;
        private static TMPro.TextMeshProUGUI _label, _note;
        private static Button _prev, _next;
        private static readonly AccessTools.FieldRef<HudManager, GameObject> DescriptionBox =
            AccessTools.FieldRefAccess<HudManager, GameObject>("UpgradeTree_DescriptionBox_Parent");
        private static readonly AccessTools.FieldRef<HudManager, TMPro.TMP_Text> DescriptionText =
            AccessTools.FieldRefAccess<HudManager, TMPro.TMP_Text>("UpgradeTree_DescriptionBox_DescriptionText");

        public static void Tick()
        {
            var gm = GameManager.Singleton;
            if (gm == null || HudManager.Singleton == null || Count <= 1) return;
            RestoreLastPage(gm);
            if (_selector == null && !BuildSelector()) return;
            PlaceSelector();
            _label.text = $"SHOP {Current}/{Count}";  // like the game's own "SHOP" title, which isn't translated
            _prev.interactable = Current > 1;
            _next.interactable = Current < Open;
            bool locked = Current == Open && Open < Count;
            _note.gameObject.SetActive(locked);
            if (locked)
            {
                var gameFont = DescriptionText(HudManager.Singleton)?.font;  // the game swaps fonts for CJK languages
                if (gameFont != null && _note.font != gameFont) _note.font = gameFont;
                _note.text = ModText.OpensAfterRewind(Open);
            }
        }

        /// <summary>
        /// The black bar (1890 wide) is wider than the HUD canvas (1600 x 900 reference), so it runs past both screen
        /// edges: place the selector from the visible left edge of the screen, not from the bar's own edge.
        /// </summary>
        private static void PlaceSelector()
        {
            var bar = (RectTransform)_selector.parent;
            var canvas = bar.GetComponentInParent<Canvas>()?.rootCanvas;
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var screenLeft = new Vector2(0f, Screen.height * 0.5f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(bar, screenLeft, cam, out var local)) return;
            float x = Mathf.Max(local.x + 125f, -bar.rect.width / 2f + 110f);
            if (Mathf.Abs(_selector.anchoredPosition.x - x) > 0.5f) _selector.anchoredPosition = new Vector2(x, 0f);
        }

        private static bool BuildSelector()
        {
            var box = DescriptionBox(HudManager.Singleton);
            var backer = box != null ? box.transform.parent.Find("Description Box _ Black Backer") : null;
            if (backer == null) return false;
            _selector = UiKit.Rect("AP Shop Pages", backer, Vector2.zero, new Vector2(200f, 190f));
            PlaceSelector();

            _label = UiKit.Text(_selector, new Vector2(0f, 48f), new Vector2(200f, 44f), UiKit.VcrFont, 34f,
                                Color.white, TMPro.TextAlignmentOptions.Center);
            var arrow = UiKit.Sprite("VCR_PlaySymbol");
            var nextImg = UiKit.Image(_selector, new Vector2(45f, -2f), new Vector2(46f, 46f), arrow, Color.white);
            var prevImg = UiKit.Image(_selector, new Vector2(-45f, -2f), new Vector2(46f, 46f), arrow, Color.white);
            prevImg.rectTransform.localScale = new Vector3(-1f, 1f, 1f);  // the play symbol points right
            _next = UiKit.Button(nextImg, () => Show(Current + 1));
            _prev = UiKit.Button(prevImg, () => Show(Current - 1));

            _label.enableAutoSizing = true;  // "SHOP 10/35" must fit
            _label.fontSizeMin = 18f;
            _label.fontSizeMax = 34f;

            _note = UiKit.Text(_selector, new Vector2(0f, -52f), new Vector2(196f, 50f), UiKit.HandFont, 20f,
                               UiKit.OffWhite, TMPro.TextAlignmentOptions.Center);
            _note.textWrappingMode = TMPro.TextWrappingModes.Normal;
            _note.enableAutoSizing = true;
            _note.fontSizeMin = 11f;
            _note.fontSizeMax = 20f;
            Plugin.Log("[AP] Shop page selector built");
            return true;
        }

        // ---- pages 2+ purchases, next to the save ----
        private static string FilePath =>
            Path.Combine(Application.persistentDataPath, ApSaves.SubFolder(), "shop_pages.txt");

        private static void LoadBought()
        {
            Bought.Clear();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var part in File.ReadAllText(FilePath).Split(','))
                    if (long.TryParse(part.Trim(), out var id)) Bought.Add(id);
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not read shop_pages.txt: " + e.Message); }
        }

        private static void SaveBought()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, string.Join(",", Bought.OrderBy(x => x)));
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not save shop_pages.txt: " + e.Message); }
        }
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    /// <summary>Every check slot costs its page's price, and Rewind n costs Shop n's.</summary>
    [HarmonyPatch(typeof(UpgradeTreeButton), nameof(UpgradeTreeButton.CalculateCurrentPrice))]
    public static class PagePricePatch
    {
        public static void Postfix(UpgradeTreeButton __instance)
        {
            if (!ApSaves.InMultiworld) return;
            if (__instance.upgradeIdentity == UpgradeTreeIdentity.Rewind)
            {
                // calculatedPrice is the vanilla Rewind price here (it stops rising at $2M).
                if (PlayerStats.Singleton == null) return;
                int next = PlayerStats.Singleton.rewind_TimesUsed + 1;  // the Rewind being bought
                __instance.calculatedPrice =
                    ShopPages.PagePrice(__instance.calculatedPrice, Mathf.Min(next, ShopPages.Count));
            }
            else if (ShopLines.IsCheck(__instance, out _))
                __instance.calculatedPrice = ShopPages.PagePrice(__instance.basePrice, ShopPages.Current);
        }
    }

    /// <summary>Every check slot is visible from the start.</summary>
    [HarmonyPatch(typeof(UpgradeTreeManager), nameof(UpgradeTreeManager.UpdateAllUpgradeTreeTiles))]
    public static class ShowAllSlotsPatch
    {
        public static void Postfix()
        {
            if (!ApSaves.InMultiworld) return;
            foreach (var kv in ShopLines.All)
            {
                if (kv.Key == null) continue;
                kv.Key.gameObject.SetActive(true);
                kv.Key.ChangeVisualsBasedOnAffordability();
            }
            ShopCues.Refresh();
        }
    }

    /// <summary>...but the purchase chain stays: a locked slot looks and acts like one you can't pay for.</summary>
    [HarmonyPatch(typeof(UpgradeTreeButton), nameof(UpgradeTreeButton.CanAfford))]
    public static class ChainCanAffordPatch
    {
        public static void Postfix(UpgradeTreeButton __instance, ref bool __result)
        {
            if (ShopOrbs.IsLocked(__instance)) { __result = ShopOrbs.CanUnlock(__instance); return; }  // Star Locked
            if (__result && ApSaves.InMultiworld && ShopLines.IsCheck(__instance, out _) && ShopPages.ChainLocked(__instance))
                __result = false;
        }
    }

    [HarmonyPatch(typeof(UpgradeTreeButton), nameof(UpgradeTreeButton.CanAlmostAfford))]
    public static class ChainCanAlmostAffordPatch
    {
        public static void Postfix(UpgradeTreeButton __instance, ref bool __result)
        {
            if (ShopOrbs.IsLocked(__instance)) { __result = ShopOrbs.CanAlmostUnlock(__instance); return; }
            __result = __result && !(ApSaves.InMultiworld && ShopLines.IsCheck(__instance, out _)
                                     && ShopPages.ChainLocked(__instance));
        }
    }

    /// <summary>
    /// Before the shop closes: remember the page (shown again when the shop next opens). Wake Up keeps the page on
    /// screen; the save still gets Shop 1's bought
    /// slots from SaveShop1OnlyPatch. A Rewind still switches back to Shop 1: it has just cleared the slots, and
    /// switching back puts Shop 1's kept states in place.
    /// </summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.InShop_CloseShopAndStartNextRound))]
    public static class ShopCloseResetPagePatch
    {
        public static void Prefix()
        {
            if (!ApSaves.InMultiworld) return;
            ShopPages.RememberPage();
            if (RewindFlagPatch.Rewinding && ShopPages.Current != 1) ShopPages.Show(1);
        }
    }

    [HarmonyPatch(typeof(GameManager), nameof(GameManager.ActivateRewind))]
    public static class RewindFlagPatch
    {
        public static bool Rewinding;  // until the next day's scene starts (ShopPages.OnSceneStart)
        public static void Prefix() => Rewinding = true;
    }

    /// <summary>The save only has room for Shop 1's slots: whatever page is shown, it gets Shop 1's bought states
    /// (Shops 2+ are kept in the mod's own file). Covers every save: Wake Up, Rewind and the save after a purchase.</summary>
    [HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.CreateNewPlayerData))]
    public static class SaveShop1OnlyPatch
    {
        public static void Postfix(SaveLoadManager.SavedPlayerData __result)
        {
            if (!ApSaves.InMultiworld || ShopPages.Current == 1 || __result == null || UpgradeTreeManager.Singleton == null)
                return;
            var buttons = UpgradeTreeManager.Singleton.allUpgradeTreeButtons;
            for (int i = 0; i < buttons.Count && i < __result.saved_UpgradeTreeUnlocks.Count; i++)
                __result.saved_UpgradeTreeUnlocks[i] = ShopPages.Shop1Bought(buttons[i]);
        }
    }
}
