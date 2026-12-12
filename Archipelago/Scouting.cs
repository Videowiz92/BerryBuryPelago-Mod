using System.Collections.Generic;
using System.Linq;
using Archipelago.MultiClient.Net.Enums;

namespace BerryAP.Ap
{
    /// <summary>
    /// What every location of this slot holds, scouted once after connecting (shop slots, Rewinds, props, ...).
    /// The texts are TextMeshPro rich text: the item colored by type (standard Archipelago client colors), with "to <player>"
    /// as subtext when it isn't yours.
    /// </summary>
    public static class Scouting
    {
        public const string Progression = "#AF99EF", Useful = "#6D8BE8", Filler = "#00EEEE", Trap = "#FA8072",
                            PlayerColor = "#FAFAD2";

        private sealed class Info
        {
            public string Item, Player;
            public bool Own;
            public ItemFlags Flags;
        }

        private static readonly object Lock = new object();
        private static Dictionary<long, Info> _scouted = new Dictionary<long, Info>();

        public static void ScoutAll()
        {
            var session = ApClient.Session;
            var ids = session.Locations.AllLocations.ToArray();
            session.Locations.ScoutLocationsAsync(ids).ContinueWith(task =>
            {
                if (task.IsFaulted)
                {
                    Plugin.Logger.LogWarning("[AP] Scouting failed: " + task.Exception?.GetBaseException().Message);
                    return;
                }
                var result = new Dictionary<long, Info>();
                int mySlot = session.ConnectionInfo.Slot;
                foreach (var kv in task.Result)
                    result[kv.Key] = new Info
                    {
                        Item = kv.Value.ItemName, Player = kv.Value.Player.Name,
                        Own = kv.Value.Player.Slot == mySlot, Flags = kv.Value.Flags,
                    };
                lock (Lock) _scouted = result;
                Plugin.Log($"[AP] Scouted {result.Count} locations");
            });
        }

        public static bool Has(long locationId)
        {
            lock (Lock) return _scouted.ContainsKey(locationId);
        }

        /// <summary>"Hookshot to Alice" / "Hookshot" without colors (logs).</summary>
        public static string Plain(long locationId)
        {
            Info info;
            lock (Lock) if (!_scouted.TryGetValue(locationId, out info)) return "(unknown item)";
            return info.Own ? info.Item : info.Item + " " + ModText.ToPlayer(info.Player);
        }

        /// <summary>The item name only, as colored rich text for the game's TextMeshPro labels.</summary>
        public static string ItemText(long locationId)
        {
            Info info;
            lock (Lock) if (!_scouted.TryGetValue(locationId, out info)) return "?";
            return $"<color={ColorOf(info.Flags)}>{info.Item}</color>";
        }

        /// <summary>True if the location holds this item for the player themselves.</summary>
        public static bool IsOwn(long locationId, string item)
        {
            lock (Lock) return _scouted.TryGetValue(locationId, out var info) && info.Own && info.Item == item;
        }

        /// <summary>"to Alice" in the player color, or "" when the item is yours.</summary>
        public static string ReceiverText(long locationId)
        {
            Info info;
            lock (Lock) if (!_scouted.TryGetValue(locationId, out info) || info.Own) return "";
            return ModText.ToPlayer($"<color={PlayerColor}>{info.Player}</color>");
        }

        /// <summary>The receiving player's name in the player color, or null when the item is yours.</summary>
        public static string ReceiverName(long locationId)
        {
            Info info;
            lock (Lock) if (!_scouted.TryGetValue(locationId, out info) || info.Own) return null;
            return $"<color={PlayerColor}>{info.Player}</color>";
        }

        /// <summary>Item with the receiver as a smaller line below it.</summary>
        public static string TwoLines(long locationId)
        {
            var to = ReceiverText(locationId);
            return to == "" ? ItemText(locationId) : ItemText(locationId) + "\n<size=70%>" + to + "</size>";
        }

        /// <summary>The item's type color ("#AF99EF", ...), or null if the location isn't scouted (yet).</summary>
        public static string ColorFor(long locationId)
        {
            lock (Lock) return _scouted.TryGetValue(locationId, out var info) ? ColorOf(info.Flags) : null;
        }

        public static string ColorOf(ItemFlags flags) =>
            (flags & ItemFlags.Advancement) != 0 ? Progression
            : (flags & ItemFlags.NeverExclude) != 0 ? Useful
            : (flags & ItemFlags.Trap) != 0 ? Trap
            : Filler;
    }
}
