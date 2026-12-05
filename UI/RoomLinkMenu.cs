using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.InputSystem;

namespace lcshmod
{
    internal sealed class RoomLinkMenu : MonoBehaviour
    {
        private static readonly string[] TestMoons =
        {
            "Experimentation", "Assurance", "Vow", "Offense", "March",
            "Adamance", "Rend", "Dine", "Titan", "Artifice"
        };

        private static readonly string[] TestWeathers =
        {
            "Clear", "Rainy", "Stormy", "Foggy", "Flooded", "Eclipsed"
        };

        private readonly System.Random _rng = new();

        private ConfigManager _config = null!;
        private RoomLinkClient _client = null!;

        private bool _isOpen;
        private bool _showHud = true;
        private string _serverUrl = "";
        private string _roomToken = "";
        private string _playerNick = "";
        private volatile string _status = "Disconnected";
        private bool _isBusy;
        private Vector2 _scrollPos;
        private Rect _windowRect = new(24, 54, 370, 440);

        private int _testQuota = 1;
        private int _testDay = 1;
        private int _testQuotaTarget = 130;
        private int _testQuotaFulfilled;
        private int _testShipLoot;

        public void Init(ConfigManager config, RoomLinkClient client)
        {
            _config = config;
            _client = client;

            _serverUrl = _config.ServerUrl.Value;
            _roomToken = _config.LastRoomToken.Value;
            _playerNick = _config.LastPlayerNick.Value;
            _showHud = _config.ShowHud.Value;

            _client.OnStatusChanged += status => _status = status;
            _client.OnMessageReceived += msg =>
                Plugin.Log?.LogInfo($"[WS recv] {msg}");

            Plugin.Log?.LogInfo(
                $"[RoomLinkMenu] Init completed. go={gameObject.name}, activeSelf={gameObject.activeSelf}, activeInHierarchy={gameObject.activeInHierarchy}, enabled={enabled}");
        }

        private void Awake()
        {
            Plugin.Log?.LogInfo(
                $"[RoomLinkMenu] Awake called. go={gameObject.name}, activeSelf={gameObject.activeSelf}, enabled={enabled}");
        }

        private void OnEnable()
        {
            if (Plugin.InputActions?.ToggleMenuAction != null)
            {
                Plugin.InputActions.ToggleMenuAction.performed += OnToggleMenuPerformed;
            }
            if (Plugin.InputActions?.ToggleHudAction != null)
            {
                Plugin.InputActions.ToggleHudAction.performed += OnToggleHudPerformed;
            }
        }

        private void OnDisable()
        {
            if (Plugin.InputActions?.ToggleMenuAction != null)
            {
                Plugin.InputActions.ToggleMenuAction.performed -= OnToggleMenuPerformed;
            }
            if (Plugin.InputActions?.ToggleHudAction != null)
            {
                Plugin.InputActions.ToggleHudAction.performed -= OnToggleHudPerformed;
            }

            if (_isOpen)
            {
                SetMenuOpen(false);
            }
        }

        private void OnToggleMenuPerformed(InputAction.CallbackContext context)
        {
            if (!context.performed) return;
            SetMenuOpen(!_isOpen);
        }

        private void OnToggleHudPerformed(InputAction.CallbackContext context)
        {
            if (!context.performed) return;
            _showHud = !_showHud;
            if (_config != null)
            {
                _config.ShowHud.Value = _showHud;
            }
        }

