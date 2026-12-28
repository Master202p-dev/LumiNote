> [🇷🇺 Русский](README.md) | 🇬🇧 **English**

# LumiNote

**Clean, fast, distraction-free notes for Windows — with visual mind maps, Light Paper & Dark Graphite themes, and Funnel Warp.**

A featherweight native **C# / WPF / .NET Framework 4.x** desktop app with zero Electron bloat: instant startup, ~510 KB binary, full **RU / EN** bilingual support, a real **AES-256-CBC + HMAC** encrypted Hidden Vault, and seamless `.zip` backup & transfer.

🌐 **Website & Devlog:** https://master202p-dev.github.io/LumiNote/?lang=en  
⬇️ **Latest Release:** [LumiNoteSetup.exe v2.5](https://github.com/Master202p-dev/LumiNote/releases/latest)  
📜 **Changelog:** [CHANGELOG.en.md](CHANGELOG.en.md)

![LumiNote Screenshot EN](docs/assets/preview-app-en.png)

## Features

- **Simple, intuitive layout:**
  - two main top tabs (`Notes` | `Tasks`) in a spring-animated segmented control;
  - colored folders (`All`, `Personal`, `Work`, `Shopping`, `Ideas` + create, edit, and delete custom folders);
  - **grid / list** view toggle in the top-right corner;
  - pinned notes, Trash with restore, multi-select batch bar, and a glowing amber **`+`** action button.
- **Rich Note Editor:**
  - formatting bar (`Undo/Redo`, **B**, *I*, U, S, `H1`, `H2`, `T`, `A−/A+`, lists, quote, code, divider, text color);
  - interactive **checklists**, **🎨 Sketch Pad**, **🎙 Voice Memos**, **🧠 Mind Map Outline**, **📑 6 Templates**, and **#Tags**;
  - photo attachments via button, **`Ctrl+V`**, or **Drag-and-Drop** — your original files are **never modified**;
  - **8 glass background themes** per note (`Graphite`, `Amber`, `Sapphire`, `Lavender`, `Emerald`, `Rose`, `Sunset`, `Sage`).
- **Private Hidden Vault:**
  - password protected (`PBKDF2`, 50,000 iterations + random salt);
  - real **AES-256-CBC + HMAC-SHA256** encryption for both note payloads and attached photos (`.enc`);
  - automatic vault locking when minimizing the window.
- **Tasks & Reminders:**
  - date, time, priority, and repeat rules (`Once`, `Daily`, `Weekdays`, `Weekly`, `Monthly`);
  - in-app floating HUD toast and Windows system tray notifications.
- **Transfer & Backup (local & serverless):**
  - export single notes to `.txt`, `.md`, `.html`, or clipboard;
  - full **`.zip` backup archive** (notes, tasks, folders, media) with safe merge import;
  - import external `.txt` / `.md` notes;
  - optional local **cloud sync folder** mirror (OneDrive, Google Drive, Dropbox, USB).
- **Full Bilingual Localization (RU default + EN):**
  - large Step 1 language cards plus a concentric 28 px glass **`RU | EN`** segment in the `LumiNoteSetup.exe` header;
  - automatic OS culture detection on first launch and a clean **`Русский | English`** segmented switch inside **Settings** in the main app.
- **Smart Installer & Updater:**
  - **SHA-256** verified online (TLS 1.2) and offline installation;
  - protects all personal files, media, and subfolders during updates;
  - per-user installation (`%LOCALAPPDATA%\Programs\LumiNote`) with zero UAC prompt.

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl + N` | New note |
| `Ctrl + K` / `Ctrl + F` | Search notes & checklists |
| `Ctrl + S` | Save immediately |
| `Ctrl + 1` / `Ctrl + 2` | Switch `Notes` / `Tasks` |
| `Ctrl + Shift + H` | Open / lock Hidden Vault |
| `Ctrl + V` | Paste text or screenshot into active note |

## Build from Source

No Visual Studio, Node.js, or NuGet required — compiles directly with Windows' built-in .NET Framework 4.x `csc.exe`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\test-updater.ps1
```

## Privacy, Anonymous Diagnostics & License

Diagnostic reporting is **strictly OFF by default (Opt-In)**. You may voluntarily enable it during setup, on first launch, or inside Settings — and disable it at any time (immediately clearing the local queue and action log).
- **What may be sent:** app version (`X.Y`), Windows or Android version, language, exception type & scrubbed stack trace, operation timings, anonymized context (active tab, theme, note/group/task counts), process RAM, and free disk space in GB.
- **Never sent:** note titles or contents, file names or contents, URLs, full user paths, IP address, HWID, PC name, email, or vault passwords.
- Full scrubber and client source is open in [src/TelemetryScrubber.cs](src/TelemetryScrubber.cs), [src/TelemetryClient.cs](src/TelemetryClient.cs), and [android/src/com/master202p/luminote/TelemetryClient.java](android/src/com/master202p/luminote/TelemetryClient.java).

Licensed under **MIT** — © 2026 **Master202p**.
