# gEmuera User Manual

Welcome to **gEmuera**, a cross-platform Emuera engine for Android and desktop built with Godot 4.7.

---

## 1. Adding Games

- **Android:** Place each Era game folder (containing `ERB/` and `CSV/`) inside `/storage/emulated/0/emuera/`.
  - Grant **All files access** when prompted so gEmuera can read your games and saves.
  - Return to the app after granting permission; your games are scanned automatically.
- **Desktop:** Place games inside the `emuera/` folder next to the executable, or click **Browse** to pick any game folder directly.

## 2. Compatibility Packs (CompatPacks)

gEmuera runs a unified **Emuera 1824 + v24 + EM + EE** baseline (`v24pure`). Games that rely on other engine forks can enable a compatibility pack per game in the **Compatibility Settings** drawer:

- **`pack.gemuera.snake`** — Snake / lazyloading fork extensions (floating-point `DIMF`/`LOCALF`, SQL, extra image layers).
- **`pack.gemuera.erafl`** — eraFL layout, safe arithmetic, and extended font/input rules.
- **`pack.gemuera.erablue`** — eraBlue Resort compatibility (`SETANIMETIMER`, fault continuation).
- **`pack.gemuera.megaten`** — eraMegaten compatibility (case-insensitive label lookup, `REF`/`OUT` naming).
- **`pack.gemuera.v18`** — Classic Emuera 1824+v18 surface.

If you are unsure which pack a game needs, leave all packs unchecked first to run on the default `v24pure` baseline.

## 3. In-Game Controls

- **Tap** clickable `[number]` buttons or HTML buttons directly to interact.
- **Top-right Menu Button** opens quick actions:
  - **Options** — Font size, landscape lock (Android), quick bar, virtual mouse, pinch-zoom, V-Sync, FPS, language, and `emuera.config`.
  - **Input** — Opens the mobile text/number input bar above your on-screen keyboard.
  - **Quick** — Opens the customizable quick-action button bar (can be docked left/right or floated).
  - **Scale** — Zoom the game view (`Fit` or `1:1`).
  - **Virtual Mouse** — Floating touchpad & cursor for games that require hover tooltips or right-click.
  - **Save Log / Title / Reload / Back to Menu** — Manage the current game session.

## 4. Troubleshooting

- **Game fails to start or shows script errors:** Try enabling the matching Compatibility Pack for that game in the launcher.
- **Text looks too small or wide:** Open **Options** -> adjust **Font Size**, **Left/Right Padding** (Android), or use **Scale** -> **Fit**.
- **Screen rotation issues on Android:** Toggle **Lock Landscape** in **Options** to lock the app in landscape mode.
- **Exporting logs:** Open the **Debug / Logs** tab in the launcher to export a diagnostic log or package.
