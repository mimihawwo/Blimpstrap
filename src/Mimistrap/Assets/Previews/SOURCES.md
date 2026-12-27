# Blimpstrap preview sources

Dates refer to the post or recording. Confidence describes the visual match. All pictures are 560 × 315 unless noted. Player names, account details and chat content were cropped out or blurred. The two local frames have no public page URL. Their timestamps refer to the supplied 2026-12-21 02-16-31.mp4 recording.

| File | Source and date | Confidence | Visual evidence |
| --- | --- | --- | --- |
| topbar-new.png | [Roblox chat announcement](https://devforum.roblox.com/t/4948433/1) · 2026-10-21 | sure | Separate round Roblox button and grouped menu, chat and mic in one pill. Also visible in the local recording. |
| topbar-old.png | [Roblox TextChatService release](https://devforum.roblox.com/t/new-in-experience-text-chat-system-public-release/1848837) · 2022-06-27 | sure | Separate rounded squares for the Roblox logo and chat. |
| leaderboard-new.png | [DevForum comparison, reply 2](https://devforum.roblox.com/t/new-leaderboard-ui-contains-outdated-wording-and-scaling-issues/4761925/2) · 2026-08-06 | sure | Top-right Leaderboard title, close button at right and a separate row of stat headings. |
| leaderboard-old.png | [DevForum Windows gameplay capture](https://devforum.roblox.com/t/4996251/1) · 2026-11-19 | sure | Older layout still visible during rollout. Close button on the left and People and stats directly below without a Leaderboard title. |
| chat-new.png | [Roblox TextChatService announcement](https://devforum.roblox.com/t/4948433/1) · 2026-10-21 | likely | Rounded Write a message field with smiley and dictation controls. Roblox illustrates the channel window on mobile. Exact Windows default placement and controls may vary. |
| chat-old.png | [Roblox TextChatService release](https://devforum.roblox.com/t/new-in-experience-text-chat-system-public-release/1848837) · 2022-06-27 | sure | The original rectangular TextChatService input has the click or slash prompt and arrow. |
| joining-new.png | Local recording at 14m32.3s · 2026-12-21 | sure | Tilted Build an AI icon with a second angled outline and title underneath. |
| joining-2017.png, joining-2018.png, joining-2022.png, topbar-2015.png | Drawn by Blimpstrap itself (`--game-pictures`) · 2026-12-23 | sure | What the overlay shows in a game, measured from screenshots of 2017, 2018, 2022 and about 2019 supplied by Mimi. |
| avatar-new.png | [Published decal of the dark room](https://create.roblox.com/store/asset/7267168442/) | likely | Same block scene, no character. Not a verified capture of the Windows editor. |
| avatar-old.png | [Empty dressing room, a published game picture](https://www.roblox.com/games/6378174547/) | likely | Shelves, clothes, divider and lit platform, no character. |
| emoji-windows10.png, emoji-windows8.png | Drawn from the fonts Blimpstrap downloads, [rbxcustom-fontemojis](https://github.com/bloxstraplabs/rbxcustom-fontemojis) | sure | Three emoji each. The designs belong to Microsoft. |
| emoji-roblox.png | Drawn from TwemojiMozilla.ttf in client 0.751 | sure | [Twemoji](https://github.com/jdecked/twemoji) by Twitter and others, CC BY 4.0. |
| sky-bk, dn, ft, lf, rt, up | sky512 files of client 0.751, cropped and made smaller | sure | Roblox's default sky. |
| font-now, font-2020, font-2014 | Drawn from the font files of client 0.751 | sure | Builder Sans, Montserrat (stands in for Gotham) and Source Sans Pro. |
| esc-current.png | Drawing, after a local recording at 14m45s · 2026-12-21 | likely | People grid, Gallery tab, Join or Invite, Mute All, Respawn and the blue Resume button. |
| esc-2020.png | Drawing, measured from the May 2020 pictures 2 and 7 of the UI report · [the same picture on the DevForum](https://devforum.roblox.com/t/how-to-test-the-new-in-game-menu/573380/6), 2020-05-14 | sure | Side panel with Players, Invite Friends, Settings, Report, Controls, the dots button and Leave. |
| esc-2023.png | Drawing, measured from picture 14 of the UI report (forum post) · July 2023 | sure | One dark box, white line under the open tab, outlined buttons with Leave first. |
| esc-2015.png | Drawing of what Blimpstrap draws in the game, sizes from Core-Scripts of 2018 and two screenshots of about 2020 | sure | Grey layer over the game, slate tab bar with a blue line, three slate buttons. The tabs and buttons are in today's order. |
| hurt-new.png, hurt-old.png | HurtOverlayAsset.png and WhiteOverlayAsset.png of client 0.751 in red over a drawing | likely | InExperience.rbxm names both files next to FFlagUseNewHurtOverlayImage. The older look matches a [game picture](https://devforum.roblox.com/t/roblox-damage-indicator/969733) of 2021-01-08. The exact strength of the new one was not seen in a game. |
| inspect-old.png | Drawing, after a [bug report](https://devforum.roblox.com/t/avatar-inspect-menu-does-not-display-moods/2971102) · 2024-05-15 | sure | Panel on the right, title, square item cards, white X outside the panel. |
| inspect-new.png | Drawing, after [reply 8 of the same report](https://devforum.roblox.com/t/avatar-inspect-menu-does-not-display-moods/2971102/8) · 2026-03-27, and [a picture of November 2025](https://devforum.roblox.com/t/roblox-limitedsitems-got-outdated-ui-in-the-avatar-examine-page/3554826/4) | likely | List with small pictures, the avatar next to it, total and Buy items. Both sources are upright pictures, so the wide layout is worked out. |
| home-new.png | Drawing, after the [Roblox announcement of the new layout](https://devforum.roblox.com/t/test-new-home-layout-with-more-built-in-utility/4950387) · 2026-10-22 | sure | Pane with the avatar on the right, For You and Charts, narrow bar on the left. Roblox still tests it, so some accounts have the older one anyway. |
| home-old.png | Drawing, after a screenshot supplied by Mimi, about 2021 to 2022 | likely | Narrow icon bar and the name on the page. What the flags bring back was not checked in a running client. |
| era-today, era-2024, era-2021, era-2018, era-2015 | Drawings of what the choice really sets: top bar, Escape menu and joining screen | sure | Made of the shapes above and the joining pictures of this folder. They leave out what Blimpstrap can't bring back. |

The drawings come from `tools/previews` (`draw.mjs` explains how to make them again). They use the fonts of client 0.751. Every name, avatar and game in them is invented.

There is no picture for the tool bar, the chat tabs, the shop icon and the green play buttons. The rebuilt tool bar of 2026 (FFlagEnableNewBackpackV5) uses the same drawing code as the old one, going by the names in InExperience.rbxm. The other three are small enough for one line of text.
