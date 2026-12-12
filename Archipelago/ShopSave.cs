using System.Collections.Generic;

namespace BerryAP.Ap
{
    /// <summary>
    /// Saves the game right after every shop purchase and Star Orb unlock. The game itself only saves
    /// at Wake Up, but a purchase sends its check (and Shop 2+ purchases and orb unlocks are written to their own files)
    /// at once. Without this, quitting in the shop (or a dropped connection) and loading again gave the Money and Star
    /// Orbs back while the slots stayed bought.
    ///
    /// The save is written as Wake Up would write it, so loading it starts the next day: one more day counted, this
    /// day's play time added, Star Orbs still waiting to come out of the hole included, and only Shop 1's bought slots
    /// (whatever page is shown). Those values are put back right after, because Wake Up adds them again.
    /// </summary>
    public static class ShopSave
    {
        public static void SaveNow()
        {
            var gm = GameManager.Singleton;
            var stats = PlayerStats.Singleton;
            var slm = SaveLoadManager.Singleton;
            if (gm == null || stats == null || slm == null || gm.gameState != GameManager.GameState.RoundOverShop) return;

            var shownState = new List<KeyValuePair<UpgradeTreeButton, bool>>();
            if (ShopPages.Current != 1)
                foreach (var kv in ShopLines.All)
                {
                    if (kv.Key == null) continue;
                    shownState.Add(new KeyValuePair<UpgradeTreeButton, bool>(kv.Key, kv.Key.isUnlocked));
                    kv.Key.isUnlocked = ShopPages.Shop1Bought(kv.Key);
                }
            var orbsWaiting = new List<int>(stats.starOrbTypes_SpawnedButNotDeposited);
            float playTime = gm.totalPlayTimeForStats;
            stats.totalRounds++;
            stats.totalTimePlayed += playTime;
            try
            {
                if (AnomalousMaterial_Manager.Singleton != null)
                    AnomalousMaterial_Manager.Singleton.AddRemainingUnspawnedOrbsInQueueToSpawnsOrbsForSaving();
                slm.SaveGame();
                Plugin.Log("[AP] Saved after a shop purchase");
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not save after the purchase: " + e.Message); }
            finally
            {
                stats.totalRounds--;
                stats.totalTimePlayed -= playTime;
                for (int i = 0; i < orbsWaiting.Count; i++) stats.starOrbTypes_SpawnedButNotDeposited[i] = orbsWaiting[i];
                foreach (var kv in shownState) kv.Key.isUnlocked = kv.Value;
            }
        }
    }
}
