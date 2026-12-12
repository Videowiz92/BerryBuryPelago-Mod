using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Randomize Puzzles: the Smoothie recipe and the Red String pin layout.
    /// </summary>
    public static class MorePuzzles
    {
        // ---------------------------------------------------------------- Smoothie
        // Clue: PC file SmoothieOrder.txt, in every game language (SmoothieText). The same line is also on an unused
        // review page.
        // Clue texts are swapped as they are set (TextSwapPatch): LocTextSafeguard empties each localized text when its
        // window opens and fills it a moment later, so a one-time scan at scene start misses the PC document and email.
        private static bool _swapReady;
        private static List<KeyValuePair<string, string>> _recipeSwaps;  // (vanilla line, seed line) per language
        private static int _shortestRecipe;
        private static string _radioCode;    // RadioCode.Vanilla = no swap

        /// <summary>slot_data smoothie_recipe (12 counts), or null for vanilla.</summary>
        public static int[] Recipe()
        {
            if (ApClient.SlotInt("randomize_puzzles", 1) == 0 || ApClient.SlotData == null
                || !ApClient.SlotData.TryGetValue("smoothie_recipe", out var raw) || raw == null) return null;
            try
            {
                var arr = raw is Newtonsoft.Json.Linq.JArray j ? j.Select(t => (int)t).ToArray()
                    : ((System.Collections.IEnumerable)raw).Cast<object>().Select(System.Convert.ToInt32).ToArray();
                return arr.Length == 12 && arr.Sum() == 10 ? arr : null;
            }
            catch { return null; }
        }

        public static void OnSceneStart()
        {
            _swapReady = false;
        }

        /// <summary>
        /// Swap the vanilla Smoothie recipe (any language) and the vanilla radio code (42414, also in the 03/10/96
        /// studio email) for this seed's. Called for every text TextMeshPro is given, so it must stay cheap.
        /// </summary>
        public static string SwapClues(string s)
        {
            if (s == null || s.Length < 5 || !ApSaves.InMultiworld) return s;
            if (!_swapReady)
            {
                if (ApClient.SlotData == null) return s;
                var recipe = Recipe();
                var swap = recipe != null ? SmoothieText.Swap(recipe) : null;
                _recipeSwaps = swap.HasValue ? new List<KeyValuePair<string, string>> { swap.Value }
                                             : new List<KeyValuePair<string, string>>();
                _shortestRecipe = _recipeSwaps.Count > 0 ? _recipeSwaps.Min(kv => kv.Key.Length) : int.MaxValue;
                _radioCode = RadioCode.Code;
                _swapReady = true;
                Plugin.Log($"[AP] Clue texts: smoothie '{(_recipeSwaps.Count > 0 ? _recipeSwaps[0].Value : "vanilla")}' " +
                           $"(language {ModText.LangCode}), radio {_radioCode}");
            }
            if (s.Length >= _shortestRecipe)
                foreach (var kv in _recipeSwaps)
                    if (s.IndexOf(kv.Key, System.StringComparison.Ordinal) >= 0) { s = s.Replace(kv.Key, kv.Value); break; }
            if (_radioCode != RadioCode.Vanilla && s.IndexOf(RadioCode.Vanilla, System.StringComparison.Ordinal) >= 0)
                s = s.Replace(RadioCode.Vanilla, _radioCode);
            return s;
        }

        /// <summary>Texts already set when the scene loaded (not localized, so they never pass through the setter).</summary>
        private static float _nextTextCheck;
        private static bool _sceneScanned;
        public static void Tick()
        {
            if (_swapReady && _sceneScanned) return;
            if (!_swapReady) _sceneScanned = false;
            if (Time.unscaledTime < _nextTextCheck || GameManager.Singleton == null || !ApSaves.InMultiworld) return;
            _nextTextCheck = Time.unscaledTime + 0.5f;
            SwapClues("_____");  // prepares the swap values
            if (!_swapReady) return;
            int n = 0;
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var before = t.text;
                var after = SwapClues(before);
                if (!ReferenceEquals(before, after)) { t.text = after; n++; }
            }
            _sceneScanned = true;
            if (n > 0) Plugin.Log($"[AP] Clue texts swapped at scene start: {n}");
        }

        // ---------------------------------------------------------------- Red String
        // "Push Pin Puzzle": 30 pins, a Center Large Pin, and three LineRenderers (Circle, Square, Triangle) that run
        // from the center through some pins to the pin by their polaroid. The answer for each shape's pin cushion is
        // the number of pins on its line (vanilla 4 / 7 / 8; a cushion holds at most 9).
        private static readonly string[] LineNames = { "Line Rend_Circle", "Line Rend_Square", "Line Rend_Triangle" };
        public static int[] RedStringAnswer;  // per pin cushion, or null = vanilla

        public static void RandomizeRedString(Puzzle_RedString puzzle, long seed)
        {
            RedStringAnswer = null;
            var root = GameObject.Find("Push Pin Puzzle");
            if (root == null) { Plugin.Logger.LogWarning("[AP] Red String: 'Push Pin Puzzle' not found"); return; }
            var pins = new Dictionary<Transform, Vector3>();
            Transform center = null;
            var lines = new LineRenderer[3];
            foreach (Transform child in root.transform)
            {
                if (child.name.StartsWith("PushPin_01")) pins[child] = child.localPosition;
                else if (child.name == "Center Large Pin") center = child;
                int i = System.Array.IndexOf(LineNames, child.name);
                if (i >= 0) lines[i] = child.GetComponent<LineRenderer>();
            }
            if (center == null || lines.Any(l => l == null) || pins.Count < 20)
            {
                Plugin.Logger.LogWarning("[AP] Red String: puzzle objects not as expected; left vanilla");
                return;
            }

            // Each line keeps its start pin (next to its polaroid): the pin nearest its last point.
            var starts = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var last = lines[i].transform.TransformPoint(lines[i].GetPosition(lines[i].positionCount - 1));
                starts[i] = pins.Keys.OrderBy(p => (p.position - last).sqrMagnitude).First();
            }

            var rng = new System.Random((int)(seed & int.MaxValue));
            for (int attempt = 0; attempt < 3000; attempt++)
            {
                var pool = pins.Keys.Where(p => !starts.Contains(p)).ToList();
                var paths = new List<Transform>[3];
                var counts = new int[3];
                for (int i = 0; i < 3; i++)
                {
                    counts[i] = rng.Next(3, 10);  // pins on the line incl. its start pin: 3..9
                    var chosen = new List<Transform>();
                    for (int k = 0; k < counts[i] - 1; k++)
                    {
                        var p = pool[rng.Next(pool.Count)];
                        pool.Remove(p);
                        chosen.Add(p);
                    }
                    // Order: walk from the center to the nearest chosen pin each time, then end at the start pin.
                    var path = new List<Transform>();
                    var at = center.localPosition;
                    while (chosen.Count > 0)
                    {
                        var next = chosen.OrderBy(p => (pins[p] - at).sqrMagnitude).First();
                        chosen.Remove(next);
                        path.Add(next);
                        at = pins[next];
                    }
                    path.Add(starts[i]);
                    paths[i] = path;
                }
                if (!Readable(paths, pins, center)) continue;

                for (int i = 0; i < 3; i++)
                {
                    float y = lines[i].GetPosition(0).y;
                    var points = new List<Vector3> { Local(lines[i], center.localPosition, y) };
                    points.AddRange(paths[i].Select(p => Local(lines[i], pins[p], y)));
                    lines[i].positionCount = points.Count;
                    lines[i].SetPositions(points.ToArray());
                    Traverse.Create(puzzle.pinCushions[i]).Field("correctPinAmt").SetValue(counts[i]);
                }
                RedStringAnswer = counts;
                Plugin.Log($"[AP] Red String randomized: circle {counts[0]}, square {counts[1]}, triangle {counts[2]} " +
                           $"(attempt {attempt + 1})");
                return;
            }
            Plugin.Logger.LogWarning("[AP] Red String: no readable layout found; left vanilla");
        }

        private static Vector3 Local(LineRenderer line, Vector3 pinLocal, float y)
        {
            var p = pinLocal - line.transform.localPosition;  // both are children of Push Pin Puzzle
            return new Vector3(p.x, y, p.z);
        }

        /// <summary>No line may pass over a pin it doesn't use (that pin would look like it's on the line).</summary>
        private static bool Readable(List<Transform>[] paths, Dictionary<Transform, Vector3> pins, Transform center)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                var pts = new List<Vector3> { center.localPosition };
                pts.AddRange(paths[i].Select(p => pins[p]));
                foreach (var kv in pins)
                {
                    if (paths[i].Contains(kv.Key)) continue;
                    for (int s = 0; s + 1 < pts.Count; s++)
                        if (DistanceToSegmentXZ(kv.Value, pts[s], pts[s + 1]) < 0.4f) return false;  // vanilla itself comes within 0.07
                }
            }
            return true;
        }

        private static float DistanceToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            var pa = new Vector2(p.x - a.x, p.z - a.z);
            var ba = new Vector2(b.x - a.x, b.z - a.z);
            float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(ba.sqrMagnitude, 1e-6f));
            return (pa - ba * t).magnitude;
        }
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    /// <summary>Every text TextMeshPro is given passes through MorePuzzles.SwapClues (Smoothie recipe, radio code).</summary>
    [HarmonyPatch]
    public static class TextSwapPatch
    {
        public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.PropertySetter(typeof(TMP_Text), nameof(TMP_Text.text));
            yield return AccessTools.Method(typeof(TMP_Text), nameof(TMP_Text.SetText), new[] { typeof(string) });
            yield return AccessTools.Method(typeof(TMP_Text), nameof(TMP_Text.SetText), new[] { typeof(string), typeof(bool) });
        }

        public static void Prefix(ref string __0) => __0 = MorePuzzles.SwapClues(__0);
    }

    [HarmonyPatch(typeof(Puzzle_Smoothie), nameof(Puzzle_Smoothie.Start))]
    public static class SmoothiePuzzlePatch
    {
        public static void Postfix(Puzzle_Smoothie __instance)
        {
            if (!ApSaves.InMultiworld) return;
            var recipe = MorePuzzles.Recipe();
            if (recipe != null) Traverse.Create(__instance).Field("solutionArray").SetValue(recipe);
        }
    }

    [HarmonyPatch(typeof(Puzzle_RedString), nameof(Puzzle_RedString.Start))]
    public static class RedStringPuzzlePatch
    {
        public static void Postfix(Puzzle_RedString __instance)
        {
            if (!ApSaves.InMultiworld || ApClient.SlotInt("randomize_puzzles", 1) == 0) return;
            long seed = ApClient.SlotInt("red_string_seed");
            if (seed != 0) MorePuzzles.RandomizeRedString(__instance, seed);
        }
    }

    /// <summary>After solving, the cushions show the answer: vanilla hard-codes 4 / 7 / 8.</summary>
    [HarmonyPatch(typeof(Puzzle_RedString), nameof(Puzzle_RedString.CompletePuzzle))]
    public static class RedStringCompletePatch
    {
        public static void Postfix(Puzzle_RedString __instance)
        {
            var answer = MorePuzzles.RedStringAnswer;
            if (answer == null) return;
            for (int i = 0; i < answer.Length && i < __instance.pinCushions.Count; i++)
                __instance.pinCushions[i].SetPinAmount(answer[i]);
        }
    }
}
