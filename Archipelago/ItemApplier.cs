using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Received items are the only source of upgrades (shop buttons are checks). The game rebuilds
    /// PlayerStats on every scene load, so after each load every received item is applied again ("rebuild"); items
    /// newer than the save's applied count are applied as new (Buddies spawn only then).
    /// </summary>
    public static class ItemApplier
    {
        /// <summary>How many of the server's items this save has. -1 = not known yet.</summary>
        public static int AppliedCount = -1;
        /// <summary>A game scene is open and its save (if any) has finished loading.</summary>
        public static bool SaveReady;
        /// <summary>True while the mod itself calls UnlockUpgrade to apply an item's effect.</summary>
        public static bool Granting;

        // How many copies of each item this save has (applied items only).
        private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();

        public static int Have(string item) => Counts.TryGetValue(item, out var n) ? n : 0;

        private static bool _syncedThisScene;

        public static void OnSceneStart(bool loadingSave)
        {
            _syncedThisScene = false;
            Filler.OnSceneStart();
            ShopPages.OnSceneStart();
            ShopOrbs.OnSceneStart();
            MorePuzzles.OnSceneStart();
            DeathLinkHandler.OnSceneStart();
            SaveReady = !loadingSave;
            AppliedCount = loadingSave ? -1 : 0;
            Counts.Clear();
        }

        /// <summary>Right after the game restored a save: re-apply every item the save already had.</summary>
        public static void RebuildAfterLoad()
        {
            if (!ApClient.Connected || !ShopLines.EnsureBuilt()) return;
            AppliedCount = AppliedStore.Read(MenuToGameBridger.Singleton.activeSaveGameSlot);
            int count = System.Math.Min(AppliedCount, ApClient.ReceivedCount);
            Counts.Clear();
            Filler.RestoreWaiting(AppliedStore.ReadWaiting(MenuToGameBridger.Singleton.activeSaveGameSlot));
            for (int i = 0; i < count; i++) Apply(ApClient.GetReceived(i), isNew: false);
            Plugin.Log($"[AP] Rebuilt {count} received items after loading the save");
            ShopChecks.ResendBought();
            ShopChecks.Send(PropChecks.EatenThisRun());  // props eaten this run (covers eats while disconnected)
        }

        public static void Tick()
        {
            if (!ApClient.Connected || !SaveReady) return;
            var gm = GameManager.Singleton;
            if (gm == null || UpgradeTreeManager.Singleton == null || PlayerStats.Singleton == null) return;
            if (gm.gameState != GameManager.GameState.Playing && gm.gameState != GameManager.GameState.RoundOverShop)
                return;
            if (!ShopLines.EnsureBuilt()) return;
            if (AppliedCount < 0) RebuildAfterLoad();  // connected after the save loaded
            if (!_syncedThisScene)
            {
                ShopChecks.SyncFromServer();
                _syncedThisScene = true;
            }

            int total = ApClient.ReceivedCount;
            if (AppliedCount >= total) return;
            while (AppliedCount < total)
            {
                Apply(ApClient.GetReceived(AppliedCount), isNew: true);
                AppliedCount++;
            }
            RefreshAfterGrant();
        }

        private static void Apply(string name, bool isNew)
        {
            int copy = Have(name);  // 0-based index of this copy
            Counts[name] = copy + 1;
            if (Filler.Handles(name))
            {
                // Filler and traps happen once, when new; they wait for daytime (Filler queue).
                if (isNew) Filler.Enqueue(name);
                return;
            }
            var line = ShopLines.ForItem(name);
            if (line == null || copy >= line.Buttons.Count)
            {
                // Not a shop upgrade, or a copy past the base game's tiers (AP-only extras).
                bool handled = Progression.Apply(name, copy, isNew);
                if (isNew) Plugin.Log(handled ? $"[AP] Received {name} #{copy + 1}" : $"[AP] Received {name}: not implemented yet");
                return;
            }
            var button = line.Buttons[copy];
            Grant(button);
            if (isNew)
            {
                // The game only spawns a bought Buddy in the shop; spawn it ourselves the rest of the time.
                if (button.upgradeIdentity == UpgradeTreeIdentity.Cultist_AddNewBlueBerry
                    && GameManager.Singleton.gameState != GameManager.GameState.RoundOverShop)
                    UpgradeTreeManager.Singleton.SpawnANewCultistFromUpgradeButtonClick(0);
                Plugin.Log($"[AP] Received {name} #{copy + 1}");
            }
        }

        private static void Grant(UpgradeTreeButton button)
        {
            // UnlockUpgrade charges the price while the shop is open; a received item is free, so put it back.
            // _SetValuesAfter = false: SetValuesFromUnlocks would also reset the day timer (free time mid-day).
            var stats = PlayerStats.Singleton;
            int money = stats.money, starOrbs = stats.starOrbs;
            long moneySpent = stats.totalMoneySpent, orbsSpent = stats.totalStarOrbsSpent;
            Granting = true;
            try { UpgradeTreeManager.Singleton.UnlockUpgrade(button, false); }
            finally { Granting = false; }
            stats.money = money;
            stats.starOrbs = starOrbs;
            stats.totalMoneySpent = moneySpent;
            stats.totalStarOrbsSpent = orbsSpent;
        }

        /// <summary>The parts of SetValuesFromUnlocks / GameManager.OnRoundStart that make new upgrades show up now.</summary>
        public static void RefreshAfterGrant()
        {
            var stats = PlayerStats.Singleton;
            if (stats.autoCoinPickup_Unlocked) Player.Singleton.AutoCoinPickUpSphere_Enable();
            if (stats.goldRush_Unlocked) HudManager.Singleton.ShowAbilityUI_GoldRush();
            if (stats.bigHole_Unlocked) HudManager.Singleton.ShowAbilityUI_BigHole();
            UpgradeTreeManager.Singleton.UpdateAllUpgradeTreeTiles();
            if (GameManager.Singleton.gameState == GameManager.GameState.Playing) RefreshTools();
            // The Buddy "can upgrade" sparkles and the HUD notice only refresh when Star Orbs change. A new Buddy Tier
            // (or Star Wand) can make an upgrade possible without that, so fire the same event.
            stats.OnStarOrbsChanged_Action?.Invoke();
        }

        /// <summary>
        /// The tool part of GameManager.OnRoundStart, so tools received mid-day appear right away. Only switches tools
        /// ON: the game toggles some of them itself (e.g. the Berry Picker), so never hide anything here.
        /// </summary>
        private static void RefreshTools()
        {
            var gm = Traverse.Create(GameManager.Singleton);
            var stats = PlayerStats.Singleton;
            void Show(GameObject go, bool unlocked)
            {
                if (go != null && unlocked && !go.activeSelf) go.SetActive(true);
            }
            Show(gm.Field("tool_StarWand").GetValue<GameObject>(), stats.StarWand_Unlocked);
            var hammer = gm.Field("tool_SledgeHammer").GetValue<SledgeHammer>();
            if (hammer != null && stats.SledgeHammer_Unlocked)
            {
                hammer.gameObject.SetActive(true);
                hammer.SetHammerMaterialFromTier();
            }
            var chainsaw = gm.Field("tool_Chainsaw").GetValue<GameObject>();
            if (chainsaw != null && stats.blenderBot_Unlocked)
            {
                chainsaw.SetActive(true);
                var teeth = gm.Field("tool_ChainsawTeethRends").GetValue<List<MeshRenderer>>();
                if (hammer != null && teeth != null)
                {
                    var materials = hammer.GetHammerMaterialList();
                    foreach (var rend in teeth)
                    {
                        bool wasActive = rend.gameObject.activeSelf;
                        rend.gameObject.SetActive(true);
                        var m = rend.materials;
                        m[0] = materials[stats.SledgeHammer_Tier];
                        rend.materials = m;
                        rend.gameObject.SetActive(wasActive);
                    }
                }
            }
            Show(gm.Field("tool_StarKey").GetValue<GameObject>(), stats.starKey_Unlocked);
            Show(gm.Field("tool_Trampoline").GetValue<GameObject>(), stats.trampoline_Unlocked);
            Show(gm.Field("berryPickerInScene").GetValue<Component>()?.gameObject, stats.berryPicker_IsUnlocked);
        }
    }

    /// <summary>
    /// "Items applied" count and the filler/traps still waiting to go off, per save slot, written whenever the game saves, next to the save in the multiworld's AP
    /// save folder. The file also records the seed and slot as a safety check.
    /// </summary>
    public static class AppliedStore
    {
        private static string PathFor(int saveSlot) =>
            Path.Combine(Application.persistentDataPath, ApSaves.SubFolder(), $"applied_slot{saveSlot}.txt");

        public static int Read(int saveSlot)
        {
            var path = PathFor(saveSlot);
            if (!File.Exists(path)) return 0;
            var parts = File.ReadAllText(path).Split('\n');
            if (parts.Length < 3 || parts[0] != ApClient.SeedName || parts[1] != ApClient.SlotName)
            {
                Plugin.Log("[AP] This save belongs to another multiworld or slot: starting from item 0");
                return 0;
            }
            return int.TryParse(parts[2], out var n) ? n : 0;
        }

        /// <summary>Filler and traps that were received but had not gone off when the game saved (line 4 on).</summary>
        public static List<string> ReadWaiting(int saveSlot)
        {
            var waiting = new List<string>();
            var path = PathFor(saveSlot);
            if (!File.Exists(path)) return waiting;
            var parts = File.ReadAllText(path).Split('\n');
            if (parts.Length < 4 || parts[0] != ApClient.SeedName || parts[1] != ApClient.SlotName) return waiting;
            for (int i = 3; i < parts.Length; i++)
                if (parts[i].Trim().Length > 0) waiting.Add(parts[i].Trim());
            return waiting;
        }

        public static void Write(int saveSlot, int count, List<string> waiting)
        {
            var path = PathFor(saveSlot);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, ApClient.SeedName + "\n" + ApClient.SlotName + "\n" + count
                                    + string.Concat(waiting.ConvertAll(name => "\n" + name)));
        }
    }
}