        private void SetMenuOpen(bool open)
        {
            _isOpen = open;

            var localPlayer = GameNetworkManager.Instance?.localPlayerController;

            if (_isOpen)
            {
                if (localPlayer != null)
                {
                    localPlayer.disableLookInput = true;
                }

                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            else
            {
                if (localPlayer != null)
                {
                    localPlayer.disableLookInput = false;
                }

                var inTerminal = localPlayer != null && localPlayer.inTerminalMenu;
                var inPauseMenu = localPlayer != null && localPlayer.quickMenuManager != null && localPlayer.quickMenuManager.isMenuOpen;

                if (!inTerminal && !inPauseMenu)
                {
                    Cursor.visible = false;
                    Cursor.lockState = CursorLockMode.Locked;
                }
            }
        }

        private void Update()
        {
            if (_isOpen)
            {
                var localPlayer = GameNetworkManager.Instance?.localPlayerController;
                if (localPlayer != null && !localPlayer.disableLookInput)
                {
                    localPlayer.disableLookInput = true;
                }

                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        private void OnGUI()
        {
            TerminalTheme.EnsureInitialized();

            var menuKey = FormatBinding(Plugin.InputActions?.ToggleMenuAction, "F9");
            var hudKey = FormatBinding(Plugin.InputActions?.ToggleHudAction, "F10");

            DrawHudIndicator(menuKey, hudKey);

            if (!_isOpen) return;

            _windowRect.height = _client.IsConnected ? 470f : 335f;
            _windowRect.x = Mathf.Clamp(_windowRect.x, 8f, Mathf.Max(8f, Screen.width - _windowRect.width - 8f));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 8f, Mathf.Max(8f, Screen.height - _windowRect.height - 8f));

            _windowRect = GUI.Window(94812, _windowRect, DrawWindow, "LETHAL COMPANY // LCH TERMINAL", TerminalTheme.WindowStyle);
            TerminalTheme.DrawBorder(_windowRect, TerminalTheme.BorderOrange, 1.5f);
        }

        private static string FormatBinding(InputAction? action, string fallback)
        {
            try
            {
                var display = action?.GetBindingDisplayString();
                return string.IsNullOrWhiteSpace(display) ? fallback : display.ToUpperInvariant();
            }
            catch
            {
                return fallback;
            }
        }

        private void DrawHudIndicator(string menuKey, string hudKey)
        {
            var snapshot = Plugin.Telemetry?.GetSnapshot() ?? new TelemetrySnapshot();

            Color connColor;
            string connLabel;
            if (_client.IsConnected)
            {
                connColor = TerminalTheme.Green;
                connLabel = $"● LINKED [{_client.ActiveRoomCode ?? "OK"}]";
            }
            else if (_client.IsReconnecting)
            {
                connColor = TerminalTheme.Yellow;
                connLabel = "◐ RECONNECTING...";
            }
            else
            {
                connColor = TerminalTheme.Red;
                connLabel = "○ OFFLINE";
            }

            if (!_showHud)
            {
                var pillRect = new Rect(Screen.width - 210f, 12f, 196f, 26f);
                GUI.Box(pillRect, GUIContent.none, TerminalTheme.HudBoxStyle);
                TerminalTheme.DrawBorder(pillRect, connColor, 1f);

                GUILayout.BeginArea(new Rect(pillRect.x + 8f, pillRect.y + 4f, pillRect.width - 16f, pillRect.height - 8f));
                GUILayout.BeginHorizontal();
                var prevColor = GUI.color;
                GUI.color = connColor;
                GUILayout.Label(_client.IsConnected ? "●" : "○", TerminalTheme.HudTitleStyle, GUILayout.Width(14));
                GUI.color = prevColor;
                GUILayout.Label($"[{menuKey}] Menu  [{hudKey}] HUD", TerminalTheme.HudRowStyle);
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }

            float hudWidth = 264f;
            float hudHeight = snapshot.IsInGame ? 128f : 72f;
            var hudRect = new Rect(Screen.width - hudWidth - 14f, 12f, hudWidth, hudHeight);

            GUI.Box(hudRect, GUIContent.none, TerminalTheme.HudBoxStyle);
            TerminalTheme.DrawBorder(hudRect, TerminalTheme.BorderOrange, 1f);

            GUILayout.BeginArea(new Rect(hudRect.x + 9f, hudRect.y + 6f, hudRect.width - 18f, hudRect.height - 12f));

            // Header row: Connection + hotkeys
            GUILayout.BeginHorizontal();
            var prev = GUI.color;
            GUI.color = connColor;
            GUILayout.Label(connLabel, TerminalTheme.HudTitleStyle);
            GUI.color = prev;
            GUILayout.FlexibleSpace();
            GUILayout.Label($"[{menuKey}] [{hudKey}]", TerminalTheme.HudSmallStyle);
            GUILayout.EndHorizontal();

            if (snapshot.IsInGame)
            {
                // Quota row
                int remaining = Mathf.Max(0, snapshot.QuotaTarget - snapshot.QuotaFulfilled);
                GUILayout.Label(
                    $"QUOTA #{snapshot.QuotaNumber}: ${snapshot.QuotaFulfilled} / ${snapshot.QuotaTarget}   (D{snapshot.DayInQuota}/3)",
                    TerminalTheme.HudRowStyle
                );

                // Ship Loot vs Quota remaining
                GUILayout.BeginHorizontal();
                GUILayout.Label($"SHIP: ${snapshot.ShipLoot}", TerminalTheme.HudRowStyle, GUILayout.Width(100));

                Color diffColor;
                string diffText;
                if (remaining == 0)
                {
                    diffColor = TerminalTheme.Green;
                    diffText = "QUOTA MET";
                }
                else if (snapshot.ShipLoot >= remaining)
                {
                    diffColor = TerminalTheme.Green;
                    diffText = $"+${snapshot.ShipLoot - remaining} OVER";
                }
                else
                {
                    diffColor = TerminalTheme.Yellow;
                    diffText = $"NEED ${remaining - snapshot.ShipLoot}";
                }

                GUI.color = diffColor;
                GUILayout.Label(diffText, TerminalTheme.HudRowStyle);
                GUI.color = prev;
                GUILayout.EndHorizontal();

                // Moon + Weather
                GUILayout.Label(
                    $"MOON: {snapshot.Moon} ({snapshot.Weather})",
                    TerminalTheme.HudRowStyle
                );

                // Next Roll estimate
                GUILayout.Label(
                    $"NEXT ROLL: +{snapshot.NextRollMin} / +{snapshot.NextRollAvg} / +{snapshot.NextRollMax}",
                    TerminalTheme.HudSmallStyle
                );
            }
            else
            {
                GUILayout.Label("STANDBY: Waiting for lobby...", TerminalTheme.HudRowStyle);
            }

            GUILayout.Label($"SYNC: {_client.LastSyncedSummary}", TerminalTheme.HudSmallStyle);

            GUILayout.EndArea();
        }

        private static string FormatShortStatus(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "Disconnected";

            var trimmed = raw.Trim();
            if (trimmed.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0 ||
                trimmed.IndexOf("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var titleMatch = Regex.Match(trimmed, "<title>\\s*(.*?)\\s*</title>", RegexOptions.IgnoreCase);
                var title = titleMatch.Success ? titleMatch.Groups[1].Value.Trim() : "HTML error page";
                var prefixEnd = trimmed.IndexOf('<');
                var prefix = prefixEnd > 0 ? trimmed.Substring(0, prefixEnd).Trim() : "Error:";
                trimmed = $"{prefix} {title} (see BepInEx log)";
            }

            var singleLine = trimmed.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            return singleLine.Length > 140 ? singleLine.Substring(0, 137) + "..." : singleLine;
        }

        private void DrawWindow(int windowId)
        {
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, false, true);

            // Connection Status Box
            GUILayout.BeginVertical(TerminalTheme.SectionStyle);
            var prev = GUI.color;
            GUI.color = _client.IsConnected
                ? TerminalTheme.Green
                : (_client.IsReconnecting ? TerminalTheme.Yellow : TerminalTheme.Red);
            GUILayout.Label($"STATUS: {FormatShortStatus(_status)}", TerminalTheme.ValueStyle);
            GUI.color = prev;
            GUILayout.EndVertical();

            GUILayout.Space(6);

            // Connection Fields
            GUILayout.BeginVertical(TerminalTheme.SectionStyle);
            GUILayout.Label("SERVER URL:", TerminalTheme.LabelStyle);
            _serverUrl = GUILayout.TextField(_serverUrl ?? "", TerminalTheme.InputStyle);

            GUILayout.Space(3);
            GUILayout.Label("ROOM MOD TOKEN:", TerminalTheme.LabelStyle);
            _roomToken = GUILayout.TextField(_roomToken ?? "", TerminalTheme.InputStyle);

            GUILayout.Space(3);
            GUILayout.Label("HOST TAG (OPTIONAL):", TerminalTheme.LabelStyle);
            _playerNick = GUILayout.TextField(_playerNick ?? "", TerminalTheme.InputStyle);
            GUILayout.EndVertical();

            GUILayout.Space(6);

            GUI.enabled = !_isBusy;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_client.IsConnected ? "RE-LINK ROOM" : "LINK TO ROOM", TerminalTheme.PrimaryButtonStyle))
            {
                _ = LinkAsync();
            }

            if (_client.IsConnected && GUILayout.Button("DISCONNECT", TerminalTheme.DangerButtonStyle))
            {
                _ = DisconnectAsync();
            }
            GUILayout.EndHorizontal();

            if (_client.IsConnected)
            {
                GUILayout.Space(6);
                GUILayout.BeginVertical(TerminalTheme.SectionStyle);
                GUILayout.Label($"TEST TELEMETRY (NEXT: Q{_testQuota} D{_testDay})", TerminalTheme.TitleStyle);

                if (GUILayout.Button("SEND RANDOM DAY", TerminalTheme.SuccessButtonStyle))
                {
                    _ = SendRandomTestDayAsync();
                }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("SEND RANDOM SELL", TerminalTheme.SecondaryButtonStyle))
                {
                    _ = SendRandomTestSellAsync();
                }

                if (GUILayout.Button("RESET TABLE", TerminalTheme.DangerButtonStyle))
                {
                    _ = SendTestResetAsync();
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
            GUI.enabled = true;

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_showHud ? "HUD: ON" : "HUD: OFF", TerminalTheme.SecondaryButtonStyle))
            {
                _showHud = !_showHud;
                if (_config != null)
                {
                    _config.ShowHud.Value = _showHud;
                }
            }

