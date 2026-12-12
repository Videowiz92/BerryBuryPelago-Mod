using BepInEx.Configuration;
using UnityEngine.InputSystem;

namespace BerryAP.Ap
{
    public enum PopupPosition { TopLeft, BottomLeft, TopRight, BottomRight, Off }

    /// <summary>
    /// The mod's display settings: per player, for every seed, in BepInEx/config (and editable in game
    /// with BepInEx.ConfigurationManager, F1). Things that change the game itself stay YAML options.
    /// </summary>
    public static class ModConfig
    {
        public static ConfigEntry<PopupPosition> ItemPopups { get; private set; }
        public static ConfigEntry<PopupPosition> ChatPopups { get; private set; }
        public static ConfigEntry<bool> HoverCheckText { get; private set; }
        public static ConfigEntry<Key> ChatKey { get; private set; }
        public static ConfigEntry<bool> SkipEndingCutscenes { get; private set; }

        public static void Init(ConfigFile config)
        {
            ItemPopups = config.Bind("Messages", "ItemPopups", PopupPosition.TopLeft,
                "Where item messages pop up (found / sent / received, filler and traps). The same corner as ChatPopups " +
                "puts both in one stack. Off = no item popups.");
            ChatPopups = config.Bind("Messages", "ChatPopups", PopupPosition.BottomLeft,
                "Where chat, hints and other server messages pop up. Off = only in the chat box. Bottom left stays " +
                "above the Berry Blitz / Berry Fountain buttons.");
            HoverCheckText = config.Bind("Messages", "HoverCheckText", true,
                "Looking at a prop, cassette or black star that is still a check shows the item it holds under the cursor.");
            ChatKey = config.Bind("Chat", "OpenKey", Key.T,
                "Key that opens the Archipelago chat box in a game (Input System key name, e.g. T, Y, Slash).");
            SkipEndingCutscenes = config.Bind("Gameplay", "SkipEndingCutscenes", true,
                "The New Game+ Cutscene Skip modifier: skip the ending cutscenes (the ending still counts).");
            // Takes effect at once, also mid-game.
            SkipEndingCutscenes.SettingChanged += (sender, args) => NgPlus.ApplyCutsceneSkip();
        }
    }
}
