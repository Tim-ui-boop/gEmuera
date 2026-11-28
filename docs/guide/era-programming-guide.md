# Complete Guide to Era Games Programming (`eramaker` / `Emuera` / `EMEE`)

> **How to read this guide:** Every section begins with a plain-English overview of *what the feature does and why it exists*, followed by exact syntax, examples, and engine rules verified against the official offline Emuera/eramaker/EMEE documentation (`eradoc`) and real-world Era games (`eraTW`, `eraBlue Resort`).

---

## 1. What Era Games Are & Engine Lineage

In plain English, an **Era game** is a Japanese text-based simulation, RPG, or life-sim game. Instead of 3D worlds, the game displays styled text, clickable menu buttons, status bars, and optional 2D sprites in a scrolling console window. You play by clicking buttons or typing numbers/commands, and the game updates character stats, relationships, inventory, and story flags.

All Era games are written in a custom scripting language often called **ERA BASIC** (stored in `.ERB` script files, `.ERH` header files, and `.CSV` data tables). Over the years, the engine running these games evolved through several generations:

| Generation | Engine | What Changed |
| --- | --- | --- |
| **1st Gen** | **eramaker** (original by Circle Baku) | 32-bit signed integers, Shift-JIS text only, flat `CSV/` + `ERB/` folders, max 100 character templates (`Chara00.csv`–`Chara99.csv`), fixed array sizes, no custom variables, no HTML or sprites. |
| **2nd Gen** | **Emuera (up to 1.824)** | Open-source C#/.NET rewrite and massive superset: 64-bit signed integers, unlimited characters, `VariableSize.csv`, `.ERH` headers, `#DIM`/`#DIMS` custom variables (1D–3D), `#FUNCTION`/`#FUNCTIONS` expression functions, `FOR`/`WHILE`/`DO`/`SELECTCASE`, `TRY*`/`*FORM`, `HTML_PRINT`, `resources/` sprites, `G*`/`SPRITE*`/`CBG*` graphics, binary/UTF-8 saves, and debug mode. |
| **3rd Gen** | **Emuera Private (`1824+v1` .. `+v24`)** | Community maintenance base after original Emuera stopped updating. Adds bugfixes, performance improvements, and compatibility tweaks. |
| **4th Gen** | **Emuera.EM + EE (`1824+v24+EMv18+EEv55+`)** | The modern standard for large Era games. Adds `HTML_PRINT` `<div>` layouts, `px` coordinates, audio (`PLAYSOUND`/`PLAYBGM`), `DataTable` (`DT_*`), `Map` (`MAP_*`), `XML` (`XML_*`), Regex, `ERD` named indices, `.als` aliases, `GCREATEFROMFILE`, WebP/animated sprites, and `CALLSHARP` C# plugins. |
| **5th Gen** | **Community Forks & Mobile Ports** | **Snake / lazyloading** (lazy ERB loading, floating-point `DIMF`/`LOCALF`/`FUNCTIONF`, SQL/Skia extensions), **uEmuera** (Unity), **XEmuera** (Xamarin/SkiaSharp), and **gEmuera** (Godot 4.7 + C# with modular CompatPacks). |

---

## 2. Anatomy of an Era Game Folder

Every Era game lives in a self-contained folder. At minimum, a valid game needs an `ERB/` folder (scripts) and a `CSV/` folder (data tables). Larger modern games also include `resources/`, `sound/`, and `sav/`.

```text
MyEraGame/
├── emuera.config           # User/game runtime settings (font, window size, saves, compat flags)
├── CSV/                    # Static data definitions loaded BEFORE any ERB script runs
│   ├── GameBase.csv        # Game title, author, version, game code, default character
│   ├── VariableSize.csv    # Customizes array sizes for built-in variables
│   ├── _fixed.config       # Author-locked config (overrides emuera.config)
│   ├── _default.config     # Author default config (used when emuera.config is absent)
│   ├── _Replace.csv        # Replaces default engine strings (e.g., currency unit, shop item cap)
│   ├── _Rename.csv         # Raw text search-and-replace applied before parsing ERH/ERB
│   ├── ABL.csv             # Ability names & numeric IDs
│   ├── TALENT.csv          # Trait/talent names & IDs
│   ├── EXP.csv             # Experience counter names & IDs
│   ├── BASE.csv            # Stat/bar names (HP, Stamina, Energy, etc.)
│   ├── CFLAG.csv           # Per-character flag names & IDs
│   ├── ITEM.csv            # Purchasable items & prices
│   ├── Train.csv           # Training/action command names & IDs (@COM0, @COM1, ...)
│   ├── Str.csv             # Initial values for the STR string array (NOT saved!)
│   ├── VarExt.csv          # EMEE: persists named DataTables / Maps in save files
│   └── Chara*.csv          # Character templates (e.g., Chara001_Reimu.csv)
├── ERB/                    # All game logic (subfolders supported in Emuera)
│   ├── *.ERH               # Header files: global #DIM/#DIMS variables and #DEFINE macros
│   └── *.ERB               # Script files: @FUNCTION definitions
├── resources/              # Images (PNG/WebP/BMP) + *.csv sprite/atlas definitions
├── sound/                  # Audio files (WAV/OGG/MP3) for PLAYSOUND / PLAYBGM
├── Plugins/                # Optional C# plugin DLLs invoked via CALLSHARP (EMEE)
└── sav/                    # Save files (save00.sav, global.sav, etc.)
```

### Key CSV Rules
- **CSV lines** use `Index,Name[,Extra]` (for example, `0,Stamina` in `BASE.csv`). Once defined, scripts can refer to `BASE:Stamina` instead of `BASE:0`.
- **Character files (`Chara*.csv`)** define each character's unique template `番号` (`NO`), `名前` (`NAME`), `呼び名` (`CALLNAME`), and initial `BASE`, `ABL`, `TALENT`, `EXP`, `CFLAG`, `RELATION`, etc.
- **Configuration precedence**: `_fixed.config` (highest, cannot be changed by player) -> `emuera.config` -> `_default.config` -> engine built-in defaults.
- **Subdirectory & `#` folder priority**: In Emuera/EMEE, `ERB/` and `CSV/` are scanned recursively. Folders whose names start with `#` are loaded first in EMEE so core headers/overrides register before regular scripts.

---

## 3. File Encoding, Preprocessing & Macros

Before Emuera executes a single line of code, it reads files from disk and runs a **preprocessing pass**. Many frustrating bugs come from misunderstanding this stage.

### Encoding & Line Endings
- **Legacy games** use **Shift-JIS (CP932)** with **CRLF (`\r\n`)**.
- **Modern/translated games** typically use **UTF-8** (either **UTF-8 with BOM** — required by some older Emuera builds to auto-detect UTF-8 — or **plain UTF-8 without BOM**).
- **Golden rule when editing**: Always preserve the existing file's encoding, BOM presence, and line endings (`CRLF` vs `LF`). Mixing encodings can turn Japanese identifiers into mojibake and break script loading.

### Comments & Engine-Conditional Lines
- `;` starts a comment to the end of the line (except inside raw `PRINT` text, where `;` is printed literally!).
- `;!;` — Treated as a comment by `eramaker`, **executed** by `Emuera`.
- `;#;` — Executed **only in Debug Mode** (`-DEBUG`).
- `;^;` — Treated as a comment by `eramaker` and stock `Emuera`, **executed only in EMEE** (added in EE v48).

### Line Continuation (`{` ... `}`)
You can split a long statement across multiple lines by placing `{` on its own line and `}` on its own line:

```erb
{
IF TALENT:TARGET:恋慕
    && BASE:TARGET:体力 > 500
    && FLAG:天候 == 0
}
    PRINTL Conditions met!
ENDIF
```

> **Critical trap:** Emuera concatenates `{ ... }` lines **before** stripping `;` comments! If you put `; some note` inside a `{ ... }` block, it comments out every remaining line until `}` and causes a syntax error.

### Conditional Compilation & Macros
- `[SKIPSTART]` ... `[SKIPEND]`: Entire block is ignored by the parser.
- `[IF MACRO]` / `[ELSEIF MACRO]` / `[ELSE]` / `[ENDIF]`: Includes code only if `MACRO` was defined via `#DEFINE` in an `.ERH` file.
- `[IF_DEBUG]` / `[IF_NDEBUG]` ... `[ENDIF]`: Compiles code only in Debug or Release mode.
- **`#DEFINE NAME value`** (allowed only in `.ERH`): Expands recursively **only inside expressions** in `.ERB` files (not in raw `PRINT` text, CSVs, or instruction names). Expansion is purely textual without auto-parentheses, so `#DEFINE SIX 1 + 5` followed by `SIX * 2` becomes `1 + 5 * 2` (`11`), not `12`! Always wrap macro expressions in parentheses: `#DEFINE SIX (1 + 5)`.
- **`_Rename.csv`**: Raw text find-and-replace across `.ERH` and `.ERB` before parsing (commonly used for project-wide shorthands like `[[Reimu]]` -> `1`).

---

## 4. The Core Game Loop & System Event Functions

In plain English, an Era game is a **state machine**—a set of named rooms or phases (`TITLE`, `FIRST`, `SHOP`, `TRAIN`, `AFTERTRAIN`, `ABLUP`, `TURNEND`). You move between phases using `BEGIN <PHASE>`.

**Important:** `BEGIN` immediately discards the entire call stack (like a hard reset of the current execution flow) and jumps to the new phase. Any code written after `BEGIN` on the next line never runs.

```text
  [Launch / BEGIN TITLE]
          │
          ▼
   @SYSTEM_TITLE  (or built-in Title menu)
      ├── [New Game] ──► BEGIN FIRST ──► @EVENTFIRST ──► BEGIN SHOP
      └── [Load Game] ─► LOADDATA ─────► @SYSTEM_LOADEND ─► @EVENTLOAD ─► @SHOW_SHOP
                                                                            │
                 ┌──────────────────────────────────────────────────────────┘
                 ▼
            [BEGIN SHOP]
            @EVENTSHOP (skipped right after load)
            @SHOW_SHOP (displays menu & items)
            Wait for input:
              • 0..99   → buy item → @EVENTBUY (or @USERSHOP)
              • 100+    → @USERSHOP (usually calls BEGIN TRAIN or custom menus)
                 │
                 ▼ (BEGIN TRAIN)
            [BEGIN TRAIN]
            @EVENTTRAIN
            ┌──► @SHOW_STATUS → @SHOW_USERCOM → Wait for input:
            │      • 0..999 → @COM_ABLE# → @EVENTCOM → @COM# → @SOURCE_CHECK → @EVENTCOMEND
            │      • else   → @USERCOM
            └──── (loops until BEGIN AFTERTRAIN)
                 │
                 ▼ (BEGIN AFTERTRAIN)
            @EVENTEND ──► BEGIN ABLUP (optional) ──► BEGIN TURNEND (@EVENTTURNEND) ──► BEGIN SHOP
```

### System Event Attributes (`#ONLY`, `#PRI`, `#LATER`, `#SINGLE`)
Unlike normal functions (whose names must be unique), **event functions** (`@EVENTFIRST`, `@EVENTSHOP`, `@EVENTTRAIN`, `@EVENTCOM`, `@EVENTCOMEND`, `@EVENTEND`, `@EVENTTURNEND`, `@EVENTLOAD`) can be defined **multiple times** across different `.ERB` files! Emuera runs all of them in priority order:

1. `#ONLY` — Runs *only* this definition and suppresses all others.
2. `#PRI` — Runs before normal event functions.
3. *(no attribute)* — Normal priority.
4. `#LATER` — Runs after normal event functions.
5. `#SINGLE` — If this event returns `1`, stops running further events in the same group.

> **Modern Era games (like eraTW):** Many large games use `@SYSTEM_TITLE` -> `BEGIN FIRST` -> `@EVENTFIRST` -> `BEGIN SHOP`, and then run their entire custom day/map/interaction loop inside `@SHOW_SHOP` / `@USERSHOP` or custom `@TRAIN` hooks rather than strictly using the classic `eramaker` training cycle.

---

## 5. Data Model & Variable System

Era has two fundamental data types (plus a 3rd in Snake/gEmuera):
1. **64-bit signed integers** (`-9,223,372,036,854,775,808` to `9,223,372,036,854,775,807`). Booleans are just integers: `0` is false, any non-zero value is true.
2. **Strings** (arbitrary Unicode text).
3. *(Snake / gEmuera extension)* **64-bit floating-point numbers** (`DIMF`, `LOCALF`, `ARGF`, `RESULTF`, `FUNCTIONF`).

### Global Built-In Variables
- **Scratch & return values**: `RESULT` (int array, set by `RETURN`), `RESULTS` (string array, set by `RETURN` / string instructions), `COUNT` (loop counter for `REPEAT`), `A`–`Z` (legacy single-letter int variables).
- **World state**: `FLAG:n` (saved global int flags), `TFLAG:n` (temporary flags cleared on train end, not saved), `STR:n` (unsaved global strings from `Str.csv`), `SAVESTR:n` (saved global strings), `TSTR:n` (temporary strings), `ITEM:n`, `ITEMSALES:n`, `ITEMPRICE:n`, `MONEY`, `DAY`, `TIME`.
- **Character pointers**: `CHARANUM` (total characters currently in the game), `MASTER` (player character slot, usually `0`), `TARGET` (current target character slot), `ASSI` (assistant slot), `PLAYER` (acting character slot).

### Character-Scoped Variables
Every character added via `ADDCHARA` occupies a **slot index** (`0` to `CHARANUM - 1`).
- **`NO:slot`** is the character's permanent CSV template ID; **`slot`** is their current position in the character list. (Deleting a character shifts later slot indices!)
- Character arrays take the form `VAR:CharacterSlot:Index` (e.g., `BASE:TARGET:体力`, `TALENT:0:処女`, `CFLAG:CHARA:好感度`).
- **Implicit `TARGET`**: If you omit the character slot (writing `BASE:体力` instead of `BASE:TARGET:体力`), Emuera automatically uses `TARGET`!
- Common character arrays:
  - `BASE` / `MAXBASE` (HP, stamina, etc.)
  - `ABL` (abilities/skills), `TALENT` (traits), `EXP` (experience), `EX` (session counters)
  - `PALAM` (temporary session parameters), `JUEL` (orbs/gems), `MARK` (marks), `SOURCE`, `CUP`/`CDOWN`
  - `CFLAG` (saved character integer flags), `CSTR` (saved character strings), `TCVAR` (unsaved temporary character variables)
  - `EQUIP`, `TEQUIP`, `STAIN`, `RELATION`
  - `NAME`, `CALLNAME`, `NICKNAME`, `MASTERNAME` (character strings)

### Function-Local Variables: Static Persistence vs `DYNAMIC`
This is one of the most important quirks in Era programming:
- **`LOCAL:n` and `LOCALS:n`** (and `LOCALF:n` in gEmuera/Snake) are **per-function static arrays**. They are **NOT** reset to `0`/`""` when a function is called again! If `@MY_FUNC` sets `LOCAL:0 = 5`, the next time `@MY_FUNC` runs, `LOCAL:0` is still `5` (unless you explicitly reset it or clear it with `VARSET LOCAL`).
- **`ARG:n` and `ARGS:n`** (and `ARGF:n`) are **per-call** parameter arrays. Each recursive call gets its own fresh `ARG`/`ARGS`.

### User-Defined Variables (`#DIM` / `#DIMS`)
Declared inside a function (private to that function) or in an `.ERH` file (global across the whole game):

```erb
; In an .ERH file (global):
#DIM SAVEDATA WEATHER_HISTORY, 30      ; 1D saved integer array of 30 elements
#DIMS CHARADATA CUSTOM_TITLE, 5        ; Saved per-character string array
#DIM CONST MAX_PARTY_SIZE = 4          ; Compile-time constant
#DIM GLOBAL UNLOCKED_ENDINGS, 20       ; Persisted in global.sav across all saves

; Inside a @FUNCTION (private):
#DIM DYNAMIC i                         ; Fresh per-call local (safe for recursion!)
#DIM REF targetArray                   ; Pass-by-reference array parameter
```

- Up to **3 dimensions** (`#DIM GRID, 10, 10, 4`).
- Default private `#DIM` without `DYNAMIC` is **static** (persists across calls, just like `LOCAL`). Add `DYNAMIC` whenever you want normal local-variable behavior.
- **`ERD` & `.als` (EMEE)**: Placing a `MYVAR.ERD` file next to CSVs lets you give named indices to `#DIM` arrays (`MYVAR:HeroName`). `.als` files define multiple aliases for a single CSV index.

---

## 6. Expressions, Operators & String Formatting

### Operators & Precedence
Era expressions look very similar to C / JavaScript:
- **Arithmetic**: `+`, `-`, `*`, `/`, `%` (integer division truncates toward zero), `++`, `--`
- **Bitwise**: `&`, `|`, `^`, `~`, `<<`, `>>`
- **Comparison**: `==`, `!=`, `<`, `<=`, `>`, `>=`
- **Logical**: `&&`, `||`, `!`, `^^` (logical XOR). `&&` and `||` **short-circuit** (right side is not evaluated if the left side decides the result).
- **Ternary**: `condition ? valueIfTrue # valueIfFalse` (notice `#` instead of `:`!).
- **Assignment**:
  - `=` assigns integers *or* strings (in modern Emuera, `STR_VAR = hello` sets a literal string unless using `'=`).
  - `'=` assigns a **string expression** (`S '= "Hello " + CALLNAME:TARGET`).
  - `+=`, `-=`, `*=`, `/=`, `%=` work on numbers; `+=` also concatenates strings.
- **Formatted string literal**: `@"HP: {BASE:体力}/{MAXBASE:体力}"` evaluates FORM interpolation inside any string expression.

### `PRINTFORM` Interpolation & Escaping
In any `*FORM` instruction (`PRINTFORM`, `PRINTFORML`, `PRINTFORMW`, `CALLFORM`, `DATAFORM`, etc.) or `@"..."` literal:
- `{expr}` — Inserts the result of an integer expression. Optional alignment: `{expr, width, LEFT|RIGHT}`.
- `%strExpr%` — Inserts the result of a string expression. Optional alignment: `%strExpr, width, LEFT|RIGHT%`.
- `\@ cond ? trueText # falseText \@` — Inline conditional text!
- `\` escapes special characters (`\{`, `\%`, `\@`, `\\`).

### The `PRINT` Instruction Family
Most print commands follow the composable pattern: `PRINT[Mode][Modifier][Ending]`

| Part | Options | Meaning |
| --- | --- | --- |
| **Mode** | *(none)* / `V` / `S` / `FORM` / `FORMS` | Literal text / comma-separated expressions / string expression / interpolated FORM text / string expression *then* FORM-interpolated |
| **Modifier** | `K` / `D` | `K` = force katakana (`FORCEKANA`), `D` = ignore `SETCOLOR` and use default text color |
| **Ending** | *(none)* / `L` / `W` / `N` | No newline / newline (`L`) / newline + `WAIT` (`W`) / `WAIT` without newline (`N`, EMEE) |

Other essential print commands:
- `PRINTC` / `PRINTLC` / `PRINTFORMC` / `PRINTFORMLC`: Fixed-width right/left-aligned columns (great for menus).
- `PRINTBUTTON text, value` / `PRINTBUTTONC` / `PRINTBUTTONLC`: Creates an explicit clickable button returning `value` (int or string) to `INPUT`/`INPUTS`.
- `PRINTPLAIN` / `PRINTPLAINFORM`: Prints text **without** auto-converting `[123]` into clickable buttons.
- `PRINTDATA` / `PRINTDATAL` / `PRINTDATAW` with `DATA` / `DATAFORM` / `ENDDATA`: Randomly picks one line/block to print.
- `PRINT_IMG`, `PRINT_RECT`, `PRINT_SPACE`: Inline sprites, colored rectangles, and pixel spacers.
- `HTML_PRINT strExpr`: Renders rich Emuera pseudo-HTML (see Section 8).

---

## 7. Control Flow & Functions

### Branching & Loops
- **`IF cond` / `ELSEIF cond` / `ELSE` / `ENDIF`**: Standard multi-line conditional.
- **`SIF cond`**: Single-line `IF`. Executes or skips **only the single next non-blank, non-comment line**. Cannot wrap block headers like `IF`, `FOR`, or `REPEAT`!
- **`SELECTCASE expr` / `CASE ...` / `CASEELSE` / `ENDSELECT`**: Works on integers or strings. **No fallthrough** (no `BREAK` needed; in fact `BREAK` exits an enclosing loop, not `SELECTCASE`). Supports lists (`CASE 1, 3, 5`), inclusive ranges (`CASE 10 TO 20`), and comparisons (`CASE IS >= 100`).
- **`FOR var, start, end[, step]` ... `NEXT`**: Nestable loop (`start` inclusive, `end` exclusive). Bounds and `step` are evaluated once on entry.
- **`REPEAT count` ... `REND`**: Legacy loop using global `COUNT:0` (`0` to `count - 1`). **Cannot be nested** because `COUNT` is global!
- **`WHILE cond` ... `WEND`** and **`DO` ... `LOOP cond`**: Pre-test and post-test loops.
- **`BREAK` / `CONTINUE`**: Work inside `FOR`, `REPEAT`, `WHILE`, `DO`.
- **`GOTO label` / `$label`** (plus `GOTOFORM`, `TRYGOTO`, `TRYGOTOFORM`): Jumps to `$label` within the same function.

### Functions: Standard Calls vs Expression Functions
1. **Standard functions** (called as statements):
   ```erb
   @HEAL_CHARACTER(CHARA_ID, AMOUNT = 100)
   #DIM CHARA_ID
   #DIM AMOUNT
   BASE:CHARA_ID:体力 = MIN(BASE:CHARA_ID:体力 + AMOUNT, MAXBASE:CHARA_ID:体力)
   RETURN BASE:CHARA_ID:体力
   ```
   - `CALL FUNC(args)` / `CALLFORM FUNC_{ID}(args)`: Pushes a call frame; returns to the next line. Return values go into `RESULT:0, RESULT:1, ...` (or `RESULTS` via `RETURNF`/instructions).
   - `TRYCALL` / `TRYCALLFORM`: Silently does nothing if the function doesn't exist.
   - `TRYCCALL` / `TRYCCALLFORM` ... `CATCH` ... `ENDCATCH`: Runs the `CATCH` block if the function doesn't exist.
   - `JUMP` / `JUMPFORM`: Tail-call jump—replaces the current function frame (never returns to the caller's next line).
   - `RESTART`: Jumps back to the top of the current function (does *not* re-initialize `DYNAMIC` locals).

2. **Expression functions** (`#FUNCTION` / `#FUNCTIONS`):
   Can be called directly inside `IF`, math, or `PRINTFORM`!
   ```erb
   @IS_TIRED(CHARA_ID)
   #FUNCTION
   #DIM CHARA_ID
   RETURNF BASE:CHARA_ID:体力 < 300
   ```
   - `#FUNCTION` returns an integer via `RETURNF expr`.
   - `#FUNCTIONS` returns a string via `RETURNF strExpr`.
   - `#FUNCTIONF` *(Snake/gEmuera)* returns a float via `RETURNF floatExpr`.
   - You can also invoke an expression function as a standalone statement using `CALLF` / `CALLFORMF`.
   - **Rule:** Expression functions cannot wait for input (`WAIT`/`INPUT`) or use `BEGIN`. Avoid mutating state inside them because `&&`/`||` short-circuiting or the debug watcher can skip or re-run them.

### Useful Built-In Array & Character Helpers
- `VARSET arr[, val, start, end]` / `CVARSET` (across all characters)
- `ARRAYSHIFT`, `ARRAYREMOVE`, `ARRAYCOPY`, `ARRAYSORT`, `FINDELEMENT`, `FINDLASTELEMENT`, `MATCH`, `INRANGE`, `LIMIT`, `MIN`, `MAX`, `RAND(n)`
- `ADDCHARA no`, `DELCHARA slot`, `GETCHARA(no)` (converts CSV `NO` to current slot index, or `-1`), `FINDCHARA`, `SWAPCHARA`

---

## 8. Input, Console UI, `HTML_PRINT`, Graphics & Audio

### Waiting & Reading Player Input
- `WAIT` / `FORCEWAIT`: Pauses until the player clicks or presses Enter. (`FORCEWAIT` ignores right-click skip.)
- `INPUT [default]`: Waits for an integer (typed or clicked button) and stores it in `RESULT`.
- `INPUTS [default]`: Waits for a string and stores it in `RESULTS`.
- `ONEINPUT` / `ONEINPUTS`: Accepts a single keystroke without pressing Enter.
- `TINPUT timeoutMs, defaultVal, displayTimer` / `TINPUTS`: Timed input; auto-submits `defaultVal` on expiry.
- `BINPUT` / `BINPUTS` *(EMEE)*: Button-only input—rejects arbitrary typed values that do not match an active button on screen!
- `AWAIT ms`: Pauses briefly while still allowing animations/input polling.

### Console Styling & Redraw Control
- `REDRAW 0` pauses screen repaints while building a complex UI; `REDRAW 1` resumes and flushes (prevents flicker and speeds up rendering dramatically).
- `CLEARLINE count`: Deletes the last `count` lines from the console (widely used for in-place menus).
- `REUSELASTLINE text`: Replaces the bottom line (useful for status/loading messages).
- `SETCOLOR 0xRRGGBB` / `RESETCOLOR`, `SETBGCOLOR`, `FONTBOLD`, `FONTITALIC`, `FONTREGULAR`, `FONTSTYLE`, `SETFONT`, `ALIGNMENT LEFT|CENTER|RIGHT`, `DRAWLINE`, `CUSTOMDRAWLINE -`.

### `HTML_PRINT` (Rich Layout & EMEE `<div>`)
`HTML_PRINT` takes a single string containing Emuera pseudo-HTML and renders it as one logical line (or positioned overlay):

```erb
HTML_PRINT "<button value='100' title='Rest until morning'><font color='#88CCFF'><b>[100] Sleep</b></font></button>  <img src='icon_bed' height='120'>"
```

Common tags:
- `<p align='left|center|right'>...</p>` — Paragraph alignment.
- `<nobr>...</nobr>` — Disables automatic line wrapping.
- `<b>`, `<i>`, `<u>`, `<s>` — Bold, italic, underline, strikethrough.
- `<font face='...' color='#RRGGBB' bcolor='#RRGGBB'>` — Font, text color, hover highlight color.
- `<button value='...' pos='...' title='...'>` / `<nonbutton>` — Clickable button with optional horizontal offset (`pos`) and hover tooltip (`title`).
- `<img src='sprite' srcb='hoverSprite' width='...' height='...' ypos='...'>` — Inline sprite (`100` = 100% of font height, or `120px` in EMEE).
- `<shape type='rect' param='x,y,w,h' color='#RRGGBB' bcolor='#RRGGBB'>` / `<shape type='space' param='w'>` — Vector rectangles (HP/stamina bars) and spacers.
- `<div rect='x,y,w,h' depth='z' color='#AARRGGBB' bcolor='#RRGGBB' border='px' padding='px' radius='px'>...</div>` *(EMEE)* — Floating/layered UI boxes with z-ordering (`depth`), borders, and backgrounds.

### Graphics, Sprites & Audio
- **Static Sprites (`resources/*.csv`)**: Define named sprites cropped from PNG/WebP sheets (`SpriteName,sheet.png,x,y,w,h[,posX,posY]`), plus animated sprites (`ANIME`).
- **Dynamic Graphics (`G*` / `SPRITE*` / `CBG*`)**:
  - `GCREATE gid, w, h` / `GCREATEFROMFILE gid, path` / `GDISPOSE gid` — Create/load/free offscreen canvas buffers (G-surfaces).
  - `GDRAWG`, `GDRAWSPRITE`, `GDRAWTEXT`, `GFILLRECTANGLE`, `GCLEAR` — Composite images, color matrices, and text onto a G-surface.
  - `SPRITECREATE name, gid[, x, y, w, h]` — Turn a G-surface into a sprite usable in `PRINT_IMG` or `<img src='...'>`.
  - `CBGSETG gid, x, y, zDepth` / `CBGSETSPRITE` / `CBGCLEAR` — Draw persistent Client Background Graphics (portraits, maps, overlays) anchored to the bottom-left of the viewport.
  - `SETANIMETIMER ms` — Sets frame interval for animated sprites.
- **Audio *(EMEE / Snake / gEmuera)***:
  - `PLAYSOUND path` / `STOPSOUND` — One-shot sound effects.
  - `PLAYBGM path` / `STOPBGM` — Looping background music.

---

## 9. Saving, Loading & Persistence

- **Built-in menus**: `SAVEGAME` / `LOADGAME` display standard slot pickers and call `@SAVEINFO` (which uses `PUTFORM` to write the slot description).
- **Scripted saves**:
  - `SAVEDATA slot, description` — Saves all built-in saved variables, character data, and `#DIM SAVEDATA` variables to `sav/saveXX.sav`.
  - `LOADDATA slot` — Loads the slot, discards the call stack, and triggers `@SYSTEM_LOADEND` -> `@EVENTLOAD`.
  - `CHKDATA slot` — Checks if a save slot exists (`RESULT == 0` means valid; `RESULTS` receives its description).
  - `SAVEGLOBAL` / `LOADGLOBAL` — Persists `GLOBAL`, `GLOBALS`, and `#DIM GLOBAL` variables to `sav/global.sav` (shared across all playthroughs).
- **Save formats**: Legacy plain-text saves, UTF-8 saves (`Save UTF-8:YES`), binary saves (`バイナリ形式でセーブする:YES`), and compressed saves (`Compress:YES`).
- **EMEE `CSV/VarExt.csv`**: Declares `SAVE_DTS` and `SAVE_MAPS` so named DataTables and Maps are automatically serialized alongside save files.

---

## 10. Modern EMEE Extensions & Real-World Dialects

Large modern Era games (like `eraTW`, `eraBlue Resort`, `eraFL`, and `eraMegaten`) rely heavily on EMEE and fork-specific extensions:

- **DataTable (`DT_*`)**: In-memory relational tables with typed columns (`DT_CREATE`, `DT_COLUMN_ADD`, `DT_ROW_ADD`, `DT_CELL_GET`/`GETS`/`SET`, `DT_SELECT`, `DT_TOXML`/`DT_FROMXML`).
- **Map (`MAP_*`)**: String-to-string dictionaries (`MAP_CREATE`, `MAP_GET`/`SET`/`HAS`/`REMOVE`/`GETKEYS`, `MAP_TOXML`/`FROMXML`).
- **XML (`XML_*`)**: XPath-capable XML DOM (`XML_DOCUMENT`, `XML_GET`/`SET`, `XML_ADDNODE`, `XML_TOSTR`).
- **Regex**: `REGEXPMATCH(str, pattern[, ...])` and regex `REPLACE`.
- **Reflection**: `EXISTFUNCTION`, `EXISTVAR`, `ISDEFINED`, `ENUMFUNC*`, `GETVAR`/`GETVARS`/`SETVAR`.
- **Tooltips**: `TOOLTIP_CUSTOM`, `TOOLTIP_SETCOLOR`, `TOOLTIP_SETFONT`, `TOOLTIP_SETFONTSIZE`, `TOOLTIP_IMG`.
- **Floating-Point *(Snake & gEmuera)***: `DIMF`, `FUNCTIONF`, `LOCALF`, `ARGF`, `RESULTF`, float literals, and math helpers (`SIN`, `COS`, `TAN`).

### Real-World Dialect Differences
Different Era games target slightly different engine quirks—which is exactly why **gEmuera uses CompatPacks**:
- **eraTW (AnonTW)** uses `_fixed.config` to lock binary saves, subdirectories, `_Rename.csv`/`_Replace.csv`, `AUTO TOSTR:YES`, `ERD:YES`, and WebP sprite sheets; many forks also rely on Snake extensions.
- **eraBlue Resort** ships `Emuera.NET 1824+v24+EMv18+EEv57` with `UseLazyLoading:YES`, `Save UTF-8:YES`, `Align VARSIZE with ERD:YES`, `AUTO TOSTR:NO`, `Plugins/`, and 20+ persisted DataTables in `CSV/VarExt.csv`.
- **eraFL** relies heavily on `HTML_PRINT` `<div>` layouts, float literals, safe arithmetic guards, and extended font/input attributes.
- **eraMegaten** relies on case-insensitive label quirks, `REF`/`OUT` naming compatibility, and startup fault continuation.

---

## 11. Top 10 Common Pitfalls & Best Practices

1. **Breaking file encoding or BOM**: Editing a Shift-JIS or UTF-8-BOM file in a tool that silently converts it to plain UTF-8 (or vice versa) corrupts Japanese identifiers. Always match the original file's encoding and line endings.
2. **Translating executable Japanese identifiers**: CSV keys (`ABL:戦闘能力`, `TALENT:処女`), ERH constants, `@FUNCTION` names, and DataTable column names are *code*, not display text. Never translate them without updating every reference (and usually you should translate only the display layer).
3. **Forgetting `LOCAL`/`LOCALS` persist across calls**: Unlike local variables in Python/C#/JS, `LOCAL` and `LOCALS` keep their old values on the next call to the same function. Use `VARSET LOCAL` or `#DIM DYNAMIC` when you need fresh locals.
4. **The `SIF` single-line trap**: `SIF` only guards the *one* next executable line. Putting a second indented line under `SIF` means that second line **always runs**, regardless of the condition!
5. **Nesting `REPEAT`**: `REPEAT` uses the single global `COUNT:0`. Calling a helper function that also uses `REPEAT` overwrites the outer loop's counter. Prefer `FOR` with `#DIM DYNAMIC i`.
6. **Putting `;` comments inside `{ ... }` line continuation**: Because `{ ... }` joins lines *before* removing comments, an inline `;` inside `{ ... }` eats all remaining lines in the block.
7. **Confusing `CALL`, `JUMP`, and `BEGIN`**: `CALL` returns; `JUMP` replaces the current frame; `BEGIN` wipes the entire call stack and switches game phase.
8. **Confusing `STR` with `SAVESTR`**: `STR` is **never saved** in save files. Use `SAVESTR` or `#DIMS SAVEDATA` for persistent strings.
9. **Implicit `[123]` button conversion**: `PRINT` automatically turns `[123]` into a clickable button. Use `PRINTPLAIN` when printing literal brackets, and `BINPUT` instead of `INPUT` when you don't want players typing arbitrary numbers.
10. **Side effects in `#FUNCTION` / `#FUNCTIONS`**: Because `&&`/`||` short-circuit and the debug watcher re-evaluates expressions, mutating game state inside an expression function can produce subtle bugs. Keep expression functions pure whenever possible.
