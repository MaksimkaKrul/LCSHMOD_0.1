using BepInEx.Configuration;

namespace lcshmod
{
    internal sealed class ConfigManager
    {
        public ConfigEntry<string> ServerUrl { get; }
        public ConfigEntry<string> LastRoomToken { get; }
        public ConfigEntry<string> LastPlayerNick { get; }
        public ConfigEntry<bool> ShowHud { get; }

        public ConfigManager(ConfigFile config)
        {
            ServerUrl = config.Bind(
                "Connection",
                "ServerUrl",
                "https://lethal-company-helper-beta-1.onrender.com",
                "Base HTTP URL of the Lethal Company Helper backend (without trailing slash)."
            );

            LastRoomToken = config.Bind(
                "Session",
                "LastRoomToken",
                "",
                "Room mod token copied from the website."
            );

            LastPlayerNick = config.Bind(
                "Session",
                "LastPlayerNick",
                "Host",
                "Optional player nickname/tag shown in logs."
            );

            ShowHud = config.Bind(
                "UI",
                "ShowHud",
                true,
                "Show compact telemetry HUD overlay in-game."
            );
        }
    }
}