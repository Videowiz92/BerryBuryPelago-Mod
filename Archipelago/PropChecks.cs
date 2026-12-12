using System.Collections.Generic;
using System.Linq;

namespace BerryAP.Ap
{
    /// <summary>
    /// Every prop in GameManager.milestoneObjects_MasterList is a check: location 2000 + its index, sent the first
    /// time the hole eats it (props still come back after a Rewind).
    /// </summary>
    public static class PropChecks
    {
        public const long FirstId = 2000;
        public const int SkippedIndex = 778;  // RecyclingBin Blue (3): no collider, the game counts it automatically

        // Checks sent this session (the server's list can lag behind a send by a moment).
        private static readonly HashSet<long> SentThisSession = new HashSet<long>();

        public static bool TryGetLocation(PickUppable prop, out long locationId)
        {
            locationId = 0;
            var list = GameManager.Singleton?.milestoneObjects_MasterList;
            if (prop == null || list == null) return false;
            int index = list.IndexOf(prop);
            if (index < 0 || index == SkippedIndex) return false;
            locationId = FirstId + index;
            return true;
        }

        /// <summary>
        /// The prop is a check in this slot. Not with Prop Star Orbs = No Check, nor for the PopGun speech bubble:
        /// those props act like vanilla.
        /// </summary>
        public static bool IsPropCheck(long locationId)
        {
            var session = ApClient.Session;
            return session != null && ApClient.Connected && session.Locations.AllLocations.Contains(locationId);
        }

        public static bool IsChecked(long locationId)
        {
            if (SentThisSession.Contains(locationId)) return true;
            var session = ApClient.Session;
            return session != null && ApClient.Connected && session.Locations.AllLocationsChecked.Contains(locationId);
        }

        public static void Eaten(PickUppable prop)
        {
            if (!TryGetLocation(prop, out var id) || !IsPropCheck(id)) return;
            if (!IsChecked(id)) Plugin.Log($"[AP] Prop check {id}: {prop.name}");
            SentThisSession.Add(id);
            ShopChecks.Send(id);
        }

        /// <summary>Props eaten in the current run, from the save (covers eats while disconnected).</summary>
        public static long[] EatenThisRun()
        {
            var gm = GameManager.Singleton;
            if (gm == null) return new long[0];
            var bools = gm.milestoneObjects_MasterList_Bools;
            return Enumerable.Range(0, bools.Count)
                .Where(i => !bools[i] && i != SkippedIndex)
                .Select(i => FirstId + i)
                .ToArray();
        }

        public static void Clear() => SentThisSession.Clear();
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// Looking at something that is still a check shows what it holds under the cursor, in the game's own Berry Buddy
    /// info text (HudManager.DisplayNewCultistInfo), colored by item type: props, cassettes and
    /// black stars. A black star has two looks: before its puzzle is solved it is a display-only
    /// "dummy" the game's look ray ignores (so it gets its own ray test here), after that a grabbable orb (a pickup).
    /// Mod config "Messages / HoverCheckText" = false turns all of it off.
    /// </summary>
    [HarmonyPatch(typeof(PlayerGrabber), "RaycastFromCamera_ForPickUpsAndBuilding")]
    public static class PropLookPatch
    {
        private const long BlackStarBase = 400, CassetteBase = 650;  // = Checks.cs and the apworld

        private static readonly AccessTools.FieldRef<PlayerGrabber, GameObject> LookingAtPickup =
            AccessTools.FieldRefAccess<PlayerGrabber, GameObject>("currentLookingAtPickup");
        private static readonly AccessTools.FieldRef<PlayerGrabber, GameObject> LookingAtSuckUppable =
            AccessTools.FieldRefAccess<PlayerGrabber, GameObject>("currentLookingAtSuckUppable");
        private static readonly AccessTools.FieldRef<PlayerGrabber, GameObject> PlayerCam =
            AccessTools.FieldRefAccess<PlayerGrabber, GameObject>("playerCam");
        private static readonly AccessTools.FieldRef<PlayerGrabber, float> RayLength =
            AccessTools.FieldRefAccess<PlayerGrabber, float>("raycastLength_CurrState");
        private static readonly AccessTools.FieldRef<PlayerGrabber, PickUppable> Held =
            AccessTools.FieldRefAccess<PlayerGrabber, PickUppable>("heldPickUppable");
        private static readonly AccessTools.FieldRef<BlackStarPuzzle, GameObject> Dummy =
            AccessTools.FieldRefAccess<BlackStarPuzzle, GameObject>("blackStarOrb_Dummy");

