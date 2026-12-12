using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// Shop buttons are checks: buying one pays the normal price, marks it bought (it stays bought,
    /// even through a Rewind) and sends its location; it does not give the vanilla upgrade. Hovering a button shows
    /// the scouted item in the game's own description box (ShopDescriptionPatch).
    /// </summary>
    public static class ShopChecks
    {
        /// <summary>True while the game replays bought buttons after loading a save (they must not give upgrades).</summary>
        public static bool Loading;

        public static void Buy(UpgradeTreeButton button, long locationId)
        {
            if (GameManager.Singleton.gameState == GameManager.GameState.RoundOverShop)
            {
                if (button.upgradeCostType == UpgradeTreeCostType.Money)
                    PlayerStats.Singleton.SpendMoney(button.calculatedPrice);
                else if (button.upgradeCostType == UpgradeTreeCostType.StarOrb)
                    PlayerStats.Singleton.starOrbs -= button.calculatedPrice;
            }
            button.OnSuccessfulUnlock();
            Send(locationId);
            Plugin.Log($"[AP] Bought shop check {locationId}: {Describe(locationId)}");
        }

        /// <summary>Show a shop check as bought (state + the colors OnSuccessfulUnlock would set), without effects.</summary>
        public static void MarkBought(UpgradeTreeButton button)
        {
            button.isUnlocked = true;
            var color = UpgradeTreeManager.Singleton.upgradeTileColor_Unlocked;
            var image = button.GetComponent<UnityEngine.UI.Image>();
            if (image != null) image.color = color;
            var backer = HarmonyLib.Traverse.Create(button).Field("backerImage").GetValue<UnityEngine.UI.Image>();
            if (backer != null) backer.color = color;
        }

        /// <summary>
        /// Shop slots the server already has as checked (e.g. after a new save, or a !collect) show as bought.
        /// </summary>
        public static void SyncFromServer()
        {
            if (ShopPages.Current != 1) return;
            int marked = 0;
            foreach (var kv in ShopLines.All)
                if (!kv.Key.isUnlocked && PropChecks.IsChecked(kv.Value))
                {
                    MarkBought(kv.Key);
                    marked++;
                }
            if (marked > 0)
            {
                UpgradeTreeManager.Singleton.UpdateAllUpgradeTreeTiles();
                Plugin.Log($"[AP] {marked} shop slots were already checked on the server: shown as bought");
            }
        }

        public static void Send(params long[] locationIds)
        {
            if (!ApClient.Connected || locationIds.Length == 0) return;  // re-sent from the save on the next load
            try { ApClient.Session.Locations.CompleteLocationChecks(locationIds); }
            catch (Exception e) { Plugin.Logger.LogWarning("[AP] Sending checks failed: " + e.Message); }
        }

        /// <summary>Send every bought shop check again (cheap; the server ignores repeats). Covers offline purchases.</summary>
        public static void ResendBought()
        {
            Send(ShopLines.All.Where(kv => ShopPages.Shop1Bought(kv.Key)).Select(kv => kv.Value)
                     .Concat(ShopPages.BoughtOnOtherPages).ToArray());
        }

        public static string Describe(long locationId) => Scouting.Plain(locationId);
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    /// <summary>
    /// The shop's description box (title / detail / price) for the highlighted button: a check slot shows the item it
    /// holds (colored, with the receiving player); the Rewind button gets AP-correct wording (upgrades are kept), the
    /// shop page it unlocks, and the item it holds in the title while it is still a check.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(HudManager), nameof(HudManager.UpgradeTree_UpdateDescriptionPanel))]
    public static class ShopDescriptionPatch
    {
        private const long RewindBase = 200;

        public static void Prefix(ref string _descriptionText, ref string _detailText, ref string _priceText)
        {
            if (!ApSaves.InMultiworld) return;
            var button = UpgradeTreeManager.Singleton?.currentlyHighlightedUpgradeTreeTile;
            if (button == null) return;

            if (ShopLines.IsCheck(button, out var id))
            {
                id = ShopPages.LocationFor(id);
                if (!Scouting.Has(id)) return;
                // Star Locked: a slot that still needs its Star Orbs (the Money price line stays: it is paid after).
                if (ShopOrbs.Describe(button, id, ref _descriptionText, ref _detailText)) return;
                _descriptionText = Scouting.ItemText(id);
                // Replaces the vanilla detail ("1 -> 2"), which describes an upgrade this slot doesn't give.
                _detailText = Scouting.ReceiverText(id);
                // Your own Coin Bundle: a loss is a red line under the name and keeps the normal price;
                // a gain replaces the price line. Display only: the full price is still needed to buy it.
                if (!button.isUnlocked && button.upgradeCostType == UpgradeTreeCostType.Money
                    && Scouting.IsOwn(id, Filler.CoinBundle))
                {
                    long net = (long)Filler.CoinBundleAmount() - button.calculatedPrice;
                    var amount = "$" + System.Math.Abs(net).ToString("N0");
                    if (net < 0) _detailText = $"<color={Scouting.Trap}>{ModText.Net("-" + amount)}</color>";
                    else _priceText = $"<color=#FFFFFF>{ModText.Gain("+" + amount)}</color>";
                }
                // Your own Hole Tax Trap: the price plus what the trap will take, in the same red line.
                // It is taken after the price is paid, so it can't be more than the Money left over.
                if (!button.isUnlocked && button.upgradeCostType == UpgradeTreeCostType.Money
                    && Scouting.IsOwn(id, Filler.HoleTaxTrap))
                {
                    int money = PlayerStats.Singleton.money;
                    int left = money >= button.calculatedPrice ? money - button.calculatedPrice : int.MaxValue;
                    long loss = (long)button.calculatedPrice + Filler.HoleTaxAmount(left);
                    _detailText = $"<color={Scouting.Trap}>{ModText.Net("-$" + loss.ToString("N0"))}</color>";
                }
                var blocker = button.isUnlocked ? null : ShopPages.ChainBlocker(button);
                if (blocker != null && ShopLines.IsCheck(blocker, out var blockerId))
                {
                    var first = ModText.MustPurchaseFirst(Scouting.ItemText(ShopPages.LocationFor(blockerId)));
                    _detailText = "<size=60%>" + (_detailText == "" ? first : _detailText + "\n" + first);
                }
                return;
            }

            if (button.upgradeIdentity != UpgradeTreeIdentity.Rewind || PlayerStats.Singleton == null) return;
            int next = PlayerStats.Singleton.rewind_TimesUsed + 1;
            // Title "Rewind 2 - item" while this Rewind is still a check; "to Alice" below it for another player's item.
            string receiver = "";
            long loc = RewindBase + next;
            if (Scouting.Has(loc) && !PropChecks.IsChecked(loc))
            {
                _descriptionText += " - " + Scouting.ItemText(loc);
                receiver = Scouting.ReceiverText(loc);
            }
            var detail = "<size=60%>" + (receiver == "" ? "" : receiver + "\n")
                + ModText.RewindDetail(ApClient.SlotInt("rewind_growth_bonus") != 0, ApClient.SlotInt("prop_star_orbs") == 0);
            if (next + 1 <= ShopPages.Count)  // progression purple: the next page holds checks
                detail += $"\n<color={Scouting.Progression}>{ModText.UnlocksShop(next + 1)}</color>";
            _detailText = detail;
        }
    }
}
