# Mimistrap roadmap

From Mimi's 53-minute walkthrough. Full spec with timestamps, screenshots and sketches:
`Documents\Mimistrap-video\analysis\spec.md`. What Roblox allows today: `feasibility.md` next to it.

`[x]` built and tested, `[~]` built but needs a real game to confirm, `[?]` waits for Mimi's decision, `[-]` not possible now.

## 1. Most important
- [~] Engine settings Roblox still accepts: texture level, MSAA, DPI, gray sky, grass, renderer, older-PC preset
- [-] No title bar in fullscreen, hide GUI, lighting choice, no shadows, no post-processing, no terrain textures: not on Roblox's flag list
- [x] FastFlags: import file, paste, export, search, undo, status per flag, read from other launchers
- [?] Several Roblox windows: forbidden by Roblox since 11 December 2026, removed
- [~] Mods: several packs from ZIP or folder, order, conflicts, originals restored. Classic Roblox: cursor, sounds, font, emoji, avatar background, skybox. Not yet seen in a real game
- [?] Fleasion: patched, and asset swapping is forbidden
- [?] ReShade: reported broken, no approval from Roblox
- [-] Old escape menu, top bar, leaderboard: Lua code inside the client, pictures alone can't bring them back

## 2. Look and feel
- [x] New settings app: pages, search, native window, light and dark
- [x] Eight launch window styles by era, with preview (built by GPT-6.3 Astra; the 2008 one is an approximation)
- [x] Launch window icon, title, sound
- [~] Game name and icon on the Roblox window
- [x] First-run setup, short and skippable

## 3. Everyday
- [x] Shortcuts with own name and icon, also straight into a game
- [x] Install folder of your choice, repair
- [~] Discord: off, Roblox or Mimistrap badge, with preview
- [~] Recent games
- [~] Close Roblox when leaving a game
- [x] Cleaner

## Check in a real game
Everything marked `[~]`, plus: cancel during install, a slow teleport with "Close Roblox when I leave a game" on, and whether each engine setting has a visible effect.

## Later
- [ ] "Join server" button on Discord: needs log lines that prove a server is public
- [ ] Roblox Studio: own install and shortcut
- [ ] Update notice for Mimistrap itself (needs a place to publish releases)

## Left out on purpose
Autostart, tray, analytics, shop, hosted mod browser, old client archive, Snap Tap, packet and driver tuning,
automatic account access, own Roblox client.
