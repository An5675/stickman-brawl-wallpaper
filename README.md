# Stickman Brawl — Windows desktop page

A resizable, draggable Windows window that shows **Stickman Brawl**, a comic-style stickman
brawl engine written in HTML/JavaScript by [Edward Lee](https://github.com/edwardlee23/stickman-brawl-wallpaper)
(MIT). The engine is used **unmodified**: it lives in `www/` and is rendered by Chromium through
**WebView2**, so the page needs no external server (the folder is mapped to the virtual host
`stickbrawl.local`).

This repository is a **fork** of
[edwardlee23/stickman-brawl-wallpaper](https://github.com/edwardlee23/stickman-brawl-wallpaper):
the fork adds the Windows wrapper (`src/`, `lib/`, the build and update scripts). The engine
itself is still documented by the upstream project (Steam Workshop item
[3845187060](https://steamcommunity.com/sharedfiles/filedetails/?id=3845187060)).

## What the engine does
Fighters mix boxing, Muay Thai, taekwondo, judo, wrestling, sumo and capoeira with comic
specials (energy blasts, wall running, hits that slam them into walls), magic (fireballs,
lightning, ice shards, shields) and ninjutsu (shuriken, shadow clones, smoke escapes).
Strikes chain into combos, a block in time turns a strike aside and answers back, two strikes
meeting in mid-air knock both fighters away, knockouts turn into verlet ragdolls.
2 to 16 fighters, free-for-all or teams, round rules (normal, king, boss, ladder, survival,
tournament), backgrounds (plain, dojo, rooftop, comic, day/night, arena), weather (rain, snow),
crates and barrels, items, generated sound effects, slow-motion finish and knockout replay.

## The wrapper
- `StickBrawl.exe` — one window: resizable, draggable, remembers position and size, tray icon.
- **Languages**: English (default on first start), Italiano, Español, 中文, 日本語, 한국어 —
  menu *Language*; every label, the tray menu and the error boxes follow the choice.
- **Pause**: a checkable *Pause* entry holds the fight (it calls the page's own `setPaused`, the
  same hook Wallpaper Engine uses); untick it to resume where it left off.
- **Hand of God**: the left-click effect (shockwave, lightning, freeze, life, drag, none).
- A menu bar drives the page's own settings (the same properties Wallpaper Engine sends
  through `applyUserProperties`): fighters, game mode, round rules (normal, king, boss, ladder,
  survival, tournament, **random**), speed, figure size, background (plain, dojo, rooftop, comic,
  day/night, arena, **your own picture**, **random every 3 rounds**), weather, platforms, moving
  platforms, crates, items (staff, boomerang, heart, **bomb, hammer**), the styles (boxing, muay
  thai, taekwondo, judo, wrestling, sumo, capoeira, specials, magic, ninjutsu), **signature
  styles**, **head gear**, health bars, colours, score, sound, slow-motion finish, knockout
  replay, reduced flashing, always on top, reset size, quit.
- **Picture background**: *Background → Picture* plus **Choose a picture…** (PNG/JPG/GIF/BMP/WEBP —
  any image on the PC) and **Picture brightness** (25/50/75/100%). The chosen file is copied to
  `%LOCALAPPDATA%\StickBrawl\pics\bg.*`, exposed through a second WebView2 virtual host
  (`brawlpics.local`), and the engine's `file:///` request is rewritten to that URL — Chromium
  refuses local files from an `https` page. The engine keeps the
  picture dark under a fixed veil so fighters, lines and crates stay readable; until it loads the
  plain background is drawn. In the Edge fallback the picture is not available.
- **Hand of God** — the left-click effect, default *Divine shockwave*. All four actions carry
  "divine" in their names (Divine shockwave / lightning / freeze / life / drag, then None).
  - *Divine shockwave*: the engine's own click blast (impact ring, crack, launch).
  - *Divine lightning*: a bolt drops on the click point and hits whoever is near it (9 damage and
    a launch), with flash, sparks, thunder sound and screen shake.
  - *Divine freeze*: an ice ring that encases nearby fighters in ice for 2.2 s.
  - *Divine life*: a green ring that heals every fighter near the click point by 3.5% of their
    health (never past the full bar).
  - *Divine drag*: the engine's own grab (`dragthrow`, `wallpaper/drag.js`) — press on a fighter to
    take hold of it, carry it with the pointer and release to drop or fling it; nothing here takes
    health, so a throw never decides a round.
  The lightning, the freeze and the life are injected by the wrapper (`src/ClickFx.cs`) through the
  engine's modules (`world.js`, `fx.js`, `moves.js`, `sound.js`) without touching `www/`.
- If WebView2 is missing, the same page is opened by **Microsoft Edge** in app mode (`--app`)
  with a tiny local static server on `127.0.0.1` (`src/WebServer.cs`).
- Settings are stored in `%APPDATA%\StickBrawl\settings.txt`; a startup line is logged to
  `%TEMP%\stickbrawl.log` (build stamp and executable path).

## Build
Requirements: Windows with .NET Framework 4.x (`csc.exe`), and either the WebView2 runtime
(installed with current Edge) or Microsoft Edge.

```
compila.bat          # csc.exe + copy the WebView2 DLLs next to the exe
```
or, from a shell:
```cmd
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /unsafe /win32icon:src\app.ico /out:StickBrawl.exe /r:lib\Microsoft.Web.WebView2.Core.dll /r:lib\Microsoft.Web.WebView2.WinForms.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
copy /y lib\*.dll .
```
`build.ps1` is the same build as a PowerShell script. `/codepage:65001` (and the UTF-8 BOM on the
`src/*.cs` files that contain Chinese/Japanese/Korean) is required so `csc.exe` reads the labels
correctly.

## Update
`updater.bat` downloads the `main` branch zip of this repository
(`codeload.github.com/An5675/stickman-brawl-wallpaper/zip/refs/heads/main`), copies it over the
current folder and runs `compila.bat`. If GitHub is unreachable it falls back to the LAN share
`\\192.168.10.52\Wallpaper\StickBrawl`.

## Engine sync

The engine files in `www/` are a verbatim copy of
[upstream `wallpaper/`](https://github.com/edwardlee23/stickman-brawl-wallpaper/tree/main/wallpaper)
at a given commit. To sync: clone/fetch upstream, run its tests (`node --test`), then copy
`wallpaper/*` over `www/`.

## Layout
| Path | What |
|---|---|
| `src/` | `Program.cs` (entry, single instance), `Shell.cs` (window, WebView2, menu, tray, dark menu renderer), `Options.cs` (settings), `Loc.cs` (six-language labels), `ClickFx.cs` (injected click effects), `WebServer.cs` (fallback server), `BuildStamp.cs` (written by `compila.bat`), `app.ico` |
| `lib/` | WebView2 SDK: `Microsoft.Web.WebView2.Core.dll`, `Microsoft.Web.WebView2.WinForms.dll`, `WebView2Loader.dll` (x64) |
| `www/` | the Stickman Brawl engine (HTML/JavaScript, MIT, by Edward Lee), unmodified |
| `compila.bat`, `updater.bat`, `build.ps1` | build and update scripts |

## License
The engine in `www/` is MIT licensed by Edward Lee (see `LICENSE`). The Windows wrapper is
released under the same MIT license.
