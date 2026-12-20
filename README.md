# Left 4 Dead Eight

**Private campaign co-op for up to eight players in Left 4 Dead 2.** Bill, Zoey, Francis and Louis join Nick, Rochelle, Coach and Ellis on one team. Bots fill open seats. Eight survivors share the campaign’s usual healing supplies.

The host runs a separate dedicated server on Windows and can adjust infected spawns during play. Guests can join through the game console without installing a mod or subscribing to Workshop items.

## Get version 1.2.0

Choose a download below or see [all releases](https://github.com/VeevSlop/Left4DeadEight/releases).

| Role | Download | What to do |
| --- | --- | --- |
| Host | [Download for Windows](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Left4DeadEight-Host.zip) | Extract the ZIP and run `Install Left 4 Dead Eight.exe`. |
| Guest who wants a menu shortcut | [8 player Coop on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3860048709) | Subscribe, choose **Play Campaign → Join Eight**, then paste the host’s invite and press **Enter**. |
| Guest using the game console | None required | Paste the host’s invitation into the game console. |
| Guest who wants a Windows helper | [Download for Windows](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Left4DeadEight-Guest.zip) | Extract the ZIP and run `Join Eight.exe` with the game closed. |

Each player needs a current Steam copy of Left 4 Dead 2. Both casts are included in that game. For group play, use a trusted LAN or a shared virtual LAN.

The host needs **64-bit Windows, .NET Framework 4.7.2 or newer, an internet connection and 12 GB free on a local NTFS drive**. Setup uses SteamCMD anonymously to download Valve’s dedicated server, fetches Metamod:Source, SourceMod and L4DToolZ, and builds the plugins locally. It keeps the server separate from your Steam game.

The Windows apps are unsigned. Keep your security protections on. You can compare your download with [SHA256SUMS.txt](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/SHA256SUMS.txt) or [review and build the source](docs/BUILD.md). Setup checks each dependency archive before extracting it and supports server patch **2.2.4.3**. A Steam or dependency update can require a new installer.

## First match

Open Steam and the installed host. Choose **This PC only** for a solo trial or select your shared network address to play with friends. Pick a campaign and difficulty, then choose **Host and play**. When ready, use **Copy invite** and share the complete line privately.

See the [play guide](docs/PLAYING.md) for joining, live difficulty controls and connection help.

## Playtest status

One Steam player and seven bots formed an eight-character team on Dead Center and No Mercy. Separate bot tests covered boss pairs and difficulty changes after casualties. Eight simultaneous humans, remote play and full campaign runs still need testing. The stock HUD can omit teammates or show mismatched portraits on original campaigns.
