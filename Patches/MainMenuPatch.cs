using System.Collections.Generic;
using BerryAP.Ap;
using HarmonyLib;
using UnityEngine;

namespace BerryAP.Patches
{
    /// <summary>Play needs a connection; then one save card for that multiworld.</summary>
    [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.SaveFilesMenu_Open))]
    public static class SaveFilesMenuPatch
    {
        public static bool Prefix()
        {
            if (ApClient.Connected) return true;
            ConnectionUI.ShowNotice("Connect to Archipelago before choosing a save.");
            return false;
        }

        public static void Postfix(MainMenuManager __instance)
        {
            // Only save card 1 is used; cards 2 and 3 (and their delete buttons) are hidden.
            var cards = Traverse.Create(__instance).Field("saveSlotButtons").GetValue<List<SaveSlotUI>>();
            if (cards != null)
                for (int i = 1; i < cards.Count; i++)
                    if (cards[i] != null) cards[i].gameObject.SetActive(false);
            foreach (var del in Object.FindObjectsByType<SaveSlot_DeleteButton>(FindObjectsInactive.Include,
                                                                              FindObjectsSortMode.None))
                if (Traverse.Create(del).Field("slot").GetValue<int>() != 0) del.gameObject.SetActive(false);
            Traverse.Create(__instance).Field("ngPlusUnlockedDisplayText").GetValue<GameObject>()?.SetActive(false);
        }
    }

    /// <summary>
    /// The save card's "Upgrades X/87" counts bought Shop 1 slots, which means nothing in AP: it shows
    /// this slot's checks done / total from the server instead. The save menu only opens while connected.
    /// </summary>
    [HarmonyPatch(typeof(SaveSlotUI), nameof(SaveSlotUI.UpdateSlotUI))]
    public static class SaveCardChecksPatch
    {
        public static void Postfix(SaveSlotUI __instance)
        {
            var session = ApClient.Session;
            if (!ApClient.Connected || session == null) return;
            var text = Traverse.Create(__instance).Field("text_UpgradesUnlocked").GetValue<TMPro.TMP_Text>();
            if (text == null) return;
            text.text = ModText.Checks(session.Locations.AllLocationsChecked.Count, session.Locations.AllLocations.Count);
        }
    }

    /// <summary>
    /// Never show the NG+ modifier screen; set the modifiers from slot_data instead. The postfix runs
    /// after both the "load" and the "new game" paths and before the game scene starts.
    /// </summary>
    [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.SetSaveSlotWereUsing))]
    public static class SetSaveSlotPatch
    {
        public static void Prefix(MainMenuManager __instance)
        {
            __instance.ngPlus_Unlocked = false;
        }

        public static void Postfix()
        {
            NgPlus.ApplyFromSlotData();
        }
    }
}