            if (GUILayout.Button("CLOSE TERMINAL", TerminalTheme.SecondaryButtonStyle))
            {
                SetMenuOpen(false);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();

            GUI.DragWindow(new Rect(0, 0, 10000, 22));
        }

        private async Task SendRandomTestDayAsync()
        {
            var moon = TestMoons[_rng.Next(TestMoons.Length)];
            var weather = TestWeathers[_rng.Next(TestWeathers.Length)];
            var collected = _rng.Next(120, 950);
            var totalInLevel = collected + _rng.Next(100, 600);
            _testShipLoot += collected;

            var sentQuota = _testQuota;
            var sentDay = _testDay;
            var sentTarget = _testQuotaTarget;
            var sentFulfilled = _testQuotaFulfilled;

            _client.SetLastSyncedSummary($"Test D{sentDay} {moon} (+${collected})");

            await _client.SendEventAsync("day_completed", new
            {
                moon,
                condition = weather,
                collectedValue = collected,
                totalLevelScrap = totalInLevel,
                shipLoot = _testShipLoot,
                allPlayersDead = false,
                quotaNumber = sentQuota,
                quotaTarget = sentTarget,
                quotaFulfilled = sentFulfilled,
                dayInQuota = sentDay
            });

            _testDay++;
            if (_testDay > 3)
            {
                _testDay = 1;
                _testQuota++;
                var timesFulfilled = _testQuota - 1;
                var baseIncrease = 100.0 * (1.0 + (timesFulfilled - 1) * (timesFulfilled - 1) / 16.0);
                var rollMultiplier = 0.5 + _rng.NextDouble();
                _testQuotaTarget += Math.Max(50, (int)Math.Round(baseIncrease * rollMultiplier));
                _testQuotaFulfilled = 0;

                await _client.SendEventAsync("quota_updated", new
                {
                    reason = "TestNextQuota",
                    quotaNumber = _testQuota,
                    quotaTarget = _testQuotaTarget,
                    quotaFulfilled = _testQuotaFulfilled,
                    daysUntilDeadline = 3
                });
            }

            _status = $"Test sent: Q{sentQuota} D{sentDay} ({moon}, {collected})";
        }

