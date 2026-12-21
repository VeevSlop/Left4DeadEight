# Left 4 Dead Eight

**Private campaign co-op for up to eight players in Left 4 Dead 2.** Bill, Zoey, Francis and Louis join Nick, Rochelle, Coach and Ellis on one team. Bots fill open seats. Eight survivors share the campaign’s usual healing supplies.

The host runs a separate dedicated server on Windows and can adjust infected spawns during play. Guests can join through the game console without installing a mod or subscribing to Workshop items.

## Get version 1.3.0

Start Steam and close Left 4 Dead 2 before opening the launcher. Each person needs their own copy of Left 4 Dead 2.

| What do you want to do? | Windows download | Next step |
| --- | --- | --- |
| Join a friend | [Join Eight](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Join-Eight.exe) | Open the app, choose the game and click **Join**. |
| Update an existing host | [Host update](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Update-Left-4-Dead-Eight.exe) | Stop the server, close both launchers and click **Update**. |
| Host for the first time | [Host setup ZIP](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Left4DeadEight-Host.zip) | Extract the ZIP and run `Install Left 4 Dead Eight.exe`. |

**Playing in the same home?** The host turns on **Show on home network**, then clicks **Host and play**. If prompted, choose your home Wi-Fi or Ethernet address. Anyone on that local network can join, so enable this only on a trusted network. The guest app automatically selects a single game. Click **Join** and leave it open until the map loads.

**Playing privately or from different homes?** Select a shared network address, leave discovery off and use **Copy invite**. Send the whole line privately. Guests use **Paste invite → Join**. Friends in different homes need an existing shared virtual LAN. This app does not create a VPN or an internet relay.

The [optional Steam Workshop shortcut](https://steamcommunity.com/sharedfiles/filedetails/?id=3860048709) still opens the game console for manual invites. The Windows helper handles automatic discovery. [Setup and troubleshooting](docs/PLAYING.md) · [Guest ZIP](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Left4DeadEight-Guest.zip)

The host needs **64-bit Windows, .NET Framework 4.7.2 or newer, an internet connection and 12 GB free on a local NTFS drive**. Setup uses SteamCMD anonymously to download Valve’s dedicated server, fetches Metamod:Source, SourceMod and L4DToolZ, and builds the plugins locally. It keeps the server separate from your Steam game.

The Windows apps are unsigned. Keep your security protections on. You can compare your download with [SHA256SUMS.txt](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/SHA256SUMS.txt) or [review and build the source](docs/BUILD.md). Setup checks each dependency archive before extracting it and supports server patch **2.2.4.3**. A Steam or dependency update can require a new installer.

## Playtest status

Version 1.3 passed a local network discovery and invitation test on a single PC with the dedicated server running. Connecting two different PCs with the new discovery feature remains unverified. The server returned an error during shutdown and exited.

One Steam player and seven bots formed an eight-character team on Dead Center and No Mercy. Separate bot tests covered boss pairs and difficulty changes after casualties. Eight simultaneous humans, remote play and full campaign runs still need testing. The stock HUD can omit teammates or show mismatched portraits on original campaigns.
