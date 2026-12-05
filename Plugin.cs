using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace lcshmod
{
    [BepInPlugin("com.max.lcshmod", "Lethal Company Speedrun Helper Mod", "1.0.0")]
    [BepInDependency("com.rune580.LethalCompanyInputUtils", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource? Log { get; private set; }
        internal static LcshInputActions InputActions { get; private set; } = null!;
        internal static GameTelemetryTracker? Telemetry { get; private set; }

        private ConfigManager? _config;
        private RoomLinkClient? _client;
        private RoomLinkMenu? _menu;

        private void Awake()
        {
            Log = Logger;

            InputActions = new LcshInputActions();
            _config = new ConfigManager(Config);
            _client = new RoomLinkClient();
            Telemetry = new GameTelemetryTracker(_client);

            var menuObject = new GameObject("LcshRoomLinkMenu");
            menuObject.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(menuObject);

            _menu = menuObject.AddComponent<RoomLinkMenu>();
            _menu.Init(_config, _client);

            Log.LogInfo("[Plugin] Initialized InputUtils, ConfigManager, RoomLinkClient, GameTelemetryTracker, and RoomLinkMenu.");
        }

        private void OnDestroy()
        {
            Telemetry?.Dispose();
            Telemetry = null;
        }
    }
}