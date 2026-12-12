using BerryAP.Ap;
using HarmonyLib;

namespace BerryAP.Patches
{
    /// <summary>
    /// Keeps <see cref="ItemApplier"/> in step with the game's save: the game scene reloads every morning and loads the
    /// save a few frames later, so items must wait until that load is done, and the applied count is saved with it.
    /// </summary>
    [HarmonyPatch(typeof(SaveLoadManager), "Start")]
    public static class SaveLoadManagerStartPatch
    {
        public static void Prefix()
        {
            // Read before Start clears it. true = a save is about to load; false = a brand-new game.
            ItemApplier.OnSceneStart(MenuToGameBridger.Singleton.loadDataOnNextGameSceneLoad);
        }
    }

    [HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.LoadSavedGame))]
    public static class SaveLoadManagerLoadPatch
    {
        public static void Postfix()
        {
            ItemApplier.SaveReady = true;
        }
    }

    [HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.SaveToSlot))]
    public static class SaveLoadManagerSavePatch
    {
        public static void Postfix(int _slot)
        {
            if (ApSaves.InMultiworld && ItemApplier.AppliedCount >= 0)  // also after a dropped connection
                AppliedStore.Write(_slot, ItemApplier.AppliedCount, Filler.Waiting());
            if (ApSaves.InMultiworld) Filler.SaveBestDay();
        }
    }
}
