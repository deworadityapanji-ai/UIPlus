# UI Plus

**A HUD overhaul for Nuclear Option: four HUD styles, and an in-game editor that makes almost everything on screen yours to move, resize, restyle or hide.**

> **Beta.** UI Plus is being tested before it goes on NOMM (planned for December). Bug reports, screenshots and layout ideas are very welcome: [open an issue](https://github.com/deworadityapanji-ai/UIPlus/issues).

[**Download the latest release**](https://github.com/deworadityapanji-ai/UIPlus/releases)

---

## For mission makers

Give mission subtitle speakers a colour relative to each player with TMP link tags around the name:

```text
<link="faction:Boscali">Overlord</link>: Bandits inbound.
[<link="friendly">HQ</link>] Cleared hot.
<link="enemy">Bandit</link>: Turn back.
<link="neutral">Tower</link>: Runway clear.
```

Faction names and tags match without regard to case. Players without UI Plus see plain text: the link tags have no visible decoration. In UI Plus subtitles, a recognised link takes priority over an author's speaker colour; otherwise `<color=...>` is kept, then matching player/unit names and faction-only delivery determine the colour. Unmatched speakers stay white. Body rich text is unchanged.

Player chat names use friendly/enemy/neutral theme colours by default. **UI PLUS → Messages → Chat name colours → Game** restores the game's colours.

## HUD styles

| Style | Inspired by | In short |
|---|---|---|
| **Arcade** | Ace Combat | Clean corners, speed and altitude boxes, weapon list beside the aircraft silhouette, missile arcs |
| **Wingman** | Project Wingman | Slanted readouts, the HULL throttle and fuel bar, the weapon star |
| **Dashboard** | Cockpit instrument panels | Every instrument in one strip along the bottom, made to glance at |
| **Thunder** | War Thunder | A dense text readout, faction score bar, map in the top-right corner |
| **Native** | The game itself | The game's own HUD, with your positions |

On the **Wingman** weapon star, **LINK** and **AUTO** appear when the loaded gun or turret stations support them and there is room. The vanilla **Link Guns** and **Toggle Turret Control** keybinds always work.

Aircraft with a reversible pusher, such as the Ibis, show forward, idle, and reverse pusher throttle in the custom HUD styles. Native and Plus use the stock pusher gauge with the right camera-attached instruments.
**Hover drift indicator** is on by default and can be toggled under **UI PLUS → HUD ELEMENTS** for the replacement HUD styles.

| Arcade | Wingman |
|---|---|
| ![Arcade style](docs/screenshots/arcade.webp) | ![Wingman style](docs/screenshots/wingman.webp) |
| **Thunder** | **Dashboard** |
| ![Thunder style](docs/screenshots/thunder.webp) | ![Dashboard style](docs/screenshots/dashboard.webp) |

## The editor

Open it from the **UI PLUS** tab in the game's settings (or from Configuration Manager), then:

- **Move** anything by dragging it, or select it and use the arrows. Hold **Shift** and drag to move the selected element from anywhere on screen.
- **Resize and rotate** with the square and ↻ handles on the selected element.
- **Show or hide** any element from the list.
- **Skins:** many elements have alternative looks. For example, the weapon list (Arcade list, Wingman cluster or Tactical) and speed and altitude readouts in Arcade and Wingman. In the replacement layouts, choose the Tactical compass tape or Tactical brackets for the map.
- **Extras:** add elements from another style. For example, Arcade's fuel tapes in Wingman, Thunder's data block in Arcade, or the Wingman star on its own. The Tactical kill and score tiles, objective cards, event banner and target card start hidden in Arcade, Wingman, Dashboard, Thunder and Analog. Use ADD to show them.

Every style keeps its own saved layout. **Reset** puts the style you're editing back to its defaults, and **Reset element** does the same for one element.

## Also included

- **HUD boot animation:** Full (default), Quick or Off in **UI PLUS → HUD STARTUP**, with optional air starts. **Debug / Play boot animation now** replays it in flight; `UIPlus.Plugin.AgenticState()` reports its state.
- The HUD in **chase, cockpit and orbit** views (each can be switched off).
- **Show in HUD view** defaults to on and uses your UI Plus layout in ArcadeCam's nose camera. Requires ArcadeCam with HUD view support.
- **Targeting camera feed** on the HUD.
- **Kill feed**, mission banners and subtitles. The custom kill feed has **All**, **Mine** and **Off** modes under **UI PLUS → HUD ELEMENTS**. **Show intercepted munitions** and **Show players joining/leaving** are on by default. **Mine** includes intercepts you make and intercepted munitions you fired or that were aimed at you. Join and leave notices appear in both **All** and **Mine**. Native and Plus use the game's log.
- **Capacitor display** in **UI PLUS → HUD ELEMENTS** defaults to **Text (CAP %)**. Choose **Bar with kJ** for stored energy, capacity and a charge or drain arrow.
- **Minimap zoom** (bind "UI Plus Minimap Zoom" in Flight Controls).
- **Hide HUD** hotkey (bind "UI Plus Hide HUD"): one press hides the whole HUD while flying, for screenshots and clean views.
- **Missile arcs:** Ace Combat-style red arcs around your aircraft showing where incoming missiles come from, growing as they close in. Hidden in player-versus-player games.
- **High contrast:** a soft dark halo behind HUD text keeps it readable over bright sky (Off / Soft / Strong).
- **Steady HUD** (from SteadyHudMarkers by musket golfer): target markers no longer sway in third person, the HUD centre stays upright, and the compass can follow the camera.
- **Fix for a game bug:** the target arrow pointed the wrong way when your target was behind you.

## Main menu styles

Under **Settings → UI PLUS → MAIN MENU**, choose **Bottom bar**, **Side rail**, **Minimal corner**, or **Vanilla**. Bottom bar is the default for new installs and puts the controls in one horizontal strip, with the logo and pilot name in the top corners. Existing installs keep their saved style. Vanilla restores the stock menu. Side rail groups the original title buttons under PLAY, CREATE, and MORE. Minimal corner puts the text-only list at the bottom left. Custom styles include MissionSaveState and Join LAN Button entries when those mods add them.

Custom styles default to auto-hiding tips, showing the logo, and collapsing version and links into a clickable version label. Move the mouse to a hidden panel's screen edge to reveal it. Auto-hidden panels stay visible while a gamepad is the last input. Style changes, including a return to Vanilla, apply when you close settings on the title screen.
Set **Accent colour** to **Green** (default), **Amber**, **White**, or **HUD colour** to change the custom styles' highlight bars.
Set **Menu side** to **Left** (default) or **Right** to move the custom menu controls to that side. The change applies when you close settings on the title screen.

## Hangar

In **Settings → UI PLUS → HANGAR**, choose **Compact grid** for a searchable, scrollable aircraft grid at airbases, or **Side list by rank** for a panel docked to the left edge grouped by required rank. Press **/** or **Ctrl+F** to search by name or code, **Enter** to select the first match, or **Esc** to clear. Use the arrow keys or D-pad to move through results. The style applies the next time you open aircraft selection. **Side list by rank** is the default for new installs. Existing installs keep their saved style. **Fix weapon list scrolling** is on by default and works with either style.

Click a rank header to fold its group. Folds are saved in the config under Hangar/FoldedRankGroups. Search shows all matching rows while preserving your folds, and keyboard selection opens the target group.

**Loadout presets** adds a panel below Livery. Save a named loadout, or use **...** or right-click to rename or delete it. **Last used** records the loadout when you press Fly and can be copied with **Save as...**. Applying a preset leaves unavailable weapons empty and lists skipped slots. Presets and favourites are stored in `BepInEx/config/UIPlus/LoadoutPresets.json`.

The **Weapon picker** lists favourites and weapons from the aircraft's standard loadouts first. Click a star or press **F** on the highlighted weapon when search is unfocused to toggle a global favourite.
**Weapon picker style** offers **Popup** (default) or **Full browser**, with a card grid, arrow-key navigation, and a scrollable weapon detail pane. With **Pylon markers only**, Full browser replaces the stock weapon info strip and keeps the aircraft description in the side list footer or a panel at the bottom.

**Livery picker** (on by default) adds live search and tabs for Official, Workshop, and Custom liveries at airbases.

**Weapon slots** controls where you open weapon choices. **Hybrid** (default) shows clickable pylon markers alongside the bottom bar. **Bottom bar** keeps the stock layout. **Pylon markers only** hides the bar while the custom Weapon picker is available.
**Pylon labels** places callouts **Near pylons** by default, or in columns with **Beside aircraft**.

Pylon markers inspired by **New Loadouts** by nonze-inz8, used with permission.

## Custom backgrounds

Put PNG, JPG, JPEG, MP4, or WebM files in `BepInEx/config/UIPlus/Backgrounds/`. UI Plus creates this player folder and a short README on first use. It survives mod manager updates, which replace the plugin folder. At each new title-menu session, UI Plus scans both this folder and `BepInEx/plugins/UIPlus/Backgrounds/`, including in Vanilla style. When the player folder has supported media, only that playlist plays. Otherwise the plugin folder supplies the bundled video and any older custom files there. File names are de-duplicated case-insensitively. With neither playlist available, the game's art shows. One image stays on screen, one video loops, and multiple files play in shuffled order. Videos run to the end before the next item. If a video doesn't play, re-encode it to H.264 MP4 with AAC audio. WebM support depends on Unity's decoder, with VP8 the intended format.

Playback and video sound continue across the title, Singleplayer mission selection, and the multiplayer browser and menu-side lobby. They keep running underneath Settings, Workshop, and mission customisation. Screens without a recognised backdrop keep their stock art. Entering a mission, the mission editor, or the Encyclopedia stops playback. Returning to the title afterwards starts a new playlist and rescans the folder.

Releases include the default [Nuclear Option title video](https://www.youtube.com/watch?v=tATPDavr1fo) by [At0micVen0m_ (Atomic)](https://www.youtube.com/@At0micVen0m_), used with permission. Add your own media to `BepInEx/config/UIPlus/Backgrounds/` to replace that playlist, or turn off **Custom background** to use the game's art.

Under **Settings → UI PLUS → MAIN MENU**, **Custom background** and **Video sound** are on by default. **Open folder** opens the background folder in Explorer, and the status shows how many images and videos were found and any files rejected during the current menu visit. **Image duration** defaults to 12 seconds (3–120). **Background transition** offers **Crossfade** (default) or **Fade through black**, and **Fade duration** defaults to 1 second (0.2–3). Images can be up to 64 MB and 8192 pixels on their longest side. UI Plus downscales stills larger than 4096 pixels for display.

**Video audio output** defaults to **Smooth**, which uses Unity's Direct output to help audio continue through loading stalls and follows the game's Music and Master sliders. Switch to **Mixer** for the game's music channel and its processing. The output choice applies when the next video is prepared. To apply it to a looping video, turn **Custom background** off and back on. Decoder and device behavior can affect playback in Smooth mode. Stock menu music returns when the video ends or video sound is turned off.

## Installation

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) for Nuclear Option, if you haven't already.
2. Download `UIPlus.zip` from the [releases page](https://github.com/deworadityapanji-ai/UIPlus/releases), or install UI Plus using NOMM.
3. For manual installation, extract the zip into the Nuclear Option game folder containing `NuclearOption.exe`.
4. Start the game, open **Settings → UI PLUS**, and pick a HUD style.
   UI Plus follows the game's primary HUD colour in **Settings → Accessibility**.

To update manually, extract the new zip into the same game folder. Settings and layouts live in `BepInEx/config/UIPlus.cfg`, and player backgrounds live in `BepInEx/config/UIPlus/Backgrounds/`, so NOMM updates preserve them. Move any older custom backgrounds out of the plugin folder into the player folder before updating through a mod manager.

## Works with other mods

UI Plus needs none of these, but it works with each of them when installed. The **Mod compatibility** box in the UI PLUS tab shows which ones it found and whether each is working, with a switch to turn each integration off.

| Mod | What UI Plus does with it |
|---|---|
| **ArcadeCam** | HIT / MISS / DESTROYED callouts; the targeting screen hides during ArcadeCam's weapon camera; the UI Plus HUD shows in ArcadeCam's HUD view |
| **MissionSaveState** | Its Continue and Load Save buttons fit into the custom main menu styles, at the top of PLAY. The buttons and the saving itself come from MissionSaveState |
| **Join LAN Button** | Its LAN buttons appear in the custom main menu styles |
| **RAH-72 Pushout (KnockPush)** | The pusher prop it adds shows as each style's PROP readout, like the Ibis |
| **KaceyTronic RWR** | The scope and its alerts follow the HUD style, and both can be moved in the editor |
| **Ace Combat Style Reloads** | Weapon reserves and reload progress on the HUD |
| **NO Missile Indicators** | Its style follows the HUD style (Project Wingman's 3D indicator in Wingman, arrows elsewhere), and its arrows step aside where the missile arcs show |
| **WSO Yappinator** | Voice lines as subtitles ([see below](#voice-line-subtitles-wso-yappinator)) |
| **NeutralQoL**, **NOAutopilot** | Their fuel overlays step aside while the Thunder style shows its own |
| **NuclearMinimap** | It runs the minimap (orientation, zoom, centring) and UI Plus leaves those to it; its cockpit map stays readable |
| **SteadyHudMarkers** | Built in as UI Plus's Steady HUD; if the standalone is installed, UI Plus leaves the job to it |

## Voice line subtitles (WSO Yappinator)

UI Plus can show what the WSO says as subtitles, but it needs to know the words. Each voice pack needs a dialogue file listing its lines.

1. Open the voice pack's folder: `BepInEx/plugins/WSOYappinator/audio/<pack name>/` (where its `.wav` files are).
2. Create a text file there whose name ends in `_dialogue.txt`, for example `mypack_dialogue.txt`.
3. Add one line per sound file:

```
<sound file name>, <Speaker>: <what is said> [<mm:ss>]
```

For example:

```
missile_1.wav, Viper: Fox two, fox two! [00:02]
missile_2.wav, Viper: Missile away. [00:02]
kill_1.wav, Viper: Splash one! [00:01]
spawn_1.wav, Viper: All systems green, let's go.
```

- **Sound file name:** exactly as the file is named in the folder.
- **Speaker** (optional): shown above the subtitle. Leave out `Speaker:` to show the line alone.
- **Duration** (optional): how long the subtitle stays, in minutes and seconds. Without it, the time is worked out from the line's length.

**Ready-made: the Galaxy voice pack.** A complete dialogue file for nikkorap's **Galaxy** voice pack (all 116 lines) is included: [examples/WSOYappinator/Galaxy/galaxy_dialogue.txt](examples/WSOYappinator/Galaxy/galaxy_dialogue.txt). Put it in `BepInEx/plugins/WSOYappinator/audio/Galaxy/`. The voice pack and its lines are nikkorap's work; the file only transcribes them for subtitles.

Restart the game after adding or changing a dialogue file. The game's log (`BepInEx/LogOutput.log`) says how many lines UI Plus loaded.

## Credits

- Split out of [ArcadeCam](https://github.com/deworadityapanji-ai/ArcadeCam), itself a fork of [ChaseCamPlus by CarloApri](https://github.com/CarloApri/NO-ChaseCamPlus). The original MIT licence is kept.
- Integrations made with the permission of the authors of Ace Combat Style Reloads (Dandy-Yak), KaceyTronic RWR (KcTries) and WSO Yappinator (nikkorap). Full details in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- Steady HUD is built in from [SteadyHudMarkers](THIRD-PARTY-NOTICES.md) by musket golfer, with their permission.
- The Galaxy dialogue file transcribes the lines of nikkorap's Galaxy voice pack for WSO Yappinator. The voice pack and its lines are his.
- Made with substantial AI assistance.

UI Plus is a community mod, not affiliated with Shockfront Studios. The style names refer to the games that inspired them; this is not an official tie-in with any of them.

## Building from source

Requires the .NET SDK and a Nuclear Option install (path in `UIPlus/GameDir.targets`; override it in a `GameDir.local.targets` next to it). With the game closed:

```powershell
scripts/build.ps1
dotnet run --project tests/UIPlus.Tests
scripts/install-mod.ps1
```

## License

MIT. See [LICENSE](LICENSE).

UI Plus HUD styles use the game's legacy HUD. Choose the Stock style to keep 0.35's 3D HUD, and disable legacy-only features (chase, orbit and HUD-view HUD, layout editing, and custom instrument attachments). While any of these features is enabled, UI Plus keeps the game in LegacyCanvas mode.

Tactical HUD shows floating flight readouts, an amber heading tape, minimap objective cards, and a bracketed weapon and countermeasure display. It also shows selected-target range and closing speed, local kills and score, and brief banners for kills and faction objective completions.
