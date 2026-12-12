using BerryAP.Ap;
using HarmonyLib;

namespace BerryAP.Patches
{
    /// <summary>
    /// Every prop the game counts as consumed goes through SetMilestoneFlagToFalse: hole eats (via
    /// SpawnStarOrbsFromHoleDeposit), carried speech bubbles, and the vanilla post-Rewind bubble auto-count. The
    /// auto-count is stopped for bubbles whose check isn't sent (below), so everything reaching here is a real eat
    /// (or a repeat, which the server ignores).
    /// </summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.SetMilestoneFlagToFalse))]
    public static class PropEatenPatch
    {
        public static void Prefix(PickUppable _pickUp)
        {
            if (ApSaves.InMultiworld) PropChecks.Eaten(_pickUp);
        }
    }

    /// <summary>
    /// Prop Star Orbs = First Eat Check Only (default): the first eat only sends the check and drops no Star Orbs;
    /// later eats (after a Rewind) drop the normal orbs.
    /// </summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.SpawnStarOrbsFromHoleDeposit))]
    public static class PropStarOrbsPatch
    {
        private const long FirstEatCheckOnly = 0;

        public static bool Prefix(GameManager __instance, PickUppable _pickUp)
        {
            if (!ApSaves.InMultiworld || _pickUp.isFunPhysicsFakeMilestone) return true;
            if (ApClient.SlotInt("prop_star_orbs", FirstEatCheckOnly) != FirstEatCheckOnly) return true;
            if (!PropChecks.TryGetLocation(_pickUp, out var id) || !PropChecks.IsPropCheck(id) || PropChecks.IsChecked(id))
                return true;
            __instance.SetMilestoneFlagToFalse(_pickUp);  // counts the prop and sends the check, without orbs
            return false;
        }
    }

    /// <summary>
    /// After the first Rewind, vanilla hides most speech bubbles and counts them as eaten. Keep a bubble on the map
    /// until its check is sent, so it can't be missed.
    /// </summary>
    [HarmonyPatch(typeof(SpeechBubbleConditionChecker), nameof(SpeechBubbleConditionChecker.CheckRequirementAndHideAccordingly))]
    public static class SpeechBubbleRewindPatch
    {
        public static void Prefix(SpeechBubbleConditionChecker __instance)
        {
            if (!ApSaves.InMultiworld) return;
            var prop = __instance.GetComponent<PickUppable>();
            if (PropChecks.TryGetLocation(prop, out var id) && PropChecks.IsPropCheck(id) && !PropChecks.IsChecked(id))
                Traverse.Create(__instance).Field("showAfterRewinds").SetValue(true);
        }
    }
}
