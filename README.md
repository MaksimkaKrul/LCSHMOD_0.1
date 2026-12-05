# Lethal Company Speedrun Helper Mod (`LCSH Mod`)

A client-side BepInEx + Harmony mod for **Lethal Company** that tracks run telemetry in real time and syncs it with the **Lethal Company Speedrun Helper** web companion platform.

* **Live Web Companion:** https://gorgeous-cupcake-65d049.netlify.app
* **Web Companion Repository:** `[Link to your website GitHub repo]`
* **Backend API:** `https://lethal-company-helper-beta-1.onrender.com`

---

## Features

* **Automatic Quota & Day Sync:** Automatically captures moon name, weather condition, scrap collected, quota targets, scrap sold, and run resets (`ShipHasLeft`, `SetNewProfitQuota`, `StartGame`, `SellItemsClientRpc`, `ResetShip`).
* **Host-Authoritative Telemetry:** Uses Unity Netcode (`IsHost`) so only the lobby host sends telemetry, preventing duplicate updates in multiplayer lobbies.
* **Token-Based Room Linking:** Connects securely to any web room using a signed **Mod Token** (no website password required in-game).
* **In-Game Terminal UI (`F9`) & Compact HUD (`F10`):**
  * Styled *Lethal Company* CRT terminal window for linking and shipboard testing.
  * Non-obstructive top-right HUD displaying connection status, quota progress, live `Ship Loot`, deficit/surplus, and Next Roll (`MIN / AVG / MAX`) estimates.
* **Network Resilience:** Automatic `PING/PONG` heartbeat, exponential backoff auto-reconnect, and an offline event queue.
* **Built-in Ship Test Tools:** Send randomized test days, test sales, or reset the web table directly from the ship for quick verification.

---

## Dependencies

Before installing `LCSH Mod`, make sure you have:
1. **Lethal Company** (Steam PC, tested on v81; supports v40–v81).
2. **BepInExPack** (`BepInEx 5.x` for Lethal Company).
3. **LethalCompanyInputUtils** (`com.rune580.LethalCompanyInputUtils`) — required for rebindable `F9`/`F10` keybinds.

---

## Installation

### Option 1: Using Thunderstore Mod Manager / r2modman (Recommended)
1. Open **Thunderstore Mod Manager** (or **r2modman**) and select/create a **Lethal Company** profile.
2. Search and install **`BepInExPack`** and **`LethalCompanyInputUtils`**.
3. Download **`lcshmod.dll`** (from the Releases page, or build it from source).
4. In the mod manager, go to **Settings → Browse profile folder**, then open `BepInEx/plugins/`.
5. Copy `lcshmod.dll` into `BepInEx/plugins/`.
6. Click **Start modded** to launch the game.

### Option 2: Manual Installation
1. Install **BepInEx 5** into your `Lethal Company` installation folder.
2. Install **LethalCompanyInputUtils** inside `Lethal Company/BepInEx/plugins/`.
3. Place `lcshmod.dll` inside `Lethal Company/BepInEx/plugins/`.
4. Launch the game normally through Steam.

---

## How to Use

1. Open the web companion at **https://gorgeous-cupcake-65d049.netlify.app**, log in, and **Initialize Room** (or join an existing room).
2. In the room top bar, click **`MOD TOKEN`** to copy your signed room token.
3. Launch **Lethal Company** (as the lobby host) and press **`F9`** to open the **LCH Terminal** menu.
4. Confirm the **Server URL** (default: `https://lethal-company-helper-beta-1.onrender.com`), paste your token into **Room Mod Token**, and click **`LINK TO ROOM`**.
5. Once connected (`● LINKED`), your HUD in the top-right corner will show live telemetry and automatically update the web table after each day or sale.

### Keybinds
*(Both keys can be rebound inside the game's **Settings → Keybinds** menu.)*
* **`F9`** - Open / Close `LCH Terminal` connection & test menu.
* **`F10`** - Show / Hide the compact Telemetry HUD.

---

## Configuration

After the first launch, BepInEx generates `BepInEx/config/com.max.lcshmod.cfg`:

| Key | Section | Default | Description |
| :--- | :--- | :--- | :--- |
| `ServerUrl` | `Connection` | `https://lethal-company-helper-beta-1.onrender.com` | Backend HTTP URL (without trailing slash) |
| `LastRoomToken` | `Session` | `""` | Last used room mod token |
| `LastPlayerNick` | `Session` | `"Host"` | Optional host tag in logs |
| `ShowHud` | `UI` | `true` | Toggle compact in-game HUD |

---

## Building from Source (Developers)

1. Install **.NET SDK** (supporting `netstandard2.1`).
2. Because proprietary game/Unity binaries are excluded via `.gitignore`, create a `libs/` folder inside `lcshmod/` and copy the following DLLs from your local *Lethal Company* + *BepInEx* profile:
   * From `BepInEx/core/`: `BepInEx.dll`, `0Harmony.dll`
   * From `BepInEx/plugins/LethalCompanyInputUtils/`: `LethalCompanyInputUtils.dll`
   * From `Lethal Company_Data/Managed/`:
     * `Assembly-CSharp.dll`
     * `UnityEngine.dll`
     * `UnityEngine.CoreModule.dll`
     * `UnityEngine.InputLegacyModule.dll`
     * `UnityEngine.IMGUIModule.dll`
     * `Unity.InputSystem.dll`
     * `Unity.Netcode.Runtime.dll`
3. *(Optional)* Update or remove the `<CopyToBepInEx>` post-build path in `lcshmod.csproj` to match your local BepInEx profile folder.
4. Build the plugin:
   ```powershell
   dotnet build
