# Third-party notices

The bundled [Nuclear Option title video](https://www.youtube.com/watch?v=tATPDavr1fo) by [At0micVen0m_ (Atomic)](https://www.youtube.com/@At0micVen0m_) is used with permission and is outside the mod's licence.

This repository contains code adapted from the projects below. Their notices are reproduced here as
required by their licenses.

---

## ChaseCamPlus

UI Plus was split out of ArcadeCam, which is derived from [ChaseCamPlus by CarloApri](https://github.com/CarloApri/NO-ChaseCamPlus).
Copyright (c) 2026 CarloApri. The full original MIT notice is preserved in LICENSE.

---

## Build dependencies

### Optional Ace Combat Style Reloads and KaceyTronic RWR interoperability

[Ace Combat Style Reloads](https://github.com/Dandy-Yak/Ace-Combat-Style-Reloads-For-Nuclear-Option),
by Dandy-Yak, and [KaceyTronic RWR](https://github.com/KcTries/KaceyTronic-RWR), by KcTries, are optional
separate mods. UI Plus's HUD styles reads the reload mod's reserve and reload-progress state, and moves,
recolours and restyles the RWR's scope and alert panel, at runtime through reflection. Both authors gave
permission for this compatibility work. Neither mod's code, DLL, assets or configuration files are bundled
or replaced; users install them separately.

### WSO Yappinator (built in)

UI Plus's copilot voices are a built-in version of [WSO Yappinator](https://github.com/nikkorap/NO-WSO-Yappinator)
by nikkorap, based on the version kept up to date by
[Neutral Observer](https://github.com/SonPamungkas/NO-WSO-Yappinator) (2.1.6), included with permission. Event
names, their order of importance and the folder layout are the same, so voice packs made for the mod work unchanged.
When a separate, working copy of the mod is installed, UI Plus leaves the talking to it and only shows its lines as
subtitles.

Voice packs are not included. **UI PLUS > GET VOICE PACKS** downloads a pack from its public GitHub page when the
player clicks it. The packs belong to their authors: nikkorap (Galaxy 2, Prez), Neutral Observer (Eye-Tee and Prez),
Littlesneez (Sky Eye, Pixy), lazy1lol (Jester), phoenix1509 (Highfleet 2), giorno0075 (Highfleet Russian) and
Klawifiantix (KlawShout).

The `*_dialogue.txt` files in `examples/WSOYappinator` are transcriptions of these packs, so their
lines can show as subtitles. The voice packs, their audio and their lines belong to their authors; no audio is included.

### NO Missile Indicators (built in)

UI Plus's missile indicators are adapted from [NO Missile Indicators](https://github.com/baanish/NO-Missile-Indicators)
by baanish. While the separate mod is installed, UI Plus leaves the indicators to it and only sets its style in memory
to match the HUD style, putting the player's own choice back afterwards. Its licence:

```
MIT License

Copyright (c) 2026 Aanish Bhirud

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### SteadyHudMarkers (built in)

UI Plus's Steady HUD settings (steady target markers, upright HUD centre, compass following the camera)
are a built-in version of SteadyHudMarkers by musket golfer, included with their permission. When the standalone
SteadyHudMarkers is installed, UI Plus leaves those features to it.

### Referenced build dependencies

Not redistributed — referenced at build time and expected to be present at runtime.

- [BepInEx](https://github.com/BepInEx/BepInEx) — LGPL-2.1
- [HarmonyX](https://github.com/BepInEx/HarmonyX) — MIT
- Game assemblies from Nuclear Option (Shockfront Studios), referenced for compilation only and not
  included in this repository or in any release.

## Hangar weapon dragging

Weapon dragging between pylons, snapping, weapon counts and right-click clearing are adapted from code contributed to UI Plus by Rusty (o.o_rusty_o.o), under this project's MIT licence.
