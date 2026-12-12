using HarmonyLib;

namespace BerryAP.Ap
{
    /// <summary>
    /// New Game+ modifiers come from the YAML (slot_data), never from the NG+ screen. Cutscene Skip is
    /// the mod config setting "Gameplay / SkipEndingCutscenes".
    /// Options off / item / start_with = 0 / 1 / 2. The "item" versions (9th Day Length / Range, progressive
    /// cooldowns) are applied when those items arrive (not implemented yet).
    /// </summary>
    public static class NgPlus
    {
        private const int StartWith = 2;

        public static void ApplyCutsceneSkip()
        {
            var bridge = MenuToGameBridger.Singleton;
            if (bridge != null && bridge.activeSaveGame_NGPlusModifiers != null && ApSaves.InMultiworld)
                bridge.activeSaveGame_NGPlusModifiers.ngMod_CutSceneSkip = ModConfig.SkipEndingCutscenes.Value;
        }

        public static void ApplyFromSlotData()
        {
            var mods = MenuToGameBridger.Singleton.activeSaveGame_NGPlusModifiers;
            // Never available in AP: growth boost and the "from day 1" unlocks.
            mods.ngMod_GrowthBoost = false;
            mods.ngMod_FromStartTrampoline = false;
            mods.ngMod_FromStartStarPopper = false;
            mods.ngMod_FromStartAbilities = false;
            mods.ngMod_FromStartAutoCoinPickUp = false;
            mods.ngMod_FromStartHammerAndChainsaw = false;

            mods.ngMod_InfiniteDaytime = ApClient.SlotInt("infinite_day_length") == StartWith;
            mods.ngMod_InfiniteHoleMove = ApClient.SlotInt("infinite_hole_movement") == StartWith;
            mods.ngMod_FastAbilityCooldowns = ApClient.SlotInt("fast_ability_cooldowns") == StartWith;
            mods.ngMod_NoWalls = ApClient.SlotInt("no_walls") != 0;
            mods.ngMod_CutSceneSkip = ModConfig.SkipEndingCutscenes?.Value ?? true;

            Plugin.Log($"[AP] NG+ modifiers: infinite day {mods.ngMod_InfiniteDaytime}, infinite hole movement " +
                       $"{mods.ngMod_InfiniteHoleMove}, fast cooldowns {mods.ngMod_FastAbilityCooldowns}, " +
                       $"no walls {mods.ngMod_NoWalls}, cutscene skip {mods.ngMod_CutSceneSkip}");
        }
    }
}

namespace BerryAP.Patches
{
    /// <summary>
    /// Vanilla Infinite Hole Movement also unlocks the Movable Hole on day 1. In AP the Movable Hole stays its own item,
    /// so hide the flag from that one method.
    /// </summary>
    [HarmonyPatch(typeof(GameManager), "SetNGPlusModifiers_FirstRoundOnly")]
    public static class NoFreeMovableHolePatch
    {
        public static void Prefix(out bool __state)
        {
            var mods = MenuToGameBridger.Singleton.activeSaveGame_NGPlusModifiers;
            __state = mods.ngMod_InfiniteHoleMove;
            mods.ngMod_InfiniteHoleMove = false;
        }

        public static void Postfix(bool __state)
        {
            MenuToGameBridger.Singleton.activeSaveGame_NGPlusModifiers.ngMod_InfiniteHoleMove = __state;
        }
    }
}
