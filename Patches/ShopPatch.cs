using BerryAP.Ap;
using HarmonyLib;

namespace BerryAP.Patches
{
    /// <summary>
    /// Shop buttons that are checks: a purchase sends the check instead of giving the upgrade; replaying bought buttons
    /// after a load gives nothing (received items are re-applied instead). Other buttons (Next Round, Rewind) and the
    /// mod's own item grants run the game's code unchanged.
    /// </summary>
    [HarmonyPatch(typeof(UpgradeTreeManager), nameof(UpgradeTreeManager.UnlockUpgrade))]
    public static class UnlockUpgradePatch
    {
        public static bool Prefix(UpgradeTreeButton _upgrade)
        {
            if (!ApSaves.InMultiworld || ItemApplier.Granting) return true;
            if (!ShopLines.IsCheck(_upgrade, out long locationId)) return true;
            if (ShopChecks.Loading)
            {
                ShopChecks.MarkBought(_upgrade);  // bought in the save: show it, but give no upgrade
                return false;
            }
            if (ShopOrbs.IsLocked(_upgrade))
            {
                int orbs = PlayerStats.Singleton.starOrbs;
                ShopOrbs.Unlock(_upgrade);  // Star Locked: the first click pays the Star Orbs, the next one the Money
                if (PlayerStats.Singleton.starOrbs != orbs) ShopSave.SaveNow();
                return false;
            }
            long id = ShopPages.LocationFor(locationId);  // Shop 2+ slots have their own location IDs
            ShopChecks.Buy(_upgrade, id);
            ShopPages.RecordPurchase(id);
            ShopSave.SaveNow();
            return false;
        }
    }

    /// <summary>An item grant must not mark the shop button as bought (the button is a separate check).</summary>
    [HarmonyPatch(typeof(UpgradeTreeButton), nameof(UpgradeTreeButton.OnSuccessfulUnlock))]
    public static class OnSuccessfulUnlockPatch
    {
        public static bool Prefix() => !ItemApplier.Granting;
    }

    [HarmonyPatch(typeof(SaveLoadManager), "LoadSavedValuesIntoTheirRespectiveScripts")]
    public static class LoadSavedValuesPatch
    {
        public static void Prefix()
        {
            ShopChecks.Loading = true;
        }

        public static void Postfix()
        {
            ShopChecks.Loading = false;
            if (!ApSaves.InMultiworld) return;
            ItemApplier.RebuildAfterLoad();
            // Like the end of the vanilla load: refresh UI and start the day's timer with the rebuilt Day Length.
            UpgradeTreeManager.Singleton.SetValuesFromUnlocks();
            UpgradeTreeManager.Singleton.UpdateAllUpgradeTreeTiles();
            StartDayWithRebuiltItems();
        }

        /// <summary>
        /// The game's load ends with GameManager.ResetRoundStartValues, which fills the fuel tank and turns on the Star
        /// Orb Generator. That ran before the received items were rebuilt, so it saw a 25 tank and no generator.
        /// Redo just those parts: calling it again would tick the ability cooldowns twice.
        /// </summary>
        private static void StartDayWithRebuiltItems()
        {
            var gm = GameManager.Singleton;
            var stats = PlayerStats.Singleton;
            gm.holeMoveJuice_Curr = stats.holeMoveJuiceCapacity_Curr;
            if (!stats.starOrbGen_IsUnlocked) return;
            var generator = Traverse.Create(gm).Field("starOrbGenerator").GetValue<StarOrbGenerator>();
            if (generator == null) return;
            generator.gameObject.SetActive(true);
            generator.CalculateOrbSpawnTimesThisRound(stats.starOrbGen_SpawnsPerRound);
        }
    }
}
