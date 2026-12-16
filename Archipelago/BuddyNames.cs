using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace BerryAP.Ap
{
    /// <summary>
    /// Names from the player's YAML (slot_data buddy_names, already in hand-out order) for new Buddies.
    /// Every new Buddy gets its name from CultistNameGenerator.PickARandomName; loaded and upgraded Buddies keep theirs.
    /// The next name is the first one in the list that no Buddy holds yet, so nothing extra needs saving.
    /// </summary>
    public static class BuddyNames
    {
        private static object _namesFrom;
        private static List<string> _names = new List<string>();
        // Buddies spawned but not yet in GameManager.spawnedCultists (a Buddy adds itself in Start, a frame later).
        private static readonly List<BerryCultist_AI> _justSpawned = new List<BerryCultist_AI>();

        public static void OnSpawned(BerryCultist_AI buddy)
        {
            if (buddy != null) _justSpawned.Add(buddy);
        }

        private static List<string> Names()
        {
            if (!ReferenceEquals(_namesFrom, ApClient.SlotData))
            {
                _namesFrom = ApClient.SlotData;
                _names = new List<string>();
                if (ApClient.SlotData != null && ApClient.SlotData.TryGetValue("buddy_names", out var raw)
                    && !(raw is string) && raw is System.Collections.IEnumerable list)
                {
                    foreach (var entry in list)
                    {
                        string name = entry is Newtonsoft.Json.Linq.JValue j ? j.Value?.ToString() : entry?.ToString();
                        if (!string.IsNullOrWhiteSpace(name)) _names.Add(name.Trim());
                    }
                }
            }
            return _names;
        }

        /// <summary>The next unused name from the YAML, or null when the list is empty or used up.</summary>
        public static string Next()
        {
            if (!ApSaves.InMultiworld) return null;
            var names = Names();
            if (names.Count == 0) return null;

            // Count the names the Buddies already have, so a name the player wrote twice can be used twice.
            var held = new Dictionary<string, int>();
            var gm = GameManager.Singleton;
            if (gm != null)
            {
                _justSpawned.RemoveAll(b => b == null || gm.spawnedCultists.Contains(b));
                foreach (var buddy in gm.spawnedCultists.Concat(_justSpawned).Where(b => b != null && b.cultistsName != null))
                    held[buddy.cultistsName] = held.TryGetValue(buddy.cultistsName, out int n) ? n + 1 : 1;
            }
            foreach (var name in names)
            {
                if (held.TryGetValue(name, out int n) && n > 0) held[name] = n - 1;
                else return name;
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(CultistNameGenerator), nameof(CultistNameGenerator.PickARandomName))]
    internal static class BuddyNamePatch
    {
        private static bool Prefix(ref string __result)
        {
            string name = BuddyNames.Next();
            if (name == null) return true;  // the game's own random name
            __result = name;
            Plugin.Log($"[AP] New Buddy named '{name}' (from the YAML)");
            return false;
        }
    }

    [HarmonyPatch(typeof(UpgradeTreeManager), nameof(UpgradeTreeManager.SpawnANewCultistFromUpgradeButtonClick))]
    internal static class BuddySpawnPatch
    {
        private static void Postfix(BerryCultist_AI __result) => BuddyNames.OnSpawned(__result);
    }
}
