> [🇷🇺 Русский](CHANGELOG.md) | 🇬🇧 **English**

# LumiNote Changelog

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
