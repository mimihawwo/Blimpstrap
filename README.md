# Blimpstrap

A Roblox launcher for Windows that installs, updates and starts Roblox your way, and brings back the older looks.
Not affiliated with Roblox Corporation. The project folder and namespaces still use the first name, Mimistrap.

![The opening scene](docs/opening.png)

## Download
Get `Blimpstrap.exe` from [Releases](https://github.com/mimihawwo/Blimpstrap/releases) and open it. It is one file and needs nothing else, on 64-bit Windows 10 or 11.

## What it does
The pages follow Bloxstrap 2.9.1, so they feel familiar.
- **Integrations:** recent games, Discord status, game name and icon on the window, borderless fullscreen, several Roblox windows, programs that start with Roblox.
- **Bootstrapper:** installs and updates Roblox from its own servers (checksums verified), website links, priority, install folder, repair.
- **Roblox versions:** installs builds back to April 2024, and you choose which one every shortcut starts.
- **Mods:** mod packs from ZIP files or folders, and presets with a picture of each: old menus, cursors, sounds, avatar background, emoji, font and skybox. Roblox's own files come back when you turn them off.
- **Fast Flags:** presets, a graphics quality slider, and an editor with import, export, search, undo and profiles.
- **Appearance:** nine colour themes, your own background picture, launch windows from different eras, and the Blimp sky that can follow the time of day.
- **Shortcuts:** on the desktop or in the Start menu, with own name and icon, also straight into a game.
- **Roblox settings:** frame rate limit, quality, volume, mouse, text size and more, without starting a game.
- **ReShade:** **BlimpShade** loads real ReShade inside Roblox and supplies the game's real depth, so RoShade's presets, glossy floor reflections, ambient occlusion, depth of field and dark blue menu work. It needs a Roblox build patched by a Hyperion-emulating executor (such as Volt or Xeno); you confirm that once and Blimpstrap injects it with each launch. Every Roblox update switches the confirmation off again until you confirm the new build is patched. Keys and buttons for the menu and for on/off, and a frame rate limit for Roblox while the shaders are on, so every frame is shown. The official Unishade can be used instead; it draws a copy of the picture and needs no patched Roblox.
- **Fleasion:** downloads and starts [Fleasion](https://github.com/fleasion/Fleasion), which passes on the Fast Flags Roblox ignores. It runs without a window and closes together with Roblox. It is off until you turn it on, because it can get your account banned.

No autostart, no tray icon, no analytics. It asks GitHub for a newer Blimpstrap and updates itself before Roblox starts. Under Settings you can choose to be asked first, or turn it off.

![Mods](docs/mods.png)
![Roblox versions](docs/versions.png)

## Limits
- BlimpShade needs a Roblox build patched by a Hyperion-emulating executor such as Volt or Xeno, and Blimpstrap cannot check that. BlimpShade is based on [Luminex Shaders](https://github.com/10reasonsto10/Luminex-Shaders). Without a patched build, use the official Unishade; it works on a copy of the picture, so depth is only guessed, and it costs some frame rate.
- Classic menus and other flags outside Roblox's own list need a working Fleasion.
- Roblox's [notice of 11 December 2026](https://devforum.roblox.com/t/5027773) forbids replacing client files and running several clients at once. Accounts can be punished for it. The app's own terms say so before first use, and each feature can be turned off.

## Install and uninstall
Press **Install Blimpstrap** on the Bootstrapper page (or leave it on in the setup). It copies itself to `%LOCALAPPDATA%\Mimistrap\App`
and appears in the Start menu and in Windows' list of installed apps. Uninstall it there, or under Settings.
Website links go back to the launcher that had them before. Opening a newer Blimpstrap asks to update the installed one.

## Build and test
```
dotnet build src/Mimistrap -c Release
dotnet test tests/Mimistrap.Tests
dotnet publish src/Mimistrap -c Release -o out
```
The last one makes the single `Blimpstrap.exe`. The Release workflow does the same on GitHub when it is started by hand on a tag, and leaves the file in a draft release.

| Command | Use |
|---|---|
| `Blimpstrap.exe` | settings (setup on the first run) |
| `Blimpstrap.exe --setup` | the first-run setup again |
| `Blimpstrap.exe -player` | start the Roblox app |
| `Blimpstrap.exe --install-only` | install or update without starting, exit code 0 = ok |
| `Blimpstrap.exe --uninstall` | ask, then remove Blimpstrap (Windows' list of apps uses this) |
| `Blimpstrap.exe --screenshots <folder> [Light\|Dark]` | render every page and launch window to PNG |

## Discord
Works without setup. Both statuses ("Roblox" and "Customizing Blimpstrap") belong to one Discord application, and you can use
your own under Integrations, Discord, Advanced.

## Files made by others
- Old icon files come from Bloxstrap (MIT, see `src/Mimistrap/Assets/Icons/BLOXSTRAP-LICENSE.txt`). Classic cursors, sounds and the avatar background come from Bloxstrap and Fishstrap (MIT, see `src/Mimistrap/Assets/Mods/LICENSES.txt`). Roblox made the originals, and the old Roblox logos belong to Roblox.
- The names and limits of Roblox's own settings, and borderless fullscreen, follow Fishstrap's code (MIT).
- Unishade is MIT. The changed version and its patch are described in `tools/unishade`. BlimpShade is based on Luminex Shaders (MIT, see `tools/blimpshade` and `src/Mimistrap/Assets/BlimpShade/BlimpShade-LICENSE.txt`), renamed and with depth capture fixed. ReShade is BSD 3-Clause.
- The shader menu's font is Open Sans by Ascender (Apache License 2.0), and its colours are RoShade's.
- The RoShade presets, shaders and textures in `src/Mimistrap/Assets/BlimpShade` come from the RoShade project (MIT, see `Roshade-LICENSE.txt`) and the shader packs its presets use; each keeps its author's licence. Some pictures in `src/Mimistrap/Assets/Previews` are cut from public posts (each one is listed in `SOURCES.md` there).

If something here is yours and you want it changed or removed, open an issue.
