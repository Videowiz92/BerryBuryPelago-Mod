using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Every check that isn't a shop slot or a prop, plus the goal. Polled twice a second from game
    /// state, so anything reached while disconnected is sent on the next poll. IDs mirror locations.py.
    /// </summary>
    public static class Checks
    {
        // locations.py: milestones are numbered from 300 in this order (data.py tables).
        private static readonly int[] GnomeMilestones = { 5, 25, 50, 75, 100 };                          // 300-304
        private static readonly int[] PropMilestones = { 5, 25, 50, 75, 100, 250, 500, 750, 1000 };      // 305-313
        private static readonly long[] CoinMilestones =                                                    // 314-332
        {
            10, 25, 100, 250, 500, 1_000, 2_500, 5_000, 10_000, 25_000, 50_000, 100_000, 250_000, 500_000,
            1_000_000, 2_000_000, 10_000_000, 25_000_000, 50_000_000,
        };
        private static readonly int[] StarMilestones = { 10, 25, 50, 100, 250, 500, 1_000, 2_500, 5_000, 9_999 }; // 333-342
        private static readonly int[] WallMilestones = { 1, 2, 5, 10, 20 };                               // 343-347
        // AP-only Coin milestones (data.EXTRA_COIN_MILESTONES): only in seeds with the Star Locked shop + Prop Star
        // Orbs = No Check. Hit() only sends locations that exist in this slot, so they can be polled always.
        private static readonly long[] ExtraCoinMilestones = { 15, 30, 60, 120, 240, 480, 960, 1_920, 3_840 }; // 348-356

        private const long RewindBase = 200, MilestoneBase = 300, BlackStarBase = 400, EndingBase = 450,
                           PedestalBase = 600, CassetteBase = 650, BuddyTierBase = 1000;
        private const int Tiers = 11, MaxRewinds = 25;

        private static readonly HashSet<long> Sent = new HashSet<long>();
        private static HashSet<long> _slotLocations;
        private static float _nextPoll;
        private static bool _goalSent;

        public static void OnConnected()
        {
            Sent.Clear();
            _goalSent = false;
            _slotLocations = new HashSet<long>(ApClient.Session.Locations.AllLocations);
        }

        public static void Tick()
        {
            if (!ApClient.Connected || !ItemApplier.SaveReady || Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 0.5f;
            var gm = GameManager.Singleton;
            var stats = PlayerStats.Singleton;
            if (gm == null || stats == null || _slotLocations == null) return;

            var found = new List<long>();
            void Hit(long id)
            {
                if (_slotLocations.Contains(id) && !Sent.Contains(id) && !PropChecks.IsChecked(id)) found.Add(id);
            }

            // Milestones (single-run counts, like the logic).
            int eaten = 0, gnomes = 0;
            var props = gm.milestoneObjects_MasterList;
            var bools = gm.milestoneObjects_MasterList_Bools;
            for (int i = 0; i < bools.Count && i < props.Count; i++)
            {
                if (bools[i] || i == PropChecks.SkippedIndex) continue;
                eaten++;
                if (props[i] != null && props[i].isGnome) gnomes++;
            }
            long id = MilestoneBase;
            foreach (var n in GnomeMilestones) { if (gnomes >= n) Hit(id); id++; }
            foreach (var n in PropMilestones) { if (eaten >= n) Hit(id); id++; }
            foreach (var n in CoinMilestones) { if (stats.money >= n) Hit(id); id++; }
            foreach (var n in StarMilestones) { if (stats.starOrbs >= n) Hit(id); id++; }
            foreach (var n in WallMilestones) { if (stats.wallsBroken >= n) Hit(id); id++; }
            foreach (var n in ExtraCoinMilestones) { if (stats.money >= n) Hit(id); id++; }

            for (int n = 1; n <= Mathf.Min(stats.rewind_TimesUsed, MaxRewinds); n++) Hit(RewindBase + n);

            // Black stars, in PuzzleIdentity order (= data.BLACK_STARS order).
            var puzzles = PuzzleManager.Singleton;
            if (puzzles != null)
                for (int i = 0; i < puzzles.blackStarOrb_StatesList.Count; i++)
                    if (puzzles.blackStarOrb_StatesList[i] == BlackStarOrbState.BrokenAndCollected) Hit(BlackStarBase + i);

            // Endings: Happiness, Chainsaw, Gnome, Belladonna Buddy.
            bool[] endings = { stats.ending_Happiness, stats.ending_Chainsaw, stats.ending_Gnome, stats.ending_BelladonnaBuddy };
            for (int i = 0; i < endings.Length; i++) if (endings[i]) Hit(EndingBase + i);

            // Golden pedestals (idols), Blueberry .. Pumpkin.
            var idols = Puzzle_GoldenIdol.Singleton;
            if (idols != null)
            {
                bool[] done =
                {
                    idols.idolCompleted_Blueberry, idols.idolCompleted_Raspberry, idols.idolCompleted_Strawberry,
                    idols.idolCompleted_Kiwi, idols.idolCompleted_Plum, idols.idolCompleted_Apple,
                    idols.idolCompleted_Pear, idols.idolCompleted_Peach, idols.idolCompleted_Banana,
                    idols.idolCompleted_Pineapple, idols.idolCompleted_Watermelon, idols.idolCompleted_Pumpkin,
                };
                for (int t = 0; t < done.Length; t++) if (done[t]) Hit(PedestalBase + t);
            }

            // Cassettes 1-13.
            var tapes = CassettesManager.Singleton;
            if (tapes != null)
            {
                var t = HarmonyLib.Traverse.Create(tapes);
                for (int n = 1; n <= 13; n++)
                    if (t.Field("tapeCollected_" + n).GetValue<bool>()) Hit(CassetteBase + n);
            }

            // Buddy tiers: "Berry Buddy b - Tier" = b Buddies have reached that tier (any b of them).
            var tiers = gm.spawnedCultists.Where(c => c != null).Select(c => c.GetBerryTier()).ToList();
            for (int tier = 1; tier <= Tiers; tier++)
            {
                int atLeast = tiers.Count(x => x >= tier);
                for (int b = 1; b <= atLeast; b++) Hit(BuddyTierBase + (b - 1) * 20 + tier);
            }

            if (found.Count > 0)
            {
                foreach (var f in found) Sent.Add(f);
                ShopChecks.Send(found.ToArray());
                Plugin.Log("[AP] Checks sent: " + string.Join(", ", found));
            }

            CheckGoal(stats);
        }

        private static void CheckGoal(PlayerStats stats)
        {
            if (_goalSent) return;
            bool happiness = stats.ending_Happiness, chainsaw = stats.ending_Chainsaw,
                 gnome = stats.ending_Gnome, belladonna = stats.ending_BelladonnaBuddy;
            bool allEndings = happiness && chainsaw && gnome && belladonna;
            bool done;
            switch (ApClient.SlotInt("goal"))
            {
                case 0: done = AllPropsChecked(); break;
                case 1: done = happiness; break;
                case 2: done = chainsaw; break;
                case 3: done = gnome; break;
                case 4: done = belladonna; break;
                case 5: done = allEndings; break;
                case 6: done = allEndings && AllPropsChecked(); break;
                default: done = false; break;
            }
            long rewinds = ApClient.SlotInt("rewind_goal_count");
            if (rewinds > 0 && stats.rewind_TimesUsed < rewinds) done = false;
            if (!done) return;

            _goalSent = true;
            ApClient.Session.SetGoalAchieved();
            Plugin.Log("[AP] GOAL COMPLETE!");
        }

        private static bool AllPropsChecked()
        {
            var checkedIds = ApClient.Session.Locations.AllLocationsChecked;
            foreach (var loc in _slotLocations)
                if (loc >= PropChecks.FirstId && loc < PropChecks.FirstId + 2000 && !checkedIds.Contains(loc)
                    && !PropChecks.IsChecked(loc))
                    return false;
            return true;
        }
    }
}
