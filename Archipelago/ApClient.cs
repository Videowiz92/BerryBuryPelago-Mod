using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Helpers;

namespace BerryAP.Ap
{
    /// <summary>
    /// The connection to the Archipelago server. Network events arrive on a background thread, so received items are
    /// only stored here; <see cref="ItemApplier"/> applies them on Unity's main thread.
    /// </summary>
    public static class ApClient
    {
        public const string GameName = "BerryBuryBerry";

        public static ArchipelagoSession Session { get; private set; }
        public static bool Connecting { get; private set; }
        public static bool Connected => Session != null && _loggedIn && Session.Socket.Connected;
        /// <summary>The player pressed Disconnect (no automatic reconnect). False after a dropped connection.</summary>
        public static bool UserDisconnected { get; private set; }
        public static string Status { get; private set; } = "Not connected";
        public static string SeedName { get; private set; } = "";
        public static string SlotName { get; private set; } = "";
        public static Dictionary<string, object> SlotData { get; private set; } = new Dictionary<string, object>();

        private static volatile bool _loggedIn;
        private static string _lastHost, _lastSlot, _lastPassword;
        // Each connect attempt's number. A login that answers after it was given up (or after Disconnect) is ignored.
        private static volatile int _attempt;
        /// <summary>A login that hasn't answered by then is given up: a server that is shutting down can accept the
        /// connection and never answer, and the library has no time limit of its own there.</summary>
        private const int LoginTimeoutSeconds = 5;
        private static readonly object ReceivedLock = new object();
        // Every item the server has sent, in the server's order (the server re-sends all of them on each connect).
        private static readonly List<string> Received = new List<string>();

        public static int ReceivedCount
        {
            get { lock (ReceivedLock) return Received.Count; }
        }

        public static string GetReceived(int index)
        {
            lock (ReceivedLock) return Received[index];
        }

        /// <param name="sameMultiworld">Only accept the multiworld and slot this game session already uses (set while a
        /// game is running: switching mid-game would move the save folder under the open save).</param>
        public static void Connect(string host, string slot, string password, bool sameMultiworld = false)
        {
            if (Connecting) return;
            Close();
            Connecting = true;
            _lastHost = host;
            _lastSlot = slot;
            _lastPassword = password;
            string mustSeed = sameMultiworld ? SeedName : null, mustSlot = sameMultiworld ? SlotName : null;
            Status = "Connecting to " + host + "...";
            int attempt = ++_attempt;

            Task.Run(() =>
            {
                try
                {
                    var session = ArchipelagoSessionFactory.CreateSession(host);
                    session.Items.ItemReceived += helper =>
                    {
                        if (attempt == _attempt) OnItemReceived(helper);
                    };
                    session.Socket.SocketClosed += reason =>
                    {
                        if (!ReferenceEquals(Session, session)) return;  // an old session closing after a reconnect
                        _loggedIn = false;
                        Status = "Disconnected: " + reason;
                        Plugin.Log("[AP] " + Status);
                    };

                    var login = Task.Run(() => session.TryConnectAndLogin(
                        GameName, slot, ItemsHandlingFlags.AllItems,
                        password: string.IsNullOrEmpty(password) ? null : password,
                        requestSlotData: true));
                    if (!login.Wait(TimeSpan.FromSeconds(LoginTimeoutSeconds)) || attempt != _attempt)
                    {
                        if (attempt == _attempt) _attempt++;  // give it up: a late answer is ignored
                        login.ContinueWith(_ =>
                        {
                            try { session.Socket.DisconnectAsync(); }
                            catch { /* already closed */ }
                        });
                        Status = "Connection failed: no answer from the server";
                        Plugin.Log("[AP] " + Status);
                        return;
                    }
                    LoginResult result = login.Result;

                    if (result is LoginSuccessful && !string.IsNullOrEmpty(mustSeed)
                        && (session.RoomState.Seed != mustSeed
                            || !string.Equals(slot, mustSlot, StringComparison.OrdinalIgnoreCase)))
                    {
                        try { session.Socket.DisconnectAsync(); }
                        catch (Exception e) { Plugin.Logger.LogWarning(e); }
                        Status = "That is a different multiworld or slot: return to the main menu first";
                        Plugin.Log("[AP] " + Status);
                    }
                    else if (result is LoginSuccessful success)
                    {
                        Session = session;
                        SlotData = success.SlotData ?? new Dictionary<string, object>();
                        SeedName = session.RoomState.Seed;
                        SlotName = slot;
                        ApSaves.SetMultiworld(SeedName, SlotName);
                        _loggedIn = true;
                        UserDisconnected = false;
                        Status = "Connected as " + slot;
                        Checks.OnConnected();
                        DeathLinkHandler.OnConnected(session);
                        session.MessageLog.OnMessageReceived += Notifications.OnServerMessage;
                        session.MessageLog.OnMessageReceived += ChatClient.OnServerMessage;
                        Scouting.ScoutAll();
                        Plugin.Log($"[AP] Connected to {host} as {slot} (seed {SeedName}, {SlotData.Count} slot_data keys)");
                    }
                    else
                    {
                        var failure = (LoginFailure)result;
                        Status = "Connection failed: " + string.Join(" ", failure.Errors);
                        Plugin.Log("[AP] " + Status);
                    }
                }
                catch (Exception e)
                {
                    Status = "Connection failed: " + e.Message;
                    Plugin.Logger.LogError(e);
                }
                finally
                {
                    Connecting = false;
                }
            });
        }

        /// <summary>An integer option from slot_data (the apworld's fill_slot_data), or `fallback` if missing.</summary>
        public static long SlotInt(string key, long fallback = 0)
        {
            if (SlotData == null || !SlotData.TryGetValue(key, out var value) || value == null) return fallback;
            try { return Convert.ToInt64(value is Newtonsoft.Json.Linq.JValue j ? j.Value : value); }
            catch { return fallback; }
        }

        /// <summary>A text value from slot_data, or null if missing.</summary>
        public static string SlotString(string key)
        {
            if (SlotData == null || !SlotData.TryGetValue(key, out var value) || value == null) return null;
            return value is Newtonsoft.Json.Linq.JValue j ? j.Value?.ToString() : value.ToString();
        }

        /// <summary>Connect again with the last address, slot and password, to the same multiworld only.</summary>
        public static void Reconnect()
        {
            if (_lastHost != null) Connect(_lastHost, _lastSlot, _lastPassword, sameMultiworld: true);
        }

        /// <summary>The player's Disconnect button (and quitting the game).</summary>
        public static void Disconnect()
        {
            UserDisconnected = true;
            Close();
        }

        private static void Close()
        {
            _attempt++;
            _loggedIn = false;
            if (Session != null)
            {
                try { Session.Socket.DisconnectAsync(); }
                catch (Exception e) { Plugin.Logger.LogWarning(e); }
                Session = null;
            }
            lock (ReceivedLock) Received.Clear();
            PropChecks.Clear();
            DeathLinkHandler.OnDisconnected();
            Status = "Not connected";
        }

        private static void OnItemReceived(ReceivedItemsHelper helper)
        {
            var item = helper.DequeueItem();
            var name = item.ItemName ?? ("Item " + item.ItemId);
            lock (ReceivedLock) Received.Add(name);
            Plugin.Log($"[AP] Item #{ReceivedCount}: {name} (from {item.Player.Name})");
        }
    }
}
