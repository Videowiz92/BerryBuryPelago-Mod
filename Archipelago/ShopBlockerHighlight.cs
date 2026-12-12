using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BerryAP.Ap
{
    /// <summary>
    /// Hovering over a slot that can't be bought yet puts a yellow circle behind the slot that has to come first
    /// (e.g. the locked Chainsaw highlights Sledgehammer 1). The circle is a recoloured copy of the game's own
    /// hover circle (`UpgradeTreeManager.currHighlighted_Indicator`), which the game moves to the hovered slot every frame.
    /// Star Locked: a slot whose previous slot still needs its Star Orbs highlights that previous slot.
    /// </summary>
    [HarmonyPatch(typeof(UpgradeTreeManager), nameof(UpgradeTreeManager.HandleCurrentlySelectedIndicator))]
    public static class ShopBlockerHighlight
    {
        // The shop background's inverse (blue #0000FD -> yellow), mostly opaque so it stands out on the blue.
        private static readonly Color Highlight = new Color(1f, 1f, 0.01f, 0.85f);
        private static GameObject _circle;

        public static void Postfix(UpgradeTreeManager __instance)
        {
            var indicator = Traverse.Create(__instance).Field("currHighlighted_Indicator").GetValue<GameObject>();
            if (indicator == null) return;
            var blocker = ApSaves.InMultiworld ? Blocker(__instance.currentlyHighlightedUpgradeTreeTile) : null;
            if (blocker == null || !blocker.gameObject.activeInHierarchy)
            {
                if (_circle != null) _circle.SetActive(false);
                return;
            }
            if (_circle == null) _circle = MakeCircle(indicator);
            _circle.SetActive(true);
            _circle.transform.position = blocker.transform.position;
        }

        /// <summary>The slot to buy (or orb-unlock) before `hovered`, or null.</summary>
        private static UpgradeTreeButton Blocker(UpgradeTreeButton hovered)
        {
            if (hovered == null || hovered.isUnlocked) return null;
            if (ShopOrbs.IsLocked(hovered) && !ShopOrbs.ChainReady(hovered))
                foreach (var need in hovered.preReqUpgrades)
                    if (need != null && !need.isUnlocked && (!ShopLines.IsCheck(need, out _) || ShopOrbs.IsLocked(need)))
                        return need;
            return ShopPages.ChainBlocker(hovered);
        }

        /// <summary>A copy of the hover circle next to it (so it draws behind the slots the same way), in the highlight
        /// colour.</summary>
        private static GameObject MakeCircle(GameObject indicator)
        {
            var circle = Object.Instantiate(indicator, indicator.transform.parent);
            circle.name = "AP Blocker Highlight";
            circle.transform.SetSiblingIndex(indicator.transform.GetSiblingIndex());
            foreach (var graphic in circle.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
                graphic.color = Highlight;
            }
            return circle;
        }
    }
}
