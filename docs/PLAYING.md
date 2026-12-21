# Hosting and joining a campaign

## Set up the host

1. Extract `Left4DeadEight-Host.zip` and run `Install Left 4 Dead Eight.exe`.
2. Keep the suggested per-user folder or choose a **new folder** outside the extracted ZIP on a local NTFS drive. Allow 12 GB free.
3. Choose **Install host**. Keep the internet connection active while setup downloads the dedicated server and builds the plugins. SteamCMD signs in anonymously. Setup never needs your Steam password.
4. Sign in to Steam and choose **Open host**. For later matches, use the desktop shortcut or `Left 4 Dead Eight.exe` beside the installed `server` folder.

## Update a version 1.2 host

Stop the server and close both launchers. Open [Update Left 4 Dead Eight](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Update-Left-4-Dead-Eight.exe). If needed, select the installed folder containing `Left 4 Dead Eight.exe` and the `server` folder. Click **Update**. The updater keeps backups of changed launchers. It leaves the existing server and settings in place. Give every guest the new Join Eight app.

## Start a match

Start Steam with the game closed. For solo play leave **This PC only** selected. For friends at home, check **Show on home network**. If the app finds a single home adapter it selects it for you. Otherwise choose your Wi-Fi or Ethernet address first and check the box again. Click **Host and play**. Wait until the game loads. Keep the host window open.

Sharing starts off. When enabled, it allows anyone on the same trusted local network to join. Discovery starts only once the game reports ready and its UDP port is bound. The discovery reply lists the campaign, address and number of human players. A guest receives the encrypted session invite after clicking Join. This does not authenticate the identity of a host or secure game traffic. Only join games you recognize. Stop the server to end sharing and invalidate the current invite.

## Join without the console

1. Open Steam. Close Left 4 Dead 2. Open [Join Eight](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Join-Eight.exe).
2. Select your friend’s campaign under **Home games**. A single game is selected automatically.
3. Click **Join**. Keep the helper open while Steam starts your game. If you are watching instead of playing, type `!join` in chat.

If you don’t see a game, check that both PCs are on the same home network and subnet. Guest Wi-Fi can isolate players. **Ready to start** means the server is off. Check that the host selected the right address, turned on sharing and started a game. If there are still no games, choose **Refresh** or use a private invite.

The game uses UDP 27185. Home discovery uses UDP 27186. The apps do not change any firewall or router settings. Keep protections enabled. A visible game confirms launcher communication. The game port can still be blocked between PCs.

## Private invites and friends in other homes

For a private game, select the shared network address and leave **Show on home network** off. For different homes, use an existing shared virtual LAN and choose its address. The launcher does not set up a VPN or public hosting. Click **Host and play**, wait for the server to start and click **Copy invite**. Send the whole line privately. Guests open Join Eight with the game closed, click **Paste invite**, check the address and click **Join**. This also works with older 1.2 hosts.

The app creates a temporary `eightjoin_*.cfg` in the game’s config folder and removes it after startup or when the helper closes. A crash or edit can leave the file behind. Treat it like a private invitation.

## Join through Steam Workshop

1. [Subscribe to 8 player Coop](https://steamcommunity.com/sharedfiles/filedetails/?id=3860048709) and let the add-on load. Restart Left 4 Dead 2 if the menu hasn’t updated.
2. Copy the full invite from a trusted host. Choose **Play Campaign → Join Eight**.
3. Press **Ctrl+V** in the console. Check that the line contains only the host’s `setinfo eightkey` and `connect` commands, then press **Enter**. If you arrive as a spectator, type `!join` in game chat.

The Workshop add-on gives guests a menu shortcut. Only the host needs the [Windows server installer](https://github.com/VeevSlop/Left4DeadEight/releases/latest/download/Left4DeadEight-Host.zip). If the button is missing, check for other add-ons that change the Campaign submenu or use the regular console below.

## Join with the game console

1. Open Left 4 Dead 2. Under **Options → Keyboard/Mouse**, enable the developer console.
2. At the main menu, press the console key, usually the key below **Esc** on a US keyboard.
3. Paste the complete invitation from a trusted host and press **Enter**. If you arrive as a spectator, type `!join` in game chat.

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

- **Invite fails** — Check that everyone can reach the selected host address. Each server start creates a fresh code. Use the latest invitation with Paste invite in Join Eight.
- **Missing portraits** — Check the host’s **Characters** count. The game HUD has limited space for teammates.
- **End the match** — Choose **Stop server** and wait for the host to report closure. Some systems report an error during shutdown. Quit the game before joining unrelated servers to clear the invite.
- **Uninstall** — Stop the server, close the launcher, then remove the dedicated installation folder and its shortcut. Keep the Steam game folder intact.
