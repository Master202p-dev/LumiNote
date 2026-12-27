> [🇷🇺 Русский](CHANGELOG.md) | 🇬🇧 **English**

# LumiNote Changelog

## [2.0.0] — 2026-12-27

### 1:1 Xiaomi Notes Redesign & macOS Motion Overhaul
- **Faithful 1:1 Xiaomi Notes (MIUI / HyperOS) UI:** replaced multi-color chrome with a **single amber accent (`#FF9F0A`)**, clean `Notes | Tasks` tabs with a sliding amber underline, folder dropdown header, calm paper cards (8 subtle skins), and the iconic round amber `+` FAB.
- **Signature floating bottom editor toolbar:** clean distraction-free paper canvas + compact bottom bar (`Checklist`, `Voice`, `Photo`, `Sketch`, `Aa Format`, `Map`, `Theme`) with spring popovers.
- **Light Paper & Dark Graphite themes:** live `☀ / ☾` switcher in the header (persisted in `settings.json`), WCAG AA contrast verified by script.
- **macOS motion polish:** interruptible spring curves (`from = null`), asymmetric open/close timing, staggered card reveals, top-sliding HUD toast, **authentic macOS traffic lights** (hover glyphs, muted when inactive), specular top rims, tabular numerals, and Reduced Motion support.
- **Reliability:** centralized error logging (`%APPDATA%\LumiNote\error.log`), calm single-amber `LumiNoteSetup.exe`, and live window launch verification.

## [1.1.0] — 2026-12-27

### Fixed & Improved
- Fixed toggle clipping in `LumiNoteSetup.exe` (spacious `680×668` layout with a fixed non-overlapping footer bar and slim dark scrollbar). Enlarged all modal dialogs.
- Scaled up the entire UI for much better legibility and click comfort: header, buttons, typography, note cards, folder pills, checklists (`24 px`), bottom dock, and `+` FAB (`56×56 px`).
- Replaced bright default white system `ToolTip` and `ContextMenu` styling with Apple dark glass.
- Added visible inline placeholders for empty note titles, body text, and checklist items.

### Added
- Labeled superpowers toolbar inside every note: **Checklist**, **Photo**, **🎨 Sketch Pad** (pen, highlighter, eraser, colors, widths, Undo), **🎙 Voice Memos** (built-in Windows MCI recorder with `.wav.enc` vault encryption), **🧠 Mind Map Outline**, **📑 Templates (6 presets)**, and **#Tags**.
- Expanded formatting toolbar: `Undo / Redo`, `A− / A+`, quote snippet, code snippet, horizontal divider, and note duplication (`⧉`).

## [1.0.0] — 2026-12-26

### Added
- Initial public release of **LumiNote** — a native Windows notes app styled in Apple dark glass (macOS Sequoia / iOS 18).
- Familiar Xiaomi Notes workflow: `Notes` / `Tasks` segmented tabs, colored folders, `grid / list` view toggle, pinning, Trash with restore, and multi-select batch bar.
- Rich editor (`B / I / U / S / H1 / H2 / T`, lists, text colors), interactive checklists, photo attachments (`Ctrl+V`, Drag-and-Drop, lightbox preview), and **8 glass note themes**.
- Private **Hidden Vault**: password protection (`PBKDF2`, 50,000 iterations) and real **AES-256-CBC + HMAC-SHA256** encryption for notes and attached photos (`.enc`), with auto-lock on minimize.
- Transfer & backup suite: single-note export (`.txt` / `.md` / `.html`), full `.zip` backup archive (Mi Mover analog), safe merge import, and optional cloud sync folder mirror.
- Repeating reminders with Windows system tray notifications and floating HUD toasts.
- Full bilingual **RU (default) + EN** support across installer, app, website, devlog, and GitHub releases.
- Smart installer/updater `LumiNoteSetup.exe` with online/offline manifest (TLS 1.2), SHA-256 verification, strict user file protection, and per-user install without UAC.
