# Mimistrap

A lean Roblox launcher. No bloat: install/update Roblox, launch it, your way.

## Status (v0.1)
- [x] Installs and updates the Roblox Player straight from Roblox's CDN (MD5-verified, cached, atomic install)
- [x] Launches from website links (`roblox://`, `roblox-player:`) once set as default launcher
- [x] FastFlags editor -> `ClientSettings/ClientAppSettings.json`
- [x] Mods folder overlay (`%LOCALAPPDATA%\Mimistrap\Modifications`) with automatic revert
- [x] Discord Rich Presence from the Roblox log: game name, creator, icon, timer, buttons
- [x] Toggle: show / hide "Launched with Mimistrap" branding
- [ ] ReShade / RoShade integration
- [ ] Old Roblox experience (asset/flag proxy, old UI, old sounds) - spec pending
- [ ] Tray icon, auto-start, self-update

## Build
```
dotnet build src/Mimistrap -c Release
```
Run `Mimistrap.exe` for settings, `Mimistrap.exe -player` to launch the app,
`Mimistrap.exe --install-only` for a headless install/update (exit code 0 = ok).

## Discord setup
Create an application at https://discord.com/developers/applications named **Roblox**
(that is what shows as "Playing ..."), add Rich Presence art assets named `roblox` and
`mimistrap`, then paste the Application ID into Mimistrap's settings.
