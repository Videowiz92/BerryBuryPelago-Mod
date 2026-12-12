using System;
using System.IO;
using System.Linq;

namespace BerryAP.Ap
{
    /// <summary>
    /// Where AP saves live: persistentDataPath/ArchipelagoSaves/&lt;seed&gt;_&lt;slot&gt;/, one folder per
    /// multiworld, outside the Steam-Cloud "CloudSave" folder. While the mod is loaded the game never reads or writes
    /// the vanilla saves (see Patches/SaveFolderPatch.cs).
    /// </summary>
    public static class ApSaves
    {
        private const string Root = "ArchipelagoSaves";

        // The folder stays on the last multiworld connected to, so a dropped connection mid-day doesn't move the save.
        private static string _active;

        /// <summary>A multiworld has been connected this session (AP rules apply to the game).</summary>
        public static bool InMultiworld => _active != null;

        /// <summary>Replaces the game's "CloudSave" folder name (relative to persistentDataPath).</summary>
        public static string SubFolder() => _active ?? Path.Combine(Root, "_not_connected");

        public static void SetMultiworld(string seed, string slot)
        {
            var name = seed + "_" + slot;
            var bad = Path.GetInvalidFileNameChars();
            name = new string(name.Select(c => bad.Contains(c) ? '_' : c).ToArray());
            var folder = Path.Combine(Root, name);
            if (folder != _active)
            {
                _active = folder;
                Plugin.Log("[AP] Save folder: " + folder);
            }
        }
    }
}
