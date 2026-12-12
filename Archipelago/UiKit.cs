using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BerryAP.Ap
{
    /// <summary>
    /// Builds the mod's UI out of the game's own parts, so it looks made by the game:
    /// its fonts (VCR_OSD_MONO for menus, LoveYaLikeASister for the shop/HUD), its sprites, black panels, and the
    /// game's UI button sounds.
    /// </summary>
    public static class UiKit
    {
        public const string VcrFont = "VCR_OSD_MONO_1.001 SDF";
        public const string HandFont = "LoveYaLikeASister-Regular SDF";
        public const string HandFontOutlined = "LoveYaLikeASister_Outlined";
        public static readonly Color OffWhite = new Color32(0xF3, 0xF3, 0xF3, 0xFF);
        public static readonly Color StarYellow = new Color32(0xFF, 0xC6, 0x55, 0xFF);

        private static readonly Dictionary<string, TMP_FontAsset> Fonts = new Dictionary<string, TMP_FontAsset>();
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        public static TMP_FontAsset Font(string name)
        {
            if (Fonts.TryGetValue(name, out var f) && f != null) return f;
            f = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().FirstOrDefault(x => x.name == name);
            if (f != null) Fonts[name] = f;
            return f;
        }

        public static Sprite Sprite(string name)
        {
            if (Sprites.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(x => x.name == name);
            if (s != null) Sprites[name] = s;
            return s;
        }

        private static Transform _overlay;

        /// <summary>The mod's own screen overlay (scaled like the game's menus, 1920x1080), kept across scenes.</summary>
        public static Transform Overlay()
        {
            if (_overlay != null) return _overlay;
            var go = new GameObject("BerryAP Canvas", typeof(RectTransform));
            Object.DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            _overlay = go.transform;
            return _overlay;
        }

        /// <summary>The shop description bar's look: a rounded black panel.</summary>
        public static Image Panel(Transform parent, Vector2 pos, Vector2 size, float alpha = 0.94f)
        {
            var sprite = Sprite("NVRoundedCorners");
            var img = Image(parent, pos, size, sprite, new Color(0f, 0f, 0f, alpha));
            img.preserveAspect = false;
            if (sprite != null) img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;  // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static TextMeshProUGUI Text(Transform parent, Vector2 pos, Vector2 size, string font, float fontSize,
                                           Color color, TextAlignmentOptions align, FontStyles style = FontStyles.Bold)
        {
            var t = Rect("AP Text", parent, pos, size).gameObject.AddComponent<TextMeshProUGUI>();
            var f = Font(font);
            if (f != null) t.font = f;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.richText = true;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        public static Image Image(Transform parent, Vector2 pos, Vector2 size, Sprite sprite, Color color)
        {
            var img = Rect("AP Image", parent, pos, size).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = sprite != null;
            return img;
        }

        /// <summary>A button with the game's hover/click sounds; tinted white, Star Orb yellow on hover.</summary>
        public static Button Button(Image graphic, UnityEngine.Events.UnityAction onClick)
        {
            var b = graphic.gameObject.AddComponent<Button>();
            b.targetGraphic = graphic;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = StarYellow;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.25f);
            colors.fadeDuration = 0.05f;
            b.colors = colors;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(onClick);
            graphic.gameObject.AddComponent<UIButtonAudio>();
            return b;
        }
    }
}
