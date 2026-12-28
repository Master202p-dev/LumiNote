> [🇷🇺 Русский](CHANGELOG.md) | 🇬🇧 **English**

# LumiNote Changelog

## [2.6] — 2026-12-28

### Android App (APK) & Opt-In Anonymous Diagnostics
- **New:** native Android app **`LumiNote.apk`** (Android 7–16+, API 24–34, built without Android Studio/Gradle via `aapt2` + `javac` + `d8` + `zipalign` + `apksigner v2/v3`): Light/Dark themes, RU/EN, full group management (except All, Hidden & Trash), rich note editor, checklists, `#tags`, reminders, photos, `.txt` share, visual **Mind Maps** (collapse badges, colors, PNG export), touch **Sketch Pad with theme-adaptive eraser**, and **AES-256-GCM** Hidden Vault.
- **New:** strictly **Opt-In** anonymous crash & diagnostics telemetry (**OFF by default**): installer checkbox, first-run consent dialog on Windows & Android, Settings toggle with sample JSON & local action log viewer, `/sendlogs` command, `LumiNote.exe --send-logs` CLI (user `PATH` registered outside `%TEMP%`), and all 3 unhandled crash hooks.
- **Fixed:** `FunnelWindowAnimator` now closes its overlay before invoking `onDone` (prevents blocking startup modals). Fixed Android WebView pitfalls: zero `alert/confirm/prompt`, runtime Node.js `vm` smoke-test for TDZ/`ReferenceError`, POSIX `/` ZIP entries, HiDPI sketch canvas scaling, and debounced vault re-encryption during edits.

## [2.5] — 2026-12-28

### Live Theme-Adaptive Eraser Radius Outline in Sketch Pad
- **New:** selecting **Eraser** in Sketch Pad (`SketchDialog`) now displays a crisp dual-ring radius outline + center dot on a dedicated non-exported overlay above the canvas, showing the exact eraser edges without ever baking into the saved PNG.
- **New:** 4 clearly distinct eraser diameters for `S / M / L / XL` (`14 / 24 / 38 / 56 px`), mouse-wheel radius adjustment over the canvas, and instant live preview when changing size or canvas theme.
- **Fixed:** toggling canvas theme (`☾ Dark` ↔ `☀ Paper`) immediately adapts the eraser ring contrast and re-colors all prior eraser strokes (including Redo stack) to match the new background without ghost marks. Single-click dabbing now renders cleanly for pen, marker, and eraser.

## [2.4] — 2026-12-28

### Mouse-Wheel Group Bar Scrolling & Full Group Management
- **New:** smooth horizontal mouse-wheel scrolling on the group pill bar (`PreviewMouseWheel` with frame-rate-independent ease-out, 0% idle CPU, and Reduced Motion support), soft edge fade indicators when overflowing, and a permanently pinned **`+`** button on the right.
- **New:** **Manage Groups** dialog (`ManageGroupsDialog`, reachable via the heading dropdown `▾` and right-click menu) plus right-click edit/delete on every custom group pill.
- **Fixed:** resolved starter groups respawning on save in `StorageService.EnsureDefaults` (`DefaultFoldersSeeded`): every group (including Personal, Work, Shopping, and Ideas) can now be edited and deleted — only All, Hidden, and Trash remain protected, and notes from deleted groups stay safely under All ("No group").

## [2.3] — 2026-12-28

### Atomic Rollback Updater, Window Wakeup & Clean Exit
- **New:** rebuilt **Updates** UI in Settings (`Dialogs.cs` + `UpdateEngine.cs`) with 6 clean states (Idle, Checking with spinner, Up to date with 2.5s auto-reset, Release card with notes & size, Downloading with `tabular-nums` % & instant `Abort()` cancel, Clear Error with Retry), single-flight double-click protection, and automatic `.part` / old temp cleanup.
- **Improved:** atomic version-safe updater in `LumiNoteSetup.exe`: accepts `--update --dir --pid --target-ver --lang`, waits up to 15s for the exiting `--pid`, validates single `vX.Y` tag & `SHA-256` for every file, blocks downgrades, verifies `2.5×` free disk space, stages 100% of files inside `.staging-vX.Y`, swaps atomically via `SwapWithRollback` with full rollback on any error, verifies final `FileVersionInfo`, and launches the updated app with `--updated-from`.
- **Fixed:** resolved the lingering Task Manager process bug and silent second-launch failure — closing the window now exits `LumiNote.exe` cleanly by default (minimize-to-tray is opt-in with a one-time migration of legacy defaults), cleanly releases all timers/tray/animations/mutex, and launching `LumiNote.exe` again always wakes and focuses an existing or minimized window.

## [2.2] — 2026-12-28

