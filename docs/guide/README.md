# gEmuera & Era Games Comprehensive Documentation

Welcome to the comprehensive English handbook for **gEmuera** and **Era game programming**. This documentation is written to be approachable for newcomers and non-programmers—opening each topic with a plain-English mental model—while remaining technically complete and directly grounded in primary engine documentation and the live `gEmuera` codebase.

---

## Handbook Chapters

1. **[Era Games Programming Guide](era-programming-guide.md)**
   A complete reference to how Era games (`eramaker`, `Emuera`, and `Emuera.EM + EE`) are structured and programmed:
   - Engine history and dialect families (`eramaker` -> `Emuera 1824` -> `+v24` -> `EM/EE` -> `Snake` / mobile ports)
   - Folder anatomy (`CSV/`, `ERB/`, `resources/`, `sound/`, `sav/`, `emuera.config`, `_fixed.config`, `_Replace.csv`, `_Rename.csv`)
   - File encoding, comments, line continuation, conditional compilation, and macros
   - The core game loop state machine (`BEGIN TITLE` / `FIRST` / `SHOP` / `TRAIN` / `AFTERTRAIN` / `ABLUP` / `TURNEND`)
   - Variables, character arrays, function-local persistence (`LOCAL`/`LOCALS`), and `#DIM`/`#DIMS`
   - Expressions, string interpolation (`PRINTFORM`), and the full `PRINT` family
   - Control flow (`IF`, `SIF`, `SELECTCASE`, loops, `CALL`/`JUMP`, `#FUNCTION`/`#FUNCTIONS`)
   - Input, console styling, `HTML_PRINT` (including EMEE `<div>`), sprites/graphics (`G*`/`SPRITE*`/`CBG*`), and audio
   - Save/load persistence, modern EMEE extensions (`DataTable`, `Map`, `XML`, `Regex`, `ERD`), and the top 10 pitfalls for coders and translators

2. **[gEmuera Architecture & Internals Guide](gemuera-architecture-guide.md)**
   A complete engineering guide to how **gEmuera** itself works under the hood:
   - High-level architecture (Godot 4.7 Mono + C# across 4 assemblies: `Emuera.CompatPack`, `Emuera`, `GEmuera.Core`, `gemuera-c#`)
   - Full repository map (`scripts/`, `src/`, `packs/`, `assets/`, `tests/`, `tools/`, `docs/`, `governance/`)
   - Startup and scene lifecycle (`FirstWindow` launcher -> `EmueraMain` -> `EmueraThread` -> `Program.Main` -> `Process`)
   - Two-thread synchronization model, frame budgets, offscreen GPU shaders, and clean session teardown
   - Inside the ERB engine (parsing, lazy loading v4 cache, expression evaluation, `LOCAL`/`LOCALS`/`LOCALF` persistence vs `ARG` recursion isolation)
   - Hybrid Canvas + Control rendering, HTML geometry, `SpriteManager` memory budgets, Android atlas cropping, SkiaSharp animated WebP, and the `uEmuera` WinForms/GDI+ shim
   - Mobile UX panels (`VirtualMouse`, `Inputpad`, `QuickButtons`, `Scalepad`, `OptionWindow`), audio stack, themes, and localization
   - The **CompatPack** dialect system (single `v24pure` baseline, all 5 first-party packs, ALC isolation, desktop & Android installation)
   - Building, Android APK export, GitHub Actions CI, test suites, release gates, diagnostics, and governance

---

## Plain-English Quick Glossary

| Term | Plain-English Meaning |
| --- | --- |
| **Era game** | A Japanese text-based simulation / RPG / life-sim game driven by menus, stats, and branching dialogue (examples: eraTW, eraBlue Resort, eraMegaten, eraFL). |
| **eramaker** | The original Windows engine that invented the Era format (`.ERB` scripts + `.CSV` data tables). |
| **Emuera** | The modern open-source Windows successor to eramaker, adding 64-bit numbers, custom variables, HTML formatting, sprites, and faster execution. |
| **EM / EE (`v24`)** | Community extensions (`Emuera.EM` + `Emuera.EE`) built on top of Emuera 1824+v24, adding audio, `<div>` layouts, DataTables, Maps, XML, Regex, and ERD named indices. |
| **ERB / ERH / CSV** | The three core file types of an Era game: **CSV** defines data tables and characters, **ERH** defines shared headers/variables/macros, and **ERB** contains the actual game scripts. |
| **gEmuera** | This project: a cross-platform (Android-first + Desktop) port of Emuera built with **Godot 4.7 (C#)**, replacing Windows-only UI/GDI+ with Godot rendering and mobile touch controls. |
| **CompatPack** | An installable compatibility package (`.dll` with an embedded `compatpack.manifest.json`) that lets gEmuera's single `v24pure` core accurately run games written for other Era engine dialects (`v18`, `snake`, `erafl`, `erablue`, `megaten`). |
| **ALC (`AssemblyLoadContext`)** | A .NET sandbox that loads each CompatPack in isolation and cleanly unloads it when you close or switch games. |

---

## Authoritative Normative Specifications in This Repo

This handbook explains and connects the full system, while the documents below remain the **authoritative normative specifications** for contributors and AI agents:

- [AGENTS.md](../../AGENTS.md) — Primary onboarding rules, build/verification policy, and governance requirements (Chinese).
- [readme/README_en.md](../../readme/README_en.md) — Concise English project overview.
- [packs/README.md](../../packs/README.md) — Official CompatPack authoring, installation, and packaging guide.
- [docs/designs/compat-pack-interface.md](../designs/compat-pack-interface.md) — CompatPack ABI and architecture specification.
- [docs/compat-pack-release-gates.md](../compat-pack-release-gates.md) — Automated desktop, Android, and 6-game release gate checklist.
- [docs/ERB_API_DESIGN.md](../ERB_API_DESIGN.md) — ERB interpreter API extension design.
- [docs/FILE_STANDARD.md](../FILE_STANDARD.md) — C# file size limits, partial-class split rules, and path-pinning constraints.
- [docs/logging-convention.md](../logging-convention.md) — Unified structured logging convention.
- [governance/README.md](../../governance/README.md) — Evolution log and self-improvement workflow.
