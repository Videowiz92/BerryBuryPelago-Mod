using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Randomize Puzzles, radio. The clue "Radio Graffiti Code" is a 256x256 texture of 5 handwritten
    /// digits running diagonally down a wall behind the starting area; "Radio Graffiti Legend" shows Right = +2,
    /// Left = -1, red = reset. Puzzle_Radio checks the last presses against fixed strings: the
    /// vanilla code 42414 gives exactly "rrllrlllrrl" + 2 variants = from 0, the fewest presses to each digit in turn,
    /// in any order. For a random code the mod draws a new clue texture and swaps in the matching answers.
    /// </summary>
    public static class RadioCode
    {
        public const string Vanilla = "42414";

        public static string Code
        {
            get
            {
                if (ApClient.SlotInt("randomize_puzzles", 1) == 0) return Vanilla;
                var code = ApClient.SlotString("radio_code");
                return code != null && code.Length == 5 && code.All(char.IsDigit) ? code : Vanilla;
            }
        }

        /// <summary>Every press string that solves `code` (Right = +2, Left = -1, starting at 0).</summary>
        public static List<string> Solutions(string code)
        {
            var results = new List<string> { "" };
            int value = 0;
            foreach (char c in code)
            {
                int target = c - '0', delta = target - value;
                value = target;
                List<string> step;
                if (delta <= 0) step = new List<string> { new string('l', -delta) };
                else
                {
                    int rights = (delta + 1) / 2, lefts = 2 * rights - delta;  // lefts is 0 or 1
                    step = lefts == 0
                        ? new List<string> { new string('r', rights) }
                        : Enumerable.Range(0, rights + 1)
                            .Select(i => new string('r', i) + "l" + new string('r', rights - i)).ToList();
                }
                results = results.SelectMany(prefix => step.Select(s => prefix + s)).ToList();
            }
            return results;
        }

        /// <summary>Replace the wall clue with the code, drawn in the same style (dark ink on transparent).</summary>
        public static void RedrawClue(string code)
        {
            var go = GameObject.Find("Radio Graffiti Code");
            var renderer = go != null ? go.GetComponent<MeshRenderer>() : null;
            if (renderer == null)
            {
                Plugin.Logger.LogWarning("[AP] Radio clue 'Radio Graffiti Code' not found: the wall still shows 42414");
                return;
            }
            var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[256 * 256];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);
            for (int i = 0; i < code.Length; i++)
            {
                // Same diagonal as the original: each digit a step right and down (image y grows downwards).
                float left = 40 + i * 38, top = 22 + i * 40;
                DrawGlyph(pixels, code[i] - '0', left, top, 30f, 48f);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            var mat = renderer.material;  // instance, the shared asset stays untouched
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            Plugin.Log("[AP] Radio clue redrawn: " + code);
        }

        // Digits as polylines in a 0..1 box (x right, y down), loosely handwritten.
        private static readonly Vector2[][][] Glyphs =
        {
            new[] { Ellipse(0.5f, 0.5f, 0.42f, 0.5f) },                                                       // 0
            new[] { P(0.25f, 0.25f, 0.55f, 0.02f, 0.55f, 1f) },                                               // 1
            new[] { P(0.08f, 0.28f, 0.3f, 0.03f, 0.72f, 0.05f, 0.9f, 0.3f, 0.1f, 1f, 0.98f, 0.98f) },         // 2
            new[] { P(0.1f, 0.08f, 0.85f, 0.08f, 0.42f, 0.45f, 0.88f, 0.68f, 0.62f, 1f, 0.08f, 0.9f) },       // 3
            new[] { P(0.68f, 1f, 0.66f, 0f, 0.05f, 0.65f, 0.98f, 0.64f) },                                    // 4
            new[] { P(0.9f, 0.04f, 0.22f, 0.04f, 0.16f, 0.45f, 0.68f, 0.42f, 0.92f, 0.7f, 0.62f, 1f, 0.08f, 0.9f) }, // 5
            new[] { P(0.8f, 0.04f, 0.32f, 0.38f, 0.14f, 0.78f, 0.48f, 1f, 0.86f, 0.8f, 0.62f, 0.54f, 0.18f, 0.66f) }, // 6
            new[] { P(0.04f, 0.05f, 0.96f, 0.05f, 0.38f, 1f) },                                               // 7
            new[] { Ellipse(0.5f, 0.25f, 0.34f, 0.25f), Ellipse(0.5f, 0.74f, 0.42f, 0.26f) },                 // 8
            new[] { Ellipse(0.5f, 0.3f, 0.38f, 0.29f), P(0.88f, 0.3f, 0.8f, 1f) },                            // 9
        };

        private static Vector2[] P(params float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
            return points;
        }

        private static Vector2[] Ellipse(float cx, float cy, float rx, float ry)
        {
            var points = new Vector2[25];
            for (int i = 0; i < points.Length; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                points[i] = new Vector2(cx + Mathf.Sin(a) * rx, cy - Mathf.Cos(a) * ry);
            }
            return points;
        }

        private static void DrawGlyph(Color32[] pixels, int digit, float left, float top, float w, float h)
        {
            foreach (var line in Glyphs[digit])
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    var a = new Vector2(left + line[i].x * w, top + line[i].y * h);
                    var b = new Vector2(left + line[i + 1].x * w, top + line[i + 1].y * h);
                    int steps = Mathf.CeilToInt(Vector2.Distance(a, b)) + 1;
                    for (int s = 0; s <= steps; s++) Stamp(pixels, Vector2.Lerp(a, b, s / (float)steps), 2.6f);
                }
        }

        private static void Stamp(Color32[] pixels, Vector2 c, float radius)
        {
            int r = Mathf.CeilToInt(radius + 1);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = Mathf.RoundToInt(c.x) + dx, yImg = Mathf.RoundToInt(c.y) + dy;
                    if (x < 0 || x > 255 || yImg < 0 || yImg > 255) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte alpha = (byte)(255 * Mathf.Clamp01(radius + 0.5f - d));
                    int index = (255 - yImg) * 256 + x;  // Unity rows go bottom-up
                    if (alpha > pixels[index].a) pixels[index] = new Color32(16, 16, 16, alpha);
                }
        }
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    [HarmonyPatch(typeof(Puzzle_Radio), nameof(Puzzle_Radio.Start))]
    public static class RadioPuzzlePatch
    {
        public static void Postfix(Puzzle_Radio __instance)
        {
            if (!ApSaves.InMultiworld) return;
            var code = RadioCode.Code;
            if (code == RadioCode.Vanilla) return;
            var solutions = RadioCode.Solutions(code);
            var t = Traverse.Create(__instance);
            t.Field("solutionString").SetValue(solutions[0]);
            t.Field("altSolutions").SetValue(solutions.Skip(1).ToArray());
            RadioCode.RedrawClue(code);
            Plugin.Log($"[AP] Radio code {code}: {solutions.Count} accepted press sequences, e.g. {solutions[0]}");
        }
    }
}