### Visual Mind Map Canvas, Funnel Warp & Major Bugfix Pass
- **New:** full interactive **Mind Map canvas** (`MindMapCanvas.cs`) with dot-grid background, curved Bezier arrows, unlimited diagrams & nesting depth per note, floating `+ child` (`Tab`) & `+ sibling` (`Enter`) pills right beside the selected node, inline double-click/`F2` editing, branch collapse/expand, branch colors, pan/zoom/auto-fit, PNG export, and fullscreen canvas mode.
- **New:** right-click `ContextMenu` on note cards, Trash restore/permanent-delete banner, task priority pills & inline editing, Line/Box/Redo + Light/Dark canvas toggle in Sketch Pad, and crisp vector icons in the floating bottom toolbar.
- **Improved:** zero-lag 1:1 native window dragging (`DragMove`) + GPU **Funnel Warp** (`FunnelWindowAnimator.cs`) on open, minimize & restore + multi-monitor `WorkArea` maximize + XAML Reduced Motion resources. Unified versioning via single `VERSION` (`X.Y`) file + `bump-version.ps1`.
- **Fixed:** automatic RTF ink adaptation when toggling Light/Dark themes (no more invisible text), sidebar scroll preservation on autosave, click-outside/`Esc` dismissal for `Aa`/Theme popovers, Light theme contrast in Sketch & Voice dialogs, vault voice memo re-encryption on password change, in-place `RU | EN` installer translation without resetting folder path or progress, and editable install path box.

## [2.1.0] — 2026-12-27

### 144+ FPS Spring Follow Physics, Glass Circles & Editorial Devlog
- **New:** right-aligned vector **Glass Circles** window controls (`28×28 px`, SVG/Path) across all windows (main app, dialogs, installer) with colored hover glow and inactive window dimming.
- **New:** concentric 28 px neutral-glass **`RU | EN`** segmented switch (`9/7 px` radii) in the installer header synced two-way with Step 1 language cards. In the main app, language selection moved into **Settings** with automatic OS culture detection on first launch.
- **Improved:** lifted the 60 FPS ceiling (native display refresh `≥ 144 Hz`), added `SmoothWindowPhysics.cs` with damped **Spring Follow** dragging (`1/240 s` substep, `0%` idle CPU), plus smooth open, minimize, close, and `WorkArea` maximize transitions.
- **Improved:** every button across the app, installer, and website now uses a 5-phase spring lifecycle (`Specular Rim`, hover glow, `scale 0.955 / 0.90` press, spring release, focus ring) with cursor-tracking **Pointer Spotlight**.
- **Fixed:** rebuilt the website with a 2-column hero (interactive demo + live screenshots), animated updater folder revision preview, and a clean Master-Detail editorial devlog showing one selected release at a time.

## [2.0.0] — 2026-12-27

### Minimalist Redesign, Light/Dark Themes & Floating Toolbar
- **Calm minimalist UI:** single amber accent (`#FF9F0A`), clean `Notes | Tasks` tabs with a sliding amber underline, folder dropdown header, calm paper cards (8 subtle skins), and a round amber `+` action button.
- **Signature floating bottom editor toolbar:** clean distraction-free paper canvas + compact bottom bar (`Checklist`, `Voice`, `Photo`, `Sketch`, `Aa Format`, `Map`, `Theme`) with spring popovers.
- **Light Paper & Dark Graphite themes:** live `☀ / ☾` switcher in the header (persisted in `settings.json`), WCAG AA contrast verified by script.
- **Fluid motion:** interruptible spring curves (`from = null`), asymmetric open/close timing, staggered card reveals, top-sliding HUD toast, specular top rims, tabular numerals, and Reduced Motion support.
- **Reliability:** centralized error logging (`%APPDATA%\LumiNote\error.log`), calm single-amber `LumiNoteSetup.exe`, and live window launch verification.

## [1.1.0] — 2026-12-27

### Fixed & Improved
- Fixed toggle clipping in `LumiNoteSetup.exe` (spacious `680×668` layout with a fixed non-overlapping footer bar and slim dark scrollbar). Enlarged all modal dialogs.
- Scaled up the entire UI for much better legibility and click comfort: header, buttons, typography, note cards, folder pills, checklists (`24 px`), bottom dock, and `+` FAB (`56×56 px`).
- Replaced bright default white system `ToolTip` and `ContextMenu` styling with LumiNote dark glass.
- Added visible inline placeholders for empty note titles, body text, and checklist items.

### Added
- Labeled toolbar inside every note: **Checklist**, **Photo**, **Sketch Pad** (pen, highlighter, eraser, colors, widths, Undo), **Voice Memos** (built-in Windows MCI recorder with `.wav.enc` vault encryption), **Mind Map Outline**, **Templates (6 presets)**, and **#Tags**.
- Expanded formatting toolbar: `Undo / Redo`, `A− / A+`, quote snippet, code snippet, divider, and note duplication (`⧉`).

## [1.0.0] — 2026-12-26

### Added
- Initial public release of **LumiNote** — a native Windows notes app styled in dark glass.
- Clean workflow: `Notes` / `Tasks` segmented tabs, colored folders, `grid / list` view toggle, pinning, Trash with restore, and multi-select batch bar.
- Rich editor (`B / I / U / S / H1 / H2 / T`, lists, text colors), interactive checklists, photo attachments (`Ctrl+V`, Drag-and-Drop, lightbox preview), and **8 glass note themes**.
- Private **Hidden Vault**: password protection (`PBKDF2`, 50,000 iterations) and real **AES-256-CBC + HMAC-SHA256** encryption for notes and attached photos (`.enc`), with auto-lock on minimize.
- Transfer & backup suite: single-note export (`.txt` / `.md` / `.html`), full `.zip` backup archive, safe merge import, and optional cloud sync folder mirror.
- Repeating reminders with Windows system tray notifications and floating HUD toasts.
- Full bilingual **RU (default) + EN** support across installer, app, website, devlog, and GitHub releases.
- Smart installer/updater `LumiNoteSetup.exe` with online/offline manifest (TLS 1.2), SHA-256 verification, strict user file protection, and per-user install without UAC.
