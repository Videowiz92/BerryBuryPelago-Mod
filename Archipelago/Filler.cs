using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Filler and traps. New ones wait in a queue and only fire during the day while the player is
    /// out walking around (never in the shop, at night or in a cutscene), one at a time. Effects are temporary or
    /// small; anything "until the day ends" ends with the scene reload at night. Berry Shower carries over.
    /// </summary>
    public static class Filler
    {
        private static readonly Queue<string> Pending = new Queue<string>();
        private static float _nextFire;

        // Berry Shower: seconds left. It only runs down in daytime and carries over to the next day (saved with the
        // game); a second one adds its time.
        private static float _showerLeft;
        private static bool _announceLeft;
        private const string ShowerLine = "#BerryShowerSeconds=";
        // Traps (Time.time when they end).
        private static float _heavyUntil, _jamUntil;
        /// <summary>Extra plant growth added by the current Berry Shower, logged when it ends (diagnostics).</summary>
        public static float ShowerExtraGrowth;
        private static bool _showerLogged = true;
        private static int _slowdowns;               // Growth Slowdown traps this day (3 at most; the rest wait)
        private const int MaxSlowdowns = 3;
        private static bool _jamWasUnlocked;
        private static readonly Dictionary<PlayerMovementProfile, float[]> SlowedProfiles =
            new Dictionary<PlayerMovementProfile, float[]>();

        // Coin Bundle: 10% of the best day's earnings, tracked per multiworld save folder.
        private static long _dayStartEarned = -1, _bestDay;

        public const float BerryShowerFactor = 3f, BerryShowerSeconds = 10f, ShortSeconds = 30f;
        private const float GoldenTouchShare = 0.3f, GoldenRotShare = 0.7f, FuelRefillShare = 0.2f, FuelLeakShare = 0.25f;

        /// <summary>What a Coin Bundle pays right now: 10% of the best day's earnings, rounded up, at least $1.</summary>
        public static int CoinBundleAmount() =>
            (int)System.Math.Min(int.MaxValue, System.Math.Max(1, (_bestDay * 10 + 99) / 100));

        /// <summary>What a Hole Tax Trap takes from this much Money: 50% of the best day, never more than that.</summary>
        public static int HoleTaxAmount(int money) => (int)System.Math.Max(0, System.Math.Min(money, _bestDay / 2));

        public static bool Handles(string name) => Effects.ContainsKey(name);

        // Coin Bundles don't wait for daytime: they also pay out in the shop, so the money can be spent right away.
        public const string CoinBundle = "Coin Bundle", HoleTaxTrap = "Hole Tax Trap", SlowdownTrap = "Growth Slowdown Trap";
        private static int _pendingBundles;

        public static void Enqueue(string name)
        {
            if (name == CoinBundle) _pendingBundles++;
            else Pending.Enqueue(name);
        }

        /// <summary>Everything still waiting, in order (saved with the applied count, see AppliedStore).</summary>
        public static List<string> Waiting()
        {
            var list = new List<string>();
            for (int i = 0; i < _pendingBundles; i++) list.Add(CoinBundle);
            list.AddRange(Pending);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (_showerLeft > 0f) list.Add(ShowerLine + _showerLeft.ToString("0.0", inv));
            return list;
        }

        /// <summary>Replaces the queue with the one stored with the loaded save.</summary>
        public static void RestoreWaiting(IEnumerable<string> names)
        {
            ClearWaiting();
            foreach (var name in names)
            {
                if (name.StartsWith(ShowerLine)) _showerLeft = Seconds(name, ShowerLine);
                else if (Handles(name)) Enqueue(name);
            }
            if (_showerLeft > 0f) { ShowerExtraGrowth = 0f; _showerLogged = false; }
            _announceLeft = _showerLeft > 0f;
        }

        private static float Seconds(string line, string prefix)
        {
            return float.TryParse(line.Substring(prefix.Length), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var s) ? Mathf.Max(0f, s) : 0f;
        }

        private static void ClearWaiting()
        {
            Pending.Clear();
            _pendingBundles = 0;
            _showerLeft = 0f;
            _announceLeft = false;
        }

        public static void OnSceneStart()
        {
            // A new day: "until the day ends" effects are over. The queue comes back with the save (RestoreWaiting);
            // items newer than the save are queued again, so keeping the old queue would fire them twice.
            ClearWaiting();
            _slowdowns = 0;
            EndHeavyFeet();
            _jamUntil = 0f;
            _dayStartEarned = -1;
            _bestDay = ReadBestDay();
        }

        /// <summary>A day takes 3 Growth Slowdown Traps at most (x0.125); the rest wait for the next day.</summary>
        private static bool MustWait(string name, PlayerStats stats) =>
            name == SlowdownTrap && _slowdowns >= MaxSlowdowns;

        /// <summary>The first queued item that may go off now; waiting ones keep their place in the queue. In the shop only
        /// the Hole Tax Trap may: it takes banked Money, so it doesn't wait for daytime.</summary>
        private static bool TryDequeue(PlayerStats stats, bool inShop, out string name)
        {
            name = null;
            for (int n = Pending.Count; n > 0; n--)
            {
                var next = Pending.Dequeue();
                if (name == null && (inShop ? next == HoleTaxTrap : !MustWait(next, stats))) name = next;
                else Pending.Enqueue(next);
            }
            return name != null;
        }

        public static void Tick()
        {
            var gm = GameManager.Singleton;
            var stats = PlayerStats.Singleton;
            if (gm == null || stats == null) return;

            if (_heavyUntil > 0f && Time.time >= _heavyUntil) EndHeavyFeet();
            if (!_showerLogged && _showerLeft <= 0f)
            {
                _showerLogged = true;
                Plugin.Log($"[AP] Berry Shower ended: added {ShowerExtraGrowth:0.0} s of plant growth " +
                           $"(global growth rate now {gm.globalBerryGrowthRate:0.00}x, {gm.spawnedBerries.Count} berries on the map)");
            }
            if (_jamUntil > 0f && Time.time >= _jamUntil) EndVacuumJam();

            bool outside = gm.gameState == GameManager.GameState.Playing && !gm.hasTimerElapsed_IsNighttime;
            if (outside)
            {
                if (_announceLeft)
                {
                    _announceLeft = false;
                    if (_showerLeft > 0f) Notifications.Show($"Berry Shower: {Mathf.CeilToInt(_showerLeft)} s left", Notifications.FillerColor);
                }
                _showerLeft = Mathf.Max(0f, _showerLeft - Time.deltaTime);
            }
            bool inShop = gm.gameState == GameManager.GameState.RoundOverShop;
            // The day starts when the player is outside (the save is loaded by then), but the game banks the money at
            // the END of the day, so keep counting through the night and the shop.
            if (outside && _dayStartEarned < 0) _dayStartEarned = stats.totalMoneyEarned;
            if (_dayStartEarned >= 0) _bestDay = System.Math.Max(_bestDay, stats.totalMoneyEarned - _dayStartEarned);

            if (!outside && !inShop) return;
            if (Time.time < _nextFire) return;
            string name;
            if (_pendingBundles > 0) { _pendingBundles--; name = CoinBundle; }
            else if (!TryDequeue(stats, !outside, out name)) return;
            _nextFire = Time.time + 1.5f;
            if (Effects.TryGetValue(name, out var effect))
            {
                var text = effect();
                bool trap = name.EndsWith("Trap");
                Notifications.Show((trap ? "TRAP! " : "") + text, trap ? Notifications.TrapColor : Notifications.FillerColor);
                Plugin.Log("[AP] Fired " + name + ": " + text);
            }
        }

        /// <summary>Multiplier on the global berry growth rate (Growth Slowdown).</summary>
        public static float GrowthFactor() => Mathf.Pow(0.5f, Mathf.Min(_slowdowns, MaxSlowdowns));  // x0.5 / x0.25 / x0.125

        /// <summary>Extra multiplier for the plant only (Berry Shower).</summary>
        public static float PlantFactor() => _showerLeft > 0f ? BerryShowerFactor : 1f;

        private delegate string Effect();

        private static readonly Dictionary<string, Effect> Effects = new Dictionary<string, Effect>
        {
            // ---- Filler ----
            { "Coin Bundle", () =>
                {
                    int amount = CoinBundleAmount();
                    PlayerStats.Singleton.IncreaseMoney_Banked(amount);
                    if (UpgradeTreeManager.Singleton != null) UpgradeTreeManager.Singleton.UpdateAllUpgradeTreeTiles();
                    if (_dayStartEarned >= 0) _dayStartEarned += amount;  // bundles don't count toward the best day (no snowballing)
                    return $"Coin Bundle: +${amount:N0}";
                } },
            { "Star Orb (1)", () => SpawnOrb(StarOrbsToSpawnWhenDeposited.One, 1) },
            { "Star Orb (5)", () => SpawnOrb(StarOrbsToSpawnWhenDeposited.Five, 5) },
            { "Star Orb (25)", () => SpawnOrb(StarOrbsToSpawnWhenDeposited.TwentyFive, 25) },
            { "Star Orb (100)", () => SpawnOrb(StarOrbsToSpawnWhenDeposited.OneHundo, 100) },
            { "Berry Shower", () =>
                {
                    if (_showerLeft <= 0f) ShowerExtraGrowth = 0f;
                    _showerLeft += BerryShowerSeconds;
                    _showerLogged = false;
                    return $"Berry Shower: the plant grows {BerryShowerFactor}x faster for {BerryShowerSeconds:0} s";
                } },
            { "Golden Touch", () =>
                {
                    // 30% of the normal berries on the map, counted when it goes off.
                    var normal = new List<Berry>();
                    foreach (var berry in Berries())
                        if (!berry.isGoldenBerry && !berry.isNebulaBerry && berry.berryTier != 100) normal.Add(berry);
                    var change = TakeShare(normal, GoldenTouchShare);
                    var toGolden = AccessTools.Method(typeof(Berry), "ChangeToGoldenBerry");
                    foreach (var berry in change) toGolden.Invoke(berry, null);
                    return $"Golden Touch: {change.Count} berries turned golden";
                } },
            { "Fuel Refill", () =>
                {
                    // +20% of the full tank, never past full.
                    var gm = GameManager.Singleton;
                    float tank = PlayerStats.Singleton.holeMoveJuiceCapacity_Curr;
                    gm.holeMoveJuice_Curr = Mathf.Min(tank, gm.holeMoveJuice_Curr + tank * FuelRefillShare);
                    return "Fuel Refill: +20% hole fuel";
                } },
            { "Daylight Bonus", () =>
                {
                    GameManager.Singleton.roundTimer_Curr += 15f;
                    return "Daylight Bonus: +15 s of daylight";
                } },

            // ---- Traps ----
            { SlowdownTrap, () =>
                {
                    _slowdowns++;
                    return $"Growth Slowdown: berries grow at x{GrowthFactor()} until the day ends";
                } },
            { HoleTaxTrap, () =>
                {
                    var stats = PlayerStats.Singleton;
                    int tax = HoleTaxAmount(stats.money);
                    stats.money -= tax;
                    if (UpgradeTreeManager.Singleton != null) UpgradeTreeManager.Singleton.UpdateAllUpgradeTreeTiles();
                    return $"Hole Tax: the hole took ${tax:N0}";
                } },
            { "Sundown Trap", () =>
                {
                    var gm = GameManager.Singleton;
                    gm.roundTimer_Curr = Mathf.Max(1f, gm.roundTimer_Curr - 20f);
                    return "Sundown: -20 s of daylight";
                } },
            { "Hole Recall Trap", () =>
                {
                    var gm = Traverse.Create(GameManager.Singleton);
                    var start = gm.Field("holeStartingPOS").GetValue<Vector3>();
                    gm.Field("yardAndHoleObject").GetValue<GameObject>().transform.position = start;
                    gm.Field("desiredHoleDestination").SetValue(start);
                    return "Hole Recall: the hole snapped back to the middle";
                } },
            { "Fuel Leak Trap", () =>
                {
                    // -25% of the full tank.
                    var gm = GameManager.Singleton;
                    float tank = PlayerStats.Singleton.holeMoveJuiceCapacity_Curr;
                    gm.holeMoveJuice_Curr = Mathf.Max(0f, gm.holeMoveJuice_Curr - tank * FuelLeakShare);
                    return "Fuel Leak: -25% hole fuel";
                } },
            { "Golden Berry Rot Trap", () =>
                {
                    // 70% of the golden berries on the map, counted when it goes off.
                    var profiles = GameManager.Singleton.prefabBank.berryProfiles;
                    var golden = new List<Berry>();
                    foreach (var berry in Berries())
                        if (berry.isGoldenBerry && !berry.isNebulaBerry && berry.berryTier >= 0 && berry.berryTier < profiles.Count)
                            golden.Add(berry);
                    var rot = TakeShare(golden, GoldenRotShare);
                    foreach (var berry in rot)
                    {
                        berry.isGoldenBerry = false;
                        var normal = profiles[berry.berryTier].berryPrefab.GetComponentInChildren<Renderer>().sharedMaterial;
                        berry.GetComponentInChildren<Renderer>().material = normal;
                        berry.CalculateCoinPayout();
                    }
                    return $"Golden Berry Rot: {rot.Count} golden berries went bad";
                } },
            { "Heavy Feet Trap", () =>
                {
                    StartHeavyFeet();
                    return $"Heavy Feet: you walk slower for {ShortSeconds:0} s";
                } },
            { "Vacuum Jam Trap", () =>
                {
                    var stats = PlayerStats.Singleton;
                    if (_jamUntil <= 0f) _jamWasUnlocked = stats.vacuum_Unlocked;
                    stats.vacuum_Unlocked = false;
                    _jamUntil = Time.time + ShortSeconds;
                    return $"Vacuum Jam: the vacuum is jammed for {ShortSeconds:0} s";
                } },
        };

        private static string SpawnOrb(StarOrbsToSpawnWhenDeposited size, int value)
        {
            AnomalousMaterial_Manager.Singleton.SpawnAnomalousMaterial(size, false,
                GameManager.Singleton.GetStarOrbSpawnPosition(), 0.25f, 2f, _fromMilestone: true);  // true = the game saves an unbroken orb and respawns it at the hole next day
            return $"Star Orb ({value}) popped out of the hole";
        }

        /// <summary>A random `share` of the list (rounded; at least 1 when the list isn't empty).</summary>
        private static List<Berry> TakeShare(List<Berry> berries, float share)
        {
            int n = berries.Count == 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(berries.Count * share), 1, berries.Count);
            for (int i = 0; i < n; i++)  // partial Fisher-Yates shuffle
            {
                int j = Random.Range(i, berries.Count);
                (berries[i], berries[j]) = (berries[j], berries[i]);
            }
            return berries.GetRange(0, n);
        }

        private static IEnumerable<Berry> Berries()
        {
            foreach (var go in GameManager.Singleton.spawnedBerries)
            {
                if (go == null) continue;
                var berry = go.GetComponent<Berry>();
                if (berry != null) yield return berry;
            }
        }

        private static void StartHeavyFeet()
        {
            _heavyUntil = Time.time + ShortSeconds;
            var manager = Object.FindFirstObjectByType<PlayerMovementProfileManager>();
            var profiles = manager == null ? null
                : Traverse.Create(manager).Field("movementProfiles").GetValue<List<PlayerMovementProfile>>();
            if (profiles == null) return;
            foreach (var p in profiles)
            {
                if (p == null || SlowedProfiles.ContainsKey(p)) continue;
                SlowedProfiles[p] = new[] { p.maxMoveSpeed, p.maxMoveSpeed_Running, p.maxMoveSpeed_Crouching };
                p.maxMoveSpeed *= 0.5f;
                p.maxMoveSpeed_Running *= 0.5f;
                p.maxMoveSpeed_Crouching *= 0.5f;
            }
        }

        private static void EndHeavyFeet()
        {
            _heavyUntil = 0f;
            foreach (var kv in SlowedProfiles)
            {
                if (kv.Key == null) continue;
                kv.Key.maxMoveSpeed = kv.Value[0];
                kv.Key.maxMoveSpeed_Running = kv.Value[1];
                kv.Key.maxMoveSpeed_Crouching = kv.Value[2];
            }
            SlowedProfiles.Clear();
        }

        private static void EndVacuumJam()
        {
            _jamUntil = 0f;
            if (PlayerStats.Singleton != null && _jamWasUnlocked) PlayerStats.Singleton.vacuum_Unlocked = true;
        }

        // ---- best day's earnings, next to the save ----
        private static string BestDayPath =>
            Path.Combine(Application.persistentDataPath, ApSaves.SubFolder(), "best_day.txt");

        private static long ReadBestDay()
        {
            try { return File.Exists(BestDayPath) ? long.Parse(File.ReadAllText(BestDayPath)) : 0; }
            catch { return 0; }
        }

        public static void SaveBestDay()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BestDayPath));
                File.WriteAllText(BestDayPath, System.Math.Max(_bestDay, ReadBestDay()).ToString());
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not save best day: " + e.Message); }
        }
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    /// <summary>Growth Slowdown scales the global berry growth rate (plant and Buddies).</summary>
    [HarmonyPatch(typeof(GameManager), "UpdateGlobalBerryGrowthRate")]
    public static class GrowthFactorPatch
    {
        public static void Postfix(GameManager __instance)
        {
            if (ApSaves.InMultiworld) __instance.globalBerryGrowthRate *= Filler.GrowthFactor();
        }
    }

    /// <summary>Berry Shower: the plant's growers (not the Buddies') grow faster for a while.</summary>
    [HarmonyPatch(typeof(BerryGrower), nameof(BerryGrower.HandleGrowth))]
    public static class BerryShowerPatch
    {
        private static readonly AccessTools.FieldRef<BerryGrower, bool> IsCultist =
            AccessTools.FieldRefAccess<BerryGrower, bool>("isCultist");
        private static readonly AccessTools.FieldRef<BerryGrower, float> CurrentGrowth =
            AccessTools.FieldRefAccess<BerryGrower, float>("currentGrowth");
        private static readonly AccessTools.FieldRef<BerryGrower, float> GrowTimeMax =
            AccessTools.FieldRefAccess<BerryGrower, float>("growTimeMax");

        public static void Postfix(BerryGrower __instance)
        {
            float factor = Filler.PlantFactor();
            if (factor <= 1f || IsCultist(__instance) || __instance.isGrowingHalted || __instance.delayBeforeGrowing > 0f)
                return;
            var gm = GameManager.Singleton;
            if (gm.gameState != GameManager.GameState.Playing || gm.hasTimerElapsed_IsNighttime) return;
            ref float growth = ref CurrentGrowth(__instance);
            if (growth > 0f && growth < GrowTimeMax(__instance))
            {
                float extra = Time.deltaTime * 1.25f * gm.globalBerryGrowthRate * (factor - 1f);
                growth += extra;
                Filler.ShowerExtraGrowth += extra;
            }
        }
    }
}
