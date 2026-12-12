using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BerryAP.Ap
{
    /// <summary>
    /// Star Locked shop style (YAML shop_style). Every check slot is first unlocked with Star Orbs
    /// (slot_data shop_orb_costs: per page, per Shop 1 location), then bought with Money as usual. Slots unlock in their
    /// purchase-chain order: the previous slot must be orb-unlocked (or bought). A locked slot shows a padlock instead of
    /// the $; yellow when it can be unlocked now. Unlocks are kept in shop_orb_unlocks.txt next to the save (location IDs,
    /// so every page has its own).
    /// </summary>
    public static class ShopOrbs
    {
        public static bool Active => ApSaves.InMultiworld && ApClient.SlotInt("shop_style") == 1;

        private static readonly HashSet<long> Unlocked = new HashSet<long>();
        private static int[][] _costs;
        private static object _costsFrom;

        public static void OnSceneStart()
        {
            LoadUnlocked();
        }

        /// <summary>Star Orbs to unlock this slot on the shown page, or 0 if it has no orb lock.</summary>
        public static int Cost(UpgradeTreeButton button)
        {
            if (!Active || !ShopLines.IsCheck(button, out var shop1)) return 0;
            if (!ReferenceEquals(_costsFrom, ApClient.SlotData))
            {
                _costsFrom = ApClient.SlotData;
                _costs = null;
                if (ApClient.SlotData != null && ApClient.SlotData.TryGetValue("shop_orb_costs", out var raw)
                    && raw is Newtonsoft.Json.Linq.JArray pages)
                    _costs = pages.Select(p => p.Select(c => (int)c).ToArray()).ToArray();
            }
            int page = ShopPages.Current;
            if (_costs == null || page < 1 || page > _costs.Length || shop1 < 1 || shop1 > _costs[page - 1].Length) return 0;
            return _costs[page - 1][shop1 - 1];
        }

        /// <summary>Still needs its Star Orbs (not orb-unlocked, not bought) on the shown page.</summary>
        public static bool IsLocked(UpgradeTreeButton button)
        {
            if (!Active || button == null || button.isUnlocked || !ShopLines.IsCheck(button, out var shop1)) return false;
            return Cost(button) > 0 && !Unlocked.Contains(ShopPages.LocationFor(shop1));
        }

        /// <summary>The previous slots in its chain are orb-unlocked or bought.</summary>
        public static bool ChainReady(UpgradeTreeButton button)
        {
            foreach (var need in button.preReqUpgrades)
                if (need != null && !need.isUnlocked && (!ShopLines.IsCheck(need, out _) || IsLocked(need))) return false;
            return true;
        }

        public static bool CanUnlock(UpgradeTreeButton button) =>
            IsLocked(button) && ChainReady(button) && PlayerStats.Singleton != null
            && PlayerStats.Singleton.starOrbs >= Cost(button);

        public static bool CanAlmostUnlock(UpgradeTreeButton button) =>
            IsLocked(button) && ChainReady(button) && PlayerStats.Singleton != null
            && PlayerStats.Singleton.starOrbs >= Cost(button) * 0.6f;

        /// <summary>Clicked a locked slot that can be unlocked: pay the Star Orbs. The check is NOT sent yet.</summary>
        public static void Unlock(UpgradeTreeButton button)
        {
            if (!CanUnlock(button) || !ShopLines.IsCheck(button, out var shop1)) return;
            int cost = Cost(button);
            var stats = PlayerStats.Singleton;
            stats.starOrbs -= cost;
            stats.totalStarOrbsSpent += cost;
            stats.OnStarOrbsChanged_Action?.Invoke();
            long id = ShopPages.LocationFor(shop1);
            Unlocked.Add(id);
            SaveUnlocked();
            UpgradeTreeManager.Singleton.UpdateAllUpgradeTreeTiles();
            Plugin.Log($"[AP] Orb-unlocked shop slot {id} for {cost} Star Orbs: {Scouting.Plain(id)}");
        }

        // ---- the padlock in place of the $ ----
        private static Sprite _padlock;
        private static readonly Dictionary<Image, Sprite> OriginalSprite = new Dictionary<Image, Sprite>();
        private static readonly Dictionary<Image, Color> OriginalColor = new Dictionary<Image, Color>();

        /// <summary>Called after every shop refresh (ShopCues.Refresh).</summary>
        public static void RefreshIcons()
        {
            foreach (var kv in ShopLines.All)
            {
                var button = kv.Key;
                if (button == null) continue;
                var icon = Icon(button);
                if (icon == null) continue;
                if (!OriginalSprite.ContainsKey(icon))
                {
                    OriginalSprite[icon] = icon.sprite;
                    OriginalColor[icon] = icon.color;
                }
                if (IsLocked(button))
                {
                    icon.sprite = Padlock();
                    icon.color = CanUnlock(button) ? UpgradeTreeManager.Singleton.upgradeTileColor_Unlocked
                                                   : OriginalColor[icon];
                }
                else if (icon.sprite != OriginalSprite[icon])
                {
                    icon.sprite = OriginalSprite[icon];
                    icon.color = OriginalColor[icon];
                }
            }
        }

        private static Image Icon(UpgradeTreeButton button)
        {
            foreach (var image in button.GetComponentsInChildren<Image>(true))
                if (image.gameObject != button.gameObject && image.name == "Upgrade Sprite") return image;
            return null;
        }

        /// <summary>A white padlock drawn once (tinted by the Image color like the game's $ sprite).</summary>
        private static Sprite Padlock()
        {
            if (_padlock != null) return _padlock;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            var white = new Color32(255, 255, 255, 255);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    bool body = fx >= 12 && fx <= 52 && fy >= 6 && fy <= 36;
                    // Shackle: a ring (radius 11-17) over the body, upper half only.
                    float dx = fx - 32, dy = fy - 36, r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool shackle = fy >= 36 && r >= 11 && r <= 17 || fy >= 30 && fy < 36 && Mathf.Abs(dx) >= 11 && Mathf.Abs(dx) <= 17;
                    // Keyhole: a dot and a slot cut out of the body.
                    float kx = fx - 32, ky = fy - 24;
                    bool hole = kx * kx + ky * ky <= 25 || Mathf.Abs(kx) <= 2 && fy >= 12 && fy <= 24;
                    pixels[y * size + x] = (body && !hole) || shackle ? white : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            _padlock = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _padlock.hideFlags = HideFlags.HideAndDontSave;
            return _padlock;
        }

        // ---- star-yellow cost text (the "*48" in star yellow, "Unlock" / "Locked" stay white) ----
        private static string _starHex;

        /// <summary>"*48" in the colour of the HUD's Star Orb counter (read from the game once it is known).</summary>
        public static string StarCost(int orbs) => "<color=" + StarHex() + ">*" + orbs + "</color>";

        private static string StarHex()
        {
            if (_starHex != null) return _starHex;
            var hud = HudManager.Singleton;
            var go = hud != null ? hud.currencyDisplay_StarOrbs : null;
            var text = go != null ? go.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            if (text == null) return "#F5B21B";  // close to the HUD star; not cached, so the real one is used later
            var c = text.enableVertexGradient ? text.colorGradient.topLeft * text.color : text.color;
            c.a = 1f;
            _starHex = "#" + ColorUtility.ToHtmlStringRGB(c);
            Plugin.Log($"[AP] Star Orb text colour: {_starHex}");
            return _starHex;
        }

        // ---- the description box for a locked slot ----
        /// <summary>
        /// "Unlock *48" (or "Locked *48" + "Must unlock previous slot"), then "Contains item" and "for player".
        /// Returns false if the slot has no orb lock.
        /// </summary>
        public static bool Describe(UpgradeTreeButton button, long locationId, ref string title, ref string detail)
        {
            if (!IsLocked(button)) return false;
            int cost = Cost(button);
            bool ready = ChainReady(button);
            title = ready ? ModText.UnlockOrbs(cost) : ModText.LockedOrbs(cost);
            var lines = new List<string>();
            if (!ready) lines.Add(ModText.MustUnlockPrevious);
            lines.Add(ModText.Contains(Scouting.ItemText(locationId)));
            var player = Scouting.ReceiverName(locationId);
            if (player != null) lines.Add(ModText.ForPlayer(player));
            detail = "<size=60%>" + string.Join("\n", lines);
            return true;
        }

        // ---- saved unlocks, next to the save ----
        private static string FilePath =>
            Path.Combine(Application.persistentDataPath, ApSaves.SubFolder(), "shop_orb_unlocks.txt");

        private static void LoadUnlocked()
        {
            Unlocked.Clear();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var part in File.ReadAllText(FilePath).Split(','))
                    if (long.TryParse(part.Trim(), out var id)) Unlocked.Add(id);
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not read shop_orb_unlocks.txt: " + e.Message); }
        }

        private static void SaveUnlocked()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, string.Join(",", Unlocked.OrderBy(x => x)));
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not save shop_orb_unlocks.txt: " + e.Message); }
        }
    }

    /// <summary>
    /// Star Locked: Buddy tiers come only from Progressive Buddy Tier items. Every Buddy (new ones too) is brought up to
    /// the tier received (Blueberry + n, at most Pumpkin). The 12th item makes one Pumpkin Buddy the Belladonna Buddy
    /// until the Belladonna ending is done; the game never saves that form, so after the ending the Buddy stays Pumpkin.
    /// </summary>
    public static class BuddyTiers
    {
        private const int Pumpkin = 11, Belladonna = 12;
        private const long BelladonnaEndingLocation = 453;  // locations.py: endings 450-453

        public static void Tick()
        {
            if (!ShopOrbs.Active || !ItemApplier.SaveReady) return;
            var gm = GameManager.Singleton;
            var stats = PlayerStats.Singleton;
            if (gm == null || stats == null || UpgradeTreeManager.Singleton == null) return;
            if (gm.gameState != GameManager.GameState.Playing || gm.hasTimerElapsed_IsNighttime
                || gm.hatchDoorEnvironment_IsActive || gm.belladonnaBuddyEnding_IsActive) return;

            int items = ItemApplier.Have(Progression.BuddyTier);
            int target = Mathf.Min(items, Pumpkin);
            if (target > stats.highestBerryTierGrown) stats.highestBerryTierGrown = target;  // the plant drops up to it

            // One Buddy per frame: replacing one changes the list.
            foreach (var buddy in gm.spawnedCultists)
            {
                if (buddy != null && buddy.GetBerryTier() < target)
                {
                    Replace(buddy, target);
                    return;
                }
            }
            if (items > Pumpkin && !stats.ending_BelladonnaBuddy && !PropChecks.IsChecked(BelladonnaEndingLocation)
                && !gm.spawnedCultists.Any(b => b != null && b.GetBerryTier() >= Belladonna))
            {
                var pumpkin = gm.spawnedCultists.FirstOrDefault(b => b != null && b.GetBerryTier() == Pumpkin);
                if (pumpkin != null)
                {
                    Replace(pumpkin, Belladonna);
                    Plugin.Log("[AP] Buddy Tier 12: a Pumpkin Buddy became the Belladonna Buddy");
                }
            }
        }

        /// <summary>Like the Star Wand upgrade (PickUppable.OnCollisionEnter), without the Star Orb cost.</summary>
        private static void Replace(BerryCultist_AI buddy, int tier)
        {
            string name = buddy.cultistsName;
            var position = buddy.transform.position;
            Object.Destroy(buddy.gameObject);
            GameManager.Singleton.spawnedCultists.Remove(buddy);
            var upgraded = UpgradeTreeManager.Singleton.SpawnANewCultistFromUpgradeButtonClick(tier, _randomizeName: false);
            upgraded.cultistsName = name;
            upgraded.transform.position = position;
            AudioManager.Singleton.PlayUpgradeCultistSFX(position, tier == Belladonna);
            var particles = Object.Instantiate(GameManager.Singleton.prefabBank.cultistUpgradeParticles_Prefab,
                                               position, Quaternion.identity);
            particles.transform.SetParent(upgraded.transform);
            particles.transform.localPosition = Vector3.zero;
            GameManager.Singleton.OnBerryBuddyUpgraded_CallEvent();
        }
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    /// <summary>Star Locked: looking at a Buddy shows only its name, no "++ *cost ++".</summary>
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.DisplayNewCultistInfo))]
    public static class BuddyInfoNoCostPatch
    {
        public static void Prefix(ref int _upgradeCost)
        {
            if (ShopOrbs.Active) _upgradeCost = -1;
        }
    }
}
