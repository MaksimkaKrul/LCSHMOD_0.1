using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace lcshmod
{
    internal sealed class TelemetrySnapshot
    {
        public bool IsInGame;
        public int QuotaNumber = 1;
        public int QuotaTarget = 130;
        public int QuotaFulfilled;
        public int DayInQuota = 1;
        public int ShipLoot;
        public int NextRollMin = 50;
        public int NextRollAvg = 100;
        public int NextRollMax = 150;
        public string Moon = "Company";
        public string Weather = "Clear";
    }

    internal sealed class GameTelemetryTracker : IDisposable
    {
        private readonly RoomLinkClient _client;
        private readonly Harmony _harmony;

        private int _lastSentQuotaNumber = -1;
        private int _lastSentQuotaTarget = -1;
        private int _lastSentQuotaFulfilled = -1;

        private string _lastDayKey = "";
        private long _lastDayTickMs = -1;

        private long _lastSoldTickMs = -1;
        private int _lastSoldValue = -1;

        private bool _hasRunProgress;

        private GameObject? _cachedHangarShip;
        private long _lastSnapshotTickMs = -1;
        private TelemetrySnapshot _cachedSnapshot = new();

        public GameTelemetryTracker(RoomLinkClient client)
        {
            _client = client;
            _harmony = new Harmony("com.max.lcshmod.telemetry");
            _harmony.PatchAll(typeof(GameTelemetryTracker).Assembly);

            var resetShipMethod = AccessTools.Method(typeof(StartOfRound), "ResetShip");
            if (resetShipMethod != null)
            {
                var postfix = AccessTools.Method(typeof(GameTelemetryTracker), nameof(OnResetShipPostfix));
                _harmony.Patch(resetShipMethod, postfix: new HarmonyMethod(postfix));
            }

            Plugin.Log?.LogInfo("[Telemetry] Harmony patches installed.");
        }

        public void Dispose()
        {
            _harmony.UnpatchSelf();
        }

        internal void ResetSessionTracking()
        {
            _lastSentQuotaNumber = -1;
            _lastSentQuotaTarget = -1;
            _lastSentQuotaFulfilled = -1;
            _lastDayKey = "";
            _lastDayTickMs = -1;
            _lastSoldTickMs = -1;
            _lastSoldValue = -1;
            _hasRunProgress = false;
            _lastSnapshotTickMs = -1;
        }

        internal TelemetrySnapshot GetSnapshot()
        {
            long now = GetMonotonicMs();
            if (_lastSnapshotTickMs >= 0 && now - _lastSnapshotTickMs < 500)
            {
                return _cachedSnapshot;
            }

            _lastSnapshotTickMs = now;

            var round = StartOfRound.Instance;
            var timeOfDay = TimeOfDay.Instance;
            if (round == null || timeOfDay == null)
            {
                _cachedHangarShip = null;
                _cachedSnapshot = new TelemetrySnapshot { IsInGame = false };
                return _cachedSnapshot;
            }

            var quotaNumber = timeOfDay.timesFulfilledQuota + 1;
            var quotaTarget = timeOfDay.profitQuota;
            var quotaFulfilled = timeOfDay.quotaFulfilled;
            var daysUntilDeadline = timeOfDay.daysUntilDeadline;
            var dayInQuota = Math.Clamp(3 - daysUntilDeadline + 1, 1, 3);

            var timesFulfilled = Math.Max(0, timeOfDay.timesFulfilledQuota);
            var baseIncrease = 100.0 * (1.0 + (double)timesFulfilled * timesFulfilled / 16.0);

            var level = round.currentLevel;
            var moon = IsCompanyBuilding(level)
                ? "Company"
                : NormalizeMoonName(level?.PlanetName ?? level?.name);
            var weather = NormalizeWeatherName(level?.currentWeather.ToString());

            _cachedSnapshot = new TelemetrySnapshot
            {
                IsInGame = true,
                QuotaNumber = quotaNumber,
                QuotaTarget = quotaTarget,
                QuotaFulfilled = quotaFulfilled,
                DayInQuota = dayInQuota,
                ShipLoot = EstimateShipLootValue(),
                NextRollMin = (int)Math.Floor(baseIncrease * 0.5),
                NextRollAvg = (int)Math.Floor(baseIncrease * 1.0),
                NextRollMax = (int)Math.Floor(baseIncrease * 1.5),
                Moon = moon,
                Weather = weather
            };

            return _cachedSnapshot;
        }

        private static long GetMonotonicMs()
        {
            return (long)(Stopwatch.GetTimestamp() * (1000.0 / Stopwatch.Frequency));
        }

        private static bool IsHost()
        {
            if (StartOfRound.Instance != null)
                return StartOfRound.Instance.IsHost;

            return NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        }

        private static string NormalizeMoonName(string? rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return "Experimentation";

            var cleaned = Regex.Replace(rawName.Trim(), @"^\d+\s+", "").Trim();
            return string.IsNullOrEmpty(cleaned) ? "Experimentation" : cleaned;
        }

        private static string NormalizeWeatherName(string? rawWeather)
        {
            if (string.IsNullOrWhiteSpace(rawWeather))
                return "Clear";

            return rawWeather switch
            {
                "None" => "Clear",
                "DustClouds" => "Clear",
                _ => rawWeather
            };
        }

        private static bool IsCompanyBuilding(SelectableLevel? level)
        {
            if (level == null) return false;
            if (!level.spawnEnemiesAndScrap) return true;

            var name = level.PlanetName ?? level.name ?? "";
            return name.IndexOf("Gordion", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal void ReportDayCompleted(StartOfRound round)
        {
            if (round == null || !IsHost()) return;

            var level = round.currentLevel;
            if (IsCompanyBuilding(level))
            {
                Plugin.Log?.LogInfo("[Telemetry] Leaving Company Building (Gordion) - skipping day_completed.");
                return;
            }

            var timeOfDay = TimeOfDay.Instance;
            var roundManager = RoundManager.Instance;

            var moon = NormalizeMoonName(level?.PlanetName ?? level?.name);
            var condition = NormalizeWeatherName(level?.currentWeather.ToString());

            var allPlayersDead = round.allPlayersDead;
            var collectedValue = allPlayersDead
                ? 0
                : (roundManager != null ? Math.Max(0, roundManager.scrapCollectedInLevel) : 0);
            var totalLevelScrap = roundManager != null ? Math.Max(0, (int)roundManager.totalScrapValueInLevel) : 0;
            var shipLoot = allPlayersDead ? 0 : EstimateShipLootValue();

            var quotaNumber = timeOfDay != null ? timeOfDay.timesFulfilledQuota + 1 : 1;
            var quotaTarget = timeOfDay != null ? timeOfDay.profitQuota : 130;
            var quotaFulfilled = timeOfDay != null ? timeOfDay.quotaFulfilled : 0;
            var daysUntilDeadline = timeOfDay != null ? timeOfDay.daysUntilDeadline : 3;
            var dayInQuota = Math.Clamp(3 - daysUntilDeadline + 1, 1, 3);

            var dayKey = $"{quotaNumber}:{dayInQuota}:{moon}:{condition}:{collectedValue}";
            long now = GetMonotonicMs();
            if (_lastDayKey == dayKey && now - _lastDayTickMs < 4000)
                return;

            _lastDayKey = dayKey;
            _lastDayTickMs = now;
            _hasRunProgress = true;
            _lastSnapshotTickMs = -1;

            _client.SetLastSyncedSummary($"D{dayInQuota} {moon} (+${collectedValue})");

            _ = _client.SendEventAsync("day_completed", new
            {
                moon,
                condition,
                collectedValue,
                totalLevelScrap,
                shipLoot,
                allPlayersDead,
                quotaNumber,
                quotaTarget,
                quotaFulfilled,
                dayInQuota
            });
        }

        internal void ReportQuotaState(string reason)
        {
            if (!IsHost()) return;

            var timeOfDay = TimeOfDay.Instance;
            if (timeOfDay == null) return;

            var quotaNumber = timeOfDay.timesFulfilledQuota + 1;
            var quotaTarget = timeOfDay.profitQuota;
            var quotaFulfilled = timeOfDay.quotaFulfilled;
            var daysUntilDeadline = timeOfDay.daysUntilDeadline;

            if (reason == "StartGame" &&
                _hasRunProgress &&
                quotaNumber == 1 &&
                quotaTarget == 130 &&
                quotaFulfilled == 0 &&
                daysUntilDeadline == 3)
            {
                ResetSessionTracking();
                _client.SetLastSyncedSummary("Run Reset (Fresh Save)");
                _ = _client.SendEventAsync("run_reset", new
                {
                    reason = "FreshSaveStarted"
                });
            }

            if (quotaNumber > 1 || quotaFulfilled > 0 || daysUntilDeadline < 3)
            {
                _hasRunProgress = true;
            }

            if (reason != "RoomLinked" &&
                _lastSentQuotaNumber == quotaNumber &&
                _lastSentQuotaTarget == quotaTarget &&
                _lastSentQuotaFulfilled == quotaFulfilled)
            {
                return;
            }

            _lastSentQuotaNumber = quotaNumber;
            _lastSentQuotaTarget = quotaTarget;
            _lastSentQuotaFulfilled = quotaFulfilled;
            _lastSnapshotTickMs = -1;

            _client.SetLastSyncedSummary($"Quota #{quotaNumber}: ${quotaFulfilled}/${quotaTarget}");

            _ = _client.SendEventAsync("quota_updated", new
            {
                reason,
                quotaNumber,
                quotaTarget,
                quotaFulfilled,
                daysUntilDeadline
            });
        }

        internal void ReportLootSold(int soldValue, float buyingRate)
        {
            if (!IsHost() || soldValue <= 0) return;

            long now = GetMonotonicMs();
            if (_lastSoldValue == soldValue && now - _lastSoldTickMs < 500)
                return;

            _lastSoldValue = soldValue;
            _lastSoldTickMs = now;
            _hasRunProgress = true;
            _lastSnapshotTickMs = -1;

            var timeOfDay = TimeOfDay.Instance;
            var quotaNumber = timeOfDay != null ? timeOfDay.timesFulfilledQuota + 1 : 1;
            var quotaFulfilled = timeOfDay != null ? timeOfDay.quotaFulfilled : soldValue;

            _client.SetLastSyncedSummary($"Sold +${soldValue} (${quotaFulfilled})");

            _ = _client.SendEventAsync("loot_sold", new
            {
                soldValue,
                buyingRate,
                quotaNumber,
                quotaFulfilled
            });
        }

        internal void ReportRunReset(string reason)
        {
            if (!IsHost()) return;
            if (!_hasRunProgress) return;

            ResetSessionTracking();
            _client.SetLastSyncedSummary("Run Reset");
            _ = _client.SendEventAsync("run_reset", new
            {
                reason
            });
        }

        private int EstimateShipLootValue()
        {
            int total = 0;
            if (_cachedHangarShip == null)
            {
                _cachedHangarShip = GameObject.Find("/Environment/HangarShip");
            }

            if (_cachedHangarShip == null) return total;

            var items = _cachedHangarShip.GetComponentsInChildren<GrabbableObject>(includeInactive: false);
            var seen = new HashSet<int>();
            foreach (var item in items)
            {
                if (item == null || item.isHeld || item.isPocketed) continue;
                if (!item.itemProperties || !item.itemProperties.isScrap) continue;
                if (!seen.Add(item.GetInstanceID())) continue;
                total += Math.Max(0, item.scrapValue);
            }

            return total;
        }

        private static void OnResetShipPostfix()
        {
            try
            {
                Plugin.Telemetry?.ReportRunReset("ShipReset");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Telemetry] ResetShip error: {ex}");
            }
        }

        [HarmonyPatch(typeof(StartOfRound), "ShipHasLeft")]
        private static class PatchStartOfRoundShipHasLeft
        {
            private static void Prefix(StartOfRound __instance)
            {
                try
                {
                    Plugin.Telemetry?.ReportDayCompleted(__instance);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[Telemetry] ShipHasLeft error: {ex}");
                }
            }
        }

        [HarmonyPatch(typeof(TimeOfDay), nameof(TimeOfDay.SetNewProfitQuota))]
        private static class PatchTimeOfDaySetNewProfitQuota
        {
            private static void Postfix()
            {
                try
                {
                    Plugin.Telemetry?.ReportQuotaState("SetNewProfitQuota");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[Telemetry] SetNewProfitQuota error: {ex}");
                }
            }
        }

        [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.StartGame))]
        private static class PatchStartOfRoundStartGame
        {
            private static void Postfix()
            {
                try
                {
                    Plugin.Telemetry?.ReportQuotaState("StartGame");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[Telemetry] StartGame error: {ex}");
                }
            }
        }

        [HarmonyPatch(typeof(DepositItemsDesk), nameof(DepositItemsDesk.SellItemsClientRpc))]
        private static class PatchDepositItemsDeskSellItemsClientRpc
        {
            private static void Postfix(DepositItemsDesk __instance, int itemProfit, int newGroupCredits, int itemsSold, float buyingRate)
            {
                try
                {
                    Plugin.Telemetry?.ReportLootSold(itemProfit, buyingRate);
                    Plugin.Telemetry?.ReportQuotaState("SellItems");
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[Telemetry] SellItemsClientRpc error: {ex}");
                }
            }
        }
    }
}