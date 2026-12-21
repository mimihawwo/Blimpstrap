# Mimistrap

A lean Roblox launcher for Windows: installs, updates and starts Roblox, your way.
Not affiliated with Roblox Corporation.

## What it does
- **Launch:** installs and updates the Roblox Player from Roblox's own servers (checksums verified), starts the app without the website, opens website links once you make it the default, shortcuts straight into a game, own install folder, repair.
- **Appearance:** launch window styles from different eras, own icon, title and sound, preview without side effects, light and dark settings window.
- **Engine:** settings for the FastFlags Roblox still accepts, plus import, paste, export, search, undo and a status for each flag. Settings Roblox ignores are listed as such instead of pretending to work.
- **Mod packs:** import several packs from ZIP files or folders, turn them on or off, change their order, and see which files clash. Roblox's own files come back when a pack is off.
- **Classic Roblox:** old cursors, character sounds, avatar editor background, emoji, and your own cursor, death sound, font or skybox. Each has a default.
- **Integrations:** Discord status (off, Roblox, or with a Mimistrap badge) and recent games.
- **Settings:** cleaner for old logs and downloads.

No autostart, no tray icon, no analytics.

## Roblox's rules
Roblox's [notice of 11 December 2026](https://devforum.roblox.com/t/5027773) allows install locations, allowlisted settings, shortcuts and window tools.
It forbids replacing client files (cursors, fonts, UI), several clients at once, unreleased channels and alternative clients.
Mimistrap has no multi-instance or channel option. Mod packs and Classic Roblox do replace client files, so using them goes against that notice.

## Build and test
```
dotnet build src/Mimistrap -c Release
dotnet test tests/Mimistrap.Tests
```
| Command | Use |
|---|---|
| `Mimistrap.exe` | settings (setup on the first run) |
| `Mimistrap.exe -player` | start the Roblox app |
| `Mimistrap.exe --install-only` | install or update without starting, exit code 0 = ok |
| `Mimistrap.exe --screenshots <folder> [Light\|Dark]` | render every page and launch window to PNG |

## Discord setup
Create an application named **Roblox** at https://discord.com/developers/applications, add Rich Presence images
named `roblox` and `mimistrap`, and paste the application ID under Integrations.

## Before any public release
The Mimistrap logo is a recoloured Roblox logo, and the old Roblox icons belong to Roblox. Replace them first.
Old icon files come from Bloxstrap (MIT, see `src/Mimistrap/Assets/Icons/BLOXSTRAP-LICENSE.txt`).
Classic cursors, sounds and the avatar background come from Bloxstrap and Fishstrap (MIT, see `src/Mimistrap/Assets/Mods/LICENSES.txt`).
The originals of those files were made by Roblox.
