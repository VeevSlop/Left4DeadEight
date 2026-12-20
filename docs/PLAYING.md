# Hosting and joining a campaign

## Set up the host

1. Extract `Left4DeadEight-Host.zip` and run `Install Left 4 Dead Eight.exe`.
2. Keep the suggested per-user folder or choose a **new folder** outside the extracted ZIP on a local NTFS drive. Allow 12 GB free.
3. Choose **Install host**. Keep the internet connection active while setup downloads the dedicated server and builds the plugins. SteamCMD signs in anonymously. Setup never needs your Steam password.
4. Sign in to Steam and choose **Open host**. For later matches, use the desktop shortcut or `Left 4 Dead Eight.exe` beside the installed `server` folder.

## Start a match

For a solo trial, select **This PC only**. This mode uses a private network adapter and accepts players only from the host PC. Seven bots join you.

For friends, select **Host address** and choose the address everyone can reach. Use a shared virtual LAN if the group is split across homes. The launcher uses UDP port 27185. It does not set up a VPN or public hosting.

Choose a campaign and difficulty. With the game closed, select **Host and play**. If you are already at the game menu and hosting a group, use **Server only** and join through the console like a guest.

When the server is ready, select **Copy invite**. Share the line privately with your group. The roster fills a few seconds after the first person joins. Keep the host window open.

## Join through Steam Workshop

1. [Subscribe to 8 player Coop](https://steamcommunity.com/sharedfiles/filedetails/?id=3860048709) and let the add-on load. Restart Left 4 Dead 2 if the menu hasn’t updated.
2. Copy the full invite from a trusted host. Choose **Play Campaign → Join Eight**.
3. Press **Ctrl+V** in the console. Check that the line contains only the host’s `setinfo eightkey` and `connect` commands, then press **Enter**. If you arrive as a spectator, type `!join` in game chat.

The Workshop add-on gives guests a menu shortcut. Only the host needs the [Windows server installer](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Left4DeadEight-Host.zip). If the button is missing, check for other add-ons that change the Campaign submenu or use the regular console below.

## Join with the game console

1. Open Left 4 Dead 2. Under **Options → Keyboard/Mouse**, enable the developer console.
2. At the main menu, press the console key, usually the key below **Esc** on a US keyboard.
3. Paste the complete invitation from a trusted host and press **Enter**. If you arrive as a spectator, type `!join` in game chat.

### Optional Windows helper

With Steam running and the game closed, open `Join Eight.exe`, choose **Paste invite**, check the host address and choose **Join**. Keep the helper open until the map loads. If you stay at the menu, use **Copy console line** and follow the steps above.

The helper writes a temporary `eightjoin_*.cfg` containing the invite in the game’s `left4dead2/cfg` folder. It removes the unchanged file automatically. A crash or a manual edit can leave it behind. Keep that file private.

## Adjust difficulty during play

Both switches start on. Use **Alt+Tab** to change the host controls. Existing enemies remain in play.

- **Extra commons** adds 20% per standing human above four by default. Choose 0–30%. Every missing, dead, incapacitated or hanging teammate, including a bot, reduces the target by five percentage points. With six humans and two bots standing, the default target is +40%. If one bot goes down, it drops to +35%.
- **Double ordinary specials** raises spawn limits. The Director still chooses when to spawn enemies and can impose lower limits.
- **Double Tanks and Witches** allows one companion attempt per boss type per round. The server needs a clear location and four or more standing survivors. Five losses stop new pairs until the team recovers. Finales and selected scripted chapters are excluded.

| Survivors standing | Usual special infected cap | Boss companion eligible |
| --- | --- | --- |
| 8 | 6 | Yes |
| 7 | 5 | Yes |
| 5–6 | 4 | Yes |
| 4 | 3 | Yes |
| 1–3 | 3 | No |

These controls add no medkits, pills, adrenaline or defibrillators.

## Finish or troubleshoot

- **Invite fails** — Check that everyone can reach the selected host address. Each server start creates a fresh code. Use the latest invitation in the game console.
- **Missing portraits** — Check the host’s **Characters** count. The game HUD has limited space for teammates.
- **End the match** — Choose **Stop server** and wait for the host to report closure. Some systems report an error during shutdown. Quit the game before joining unrelated servers to clear the invite.
- **Uninstall** — Stop the server, close the launcher, then remove the dedicated installation folder and its shortcut. Keep the Steam game folder intact.
