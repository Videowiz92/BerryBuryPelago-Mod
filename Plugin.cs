using BepInEx;
using BepInEx.Logging;
using BerryAP.Ap;
using HarmonyLib;

namespace BerryAP;

// Berry Bury Berry Archipelago client. Continues Caigan's MIT-licensed BerryAP mod.
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInProcess("BerryBerryBerryBerryBerryBerryBerryBerryBerry.exe")]
public class Plugin : BaseUnityPlugin
{
    private const string HarmonyId = "BerryBuryBerryAP.Caigan.Tokucade";
    private readonly Harmony _harmony = new Harmony(HarmonyId);
    internal static new ManualLogSource Logger;
    private ConnectionUI _ui;

    private void Awake()
    {
        Logger = base.Logger;
        _ui = new ConnectionUI(Config);
        ModConfig.Init(Config);
        _harmony.PatchAll();
        Logger.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} {MyPluginInfo.PLUGIN_VERSION} is loaded!");
    }

    private void Update()
    {
        _ui.Tick();
        ConnectionGuard.Tick();
        ChatClient.Tick();
        Notifications.Tick();
        ItemListScreen.Tick();
        ItemApplier.Tick();
        Progression.TickCooldowns();
        Checks.Tick();
        if (ApSaves.InMultiworld)
        {
            Filler.Tick();
            MorePuzzles.Tick();
            DeathLinkHandler.Tick();
            ShopPages.Tick();
            BuddyTiers.Tick();
        }
    }

    private void OnGUI()
    {
        ShopPages.OnGUI();
    }

    private void OnDestroy()
    {
        ApClient.Disconnect();
    }

    public static void Log(string s)
    {
        Logger.LogInfo(s);
    }
}