        private async Task SendRandomTestSellAsync()
        {
            var soldAmount = _rng.Next(130, 550);
            _testQuotaFulfilled += soldAmount;
            _testShipLoot = Math.Max(0, _testShipLoot - soldAmount);

            _client.SetLastSyncedSummary($"Test Sold +${soldAmount}");

            await _client.SendEventAsync("loot_sold", new
            {
                soldValue = soldAmount,
                buyingRate = 1.0f,
                quotaNumber = _testQuota,
                quotaFulfilled = _testQuotaFulfilled
            });

            await _client.SendEventAsync("quota_updated", new
            {
                reason = "TestSellItems",
                quotaNumber = _testQuota,
                quotaTarget = _testQuotaTarget,
                quotaFulfilled = _testQuotaFulfilled,
                daysUntilDeadline = Math.Max(0, 3 - _testDay + 1)
            });

            _status = $"Test sell: +{soldAmount} (Total: {_testQuotaFulfilled})";
        }

        private async Task SendTestResetAsync()
        {
            _testQuota = 1;
            _testDay = 1;
            _testQuotaTarget = 130;
            _testQuotaFulfilled = 0;
            _testShipLoot = 0;

            Plugin.Telemetry?.ResetSessionTracking();
            _client.SetLastSyncedSummary("Test Reset");

            await _client.SendEventAsync("run_reset", new
            {
                reason = "ManualTestReset"
            });

            _status = "Test sent: run_reset";
        }

        private async Task LinkAsync()
        {
            _isBusy = true;
            try
            {
                _serverUrl = (_serverUrl ?? "").Trim();
                _roomToken = (_roomToken ?? "").Trim();
                _playerNick = (_playerNick ?? "").Trim();

                _config.ServerUrl.Value = _serverUrl;
                _config.LastRoomToken.Value = _roomToken;
                _config.LastPlayerNick.Value = _playerNick;

                await _client.LinkToRoomAsync(_serverUrl, _roomToken, _playerNick);
            }
            catch (Exception ex)
            {
                _status = $"Error: {ex.Message}";
                Plugin.Log?.LogError($"LinkAsync failed: {ex}");
            }
            finally
            {
                _isBusy = false;
            }
        }

        private async Task DisconnectAsync()
        {
            _isBusy = true;
            try
            {
                await _client.DisconnectAsync();
            }
            finally
            {
                _isBusy = false;
            }
        }

        private void OnDestroy()
        {
            if (_isOpen)
            {
                SetMenuOpen(false);
            }

            _client?.Dispose();
        }
    }
}