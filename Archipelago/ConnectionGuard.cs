using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BerryAP.Ap
{
    /// <summary>
    /// No playing without a connection. When the connection drops in a game, the day holds still
    /// (time scale 0) while the mod tries to reconnect for <see cref="RetryWindow"/> seconds. If that fails, or the
    /// player pressed Disconnect, the game goes back to the main menu. Nothing is lost: the save is from the last Wake Up
    /// (or the last shop purchase, see ShopSave), and every item newer than that save comes back from the server and
    /// is queued again. So filler and traps can't be skipped this way, and with no offline play they can't be put off
    /// either. An ending cutscene is left to finish first (it saves, then goes to the credits).
    /// </summary>
    public static class ConnectionGuard
    {
        private const float RetryWindow = 10f;
        private const float RetryEvery = 3f;

        private static bool _retrying, _kickPending;
        private static float _lostAt, _lastTry;
        private static GameObject _panel;
        private static TextMeshProUGUI _title, _line;

        public static void Tick()
        {
            var gm = GameManager.Singleton;
            if (gm == null || !ApSaves.InMultiworld)
            {
                Reset();
                return;
            }
            if (ApClient.Connected)
            {
                if (_retrying) OnReconnected(gm);
                _retrying = _kickPending = false;
                ShowPanel(false);
                return;
            }

            float now = Time.unscaledTime;
            if (ApClient.UserDisconnected)
            {
                _retrying = false;  // the Disconnect button: no retry
                _kickPending = true;
            }
            else if (!_retrying && !_kickPending)
            {
                _retrying = true;
                _lostAt = now;
                _lastTry = -RetryEvery;
                Plugin.Log("[AP] Connection lost in game: reconnecting");
            }

            if (_retrying)
            {
                // Don't wait for an attempt still running: logins time out on their own (ApClient), and a stuck
                // one must never keep the game held.
                if (now - _lostAt >= RetryWindow)
                {
                    _retrying = false;
                    _kickPending = true;
                    Plugin.Log("[AP] Could not reconnect: " + ApClient.Status);
                }
                else if (!ApClient.Connecting && now - _lastTry >= RetryEvery)
                {
                    _lastTry = now;
                    ApClient.Reconnect();
                }
            }

            bool cutscene = InCutscene(gm);
            if (_kickPending && !cutscene)
            {
                Kick();
                return;
            }
            if (_retrying && !cutscene) Time.timeScale = 0f;  // the day waits (the game's own pause does the same)

            // The pause menu stays usable (its Quit to Menu always works); otherwise clicks are caught.
            var hud = HudManager.Singleton;
            bool pauseMenu = hud != null && hud.activeUiGroup == HudManager.ActiveUiGroup.Paused;
            ShowPanel(true, blockClicks: !cutscene && !pauseMenu);
            if (_title == null) return;
            _title.text = ModText.ConnectionLost;
            _line.text = _retrying
                ? ModText.Reconnecting(Mathf.Max(1, Mathf.CeilToInt(RetryWindow - (now - _lostAt))))
                : ModText.BackToMenuAfterCutscene;
        }

        /// <summary>An ending or other cutscene: let it play out (endings save before they leave the scene).</summary>
        private static bool InCutscene(GameManager gm) =>
            gm.gameState == GameManager.GameState.Cutscene || gm.gameState == GameManager.GameState.Intro
            || gm.hatchDoorEnvironment_IsActive || gm.belladonnaBuddyEnding_IsActive;

        private static void OnReconnected(GameManager gm)
        {
            Plugin.Log("[AP] Reconnected");
            var hud = HudManager.Singleton;
            bool gamePaused = hud != null && (hud.activeUiGroup == HudManager.ActiveUiGroup.Paused
                                              || hud.activeUiGroup == HudManager.ActiveUiGroup.DemoEnding);
            if (!gamePaused) Time.timeScale = 1f;
            // Checks that may have been lost with the connection (the server ignores repeats).
            if (ItemApplier.SaveReady && ShopLines.EnsureBuilt())
            {
                ShopChecks.ResendBought();
                ShopChecks.Send(PropChecks.EatenThisRun());
            }
            Notifications.Show("Reconnected to Archipelago", Notifications.FillerColor);
        }

        private static void Kick()
        {
            Plugin.Log("[AP] Not connected: back to the main menu (the day restarts from the save)");
            _retrying = _kickPending = false;
            ShowPanel(false);
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // The settings screen and the audio outlive the scene (DontDestroyOnLoad): close the settings like the
            // game's own Quit to Main Menu button does, and stop the shop music.
            if (AudioManager.Singleton != null) AudioManager.Singleton.StopShopMusic();
            if (OptionsManager.Singleton != null) OptionsManager.Singleton.ButtonClick_QuitToMainMenu();
            else SceneManager.LoadScene("MainMenu");
        }

        private static void Reset()
        {
            _retrying = _kickPending = false;
            ShowPanel(false);
        }

        private static void ShowPanel(bool show, bool blockClicks = false)
        {
            if (!show)
            {
                if (_panel != null && _panel.activeSelf) _panel.SetActive(false);
                return;
            }
            if (_panel == null && !Build()) return;
            _panel.SetActive(true);
            _panel.transform.SetAsLastSibling();
            _blocker.raycastTarget = blockClicks;
            _blocker.color = new Color(0f, 0f, 0f, blockClicks ? 0.35f : 0f);  // don't darken a cutscene
        }

        private static UnityEngine.UI.Image _blocker;

        private static bool Build()
        {
            if (UiKit.Font(UiKit.VcrFont) == null) return false;
            var root = UiKit.Overlay();
            var full = UiKit.Rect("AP Reconnect", root, Vector2.zero, Vector2.zero);
            full.anchorMin = Vector2.zero;
            full.anchorMax = Vector2.one;
            _panel = full.gameObject;
            // Full-screen dimmer: catches clicks (shop buttons) while the day is held.
            _blocker = _panel.AddComponent<UnityEngine.UI.Image>();

            var box = UiKit.Panel(full, new Vector2(0, 0), new Vector2(900, 170));
            _title = UiKit.Text(box.transform, new Vector2(0, 30), new Vector2(860, 60), UiKit.VcrFont, 48, Color.white,
                                TextAlignmentOptions.Center);
            _line = UiKit.Text(box.transform, new Vector2(0, -35), new Vector2(860, 40), UiKit.VcrFont, 28,
                               UiKit.StarYellow, TextAlignmentOptions.Center);
            _panel.SetActive(false);
            return true;
        }
    }
}
