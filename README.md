# Blimpstrap

A Roblox launcher for Windows that installs, updates and starts Roblox your way, and brings back the older looks.
Not affiliated with Roblox Corporation. The project folder and namespaces still use the first name, Mimistrap.

## What it does
- **Play:** installs and updates the Roblox Player from Roblox's own servers (checksums verified), opens website links once you make it the default, several Roblox windows at once, recent games, programs that start with Roblox, shortcuts straight into a game, own install folder, repair.
- **Look:** launch window styles from different eras, own icon, title and sound, Discord status.
- **Game:** graphics settings and FastFlags, with import, export, search, undo, profiles and a status for each flag.
- **Mods:**
  - **Classic Roblox:** older menus, cursors, character sounds, avatar background and emoji, plus your own cursor, death sound, font or skybox.
  - **Mod packs:** several packs from ZIP files or folders, with order and clashes. Roblox's own files come back when a pack is off.
  - **Fleasion:** downloads and starts [Fleasion](https://github.com/fleasion/Fleasion), which passes on the FastFlags Roblox ignores. In Auto mode it starts only while its makers say it works.
  - **ReShade:** the RoShade presets and dark blue menu, drawn over the game through [Unishade](https://github.com/OMouta/Unishade).
- **App:** light and dark window, settings backup, cleaner for old logs and downloads.

No autostart, no tray icon, no analytics.

## Limits
- ReShade is not native. It works on a copy of the picture, so depth is only guessed, and it costs some frame rate.
- Classic menus and other flags outside Roblox's own list need a working Fleasion.
- Roblox's [notice of 11 December 2026](https://devforum.roblox.com/t/5027773) forbids replacing client files and running several clients at once. Accounts can be punished for it. The app's own terms say so before first use, and each feature can be turned off.

## Build and test
```
dotnet build src/Mimistrap -c Release
dotnet test tests/Mimistrap.Tests
```
| Command | Use |
|---|---|
| `Blimpstrap.exe` | settings (setup on the first run) |
| `Blimpstrap.exe -player` | start the Roblox app |
| `Blimpstrap.exe --install-only` | install or update without starting, exit code 0 = ok |
| `Blimpstrap.exe --screenshots <folder> [Light\|Dark]` | render every page and launch window to PNG |

## Discord setup
Create an application named **Roblox** at https://discord.com/developers/applications, add Rich Presence images
named `roblox` and `mimistrap`, and paste the application ID under Discord.

## Before any public release
Ask who made the RoShade presets in `src/Mimistrap/Assets/Shaders`. They carry no licence.
The old Roblox icons belong to Roblox. Replace them first. The blimp logo is drawn by `tools/make-logo.ps1`.
Old icon files come from Bloxstrap (MIT, see `src/Mimistrap/Assets/Icons/BLOXSTRAP-LICENSE.txt`).
Classic cursors, sounds and the avatar background come from Bloxstrap and Fishstrap (MIT, see `src/Mimistrap/Assets/Mods/LICENSES.txt`).
The originals of those files were made by Roblox.
