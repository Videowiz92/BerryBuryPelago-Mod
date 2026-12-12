using System.Collections.Generic;

namespace BerryAP.Ap
{
    /// <summary>
    /// The 28 shop lines, in the apworld's order (data.SHOP_UPGRADES). Each line is one item name and one or more
    /// button identities. Location IDs 1..87 are handed out line by line, button by button, in the order the buttons
    /// appear in UpgradeTreeManager.allUpgradeTreeButtons (cheapest first). The k-th copy of an item applies the effect
    /// of the k-th button of its line.
    /// </summary>
    public static class ShopLines
    {
        public class Line
        {
            public readonly string Item;
            public readonly UpgradeTreeIdentity[] Identities;
            public readonly int Expected;  // buttons the apworld expects (vanilla tiers)
            public readonly List<UpgradeTreeButton> Buttons = new List<UpgradeTreeButton>();

            public Line(string item, int expected, params UpgradeTreeIdentity[] identities)
            {
                Item = item;
                Expected = expected;
                Identities = identities;
            }
        }

        public static readonly Line[] Lines =
        {
            // The shop's 7 Buddy buttons are Cultist_AddNewBlueBerry (AdditionalCultist buttons are disabled cut content).
            new Line("Progressive Berry Buddy", 7, UpgradeTreeIdentity.Cultist_AddNewBlueBerry),
            new Line("Movable Hole", 1, UpgradeTreeIdentity.HoleMove_Unlock),
            new Line("Progressive Hole Movement Range", 8, UpgradeTreeIdentity.HoleMoveJuiceCapacity),
            new Line("Progressive Hole Movement Speed", 3, UpgradeTreeIdentity.HoleMoveSpeed),
            new Line("Auto Pickup Coins", 1, UpgradeTreeIdentity.AutoCoinPickUp_Unlock),
            new Line("Progressive Auto Pickup Range", 4, UpgradeTreeIdentity.AutoCoinPickUp_Size),
            new Line("Vacuum", 1, UpgradeTreeIdentity.Vacuum_Unlock),
            new Line("Progressive Vacuum Capacity", 10, UpgradeTreeIdentity.Vacuum_Capacity),
            new Line("Progressive Day Length", 8, UpgradeTreeIdentity.RoundTimerIncrease),
            new Line("Chainsaw", 1, UpgradeTreeIdentity.BlenderBot_Unlock),
            new Line("Progressive JUICED Multiplier", 4, UpgradeTreeIdentity.Juiced_Multiplier),
            new Line("Progressive Sledgehammer", 4,
                     UpgradeTreeIdentity.SledgeHammer_Unlock, UpgradeTreeIdentity.SledgeHammer_TierUp),
            new Line("Progressive Golden Berry Chance", 4, UpgradeTreeIdentity.GoldenBerry_SpawnChance),
            new Line("Progressive Golden Berry Multiplier", 5, UpgradeTreeIdentity.GoldenBerry_Multiplier),
            new Line("Berry Fountain", 1, UpgradeTreeIdentity.BigHole_Unlock),
            new Line("Progressive Berry Fountain Cooldown", 5, UpgradeTreeIdentity.BigHole_Cooldown),
            new Line("Berry Blitz", 1, UpgradeTreeIdentity.GoldRush_Unlock),
            new Line("Progressive Berry Blitz Duration", 5, UpgradeTreeIdentity.GoldRush_Duration),
            new Line("Progressive Berry Blitz Bonus Growth", 4, UpgradeTreeIdentity.GoldRush_BonusGrowthRate),
            new Line("Progressive Plant Upgrade", 2, UpgradeTreeIdentity.Bush_Upgrade, UpgradeTreeIdentity.Tree_Upgrade),
            new Line("Bibble", 1, UpgradeTreeIdentity.BubbleJetpack),
            new Line("Auto Star Orb Popper", 1, UpgradeTreeIdentity.AutoPopStarOrbs_Unlock),
            new Line("Star Orb Generator", 1, UpgradeTreeIdentity.StarOrbGen_Unlock),
            new Line("Trampoline", 1, UpgradeTreeIdentity.Trampoline_Unlock),
            new Line("Berry Chooser", 1, UpgradeTreeIdentity.BerryPicker_Unlock),
            new Line("PopGun", 1, UpgradeTreeIdentity.PopGun_Unlock),
            new Line("Star Wand", 1, UpgradeTreeIdentity.StarWand_Unlock),
            new Line("Star Key", 1, UpgradeTreeIdentity.StarKey_Unlock),
        };

        private static readonly Dictionary<string, Line> ByItem = new Dictionary<string, Line>();
        private static readonly Dictionary<UpgradeTreeButton, long> LocationOf = new Dictionary<UpgradeTreeButton, long>();
        private static UpgradeTreeManager _builtFor;

        static ShopLines()
        {
            foreach (var line in Lines) ByItem[line.Item] = line;
        }

        /// <summary>Match the current scene's buttons to lines and location IDs (once per scene).</summary>
        public static bool EnsureBuilt()
        {
            var utm = UpgradeTreeManager.Singleton;
            if (utm == null) return false;
            if (_builtFor == utm) return true;
            _builtFor = utm;
            LocationOf.Clear();
            long id = 1;
            foreach (var line in Lines)
            {
                line.Buttons.Clear();
                foreach (var identity in line.Identities)
                    foreach (var button in utm.allUpgradeTreeButtons)
                        if (button != null && !button.DISABLED_DO_NOT_INCLUDE_IN_TREE && button.upgradeIdentity == identity)
                            line.Buttons.Add(button);
                if (line.Buttons.Count != line.Expected)
                    Plugin.Logger.LogError($"[AP] Shop line {line.Item}: found {line.Buttons.Count} buttons, " +
                                           $"expected {line.Expected}. Location IDs will be wrong (game update?).");
                foreach (var button in line.Buttons)
                {
                    LocationOf[button] = id++;
                    // Shop checks stay bought through a Rewind.
                    button.DO_NOT_RESET_WITH_REWIND = true;
                }
            }
            return true;
        }

        public static Line ForItem(string item) => ByItem.TryGetValue(item, out var line) ? line : null;

        public static bool IsCheck(UpgradeTreeButton button, out long locationId)
        {
            EnsureBuilt();
            return LocationOf.TryGetValue(button, out locationId);
        }

        public static IEnumerable<KeyValuePair<UpgradeTreeButton, long>> All
        {
            get
            {
                EnsureBuilt();
                return LocationOf;
            }
        }
    }
}
