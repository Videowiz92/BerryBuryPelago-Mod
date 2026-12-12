using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using HarmonyLib;
using UnityEngine;

namespace BerryAP.Ap
{
    /// <summary>
    /// DeathLink (YAML death_link). Falling into the hole sends a death. A received death works like
    /// a vanilla fall: GameManager.ForceEndRound(false) ends the day and keeps only half of the carried money (banked
    /// money is safe). It also hits at night (the night's carried coins are halved and the shop opens).
    /// In the shop or a menu it waits until a few seconds into the next day. Several deaths waiting at once count as one.
    /// </summary>
    public static class DeathLinkHandler
    {
        private const float DelayIntoDay = 3f;

        private static DeathLinkService _service;
        private static readonly object Lock = new object();
        private static DeathLink _pending;
        private static float _dayStartedAt = -1f;

        public static bool Active => _service != null;

        /// <summary>Called on the connect thread after login.</summary>
        public static void OnConnected(ArchipelagoSession session)
        {
            _service = null;
            lock (Lock) _pending = null;
            if (ApClient.SlotInt("death_link") == 0) return;
            _service = session.CreateDeathLinkService();
            _service.OnDeathLinkReceived += death =>
            {
                lock (Lock) _pending = death;
                Plugin.Log($"[AP] DeathLink received from {death.Source}: {death.Cause}");
            };
            _service.EnableDeathLink();
            Plugin.Log("[AP] DeathLink on");
        }

        public static void OnDisconnected()
        {
            _service = null;
            lock (Lock) _pending = null;
        }

        public static void OnSceneStart() => _dayStartedAt = -1f;

        private static bool InEnding(GameManager gm) => gm.hatchDoorEnvironment_IsActive || gm.belladonnaBuddyEnding_IsActive;

        public static void Tick()
        {
            if (_service == null) return;
            var gm = GameManager.Singleton;
            if (gm == null || PlayerStats.Singleton == null) return;
            // Day or night outside: ForceEndRound works the same at night (it is what falling in at night does).
            bool outside = gm.gameState == GameManager.GameState.Playing && !InEnding(gm);
            if (!outside) { _dayStartedAt = -1f; return; }
            if (_dayStartedAt < 0f) _dayStartedAt = Time.time;
            if (Time.time - _dayStartedAt < DelayIntoDay) return;

            DeathLink death;
            lock (Lock) { death = _pending; _pending = null; }
            if (death == null) return;

            // The game shows its own "money dropped" message for the carried money, so only say who caused it.
            string who = string.IsNullOrEmpty(death.Cause) ? death.Source + " died" : death.Cause;
            Notifications.Show($"DeathLink! {who}", Notifications.TrapColor);
            Plugin.Log($"[AP] DeathLink applied ({who}); carried money {PlayerStats.Singleton.money_Held} halved by the game");
            gm.ForceEndRound(_fromBed: false);
        }

        /// <summary>The player fell into the hole (not during an ending): tell everyone linked.</summary>
        public static void OnPlayerFell()
        {
            var gm = GameManager.Singleton;
            if (_service == null || gm == null || InEnding(gm) || gm.gameState != GameManager.GameState.Playing) return;
            var slot = ApClient.SlotName;
            try
            {
                _service.SendDeathLink(new DeathLink(slot, slot + " fell into the hole"));
                Plugin.Log("[AP] DeathLink sent: fell into the hole");
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("[AP] Could not send DeathLink: " + e.Message); }
        }
    }
}

namespace BerryAP.Patches
{
    using BerryAP.Ap;

    [HarmonyPatch(typeof(Player), "FellIntoHole")]
    public static class PlayerFellPatch
    {
        // Prefix: the endings check (hatch / Belladonna) still reads the state before the fall changes anything.
        public static void Prefix() => DeathLinkHandler.OnPlayerFell();
    }
}
