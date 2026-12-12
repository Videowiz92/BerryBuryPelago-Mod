using System.Collections.Generic;
using BerryAP.Ap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BerryAP.Patches
{
    /// <summary>
    /// Randomize Puzzles: Picture Memory (FlipperPuzzleManager) is a pure pairs-memory game with no clue elsewhere in
    /// the world. The 8 tiles stay where they are; their hidden values and their berry pictures
    /// ("Bottom Image" and "Bottom Image_Localized" on each tile's canvas) are shuffled together (with
    /// which half each picture shows: a pair is a left and a right half of one sprite) using
    /// slot_data picture_memory_seed. (Moving the tiles instead broke the fail animation, which snaps tiles back to
    /// where they started.) Same seed = same layout every day, like vanilla.
    /// </summary>
    [HarmonyPatch(typeof(FlipperPuzzleManager), nameof(FlipperPuzzleManager.Start))]
    public static class PictureMemoryShufflePatch
    {
        private static readonly string[] PictureNames = { "Bottom Image", "Bottom Image_Localized" };

        private struct Face
        {
            public int Value;
            public Sprite[] Sprites;
            public Color[] Colors;
            public bool[] Active;
            public int[] FillOrigins;  // which half of the picture is drawn: 0 = left, 1 = right
        }

        public static void Postfix(FlipperPuzzleManager __instance)
        {
            if (!ApSaves.InMultiworld || ApClient.SlotInt("randomize_puzzles", 1) == 0) return;
            long seed = ApClient.SlotInt("picture_memory_seed");
            if (seed == 0) return;
            var tiles = Traverse.Create(__instance).Field("flipperTiles").GetValue<List<FlipperPuzzle_Tile>>();
            if (tiles == null || tiles.Count < 2) return;

            var pictures = new List<Image[]>();
            var faces = new List<Face>();
            foreach (var tile in tiles)
            {
                var images = new Image[PictureNames.Length];
                var face = new Face
                {
                    Value = tile.tileValue,
                    Sprites = new Sprite[PictureNames.Length],
                    Colors = new Color[PictureNames.Length],
                    Active = new bool[PictureNames.Length],
                    FillOrigins = new int[PictureNames.Length],
                };
                for (int i = 0; i < PictureNames.Length; i++)
                {
                    var t = FindDeep(tile.transform, PictureNames[i]);
                    images[i] = t != null ? t.GetComponent<Image>() : null;
                    if (images[i] == null) continue;
                    face.Sprites[i] = images[i].sprite;
                    face.Colors[i] = images[i].color;
                    face.Active[i] = images[i].gameObject.activeSelf;
                    face.FillOrigins[i] = images[i].fillOrigin;
                }
                if (images[0] == null)
                {
                    Plugin.Logger.LogWarning("[AP] Picture Memory: a tile has no 'Bottom Image'; left vanilla");
                    return;
                }
                pictures.Add(images);
                faces.Add(face);
            }

            var rng = new System.Random((int)(seed & int.MaxValue));
            for (int i = faces.Count - 1; i > 0; i--)  // Fisher-Yates
            {
                int j = rng.Next(i + 1);
                (faces[i], faces[j]) = (faces[j], faces[i]);
            }
            for (int t = 0; t < tiles.Count; t++)
            {
                tiles[t].tileValue = faces[t].Value;
                for (int i = 0; i < PictureNames.Length; i++)
                {
                    var image = pictures[t][i];
                    if (image == null) continue;
                    image.sprite = faces[t].Sprites[i];
                    image.color = faces[t].Colors[i];
                    image.gameObject.SetActive(faces[t].Active[i]);
                    image.fillOrigin = faces[t].FillOrigins[i];
                }
            }
            Plugin.Log($"[AP] Picture Memory pairs shuffled (seed {seed})");
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
