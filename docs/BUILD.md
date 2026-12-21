# Building Left 4 Dead Eight

## Build the Windows packages

Use a 64-bit Windows PC with the .NET Framework 4.7.2 or newer and Windows PowerShell 5.1 or PowerShell 7. Review the files, then run `./build-release.ps1` from a checkout. It uses the .NET Framework C# compiler, runs the guest, discovery and updater fixture tests and writes the two ZIPs, standalone Join and Update apps and SHA256SUMS.txt to `dist`. No game files or logins are needed for packaging. Windows builds can differ in compiler metadata, so use the published checksums only for the published ZIPs.

The host installer embeds the launcher, optional guest helper, configuration and plugin source. The two Windows applications for joining and hosting can also be built separately with `./guest/build.ps1 -Test` and `./build-host.ps1`. These apps have no external build dependencies beyond the Windows framework.

The host and guest share `src/HomeLan.cs`. Run `./tests/test-lan.ps1` for offline protocol checks. Add `-Network` on a trusted test LAN to verify a disposable local host, broadcast discovery, session handoff, expiry and restart. This does not launch Steam. Run `./build-update.ps1 -Test` after building the host and guest to exercise backup and rollback with disposable files.

## Installation and developer checks

See [the play guide](PLAYING.md) for normal installation. The setup uses a fresh staging directory and compares four HTTPS downloads with the SHA-256 values in [Online.cs](../setup/Online.cs). SteamCMD updates itself and validates app 222860 anonymously. Setup checks the server patch, adds the server components, compiles seven SourcePawn plugins locally and moves the resulting folder into place. The installer does not change security settings or replace an existing installation.

To rebuild the four custom SourcePawn plugins in a separate, stopped test installation, run `./build-plugins.ps1 -InstallDir 'D:\EightTest'` with the path to that installation. Add `-Dependencies` to rebuild the three upstream plugins with the installed includes. To refresh includes, gamedata or other package contents, build the setup and install to a new folder.

The optional `-TestPlugins` switch builds developer tests into the disabled plugin folder. The rehearsal runs only on loopback with the test flag. Do not install test plugins on a play server. The released ZIPs contain no rehearsal plugins, games, Steam account data, live invites, network configuration or server logs.

## Sources and acknowledgments

- Valve supplies [SteamCMD](https://developer.valvesoftware.com/wiki/SteamCMD) and the Left 4 Dead 2 Dedicated Server via Steam. Each player needs their own Steam game.
- The installer retrieves [Metamod:Source](https://www.metamodsource.net/) 1.12 build 1231, [SourceMod](https://www.sourcemod.net/) 1.12 build 7265 and [L4DToolZ](https://github.com/lakwsh/l4dtoolz/releases/tag/2.5.1) 2.5.1 from the corresponding projects.
- [Left 4 DHooks Direct](https://github.com/SilvDev/Left4DHooks/tree/7672bdefc4e03a693ae7fdc06e470df41b4cc069) by Silvers and contributors provides the game hooks and supporting files.
- [MultiSlots 7.4 and CreateSurvivorBot 1.0h](https://github.com/fbef0102/L4D1_2-Plugins/tree/281e2aa4874ca97674657f854e5675ec4aeffcbf) retain their author credits. This distribution removes an upstream account-specific kick from MultiSlots. The change is marked in its source.
- The Multi-Colors 2.2.0 includes retain their contributor credits in [multicolors.inc](../plugins/include/multicolors.inc).

The [plugin directory](../plugins) includes corresponding source files, the [GNU GPL v3](../plugins/COPYING.txt) and [SourceMod license information](../plugins/SourceMod-LICENSE.txt). Those notices apply to their respective components. This is an independent community project.
