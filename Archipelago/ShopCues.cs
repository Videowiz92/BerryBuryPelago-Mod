using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BerryAP.Ap
{
    /// <summary>
    /// A border around each unbought shop slot's star in its item's type color (progression purple,
    /// useful blue, filler cyan, trap red; the same colors as the item text), so the type shows without hovering.
    /// The Rewind button gets one too while its next Rewind is still a check. The game's own fill (can't afford /
    /// can afford / almost / bought) and the $ stay as they are.
    /// </summary>
    public static class ShopCues
    {
        private const float Width = 2f;  // canvas pixels
        private const long RewindBase = 200;

        private static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>();
        private static UpgradeTreeButton _rewind;

        /// <summary>Called after every shop refresh (ShowAllSlotsPatch): page changes, purchases, money changes.</summary>
        public static void Refresh()
        {
            foreach (var kv in ShopLines.All)
            {
                var button = kv.Key;
                if (button == null) continue;
                Show(button, button.isUnlocked ? null : Scouting.ColorFor(ShopPages.LocationFor(kv.Value)));
            }

            ShopOrbs.RefreshIcons();  // Star Locked: padlocks

            var rewind = RewindButton();
            if (rewind != null && PlayerStats.Singleton != null)
            {
                long loc = RewindBase + PlayerStats.Singleton.rewind_TimesUsed + 1;
                Show(rewind, PropChecks.IsChecked(loc) ? null : Scouting.ColorFor(loc));
            }
        }

        private static void Show(UpgradeTreeButton button, string hex)
        {
            var image = button.GetComponent<Image>();
            if (image == null) return;
            var border = image.GetComponent<SmoothBorder>();
            if (hex == null)
            {
                if (border != null) border.enabled = false;
                return;
            }
            if (border == null) border = image.gameObject.AddComponent<SmoothBorder>();
            border.Set(ColorOf(hex), Width);
            border.enabled = true;
        }

        private static UpgradeTreeButton RewindButton()
        {
            if (_rewind != null) return _rewind;
            var manager = UpgradeTreeManager.Singleton;
            IEnumerable<UpgradeTreeButton> buttons = manager != null && manager.allUpgradeTreeButtons != null
                ? manager.allUpgradeTreeButtons
                : (IEnumerable<UpgradeTreeButton>)Object.FindObjectsByType<UpgradeTreeButton>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var button in buttons)
            {
                if (button != null && button.upgradeIdentity == UpgradeTreeIdentity.Rewind)
                    return _rewind = button;
            }
            if (manager == null) return null;
            // Not in the manager's list: search the scene once.
            foreach (var button in Object.FindObjectsByType<UpgradeTreeButton>(FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (button.upgradeIdentity == UpgradeTreeIdentity.Rewind) return _rewind = button;
            }
            return null;
        }

        private static Color ColorOf(string hex)
        {
            if (!Colors.TryGetValue(hex, out var c))
            {
                ColorUtility.TryParseHtmlString(hex, out c);
                Colors[hex] = c;
            }
            return c;
        }
    }

    /// <summary>
    /// An even border that keeps the graphic's shape: copies of the graphic in the border color, pushed out in
    /// 16 directions around a circle and drawn under it. (uGUI's Outline uses only 4 diagonal copies, which leaves
    /// jagged star points.) The copies fade with the graphic, like the game's faint "almost affordable" stars.
    /// </summary>
    public class SmoothBorder : BaseMeshEffect
    {
        private const int Directions = 16;

        private Color _color = Color.white;
        private float _width = 2f;
        private readonly List<UIVertex> _verts = new List<UIVertex>();
        private readonly List<UIVertex> _out = new List<UIVertex>();

        public void Set(Color color, float width)
        {
            if (_color == color && Mathf.Approximately(_width, width)) return;
            _color = color;
            _width = width;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            _verts.Clear();
            vh.GetUIVertexStream(_verts);
            _out.Clear();
            for (int d = 0; d < Directions; d++)
            {
                float angle = d * Mathf.PI * 2f / Directions;
                var offset = new Vector3(Mathf.Cos(angle) * _width, Mathf.Sin(angle) * _width, 0f);
                foreach (var source in _verts)
                {
                    var v = source;
                    v.position += offset;
                    Color32 c = _color;
                    c.a = (byte)(c.a * source.color.a / 255);
                    v.color = c;
                    _out.Add(v);
                }
            }
            _out.AddRange(_verts);  // the graphic itself, on top
            vh.Clear();
            vh.AddUIVertexTriangleStream(_out);
        }
    }
}
