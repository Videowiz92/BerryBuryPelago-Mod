using HarmonyLib;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Progression items that aren't plain shop upgrades: Hole Size, Buddy Tier, Berry Growth,
    /// the NG+ items (9th Day Length / Range, Fast Ability Cooldowns).
    /// </summary>
    public static class Progression
    {
        public const string HoleSize = "Progressive Hole Size";
        public const string BuddyTier = "Progressive Buddy Tier";
        public const string BerryGrowth = "Progressive Berry Growth";
        public const string FastCooldowns = "Progressive Fast Ability Cooldowns";

        private const int MaxHoleLevelIndex = 19;  // level 20
        private const int ItemMode = 1;            // NG+ options: off / item / start_with = 0 / 1 / 2
        private static readonly float[] CooldownMultipliers = { 1.5f, 2f, 2.5f, 3f };  // data.FAST_COOLDOWN_MULTIPLIERS

        /// <summary>Effects of a received item beyond the shop buttons. `copy` is 0-based.</summary>
        public static bool Apply(string name, int copy, bool isNew)
        {
            var stats = PlayerStats.Singleton;
            var mods = MenuToGameBridger.Singleton.activeSaveGame_NGPlusModifiers;
            switch (name)
            {
                case HoleSize:
                case BuddyTier:
                case FastCooldowns:
                    return true;  // counted in ItemApplier.Have; read by the patches below
                case BerryGrowth:
                    ApplyGrowthRate();
                    return true;
                case "Progressive Berry Buddy":
                    // Buddies past the 7 shop buttons (only from /send: the pool has 7). The save keeps them.
                    if (isNew) UpgradeTreeManager.Singleton.SpawnANewCultistFromUpgradeButtonClick(0);
                    return true;
                case "Progressive Day Length":  // the 9th: Infinite Day
                    mods.ngMod_InfiniteDaytime = true;
                    var gm = GameManager.Singleton;
                    gm.shouldTickDownRoundTime = false;
                    if (gm.smallBedForInfiniteDaytimeMod != null) gm.smallBedForInfiniteDaytimeMod.SetActive(true);
                    return true;
                case "Progressive Hole Movement Range":  // the 9th: infinite hole fuel. Movable Hole stays its own item.
                    mods.ngMod_InfiniteHoleMove = true;
                    return true;
            }
            return false;
        }

        /// <summary>Rewind Growth Bonus off: Rewinds give no growth, Progressive Berry Growth items give +25% each.</summary>
        public static void ApplyGrowthRate()
        {
            if (!ApSaves.InMultiworld || ApClient.SlotInt("rewind_growth_bonus") != 0) return;
            PlayerStats.Singleton.berryGrowthRate_Multiplier =
                1f + ItemApplier.Have(BerryGrowth) * UpgradeTreeManager.Singleton.growthRate_BonusForEachRewind;
        }

        /// <summary>The highest berry tier the Star Wand may upgrade a Buddy to (Buddy Tier Sanity). -1 = no cap.</summary>
        public static int BuddyTierCap()
        {
            if (!ApSaves.InMultiworld || ApClient.SlotInt("buddy_tier_sanity", 1) == 0) return -1;
            int cap = ItemApplier.Have(BuddyTier);
            return cap >= 11 ? 12 : cap;  // with Pumpkin unlocked, Belladonna is allowed too
        }

        /// <summary>Progressive Fast Ability Cooldowns: speed up Berry Blitz / Fountain cooldowns (each frame).</summary>
        public static void TickCooldowns()
        {
            if (!ApSaves.InMultiworld || ApClient.SlotInt("fast_ability_cooldowns") != ItemMode) return;
            int n = ItemApplier.Have(FastCooldowns);
            var gm = GameManager.Singleton;
            if (n <= 0 || gm == null || gm.gameState != GameManager.GameState.Playing || gm.hasTimerElapsed_IsNighttime)
                return;
            // The game already ticks 1x; add the rest.
            float extra = (CooldownMultipliers[Mathf.Min(n, CooldownMultipliers.Length) - 1] - 1f) * Time.deltaTime;
            if (!gm.goldRushIsActive && gm.goldRush_Cooldown_Curr > 0f) gm.goldRush_Cooldown_Curr -= extra;
            if (!gm.bigHoleIsActive && gm.bigHole_Cooldown_Curr > 0f) gm.bigHole_Cooldown_Curr -= extra;
        }
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    /// <summary>
    /// Hole Growth option: progressive_cap = feeding still levels the hole, but never past the number of
    /// Progressive Hole Size items (a full bar waits for the next item); progressive_direct = the level IS the item
    /// count; vanilla = unchanged.
    /// </summary>
    [HarmonyPatch(typeof(GameManager), "HandleHolePrestige")]
    public static class HoleGrowthPatch
    {
        private const long Cap = 0, Direct = 1;

        public static bool Prefix(GameManager __instance)
        {
            if (!ApSaves.InMultiworld || __instance.gameState != GameManager.GameState.Playing) return true;
            long mode = ApClient.SlotInt("hole_growth", Cap);
            var stats = PlayerStats.Singleton;
            int items = Mathf.Min(ItemApplier.Have(Progression.HoleSize), 19);

            if (mode == Direct)
            {
                if (stats.holeGrowth_Level < items)
                {
                    stats.holeGrowth_Level = items;
                    __instance.DisableFirstRoundPlayerOnlyHoleCollider();
                    HudManager.Singleton.ShowBigTextPopUp(0);
                    AudioManager.Singleton.PlaySFX_HoleGrowthVictoryRiff();
                }
                else if (stats.holeGrowth_Level > items)
                {
                    stats.holeGrowth_Level = items;
                }
                __instance.holePrestigeCurrPercent = 100f;
                HudManager.Singleton.UpdateHoleGrowthPrestigeUI(1f);
                return false;
            }
            if (mode == Cap && stats.holeGrowth_Level >= items && stats.holeGrowth_Level < 19)
            {
                // At the cap: show the bar filling, but don't level up until the next Hole Size item.
                // The HUD shows both the bar and a "Level N (X%)" text that reads holePrestigeCurrPercent.
                int needed = __instance.holePrestigeValues_RequiredJuicePerRank[stats.holeGrowth_Level];
                float fill = Mathf.Min(1f, (float)__instance.holePrestigeJuice_Curr / needed);
                __instance.holePrestigeCurrPercent = fill * 100f;
                HudManager.Singleton.UpdateHoleGrowthPrestigeUI(fill);
                return false;
            }
            return true;
        }
    }

    /// <summary>Buddy Tier Sanity: the Star Wand can't upgrade a Buddy past the highest tier received.</summary>
    [HarmonyPatch(typeof(PickUppable), "OnCollisionEnter")]
    public static class StarWandCapPatch
    {
        public static bool Prefix(PickUppable __instance, Collision collision)
        {
            if (__instance.GetItemIdentity() != ItemIdentity.StarWand) return true;
            int cap = Progression.BuddyTierCap();
            if (cap < 0 || collision?.collider == null) return true;
            var buddy = collision.collider.transform.root.GetComponent<BerryCultist_AI>();
            return buddy == null || buddy.GetBerryTier() + 1 <= cap;
        }
    }

    [HarmonyPatch(typeof(BerryCultist_AI), nameof(BerryCultist_AI.HasEnoughStarsToUpgrade))]
    public static class BuddyUpgradeSparklePatch
    {
        public static void Postfix(BerryCultist_AI __instance, ref bool __result)
        {
            if (ShopOrbs.Active) { __result = false; return; }  // Star Locked: no Star Orb upgrades, no sparkles
            int cap = Progression.BuddyTierCap();
            if (__result && cap >= 0 && __instance.GetBerryTier() + 1 > cap) __result = false;
        }
    }

    /// <summary>The game recomputes berry growth from the Rewind count; with Rewind Growth Bonus off, use the items.</summary>
    [HarmonyPatch(typeof(UpgradeTreeManager), nameof(UpgradeTreeManager.SetValuesFromUnlocks))]
    public static class GrowthRatePatch
    {
        public static void Postfix() => Progression.ApplyGrowthRate();
    }
}
