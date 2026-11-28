# Complete Guide to gEmuera Architecture & Internals

> **How to read this guide:** Each section opens with a plain-English explanation of *what that part of gEmuera does*, followed by the exact C# classes, Godot scenes, file paths, and architectural invariants verified directly in this repository (`gEmuera` on branch `dev`).

---

## 1. What gEmuera Is & High-Level Architecture

In plain English, **gEmuera** is a cross-platform (Android-first + Desktop) engine that runs Era text games (`.ERB` + `.CSV` + `resources/` + `sound/`) on phones and PCs.

Original desktop Emuera was built for Windows using **Windows Forms** and **GDI+**, which do not run on Android. gEmuera keeps the C# Era script interpreter and replaces the Windows-only display, input, audio, and file-UI layers with **Godot 4.7 Mono (C#)**. It uses **C# instead of GDScript** across the whole app so the Godot frontend can talk directly to the C# Emuera core with minimal friction and no language bridge overhead.

### The 4-Assembly Architecture

Rather than putting everything into one giant project, gEmuera splits its code into four clearly separated C# assemblies:

| Assembly | Project File | Targets | Dependencies | Role |
| --- | --- | --- | --- | --- |
| **`Emuera.CompatPack`** | `src/EmueraCompatPack/EmueraCompatPack.csproj` | `net8.0;net9.0` | None (pure C#) | SemVer (`1.0.0`) contract assembly defining `ICompatPack`, `CompatPackManifest`, `ISurfaceContribution`, `ICapabilityContribution`, `IInstructionVariantContribution`, and `compatpack.manifest.schema.json`. |
| **`Emuera`** (Facade) | `src/EmueraFacade/Emuera.csproj` | `net8.0` (Android: `net9.0`) | `Emuera.CompatPack` | Literal `AssemblyName=Emuera`, `Version=1.824.0.0` compatibility facade matching upstream external plugin ABI (`IPluginMethod`, `PluginManifestAbstract`) plus `[assembly: TypeForwardedTo]` shims (`CompatPackContractForwarding.cs`) for pre-split packs. |
| **`GEmuera.Core`** | `src/Core/GEmuera.Core.csproj` | `net8.0;net9.0` (Android: `net9.0`) | `Emuera.CompatPack` (**zero Godot dependency**) | Pure C# domain & platform-independent logic: CompatPack loader/composer/ALC sandbox, dialect catalog, session lifecycle (`LegacySessionFacade`, `SessionCoordinator`), audio state (`AudioV1Session`), UI math (`ContentScrollReconciliation`, `FontSizeScaling`, `WindowOrientationPolicy`), pixel surfaces, and contracts. |
| **`gemuera-c#`** (Godot Host) | `gemuera-c#.csproj` | `net8.0` (Android: `net9.0`) | `Godot.NET.Sdk/4.7.0`, `GEmuera.Core`, `Emuera`, `Emuera.CompatPack`, `SkiaSharp` `2.88.8`, `Microsoft.Data.Sqlite` `8.0.0`, `SQLitePCLRaw` `2.1.12` | Godot scenes/UI (`FirstWindow`, `EmueraMain`, `EmueraContent*`, `Panels/`, `GodotHost/`, `Shaders/`), the legacy Emuera interpreter (`scripts/Emuera/`), and the WinForms/GDI+ shim (`scripts/uEmuera/`). |

> **Why `GEmuera.Core` has zero Godot dependency:** Because it is pure C#, hundreds of fast xUnit tests (`GEmuera.Core.Tests`) can test CompatPack loading, ALC unloading, scroll math, and dialect rules in seconds without booting the Godot editor!

---

## 2. Repository Map

| Path | What Lives Here |
| --- | --- |
| `project.godot`, `gemuera-c#.csproj`, `gemuera-c#.sln`, `Directory.Build.props`, `export_presets.cfg`, `config.toml` | Godot 4.7 Mono project config, C# build settings, Android export preset (`com.godot.gemuera`, `arm64-v8a`), and default app config. |
| `scripts/` | Godot host scripts (`FirstWindow*.cs`, `EmueraMain.cs`, `EmueraThread.cs`, `EmueraContent*.cs`, `SpriteManager.cs`, `ColorMatrixGPU.cs`, `AnimatedWebpSpriteFrames.cs`, `GEmueraTheme.cs`, `MultiLanguage.cs`, `GenericUtils*.cs`). |
| `scripts/Emuera/` | The C# Era interpreter: `GameProc/` (loader, parser, execution loop, lazy loading), `GameData/` (variables, expressions, built-in methods), `GameView/` (`EmueraConsole`, `HtmlManager`, display parts), `Content/` (G-surfaces, sprites, fonts), `Compatibility/` (`CompatPackHost`), `Config/`, `Sub/`. |
| `scripts/GodotHost/` | Godot host helpers: `LegacySessionBackend.cs`, `FirstPartyPackBootstrap.cs`, `ScreenOrientationSettings.cs`, `AndroidWindowOrientationController.cs`. |
| `scripts/Panels/` | Mobile & desktop UI overlays: `VirtualMouse.cs`, `Inputpad.cs`, `QuickButtons.cs`, `QuickFloatingWindow.cs`, `Scalepad.cs`, `OptionWindow*.cs`, `SafeAreaApplicator.cs`. |
| `scripts/uEmuera/` | Lightweight WinForms / `System.Drawing` / `Media` compatibility shim so upstream Emuera code runs on Godot without Windows DLLs. |
| `scripts/Diagnostics/` & `scripts/LegacyRunner/` | Structured log router/sinks and headless test runner scene controller. |
| `scripts/Shaders/` | GPU shaders: `color_matrix.gdshader`, `color_matrix_composit.gdshader`, `health_bar.gdshader`. |
| `src/` | Pure C# modular libraries: `Core/`, `EmueraCompatPack/`, `EmueraFacade/`. |
| `packs/` | All 5 first-party CompatPacks (`pack.gemuera.{v18,megaten,erablue,erafl,snake}`) + `CommunityPackTemplate/` + `packs/README.md`. |
| `assets/` | Godot scenes (`first_window.tscn`, `main.tscn`, `mouse.tscn`, `legacy_runner.tscn`), themes (`gemuera_theme.tres`), fonts, localization files (`assets/lang/*.txt`), and `assets/text/pack-profile-map.json`. |
| `tests/` | `tests/xUnitTest/` (`GEmuera.Core.Tests`, `EmueraFacade.Tests`, `EmueraPluginAbi.Tests`, + 9 CompatPack fixtures/probes) and `tests/GDUnit4Test/` (Godot scene tests). |
| `tools/` | Build, gate, smoke, and CI tooling (`compat-pack/`, `dialect-inventory/`, `legacy-runner/`, `core-contracts/`, `doc-guards/`, `governance/`, `ci/powershell-shim.sh`). |
| `docs/` & `governance/` | Architecture specs (`docs/designs/`), standards (`FILE_STANDARD.md`, `logging-convention.md`, `compat-pack-release-gates.md`), this handbook (`docs/guide/`), and task evolution logs (`governance/evolution-log/`). |
| `addons/` | `gdUnit4` (v6.1.3) for Godot testing and `markdownlabel` (v2.0.0) for in-app Markdown rendering. |

---

## 3. Startup & Scene Lifecycle

In plain English, launching a game in gEmuera moves through two Godot scenes: **the Launcher (`FirstWindow`)** where you pick a game and its CompatPack, and **the Game Screen (`EmueraMain`)** where the Era interpreter runs on a background thread while Godot draws the console.

```text
  Godot Boot (project.godot)
     │  • Autoload: AndroidWindowOrientationController
     │  • Renderer: gl_compatibility (mobile-friendly)
     ▼
  first_window.tscn  (scripts/FirstWindow.cs + partials)
     │  • Applies FPS / VSync / Resolution / Dark Theme / Diagnostics Logging
     │  • Android: requests storage permissions & ensures /storage/emulated/0/emuera
     │  • FirstPartyPackBootstrap.EnsureInstalled() extracts bundled packs
     │  • ScanGames() lists games & lets user pick per-game CompatPacks
     │  • Writes GEMUERA_COMPAT_PACKS & switches scene to main.tscn
     ▼
  main.tscn  (scripts/EmueraMain.cs)
     │  • Resolves CompatPackSession via CompatPackHost.ConfigureForLaunch()
     │  • Binds CompatibilityPlan to Program.ConfigureCompatibilityPlan()
     │  • Starts EmueraThread (background worker)
     ▼
  EmueraThread  (scripts/EmueraThread.cs)
     │  • Calls Program.Main() -> EmueraConsole.Initialize() -> Process.InitializeAsync()
     │  • Loads CSV -> ERH -> ERB (or lazy-loading index)
     │  • Enters Process.DoScript() / Process.runScriptProc() main loop
     └─► Marshals display, input, audio & sprite updates to Godot Main Thread
```

### Key Entry Points
- **`FirstWindow._Ready()`** (`scripts/FirstWindow.cs`): Initializes settings, logging, permissions, 3-tab launcher UI (`Game`, `Diagnostics`, `Manual`), first-party pack extraction, and game directory scanning (default Android library: `/storage/emulated/0/emuera`).
- **`EmueraMain`** (`scripts/EmueraMain.cs`): Hosts `EmueraContent`, `VirtualMouse`, `Inputpad`, `QuickButtons`, `Scalepad`, `OptionWindow`, and manages clean session teardown (`StopLegacySession()` on Back/Restart/Exit).
- **`EmueraThread`** (`scripts/EmueraThread.cs`): Owns the background worker thread running the Era script engine so long script loops never freeze Godot's UI thread.

---

## 4. Threading, Synchronization & Session Teardown

In plain English, **Era scripts expect to pause mid-function when waiting for a click (`INPUT` / `WAIT`), whereas Godot must keep redrawing the screen 60 times a second**. gEmuera solves this with a strict **two-thread architecture**:

1. **Worker Thread (`EmueraThread`)**: Runs the Era interpreter (`Process.runScriptProc()`).
   - When the script needs to update the UI, play audio, or build a texture, it enqueues a delegate into `GenericUtils` (a bounded lock-free/ring queue) instead of touching Godot nodes directly.
   - When the script hits `WAIT` or `INPUT`, the worker thread sleeps on an `AutoResetEvent` (`inputEvent`) waiting for a single-slot `PendingInput` from the UI thread.
2. **Godot Main Thread (`_Process`)**:
   - Drains queued UI actions under strict per-frame budgets (**128 actions / 9ms on Android**, **96 actions / 7ms on Desktop**) so heavy `PRINT` bursts stay smooth and responsive.
   - Handles touch/mouse clicks, virtual mouse, keyboard/IME input, GPU shaders, and offscreen SubViewport compositing (used for GPU `ColorMatrix` and `GDRAWTEXT`).

### Clean Session Teardown (P0 Invariant)
When you return to the launcher, restart, or exit (`EmueraMain._ExitTree()` -> `StopLegacySession()` in `scripts/EmueraMain.cs`):
1. `EmueraThread.End()` sets `running = false`, wakes `inputEvent`, and waits up to 2000ms for quiescence.
2. `LegacySessionBackend.StopLegacyBaselineAsync()` unconditionally runs—**even if `IsRunning` is already false** (a guarded invariant checked by `Test-CompatPackLifecycle.ps1`)—clearing `CompatibilityPlan`, disposing the `CompatPackSession` (nulling the static reference *before* calling `Dispose()` so pack ALCs unload cleanly), and resetting `GenericUtils.ResetAudioV1()`.

---

## 5. Inside the ERB Engine

The interpreter lives under `scripts/Emuera/`:

### Loading & Parsing (`GameProc/` & `Sub/`)
1. **`HeaderFileLoader`** (`GameProc/HeaderFileLoader.cs`): Parses `.ERH` files (`#DEFINE` macros, global `#DIM`/`#DIMS` variables).
2. **`ErbLoader`** (`GameProc/ErbLoader.cs`): Discovers `.ERB` files (loading `#`-prefixed directories first via `CollectHashDirectories`), tokenizes with `LexicalAnalyzer` (`Sub/LexicalAnalyzer.cs`), builds logical statements with `LogicalLineParser` (`GameProc/LogicalLineParser.cs`), registers labels in `LabelDictionary` (`GameProc/LabelDictionary.cs`), and validates syntax.
3. **Lazy Loading (`GameProc/Process.LazyLoading.cs`)**: For huge games (thousands of `.ERB` files), gEmuera caches a function-to-file index in `lazyloading.bin` / `lazyloadingfiles.bin` (magic `0x4C415A59`, v4 format storing both file length and mtime so edited files invalidate reliably). Calling an unloaded `@FUNCTION` triggers `TryLazyLoadErb(functionName)` on demand.

### Execution & Expressions (`GameProc/` & `GameData/`)
- **`Process.runScriptProc()`** (`GameProc/Process.ScriptProc.cs`): Steps line-by-line, checks for infinite loops every 10,000 lines, lazily parses instruction arguments (`ArgumentParser.SetArgumentTo`), and dispatches to `FunctionIdentifier` / `Instruction` (`GameProc/Function/`).
- **`ExpressionParser` & `ExpressionMediator`** (`GameData/Expression/`): Compiles expressions into `IOperandTerm` trees (`FunctionMethodTerm`, `UserDefinedMethodTerm`, `OperatorMethod`, `SafeArithmetic`).
- **Built-in methods**: Organized by domain in `GameData/Function/Creator.Method.*.cs` (`Array`, `Csv`, `DT`, `Map`, `Math`, `PresetErd`, `Sql`, `Xml`), backed by `RuntimeDataStore.cs`.

### `LOCAL` / `LOCALS` / `LOCALF` Persistence vs `ARG` Isolation
Matching upstream Emuera semantics (`scripts/Emuera/GameData/Variable/VariableToken.cs` & `GameProc/ExecutionContext.cs`):
- **`LOCAL`, `LOCALS`, and `LOCALF`** resolve to `FallbackArray()`—the persistent array owned by that `@FUNCTION`'s `LocalVariableToken` in `VariableLocal.localVarTokens`. Their values **persist across calls** to the same function.
- **`ARG`, `ARGS`, and `ARGF`** resolve to the active `ExecutionContext` on `ProcessState.contextStack`, giving every recursive call its own isolated parameter arrays.
- Lookups are cached against a monotonic `ProcessState.ContextStackGeneration` counter so hot loops stay fast.

---

## 6. Console, Hybrid Rendering, HTML & Graphics

In plain English, **rendering hundreds of styled text lines, clickable buttons, sprites, and floating HTML `<div>` panels on a phone GPU is the hardest performance problem in gEmuera**. gEmuera solves it with a **hybrid renderer**:

### Console Data Model (`scripts/Emuera/GameView/`)
- `EmueraConsole` holds `DisplayLineList` (`ConsoleDisplayLine[]`).
- Each `ConsoleDisplayLine` contains `ConsoleButtonString[]` buttons, each composed of `AConsoleDisplayPart[]`:
  - `ConsoleStyledString` (text + color/font/style)
  - `ConsoleImagePart` (sprites, flip, `ColorMatrix` tinting)
  - `ConsoleShapePart` (rectangles/bars, spacers)
  - `ConsoleDivPart` (EMEE `<div>` boxes with nested child lines and `depth`)
- `HtmlManager` (`HtmlManager.cs`, `HtmlManager.DisplayHtml.cs`) parses `HTML_PRINT` strings into these display parts.

### Hybrid Canvas + Control Renderer (`scripts/EmueraContent*.cs`)
- **Fast Canvas path (`EmueraContent.Canvas.cs`)**: Normal lines (styled text, vector shapes, plain sprites) are drawn directly onto a custom `ConsoleRenderSurface` `_Draw()` Control with per-line hitboxes (`canvasLineButtonHits`). This avoids creating thousands of Godot UI nodes!
- **Control fallback for `<div>` & special images**: Rows containing `ConsoleDivPart` automatically fall back to Godot `Control` node trees (`lineControls`) to preserve clipping, negative-Y positioning, and cross-line z-order stacking (critical for `eraFL`). Images with `ColorMatrix`, animation, or special positioning use hybrid `EmueraImage` overlays.
- **HTML Geometry (`EmueraContent.HtmlGeometry.cs`)**: Translates Emuera's bottom-origin `MOUSEY`/`CLIENTHEIGHT` coordinate system and maps HTML `depth` to Godot `ZIndex`.
- **Safe Runtime Font Sizing (`EmueraContent.FontSize.cs`)**: Separates core font size (`8..48`) from viewport zoom (`SetContentScale`) and defers font-cache rebuilds to idle frames (`!EmueraThread.instance.Running()`).
- **Viewport & Scroll Reconciliation (`EmueraContent.Viewport.cs`)**: Debounces rotation, safe-area, and resize events into `ApplyViewportLayoutDeferred()`, refreshing Godot 4.7's `ScrollContainer` minimum-size cache and reconciling scroll offsets via pure-Core `ContentScrollReconciliation`.

### GPU Shaders, Memory Budgets & Android Graphics
- **`ColorMatrixGPU`** (`scripts/ColorMatrixGPU.cs`): LRU-caches up to 128 `ShaderMaterial`s using `color_matrix.gdshader` and `color_matrix_composit.gdshader`.
- **`SpriteManager`** (`scripts/SpriteManager.cs`): Enforces strict texture caches (**160 MiB / 384 entries on Mobile**, **512 MiB / 1536 entries on Desktop**) with async decode workers and per-frame GPU upload budgets (2/frame mobile, 6/frame desktop).
- **Android >4096px Atlas Cropping (`EmueraContent.AndroidSpriteAnime.cs`)**: Large Era sprite sheets (up to 8192px) exceed mobile GPU texture limits; gEmuera crops sub-regions on CPU into bounded `ImageTexture`s (32 MiB budget).
- **Animated WebP (`AnimatedWebpSpriteFrames.cs`)**: Decodes animated WebP frames on background threads via **SkiaSharp**, uploading RGBA8 frames under a 64 MiB (mobile) / 256 MiB (desktop) budget.
- **G-Surfaces & WinForms Shim (`scripts/Emuera/Content/` & `scripts/uEmuera/`)**: `AppContents` and `GraphicsImage` back `GCREATE`/`GDRAWG` with thread-synchronized `Godot.Image` buffers, while `scripts/uEmuera/` provides drop-in `System.Drawing` / `System.Windows.Forms` replacements.

---

## 7. Mobile UX, Input Panels, Audio & Localization

- **Touch & Input Panels (`scripts/Panels/`)**:
  - **`VirtualMouse`** (`VirtualMouse.cs`, `mouse.tscn`, Layer 90): Floating mouse cursor + touchpad with L/R/M buttons, hold support for `GETKEY`, and scroll wheel drag.
  - **`Inputpad`** (`Inputpad.cs`, ZIndex 96): Mobile text/number input bar that polls IME keyboard height every 100ms to stay above the on-screen keyboard.
  - **`QuickButtons`** (`QuickButtons.cs`): Customizable quick-action bar with inertia scrolling, resize handle, and desktop floating window mode (`QuickFloatingWindow.cs`).
  - **`Scalepad`** (`Scalepad.cs`, ZIndex 95): Viewport zoom slider (`1:1` and `AutoFit` presets).
  - **`OptionWindow`** (`OptionWindow.cs`, `OptionWindow.EmueraConfig.cs`): In-game settings popup (font size, quick bar, virtual mouse, pinch-zoom, VSync, landscape lock, max visible lines, padding, FPS, language, and live `emuera.config` editing).
  - **`SafeAreaApplicator`** (`SafeAreaApplicator.cs`) & **`ScreenOrientationSettings`** (`scripts/GodotHost/ScreenOrientationSettings.cs`): Notch/cutout insets and landscape-lock (`SensorLandscape` vs `Sensor`) persisted in `user://settings.cfg`.
- **Theme & Localization**:
  - **`GEmueraTheme`** (`scripts/GEmueraTheme.cs`): Dark-modern theme (`#14161D` background, `#1E222B` surface, `#6C8CFF` accent) with zero content-margin injection on game buttons so click hitboxes remain exact.
  - **`MultiLanguage`** (`scripts/MultiLanguage.cs`, `assets/lang/`): Supports `zh_cn.txt`, `en_us.txt`, `jp.txt`, and `default.txt` with live UI refresh.
- **Audio Stack**:
  - `EmueraContent.Audio.cs`: Single `bgmPlayer` + pooled `soundPlayers` (`AudioStreamPlayer`) with an LRU `AudioStream` cache (32 MiB mobile / 96 MiB desktop) and async BGM loading.
  - `GenericUtils.Audio.cs` & `GenericUtils.AudioV1.cs`: 10 SFX channels + 1 BGM channel bridged to Core's `AudioV1Session` (`AUDIO_*` built-ins).

---

## 8. The CompatPack & Dialect System

In plain English, **different Era games were built for slightly different forks of Emuera**. Instead of hardcoding dozens of messy `if (isSnake)` / `if (isEraFL)` branches inside the core engine, gEmuera keeps **one clean baseline (`v24pure`: `Emuera1824+v24+EMv18+EEv55`, 561 instructions / 266 functions)** and ships all dialect differences as installable **CompatPacks**.

*(On 2026-11-07, all 5 legacy built-in dialect profiles were retired into first-party data packs — "P-D module retirement".)*

### First-Party CompatPacks (`packs/`)

All 5 official packs are **manifest-only data packs** (an assembly embedding `compatpack.manifest.json` with no custom C# entrypoint class), mapped via `assets/text/pack-profile-map.json`:

| Pack ID | Purpose & Key Changes |
| --- | --- |
| **`pack.gemuera.v18`** | Pure-hide pack for classic Emuera 1824+v18 games: hides post-v18 v24 instructions and functions (`VARI`, `VARS`, `PLAYBGM`, `DT_*`, `MAP_*`, `XML_*`, `CALLSHARP`, etc.). Manifest generated by `Generate-V18PackManifest`. |
| **`pack.gemuera.megaten`** | Zero surface delta; enables 5 runtime capabilities (`startup.continue-after-fault.v1`, `parser.label-lookup-case.v1`, `parser.ref-out-name.v1`, `parser.private-system-shadow.v1`, `ui.html-rgb-zero-alpha.v1`). |
| **`pack.gemuera.erablue`** | Adds `SETANIMETIMER` instruction + `startup.continue-after-fault.v1`. |
| **`pack.gemuera.erafl`** | Adds `SETANIMETIMER` + 10 capabilities (`arith.safe-arithmetic-guard.v1`, `datatable.xml-leading-bom.v1`, `declare.out-keyword.v1`, `display.dynamic-map-transaction.v1`, `display.extended-history.v1`, `input.*`, `markup.font-extended-attributes.v1`, `type.float-literals.v1`). |
| **`pack.gemuera.snake`** | Largest pack (`v1.2.0`, `contractAbi 1.1`): +22 instructions (`CALLSTR`, `SETIMAGELAYER*`, `HTML_PRINTC/LC`, `TINPUTNF*`, etc.), +93 functions (Skiav17.2 aligned: `AUDIO_*`, `SQL_*`, `G_POLYGON_*`, `EVAL*`, `SIN/COS/TAN`, `EXIST_IN_CSV/ERD`, etc.), 20 capabilities (including full `type.float-system.v1`), and `FOR`/`SETBGIMAGE` Snake instruction variants. |
| **`community.template`** | Starter template (`packs/CommunityPackTemplate/`) for community pack authors. |

### Safety, Isolation & Installation
- **Fail-Closed Validation**: Every pack manifest is validated against `compatpack.manifest.schema.json` (checking `packId`, `packVersion`, `contractAbi`, `engineApi`, and `baseSurfaceHash` whenever `surface` or `variantSelections` is non-empty). Any error rejects the pack and falls back cleanly to `v24pure`.
- **ALC Sandbox (`CompatPackLoadContext`)**: Each pack loads inside its own collectible `AssemblyLoadContext` under a strict **one-pack-per-directory** rule (`<installRoot>/<packId>/<packId>.dll`). Only `Emuera.CompatPack`, `Emuera` facade, BCL, and the pack's own declared dependency closure can resolve (`GEmuera.Core` is blocked).
- **Install Roots**:
  - **Desktop**: `<executableDir>/compat_packs/<packId>/<packId>.dll` (or `res://compat_packs/` in editor).
  - **Android**: `/storage/emulated/0/emuera/packs/<packId>/<packId>.dll`.
- **First-Party Auto-Bootstrap**: `export_presets.cfg` bundles `compat_packs/*/*.dll` inside the APK. On startup, `FirstPartyPackBootstrap.EnsureInstalled()` extracts them to the install root and tracks SHA-256 hashes in `.first-party-packs.json` so unmodified built-in packs auto-upgrade while user-customized packs are preserved.
- **Packs vs Plugins**: CompatPacks alter *engine dialects*; game-side C# plugins (`<game>/Plugins/*.dll` called via `CALLSHARP`) are completely separate and loaded by `PluginManager`.

---

## 9. Building, Android APK Export & GitHub Actions CI

### Local Desktop Build
1. Stage the 5 first-party packs (required before export or release gates):
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/compat-pack/Build-FirstPartyPacks.ps1
   ```
2. Compile C# via Godot 4.7 Mono headless (preferred over bare `dotnet build` because of `Godot.NET.Sdk`):
   ```bash
   Godot_v4.7-stable_mono_win64_console.exe --headless --path . --build-solutions --quit
   ```
   *(Verify `.godot/mono/temp/bin/Debug/gemuera-c#.dll` updated; headless Godot 4.7 can hang/segfault during final shutdown after compilation has already succeeded.)*

### GitHub Actions Android APK Pipeline (`.github/workflows/build-apk.yml`)
Every push to `dev` (or manual `workflow_dispatch`) builds a signed `arm64-v8a` Android APK on `ubuntu-latest`:
1. Installs **.NET 8.0 + 9.0**, **Temurin JDK 17**, and caches **Godot 4.7-stable Mono** + Android export templates.
2. Stamps `version/code` (`1400 + git commit count`) and `version/name` (`1.10.0-gemuera.<CODE>`) into `export_presets.cfg`.
3. Configures signing from repository secrets (`GEMUERA_KEYSTORE_*`), or bootstraps a fresh keystore artifact if unset.
4. **Linux `.aar` Extraction Shim (`tools/ci/powershell-shim.sh`)**: `gemuera-c#.csproj` uses a PowerShell target to unpack `libe_sqlite3.so` from `SQLitePCLRaw.lib.e_sqlite3.android` `.aar` archives, which fails under Linux `pwsh`. CI installs `powershell-shim.sh` to `/usr/local/bin/powershell`, intercepting `.aar` extraction with Python's `zipfile` while delegating all other calls to `pwsh`.
5. Runs `Build-FirstPartyPacks.ps1` under `pwsh` so all 5 `compat_packs/*/*.dll` files are staged into the APK.
6. Exports `build/gemuera.apk` via Godot headless—intentionally ignoring Godot 4.7's known post-export mono-finalizer segfault and gating strictly on `[ -f build/gemuera.apk ]`, followed by `apksigner verify --print-certs` and uploading `gemuera-debug-apk`.

---

## 10. Testing, Quality Gates, Diagnostics & Governance

### Automated Test Suites & Smokes
- **xUnit Suites (`tests/xUnitTest/`)**:
  - `GEmuera.Core.Tests` — Core contracts, CompatPack composition/loader/ALC reclamation & isolation, bundle installer, first-party pack equivalence, community pack template, and pure host parsers.
  - `EmueraFacade.Tests` — Manifest parsing and frozen public API check (`CompatPackPublicApi.v1.0.txt`).
  - `EmueraPluginAbi.Tests` — Upstream `Emuera` 1.824.0.0 ABI & `TypeForwardedTo` verification.
- **GDUnit4 (`tests/GDUnit4Test/`)**: Godot scene regression tests (`PrototypeHostRegressionTest.gd`, `GodotScrollRangeBehaviorTest.gd`).
- **Three Dialect Contract Smokes**:
  - `tools/dialect-inventory/LegacyDialectSurfaceSmoke` (verifies surface closure with real `v18`/`erafl`/`snake` pack DLLs)
  - `tools/dialect-inventory/LegacyDialectRuntimeSmoke` (verifies `v24MergedInstructions=561; v24Functions=266`)
  - `tools/core-contracts/CoreContractSmoke`
- **Headless Legacy Runner (`tools/legacy-runner/Invoke-LegacyRunner.ps1`)**: Runs `legacy_runner.tscn` headlessly to verify startup, display, replay, settlement, trace, and session-cycle isolation.
- **Static & Release Gates (`tools/compat-pack/`)**:
  - `Test-CompatPackLifecycle.ps1` — Static P0 guard checking session teardown, plan cleanup, and absence of process-wide static projections.
  - `Test-CompatPackReleaseGate.ps1` — Full desktop gate (pack staging + 3 xUnit suites + 3 smokes + lifecycle guard), `-SelfTest` (10 synthetic cases), and Android + 6-game evidence verification (`eramaou`, `eramegaten`, `erablue`, `erafl`, `eraocg2`, `eratohok`).
  - `tools/doc-guards/Invoke-DocGuard.ps1` — Static integrity guard for `docs/NewFrameworkDesign/`.

### Diagnostics, File Standards & Governance
- **Structured Logging (`docs/logging-convention.md`)**: Single-line `Component: Object -> Result (k=v)` format via `GenericUtils.*` -> `DiagnosticLogRouter` -> `DiagnosticLogSinks`.
- **File Size & Split Standard (`docs/FILE_STANDARD.md`)**: New C# files target <= 600 lines (soft 800, hard 1500); existing > 2000-line files are decrease-only; split using Mode A partial classes (`Type.Feature.cs`) and always check the 6 path-pinning mechanisms before renaming or moving files.
- **Self-Evolution Governance (`governance/README.md`, `governance/evolution-log/`)**: Every landed engineering task appends a structured 6-section evolution log (goal/results, key decisions & why, `[实测]`/`[静态]`/`[未验证]` verification, AI self-review, concrete actions, and prioritized backlog) so lessons graduate from logs -> prompt patterns -> `AGENTS.md` -> automated gates.
