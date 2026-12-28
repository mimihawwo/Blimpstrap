# Blimpstrap roadmap


`[x]` built and tested, `[~]` built but needs a real game to confirm, `[?]` waits for Mimi's decision, `[-]` not possible now.

## 1. Most important
- [~] Graphics: quality level, MSAA, DPI, gray sky, grass, renderer, older-PC preset
- [~] Through Fleasion only: no title bar in fullscreen, hide GUI, terrain textures
- [-] Lighting choice, no player shadows, no post-processing: the flags are gone from Roblox
- [x] FastFlags: import file, paste, export, search, undo, status per flag, read from other launchers
- [~] Several Roblox windows
- [~] Roblox's own settings (frame rate limit, quality, volume, mouse, text size and more), with lock and undo. Tested on files, not yet seen in Roblox
- [~] Mods: several packs from ZIP or folder, order, conflicts, originals restored. Presets with pictures: cursor, sounds, font, emoji, avatar background, skybox. Not yet seen in a real game
- [~] Fleasion without setup: Blimpstrap's version is the official program started without a window or tray icon. It gets the flags, starts and closes with Roblox, and stays off until the ban warning is accepted. The official app or your own Fleasion.exe can be picked instead. Tested on files, not yet seen with a real game
- [~] Fleasion is paused after a kick by Roblox (error 268) or when it can't reach Roblox, until Roblox or Fleasion gets an update. Recognised in recorded logs, not yet seen live
- [~] ReShade over the game: BlimpShade (based on Luminex) loads real ReShade inside Roblox with real depth, plus the RoShade presets, shaders, textures and dark blue menu. Needs a patched Roblox, confirmed by the user and switched off after every Roblox update. Official Unishade stays as the second option. Real depth verified with DisplayDepth; still to see in a full game
- [ ] Vividity's own effects (`VividityFloorSSR.fx`, `VividityDepthGuard.fx`): no licence to copy them, so `BlimpFloor.fx` replaces the reflections
- [~] Title bar from Windows or Roblox's own (`FFlagCustomTitleBarM1Enabled9`), needs Fleasion
- [x] Own window frame, remembered place, colour themes, background picture
- [x] Old joining screens (2015 to 2025) and the wide top bar of 2015 to 2020, drawn over the game
- [~] Old escape menu, 2020 top bar (with the 2021 logo), leaderboard, chat box, tool bar, damage flash, Inspect window, shop button: from 2020 to 2025, needs Fleasion. Both the old and new code were found in client 0.751, not yet seen in a game
- [ ] Accounts in one of Roblox's own tests may still get the new look (`_IXP` flags). Needs a try in a game
- [-] Menus from before 2020: no flag left in Roblox

## 2. Look and feel
- [x] Pages and names like Bloxstrap 2.9.1, Fast Flag Editor like its own
- [x] Blimp flies in step with the loading bar, circles while there is nothing to measure, sky by the time of day, first start goes from the animation into the setup
- [~] "Customizing Blimpstrap" on Discord (one application for both names, built in)
- [x] New settings app: pages, search, native window, light and dark. Own colours, animations and an About page
- [x] Opening scene, and the same sky as a launch window with seven colour sets
- [~] Borderless fullscreen
- [x] Font: sample text, installed fonts or your own file
- [x] Eight launch window styles by era, with preview (the 2008 one is an approximation)
- [x] Old menu fonts without Fleasion; older Home screen with it (not tried in a running client yet)
- [x] Launch window icon, title, sound
- [~] Game name and icon on the Roblox window
- [x] Launch window: optional Roblox build details, logo spin like 2017-2022
- [x] First-run setup: terms, animation, live preview, one folder for everything, "Install and play" or "Install and configure"

## 3. Everyday
- [x] Install, update (opening a newer copy asks) and uninstall like any Windows program
- [x] Shortcuts with own name and icon, one switch each, also straight into a game
- [x] Install folder of your choice, repair
- [~] Roblox versions: install builds back to April 2024, choose the default one. Not yet tried whether Roblox lets an old one join games
- [~] Discord: off, Roblox or Blimpstrap badge, with preview
- [~] Recent games
- [~] Close Roblox when leaving a game
- [x] Cleaner
- [x] Backup file for all settings, FastFlag profiles
- [~] Programs that start and close with Roblox, Roblox priority

## Check in a real game
Everything marked `[~]`, plus: cancel during install, a slow teleport with "Close Roblox when I leave a game" on, and whether each engine setting has a visible effect.

## Later
- [ ] Show where the game server is (asks an outside website about the server address, so off by default)
- [ ] Play time per game
- [ ] "Join server" button on Discord: needs log lines that prove a server is public
- [ ] Roblox Studio: own install and shortcut
- [~] Blimpstrap finds its own updates online. Works once the first release is published

## Left out on purpose
Autostart, tray, analytics, shop, hosted mod browser, clients older than Roblox still offers, Snap Tap, packet and driver tuning,
automatic account access, own Roblox client.