        private static GameObject _lastTarget;
        private static string _text;   // null = nothing to show for the current target
        private static bool _shown;

        public static void Postfix(PlayerGrabber __instance)
        {
            var hud = HudManager.Singleton;
            if (!ApSaves.InMultiworld || hud == null) return;
            GameObject target = null;
            if (ModConfig.HoverCheckText?.Value ?? true)
            {
                target = LookingAtPickup(__instance) ?? LookingAtSuckUppable(__instance);
                // Nothing (or nothing that is a check) under the cursor: maybe an unsolved black star.
                if (target == null || (target != _lastTarget ? TextFor(target) : _text) == null)
                    target = LookedAtBlackStar(__instance) ?? target;
            }
            if (target != _lastTarget)
            {
                _lastTarget = target;
                _text = TextFor(target);
            }
            if (_text != null)
            {
                hud.DisplayNewCultistInfo(_text, -1);
                _shown = true;
            }
            else if (_shown)
            {
                _shown = false;
                // Looking at a Buddy now: the game already shows its info; anything else: clear our text.
                if (target == null || target.GetComponent<BerryCultist_AI>() == null) hud.HideCultistInfo();
            }
        }

        private static string TextFor(GameObject target)
        {
            if (target == null) return null;
            long id;
            var puzzle = target.GetComponent<BlackStarPuzzle>();
            if (puzzle != null) id = BlackStarBase + (int)puzzle.puzzleIdentity;  // an unsolved black star (see below)
            else
            {
                var prop = target.GetComponent<PickUppable>() ?? target.GetComponentInChildren<PickUppable>();
                if (prop == null) return null;
                if (PropChecks.TryGetLocation(prop, out var propId)) id = propId;
                else if (prop.puzzleIdentity_Index != -1) id = BlackStarBase + prop.puzzleIdentity_Index;  // grabbable
                else if (prop.GetItemIdentity() == ItemIdentity.Cassette) id = CassetteBase + prop.cassetteIndex;
                else return null;
            }
            return Hoverable(id) ? Scouting.TwoLines(id) : null;
        }

        /// <summary>A check in this slot, not done yet, with its item known.</summary>
        private static bool Hoverable(long id) => PropChecks.IsPropCheck(id) && !PropChecks.IsChecked(id) && Scouting.Has(id);

        /// <summary>
        /// The unsolved black star the camera points at (within the game's grab reach and not behind anything), as its
        /// BlackStarPuzzle's object; null if none. The dummy is tested by its drawn size, since it may have no collider.
        /// </summary>
        private static GameObject LookedAtBlackStar(PlayerGrabber grabber)
        {
            var puzzles = PuzzleManager.Singleton;
            var cam = PlayerCam(grabber);
            if (puzzles == null || cam == null) return null;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            float reach = RayLength(grabber);
            foreach (var puzzle in puzzles.blackStarPuzzleScripts)
            {
                if (puzzle == null || puzzle.puzzleCompleted) continue;
                var dummy = Dummy(puzzle);
                if (dummy == null || !dummy.activeInHierarchy) continue;
                if (!Hoverable(BlackStarBase + (int)puzzle.puzzleIdentity)) continue;
                var renderers = dummy.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                if (!bounds.IntersectRay(ray, out float distance) || distance > reach) continue;
                if (Blocked(grabber, ray, distance, dummy.transform)) continue;
                return puzzle.gameObject;
            }
            return null;
        }

        /// <summary>Something solid between the camera and the black star (not the star itself or the held item).</summary>
        private static bool Blocked(PlayerGrabber grabber, Ray ray, float distance, Transform star)
        {
            var held = Held(grabber);
            foreach (var hit in Physics.RaycastAll(ray, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.transform;
                if (t.IsChildOf(star) || t.CompareTag("Player")) continue;
                if (held != null && t.IsChildOf(held.transform.root)) continue;
                return true;
            }
            return false;
        }
    }
}
