using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

namespace LumiNote
{
    public class StorageService
    {
        public string DataDir { get; private set; }
        public string MediaDir { get; private set; }
        public string SettingsPath { get; private set; }
        public string NotesPath { get; private set; }
        public bool IsInMemoryMode { get; private set; }

        private readonly JavaScriptSerializer _json;

        public StorageService(bool inMemoryMode)
        {
            IsInMemoryMode = inMemoryMode;
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = 64 * 1024 * 1024;

            if (inMemoryMode)
            {
                DataDir = Path.Combine(Path.GetTempPath(), "LumiNote_Demo_" + Guid.NewGuid().ToString("N"));
            }
            else
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                DataDir = Path.Combine(appData, "LumiNote");
            }

            MediaDir = Path.Combine(DataDir, "media");
            SettingsPath = Path.Combine(DataDir, "settings.json");
            NotesPath = Path.Combine(DataDir, "notes.json");

            if (!inMemoryMode)
            {
                Directory.CreateDirectory(DataDir);
                Directory.CreateDirectory(MediaDir);
            }
        }

        public AppSettings LoadSettings()
        {
            if (IsInMemoryMode || !File.Exists(SettingsPath))
                return new AppSettings();

            try
            {
                string text = File.ReadAllText(SettingsPath, Encoding.UTF8);
                AppSettings s = _json.Deserialize<AppSettings>(text);
                if (s == null) return new AppSettings();
                if (string.IsNullOrEmpty(s.lang)) s.lang = "ru";
                if (string.IsNullOrEmpty(s.theme)) s.theme = "dark";
                if (string.IsNullOrEmpty(s.viewMode)) s.viewMode = "grid";
                if (string.IsNullOrEmpty(s.sortMode)) s.sortMode = "updated";
                if (s.windowWidth < 820) s.windowWidth = 1180;
                if (s.windowHeight < 560) s.windowHeight = 760;
                return s;
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void SaveSettings(AppSettings settings)
        {
            if (IsInMemoryMode || settings == null) return;
            try
            {
                Directory.CreateDirectory(DataDir);
                string json = _json.Serialize(settings);
                WriteFileAtomic(SettingsPath, json);
            }
            catch { }
        }

        public AppDataStore LoadStore()
        {
            if (IsInMemoryMode || !File.Exists(NotesPath))
            {
                return CreateDefaultStore();
            }

            try
            {
                string text = File.ReadAllText(NotesPath, Encoding.UTF8);
                AppDataStore store = _json.Deserialize<AppDataStore>(text);
                if (store == null) return CreateDefaultStore();
                EnsureDefaults(store);
                return store;
            }
            catch
            {
                return CreateDefaultStore();
            }
        }

        public void SaveStore(AppDataStore store)
        {
            if (IsInMemoryMode || store == null) return;
            EnsureDefaults(store);
            Directory.CreateDirectory(DataDir);
            string json = _json.Serialize(store);
            WriteFileAtomic(NotesPath, json);
        }

        private static void WriteFileAtomic(string path, string content)
        {
            string tmp = path + ".luminote.tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                string bak = path + ".luminote.bak";
                try
                {
                    File.Replace(tmp, path, bak, true);
                    if (File.Exists(bak)) File.Delete(bak);
                }
                catch
                {
                    File.Copy(tmp, path, true);
                    File.Delete(tmp);
                }
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public static void EnsureDefaults(AppDataStore store)
        {
            if (store.Folders == null) store.Folders = new List<FolderItem>();
            if (store.Notes == null) store.Notes = new List<NoteItem>();
            if (store.Tasks == null) store.Tasks = new List<TaskItem>();
            if (store.Vault == null) store.Vault = new VaultConfig();

            // Seed starter groups ONCE for brand-new stores; never respawn groups the user deleted!
            if (!store.DefaultFoldersSeeded)
            {
                if (store.Folders.Count == 0)
                {
                    store.Folders.Add(new FolderItem { Id = "personal", Name = "Личное", ColorHex = "#FF9F0A", Icon = "✨", IsSystem = false });
                    store.Folders.Add(new FolderItem { Id = "work", Name = "Работа", ColorHex = "#0A84FF", Icon = "💼", IsSystem = false });
                    store.Folders.Add(new FolderItem { Id = "shopping", Name = "Покупки", ColorHex = "#30D158", Icon = "🛒", IsSystem = false });
                    store.Folders.Add(new FolderItem { Id = "ideas", Name = "Идеи", ColorHex = "#BF5AF2", Icon = "💡", IsSystem = false });
                }
                store.DefaultFoldersSeeded = true;
            }

            // All user groups are editable & deletable (only All / Hidden / Trash virtual sections are protected)
            HashSet<string> validFolderIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FolderItem f in store.Folders)
            {
                f.IsSystem = false;
                if (!string.IsNullOrEmpty(f.Id)) validFolderIds.Add(f.Id);
            }

            foreach (NoteItem n in store.Notes)
            {
                if (n.Checklist == null) n.Checklist = new List<ChecklistItem>();
                if (n.Images == null) n.Images = new List<NoteImage>();
                if (n.Audios == null) n.Audios = new List<NoteAudio>();
                if (n.MindMap == null) n.MindMap = new List<MindMapNode>();
                if (n.MindMaps == null) n.MindMaps = new List<MindMapDiagram>();
                if (n.MindMaps.Count == 0 && n.MindMap.Count > 0)
                {
                    MindMapDiagram migrated = new MindMapDiagram { Title = string.IsNullOrEmpty(n.Title) ? Loc.T("Древо мыслей", "Mind Map") : n.Title, Nodes = new List<MindMapNode>(n.MindMap) };
                    n.MindMaps.Add(migrated);
                    n.MindMap.Clear();
                }
                foreach (MindMapDiagram d in n.MindMaps)
                {
                    if (d.Nodes == null) d.Nodes = new List<MindMapNode>();
                }
                if (n.Tags == null) n.Tags = new List<string>();
                if (string.IsNullOrEmpty(n.ThemeId)) n.ThemeId = "graphite";
                if (string.IsNullOrEmpty(n.FolderId) || !validFolderIds.Contains(n.FolderId)) n.FolderId = "";
                if (string.IsNullOrEmpty(n.ReminderRepeat)) n.ReminderRepeat = "none";
            }
        }

        public AppDataStore CreateDefaultStore()
        {
            AppDataStore store = new AppDataStore();
            EnsureDefaults(store);

            NoteItem welcome = new NoteItem
            {
                FolderId = "personal",
                ThemeId = "amber",
                IsPinned = true,
                Title = Loc.T("Добро пожаловать в LumiNote ✨", "Welcome to LumiNote ✨"),
                BodyText = Loc.T(
                    "Быстрые, чистые и удобные заметки для Windows со светлой («Бумага») и тёмной темами.\n\nПопробуйте главные функции:\n• Папки и быстрый переключатель вида (сетка / список)\n• Форматирование текста, чек-листы, рисунки, голос и вставка фото\n• 8 спокойных фоновых тем для каждой заметки\n• Напоминания с уведомлением в трее\n• Приватный сейф «Скрытые» с шифрованием AES-256\n• Перенос и резервный архив .zip в 1 клик",
                    "Fast, clean, distraction-free notes for Windows with Light Paper and Dark themes.\n\nTry the core features:\n• Folders and instant view toggle (grid / list)\n• Rich formatting, checklists, sketches, voice memos, and photo attachments\n• 8 calm background paper themes for every note\n• Reminders with system tray notifications\n• Private Hidden Vault with AES-256 encryption\n• One-click .zip transfer & backup archive"
                ),
                Checklist = new List<ChecklistItem>
                {
                    new ChecklistItem { Text = Loc.T("Создать первую заметку кнопкой +", "Create your first note with +"), IsChecked = true },
                    new ChecklistItem { Text = Loc.T("Попробовать сменить цвет темы заметки", "Try switching a note's glass theme"), IsChecked = false },
                    new ChecklistItem { Text = Loc.T("Настроить пароль для сейфа «Скрытые»", "Set up a password for the Hidden Vault"), IsChecked = false }
                }
            };
            store.Notes.Add(welcome);

            TaskItem t1 = new TaskItem
            {
                Text = Loc.T("Изучить перенос и бэкап заметок (.zip)", "Explore backup & transfer (.zip)"),
                Priority = 1,
                DueUtcTicks = DateTime.Now.AddHours(4).ToUniversalTime().Ticks,
                Repeat = "none"
            };
            store.Tasks.Add(t1);
            return store;
        }

        public static AppDataStore CreateDemoShowcaseStore(bool english)
        {
            string prev = Loc.CurrentLang;
            Loc.SetLang(english ? "en" : "ru");
            AppDataStore store = new AppDataStore();
            EnsureDefaults(store);
            store.Vault = CryptoVault.CreateConfig("demo-vault-key-2026");

            DateTime now = DateTime.UtcNow;

            NoteItem n1 = new NoteItem
            {
                Id = "demo-1",
                FolderId = "ideas",
                ThemeId = "cream",
                IsPinned = true,
                CreatedUtcTicks = now.AddDays(-2).Ticks,
                UpdatedUtcTicks = now.AddMinutes(-12).Ticks,
                ReminderUtcTicks = DateTime.Now.AddHours(3).ToUniversalTime().Ticks,
                ReminderRepeat = "daily",
                Title = english ? "Product Launch Notes" : "План запуска",
                BodyText = english
                    ? "Clean workspace with folders, checklists, sketches, voice memos, and interactive mind maps — press Ctrl+V to paste screenshots."
                    : "Чистое рабочее пространство с папками, чек-листами, рисунками, голосом и интерактивным древом мыслей — Ctrl+V вставляет скриншоты.",
                Tags = new List<string> { english ? "launch" : "запуск", english ? "notes" : "заметки" },
                MindMaps = new List<MindMapDiagram>
                {
                    new MindMapDiagram
                    {
                        Id = "demo-mm-1",
                        Title = english ? "Project ideas" : "Идеи проекта",
                        Nodes = new List<MindMapNode>
                        {
                            new MindMapNode { Id = "mm-root", ParentId = "", Text = english ? "Project ideas" : "Идеи проекта", ColorHex = "#FF9F0A" },
                            new MindMapNode { Id = "mm-1", ParentId = "mm-root", Text = english ? "Research" : "Анализ", ColorHex = "#3B82F6" },
                            new MindMapNode { Id = "mm-2", ParentId = "mm-root", Text = english ? "Design" : "Дизайн", ColorHex = "#FF9F0A" },
                            new MindMapNode { Id = "mm-2a", ParentId = "mm-2", Text = english ? "Wireframes" : "Макеты", ColorHex = "#A870E8" },
                            new MindMapNode { Id = "mm-2b", ParentId = "mm-2", Text = english ? "Colors" : "Палитра", ColorHex = "#FF9F0A" },
                            new MindMapNode { Id = "mm-3", ParentId = "mm-root", Text = english ? "Launch" : "Релиз", ColorHex = "#30B87A" }
                        }
                    }
                },
                Checklist = new List<ChecklistItem>
                {
                    new ChecklistItem { Text = english ? "Organize notes into folders" : "Разложить записи по папкам", IsChecked = true },
                    new ChecklistItem { Text = english ? "Export full .zip backup" : "Сделать полный .zip бэкап", IsChecked = false }
                }
            };

            NoteItem n2 = new NoteItem
            {
                Id = "demo-2",
                FolderId = "shopping",
                ThemeId = "default",
                IsPinned = true,
                CreatedUtcTicks = now.AddDays(-1).Ticks,
                UpdatedUtcTicks = now.AddMinutes(-44).Ticks,
                Title = english ? "Weekend Groceries" : "Список покупок",
                BodyText = english
                    ? "Pick up on the way home before Sunday dinner."
                    : "Заехать по дороге домой к вечеру.",
                Checklist = new List<ChecklistItem>
                {
                    new ChecklistItem { Text = english ? "Whole bean coffee" : "Кофе в зёрнах", IsChecked = true },
                    new ChecklistItem { Text = english ? "Avocados & sourdough" : "Авокадо и хлеб", IsChecked = true },
                    new ChecklistItem { Text = english ? "Greek yogurt & berries" : "Йогурт и ягоды", IsChecked = false }
                }
            };

            NoteItem n3 = new NoteItem
            {
                Id = "demo-3",
                FolderId = "work",
                ThemeId = "amber",
                CreatedUtcTicks = now.AddDays(-3).Ticks,
                UpdatedUtcTicks = now.AddHours(-3).Ticks,
                Title = english ? "Meeting Summary" : "Итоги встречи",
                BodyText = english
                    ? "Agreed on shipping both classic light paper and calm dark charcoal themes with one amber accent."
                    : "Договорились оставить спокойную светлую бумагу и тёмный графит с одним янтарным акцентом."
            };

            NoteItem n4 = new NoteItem
            {
                Id = "demo-4",
                FolderId = "personal",
                ThemeId = "mint",
                CreatedUtcTicks = now.AddDays(-5).Ticks,
                UpdatedUtcTicks = now.AddDays(-1).Ticks,
                Title = english ? "Trip Ideas" : "Идеи для поездки",
                BodyText = english
                    ? "Morning walk, cozy coffee spot, and sunset viewpoint by the river."
                    : "Утренняя прогулка, уютная кофейня и смотровая точка на закате."
            };

            NoteItem n5 = new NoteItem
            {
                Id = "demo-5",
                FolderId = "personal",
                ThemeId = "sky",
                CreatedUtcTicks = now.AddDays(-6).Ticks,
                UpdatedUtcTicks = now.AddDays(-2).Ticks,
                ReminderUtcTicks = DateTime.Now.AddDays(1).ToUniversalTime().Ticks,
                ReminderRepeat = "none",
                Title = english ? "Book Quotes" : "Цитаты из книг",
                BodyText = english
                    ? "Simplicity is about subtracting the obvious and adding the meaningful."
                    : "Простота — это искусство убирать лишнее и оставлять главное."
            };

            NoteItem n6 = new NoteItem
            {
                Id = "demo-6",
                FolderId = "work",
                ThemeId = "sage",
                IsHidden = true,
                CreatedUtcTicks = now.AddDays(-7).Ticks,
                UpdatedUtcTicks = now.AddDays(-3).Ticks,
                EncryptedPayload = "encrypted-demo-placeholder"
            };

            store.Notes.Add(n1);
            store.Notes.Add(n2);
            store.Notes.Add(n3);
            store.Notes.Add(n4);
            store.Notes.Add(n5);
            store.Notes.Add(n6);

            store.Tasks.Add(new TaskItem
            {
                Text = english ? "Check SHA-256 of installer release" : "Проверить SHA-256 установщика",
                Priority = 2,
                DueUtcTicks = DateTime.Now.AddHours(2).ToUniversalTime().Ticks,
                Repeat = "none"
            });
            store.Tasks.Add(new TaskItem
            {
                Text = english ? "Sync encrypted backup to cloud folder" : "Сделать резервную копию в облако",
                Priority = 1,
                DueUtcTicks = DateTime.Now.AddDays(1).ToUniversalTime().Ticks,
                Repeat = "weekly"
            });
            store.Tasks.Add(new TaskItem
            {
                Text = english ? "Reply to design feedback notes" : "Ответить по заметкам дизайна",
                Priority = 0,
                IsCompleted = true
            });

            Loc.SetLang(prev);
            return store;
        }

        // ====== Vault Encryption Helpers ======
        public string SerializePayload(NotePayload payload)
        {
            return _json.Serialize(payload);
        }

        public NotePayload DeserializePayload(string json)
        {
            if (string.IsNullOrEmpty(json)) return new NotePayload();
            NotePayload p = _json.Deserialize<NotePayload>(json);
            if (p == null) return new NotePayload();
            if (p.Checklist == null) p.Checklist = new List<ChecklistItem>();
            if (p.Images == null) p.Images = new List<NoteImage>();
            if (p.Audios == null) p.Audios = new List<NoteAudio>();
            if (p.MindMap == null) p.MindMap = new List<MindMapNode>();
            if (p.MindMaps == null) p.MindMaps = new List<MindMapDiagram>();
            if (p.MindMaps.Count == 0 && p.MindMap.Count > 0)
            {
                p.MindMaps.Add(new MindMapDiagram { Title = string.IsNullOrEmpty(p.Title) ? Loc.T("Древо мыслей", "Mind Map") : p.Title, Nodes = new List<MindMapNode>(p.MindMap) });
                p.MindMap.Clear();
            }
            if (p.Tags == null) p.Tags = new List<string>();
            return p;
        }

        public NotePayload ExtractPayload(NoteItem note)
        {
            NotePayload p = new NotePayload();
            p.Title = note.Title ?? "";
            p.BodyText = note.BodyText ?? "";
            p.BodyRtfBase64 = note.BodyRtfBase64 ?? "";
            p.Checklist = new List<ChecklistItem>();
            if (note.Checklist != null)
            {
                foreach (ChecklistItem c in note.Checklist)
                    p.Checklist.Add(new ChecklistItem { Id = c.Id, Text = c.Text, IsChecked = c.IsChecked });
            }
            p.Images = new List<NoteImage>();
            if (note.Images != null)
            {
                foreach (NoteImage img in note.Images)
                    p.Images.Add(new NoteImage { Id = img.Id, FileName = img.FileName, OriginalName = img.OriginalName, IsEncrypted = img.IsEncrypted });
            }
            p.Audios = new List<NoteAudio>();
            if (note.Audios != null)
            {
                foreach (NoteAudio a in note.Audios)
                    p.Audios.Add(new NoteAudio { Id = a.Id, FileName = a.FileName, Title = a.Title, DurationSeconds = a.DurationSeconds, IsEncrypted = a.IsEncrypted });
            }
            p.MindMap = new List<MindMapNode>();
            p.MindMaps = new List<MindMapDiagram>();
            if (note.MindMaps != null && note.MindMaps.Count > 0)
            {
                foreach (MindMapDiagram d in note.MindMaps)
                    p.MindMaps.Add(d.Clone());
            }
            else if (note.MindMap != null && note.MindMap.Count > 0)
            {
                MindMapDiagram mig = new MindMapDiagram { Title = string.IsNullOrEmpty(note.Title) ? Loc.T("Древо мыслей", "Mind Map") : note.Title };
                foreach (MindMapNode mm in note.MindMap)
                    mig.Nodes.Add(new MindMapNode { Id = mm.Id, ParentId = mm.ParentId, Text = mm.Text, ColorHex = mm.ColorHex, IsCollapsed = mm.IsCollapsed });
                p.MindMaps.Add(mig);
            }
            p.Tags = new List<string>();
            if (note.Tags != null)
            {
                foreach (string tg in note.Tags)
                    p.Tags.Add(tg);
            }
            return p;
        }

        public void SaveNoteEncrypted(NoteItem note, NotePayload payload, byte[] sessionKey)
        {
            Directory.CreateDirectory(MediaDir);
            if (payload.Images != null)
            {
                foreach (NoteImage img in payload.Images)
                {
                    if (!img.IsEncrypted && !string.IsNullOrEmpty(img.FileName))
                    {
                        string plainPath = Path.Combine(MediaDir, img.FileName);
                        if (File.Exists(plainPath))
                        {
                            byte[] raw = File.ReadAllBytes(plainPath);
                            byte[] enc = CryptoVault.EncryptBytes(raw, sessionKey);
                            string encName = img.FileName + ".enc";
                            File.WriteAllBytes(Path.Combine(MediaDir, encName), enc);
                            try { File.Delete(plainPath); } catch { }
                            img.FileName = encName;
                            img.IsEncrypted = true;
                        }
                    }
                }
            }
            if (payload.Audios != null)
            {
                foreach (NoteAudio aud in payload.Audios)
                {
                    if (!aud.IsEncrypted && !string.IsNullOrEmpty(aud.FileName))
                    {
                        string plainPath = Path.Combine(MediaDir, aud.FileName);
                        if (File.Exists(plainPath))
                        {
                            byte[] raw = File.ReadAllBytes(plainPath);
                            byte[] enc = CryptoVault.EncryptBytes(raw, sessionKey);
                            string encName = aud.FileName + ".enc";
                            File.WriteAllBytes(Path.Combine(MediaDir, encName), enc);
                            try { File.Delete(plainPath); } catch { }
                            aud.FileName = encName;
                            aud.IsEncrypted = true;
                        }
                    }
                }
            }

            string json = SerializePayload(payload);
            note.EncryptedPayload = CryptoVault.EncryptString(json, sessionKey);
            note.IsHidden = true;

            // Scrub plaintext copies from disk model
            note.Title = "";
            note.BodyText = "";
            note.BodyRtfBase64 = "";
            note.Checklist = new List<ChecklistItem>();
            note.Images = new List<NoteImage>();
            note.Audios = new List<NoteAudio>();
            note.MindMap = new List<MindMapNode>();
            note.MindMaps = new List<MindMapDiagram>();
            note.Tags = new List<string>();
            note.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
        }

        public NotePayload DecryptNotePayload(NoteItem note, byte[] sessionKey)
        {
            if (note == null || !note.IsHidden) return ExtractPayload(note);
            if (string.IsNullOrEmpty(note.EncryptedPayload)) return new NotePayload();
            string json = CryptoVault.DecryptString(note.EncryptedPayload, sessionKey);
            return DeserializePayload(json);
        }

        public void UnhideNote(NoteItem note, byte[] sessionKey)
        {
            NotePayload p = DecryptNotePayload(note, sessionKey);
            Directory.CreateDirectory(MediaDir);
            if (p.Images != null)
            {
                foreach (NoteImage img in p.Images)
                {
                    if (img.IsEncrypted && !string.IsNullOrEmpty(img.FileName))
                    {
                        string encPath = Path.Combine(MediaDir, img.FileName);
                        if (File.Exists(encPath))
                        {
                            byte[] enc = File.ReadAllBytes(encPath);
                            byte[] raw = CryptoVault.DecryptBytes(enc, sessionKey);
                            string plainName = img.FileName.EndsWith(".enc", StringComparison.OrdinalIgnoreCase)
                                ? img.FileName.Substring(0, img.FileName.Length - 4)
                                : img.FileName + ".png";
                            File.WriteAllBytes(Path.Combine(MediaDir, plainName), raw);
                            try { File.Delete(encPath); } catch { }
                            img.FileName = plainName;
                            img.IsEncrypted = false;
                        }
                    }
                }
            }

            if (p.Audios != null)
            {
                foreach (NoteAudio aud in p.Audios)
                {
                    if (aud.IsEncrypted && !string.IsNullOrEmpty(aud.FileName))
                    {
                        string encPath = Path.Combine(MediaDir, aud.FileName);
                        if (File.Exists(encPath))
                        {
                            byte[] enc = File.ReadAllBytes(encPath);
                            byte[] raw = CryptoVault.DecryptBytes(enc, sessionKey);
                            string plainName = aud.FileName.EndsWith(".enc", StringComparison.OrdinalIgnoreCase)
                                ? aud.FileName.Substring(0, aud.FileName.Length - 4)
                                : aud.FileName + ".wav";
                            File.WriteAllBytes(Path.Combine(MediaDir, plainName), raw);
                            try { File.Delete(encPath); } catch { }
                            aud.FileName = plainName;
                            aud.IsEncrypted = false;
                        }
                    }
                }
            }

            note.Title = p.Title ?? "";
            note.BodyText = p.BodyText ?? "";
            note.BodyRtfBase64 = p.BodyRtfBase64 ?? "";
            note.Checklist = p.Checklist ?? new List<ChecklistItem>();
            note.Images = p.Images ?? new List<NoteImage>();
            note.Audios = p.Audios ?? new List<NoteAudio>();
            note.MindMap = new List<MindMapNode>();
            note.MindMaps = p.MindMaps ?? new List<MindMapDiagram>();
            note.Tags = p.Tags ?? new List<string>();
            note.EncryptedPayload = "";
            note.IsHidden = false;
            note.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
        }

        public void ReencryptVault(AppDataStore store, byte[] oldKey, byte[] newKey, string newPassword)
        {
            foreach (NoteItem n in store.Notes)
            {
                if (!n.IsHidden || string.IsNullOrEmpty(n.EncryptedPayload)) continue;
                NotePayload p = DecryptNotePayload(n, oldKey);
                if (p.Images != null)
                {
                    foreach (NoteImage img in p.Images)
                    {
                        if (img.IsEncrypted && !string.IsNullOrEmpty(img.FileName))
                        {
                            string path = Path.Combine(MediaDir, img.FileName);
                            if (File.Exists(path))
                            {
                                byte[] encOld = File.ReadAllBytes(path);
                                byte[] raw = CryptoVault.DecryptBytes(encOld, oldKey);
                                byte[] encNew = CryptoVault.EncryptBytes(raw, newKey);
                                File.WriteAllBytes(path, encNew);
                            }
                        }
                    }
                }
                if (p.Audios != null)
                {
                    foreach (NoteAudio aud in p.Audios)
                    {
                        if (aud.IsEncrypted && !string.IsNullOrEmpty(aud.FileName))
                        {
                            string path = Path.Combine(MediaDir, aud.FileName);
                            if (File.Exists(path))
                            {
                                byte[] encOld = File.ReadAllBytes(path);
                                byte[] raw = CryptoVault.DecryptBytes(encOld, oldKey);
                                byte[] encNew = CryptoVault.EncryptBytes(raw, newKey);
                                File.WriteAllBytes(path, encNew);
                            }
                        }
                    }
                }
                string json = SerializePayload(p);
                n.EncryptedPayload = CryptoVault.EncryptString(json, newKey);
            }
            store.Vault = CryptoVault.CreateConfig(newPassword);
        }

        // ====== Media Helpers (never modifies user originals!) ======
        public NoteImage CopyImageToMedia(string sourceFilePath, bool encrypt, byte[] sessionKey)
        {
            if (IsInMemoryMode) return null;
            if (!File.Exists(sourceFilePath)) return null;
            Directory.CreateDirectory(MediaDir);

            string ext = Path.GetExtension(sourceFilePath);
            if (string.IsNullOrEmpty(ext)) ext = ".png";
            ext = ext.ToLowerInvariant();
            string fileName = Guid.NewGuid().ToString("N") + ext;
            string dest = Path.Combine(MediaDir, fileName);

            if (encrypt && sessionKey != null)
            {
                byte[] raw = File.ReadAllBytes(sourceFilePath);
                byte[] enc = CryptoVault.EncryptBytes(raw, sessionKey);
                fileName += ".enc";
                dest = Path.Combine(MediaDir, fileName);
                File.WriteAllBytes(dest, enc);
            }
            else
            {
                File.Copy(sourceFilePath, dest, true);
            }

            return new NoteImage
            {
                FileName = fileName,
                OriginalName = Path.GetFileName(sourceFilePath),
                IsEncrypted = encrypt && sessionKey != null
            };
        }

        public NoteImage SaveBitmapSourceToMedia(BitmapSource bmp, bool encrypt, byte[] sessionKey)
        {
            if (IsInMemoryMode || bmp == null) return null;
            Directory.CreateDirectory(MediaDir);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            byte[] raw;
            using (MemoryStream ms = new MemoryStream())
            {
                encoder.Save(ms);
                raw = ms.ToArray();
            }

            string fileName = Guid.NewGuid().ToString("N") + ".png";
            if (encrypt && sessionKey != null)
            {
                byte[] enc = CryptoVault.EncryptBytes(raw, sessionKey);
                fileName += ".enc";
                File.WriteAllBytes(Path.Combine(MediaDir, fileName), enc);
            }
            else
            {
                File.WriteAllBytes(Path.Combine(MediaDir, fileName), raw);
            }

            return new NoteImage
            {
                FileName = fileName,
                OriginalName = "clipboard_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png",
                IsEncrypted = encrypt && sessionKey != null
            };
        }

        public NoteAudio SaveAudioFileToMedia(string wavTempPath, string title, int durationSeconds, bool encrypt, byte[] sessionKey)
        {
            if (IsInMemoryMode || !File.Exists(wavTempPath)) return null;
            Directory.CreateDirectory(MediaDir);
            string fileName = Guid.NewGuid().ToString("N") + ".wav";
            if (encrypt && sessionKey != null)
            {
                byte[] raw = File.ReadAllBytes(wavTempPath);
                byte[] enc = CryptoVault.EncryptBytes(raw, sessionKey);
                fileName += ".enc";
                File.WriteAllBytes(Path.Combine(MediaDir, fileName), enc);
            }
            else
            {
                File.Copy(wavTempPath, Path.Combine(MediaDir, fileName), true);
            }
            return new NoteAudio
            {
                FileName = fileName,
                Title = title,
                DurationSeconds = durationSeconds,
                IsEncrypted = encrypt && sessionKey != null
            };
        }

        public byte[] LoadAudioBytes(NoteAudio aud, byte[] sessionKey)
        {
            if (aud == null || string.IsNullOrEmpty(aud.FileName)) return null;
            string full = Path.Combine(MediaDir, aud.FileName);
            if (!File.Exists(full)) return null;
            byte[] raw = File.ReadAllBytes(full);
            if (aud.IsEncrypted)
            {
                if (sessionKey == null) return null;
                return CryptoVault.DecryptBytes(raw, sessionKey);
            }
            return raw;
        }

        public BitmapImage LoadNoteBitmap(NoteImage img, byte[] sessionKey, int decodeWidth)
        {
            if (img == null || string.IsNullOrEmpty(img.FileName)) return null;
            string fullPath = Path.Combine(MediaDir, img.FileName);
            if (!File.Exists(fullPath)) return null;

            try
            {
                byte[] bytes;
                if (img.IsEncrypted)
                {
                    if (sessionKey == null) return null;
                    byte[] enc = File.ReadAllBytes(fullPath);
                    bytes = CryptoVault.DecryptBytes(enc, sessionKey);
                }
                else
                {
                    bytes = File.ReadAllBytes(fullPath);
                }

                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                if (decodeWidth > 0) bi.DecodePixelWidth = decodeWidth;
                bi.StreamSource = new MemoryStream(bytes);
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch
            {
                return null;
            }
        }

        // ====== Disk Space Safety ======
        public static bool HasFreeSpace(string path, long requiredBytes)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(path));
                if (string.IsNullOrEmpty(root)) return true;
                DriveInfo di = new DriveInfo(root);
                return di.AvailableFreeSpace >= requiredBytes;
            }
            catch
            {
                return true;
            }
        }

        // ====== Export Single Note ======
        public static string FormatNoteAsPlainText(NotePayload p, string folderName, DateTime updatedUtc)
        {
            StringBuilder sb = new StringBuilder();
            if (!string.IsNullOrEmpty(p.Title))
            {
                sb.AppendLine(p.Title);
                sb.AppendLine(new string('=', Math.Min(48, Math.Max(12, p.Title.Length))));
            }
            sb.AppendLine(string.Format("{0}: {1}  |  {2}: {3}",
                Loc.T("Папка", "Folder"), folderName,
                Loc.T("Обновлено", "Updated"), updatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
            sb.AppendLine();
            if (!string.IsNullOrEmpty(p.BodyText))
            {
                sb.AppendLine(p.BodyText.TrimEnd());
                sb.AppendLine();
            }
            if (p.Checklist != null && p.Checklist.Count > 0)
            {
                sb.AppendLine(Loc.T("Список дел:", "Checklist:"));
                foreach (ChecklistItem c in p.Checklist)
                    sb.AppendLine((c.IsChecked ? "[x] " : "[ ] ") + c.Text);
                sb.AppendLine();
            }
            if (p.MindMaps != null && p.MindMaps.Count > 0)
            {
                foreach (MindMapDiagram d in p.MindMaps)
                {
                    sb.AppendLine("[" + (string.IsNullOrEmpty(d.Title) ? Loc.T("Древо мыслей", "Mind Map") : d.Title) + "]");
                    AppendMindMapOutline(sb, d.Nodes, "", 0, false);
                    sb.AppendLine();
                }
            }
            return sb.ToString();
        }

        private static void AppendMindMapOutline(StringBuilder sb, List<MindMapNode> nodes, string parentId, int depth, bool markdown)
        {
            if (nodes == null || depth > 12) return;
            foreach (MindMapNode n in nodes)
            {
                string pid = n.ParentId ?? "";
                if (pid != parentId) continue;
                sb.Append(new string(' ', depth * 2));
                sb.Append(markdown ? "- " : "• ");
                sb.AppendLine(n.Text ?? "");
                AppendMindMapOutline(sb, nodes, n.Id, depth + 1, markdown);
            }
        }

        public static string FormatNoteAsMarkdown(NotePayload p, string folderName, DateTime updatedUtc)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# " + (string.IsNullOrEmpty(p.Title) ? Loc.T("Без названия", "Untitled") : p.Title));
            sb.AppendLine();
            sb.AppendLine(string.Format("> **{0}:** {1} · **{2}:** {3}",
                Loc.T("Папка", "Folder"), folderName,
                Loc.T("Обновлено", "Updated"), updatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
            sb.AppendLine();
            if (!string.IsNullOrEmpty(p.BodyText))
            {
                sb.AppendLine(p.BodyText.TrimEnd());
                sb.AppendLine();
            }
            if (p.Checklist != null && p.Checklist.Count > 0)
            {
                foreach (ChecklistItem c in p.Checklist)
                    sb.AppendLine((c.IsChecked ? "- [x] " : "- [ ] ") + c.Text);
                sb.AppendLine();
            }
            if (p.MindMaps != null && p.MindMaps.Count > 0)
            {
                foreach (MindMapDiagram d in p.MindMaps)
                {
                    sb.AppendLine("### " + (string.IsNullOrEmpty(d.Title) ? Loc.T("Древо мыслей", "Mind Map") : d.Title));
                    AppendMindMapOutline(sb, d.Nodes, "", 0, true);
                    sb.AppendLine();
                }
            }
            return sb.ToString();
        }

        public static string FormatNoteAsHtml(NotePayload p, string folderName, DateTime updatedUtc, ThemeInfo theme)
        {
            string title = WebUtility.HtmlEncode(string.IsNullOrEmpty(p.Title) ? Loc.T("Без названия", "Untitled") : p.Title);
            string body = WebUtility.HtmlEncode(p.BodyText ?? "").Replace("\r\n", "<br/>").Replace("\n", "<br/>");
            StringBuilder list = new StringBuilder();
            if (p.Checklist != null && p.Checklist.Count > 0)
            {
                list.AppendLine("<ul class=\"cl\">");
                foreach (ChecklistItem c in p.Checklist)
                {
                    string cls = c.IsChecked ? " class=\"done\"" : "";
                    string mark = c.IsChecked ? "&#10003;" : "";
                    list.AppendLine(string.Format("<li{0}><span class=\"box\">{1}</span>{2}</li>", cls, mark, WebUtility.HtmlEncode(c.Text)));
                }
                list.AppendLine("</ul>");
            }
            return "<!doctype html><html lang=\"" + Loc.CurrentLang + "\"><head><meta charset=\"utf-8\"/><title>" + title + "</title>"
                + "<style>body{margin:0;padding:48px 20px;font-family:system-ui,'Segoe UI Variable Text','Segoe UI',sans-serif;background:#0b0c12;color:#f5f5f7}"
                + ".card{max-width:740px;margin:0 auto;padding:36px 40px;border-radius:24px;background:" + theme.DarkEditorBg + ";border:1px solid rgba(255,255,255,.12);box-shadow:0 28px 80px rgba(0,0,0,.55)}"
                + "h1{margin:0 0 10px;font-size:28px;color:#fff}.meta{font-size:13px;color:rgba(255,255,255,.55);margin-bottom:24px;padding-bottom:16px;border-bottom:1px solid rgba(255,255,255,.1)}"
                + ".body{line-height:1.7;font-size:15.5px;color:rgba(255,255,255,.88)}.cl{list-style:none;padding:0;margin:24px 0 0}"
                + ".cl li{display:flex;align-items:center;gap:12px;padding:10px 0;border-bottom:1px solid rgba(255,255,255,.06)}"
                + ".cl li.done{color:rgba(255,255,255,.42);text-decoration:line-through}"
                + ".box{width:20px;height:20px;border-radius:50%;border:1.5px solid " + theme.AccentHex + ";display:inline-flex;align-items:center;justify-content:center;font-size:12px;color:#fff;flex-shrink:0}"
                + ".cl li.done .box{background:" + theme.AccentHex + "}.foot{margin-top:28px;font-size:12px;color:rgba(255,255,255,.35)}</style></head>"
                + "<body><div class=\"card\"><h1>" + title + "</h1>"
                + "<div class=\"meta\">" + WebUtility.HtmlEncode(folderName) + " &middot; " + updatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + "</div>"
                + "<div class=\"body\">" + body + "</div>" + list.ToString()
                + "<div class=\"foot\">Exported from LumiNote &middot; Master202p</div></div></body></html>";
        }

        // ====== Backup / Transfer (.zip archive) ======
        public long ExportBackupZip(AppDataStore store, AppSettings settings, string zipPath)
        {
            if (IsInMemoryMode) return 0;
            SaveStore(store);
            SaveSettings(settings);

            long estSize = 2 * 1024 * 1024;
            if (Directory.Exists(MediaDir))
            {
                foreach (string f in Directory.GetFiles(MediaDir))
                    estSize += new FileInfo(f).Length;
            }
            if (!HasFreeSpace(zipPath, estSize + 1024 * 1024))
                throw new IOException(Loc.T("Недостаточно свободного места на диске для создания резервной копии.", "Not enough free disk space to create the backup."));

            string tmpZip = zipPath + ".luminote.tmp";
            if (File.Exists(tmpZip)) File.Delete(tmpZip);

            using (ZipArchive zip = ZipFile.Open(tmpZip, ZipArchiveMode.Create))
            {
                if (File.Exists(NotesPath))
                    zip.CreateEntryFromFile(NotesPath, "notes.json", CompressionLevel.Optimal);
                if (File.Exists(SettingsPath))
                    zip.CreateEntryFromFile(SettingsPath, "settings.json", CompressionLevel.Optimal);

                if (Directory.Exists(MediaDir))
                {
                    foreach (string f in Directory.GetFiles(MediaDir))
                    {
                        string name = Path.GetFileName(f);
                        zip.CreateEntryFromFile(f, "media/" + name, CompressionLevel.Optimal);
                    }
                }
            }

            if (File.Exists(zipPath)) File.Delete(zipPath);
            File.Move(tmpZip, zipPath);
            return new FileInfo(zipPath).Length;
        }

        public int ImportBackupZipMerge(AppDataStore targetStore, string zipPath)
        {
            if (!File.Exists(zipPath)) throw new FileNotFoundException(zipPath);
            int addedCount = 0;

            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                ZipArchiveEntry notesEntry = zip.GetEntry("notes.json");
                if (notesEntry == null)
                    throw new InvalidDataException(Loc.T("Архив не содержит файл notes.json.", "The archive does not contain notes.json."));

                AppDataStore incoming;
                using (StreamReader sr = new StreamReader(notesEntry.Open(), Encoding.UTF8))
                {
                    incoming = _json.Deserialize<AppDataStore>(sr.ReadToEnd());
                }
                if (incoming == null)
                    throw new InvalidDataException(Loc.T("Не удалось прочитать notes.json из архива.", "Could not parse notes.json from archive."));

                EnsureDefaults(incoming);
                EnsureDefaults(targetStore);

                // Merge vault config only if target isn't configured yet
                if (!targetStore.Vault.IsConfigured && incoming.Vault.IsConfigured)
                    targetStore.Vault = incoming.Vault;

                HashSet<string> folderIds = new HashSet<string>();
                foreach (FolderItem f in targetStore.Folders) folderIds.Add(f.Id);
                foreach (FolderItem f in incoming.Folders)
                {
                    if (!folderIds.Contains(f.Id))
                    {
                        targetStore.Folders.Add(f);
                        folderIds.Add(f.Id);
                    }
                }

                HashSet<string> noteIds = new HashSet<string>();
                foreach (NoteItem n in targetStore.Notes) noteIds.Add(n.Id);
                foreach (NoteItem n in incoming.Notes)
                {
                    if (!noteIds.Contains(n.Id))
                    {
                        targetStore.Notes.Add(n);
                        noteIds.Add(n.Id);
                        addedCount++;
                    }
                }

                HashSet<string> taskIds = new HashSet<string>();
                foreach (TaskItem t in targetStore.Tasks) taskIds.Add(t.Id);
                foreach (TaskItem t in incoming.Tasks)
                {
                    if (!taskIds.Contains(t.Id))
                    {
                        targetStore.Tasks.Add(t);
                        taskIds.Add(t.Id);
                        addedCount++;
                    }
                }

                // Restore media files that don't exist locally (protecting against zip slip!)
                if (!IsInMemoryMode)
                {
                    Directory.CreateDirectory(MediaDir);
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string en = entry.FullName.Replace('\\', '/');
                        if (!en.StartsWith("media/", StringComparison.OrdinalIgnoreCase)) continue;
                        string fileName = Path.GetFileName(en);
                        if (string.IsNullOrEmpty(fileName) || fileName.Contains("..")) continue;
                        string dest = Path.Combine(MediaDir, fileName);
                        if (!File.Exists(dest))
                        {
                            entry.ExtractToFile(dest, false);
                        }
                    }
                }
            }

            SaveStore(targetStore);
            return addedCount;
        }

        public NoteItem ImportTextFile(string filePath, string folderId)
        {
            string content = File.ReadAllText(filePath, Encoding.UTF8);
            string title = Path.GetFileNameWithoutExtension(filePath);
            NoteItem note = new NoteItem
            {
                FolderId = string.IsNullOrEmpty(folderId) || folderId == "all" || folderId == "hidden" || folderId == "trash" ? "" : folderId,
                ThemeId = "default",
                Title = title,
                BodyText = content
            };
            return note;
        }

        public string SyncToCloudFolder(AppDataStore store, AppSettings settings)
        {
            if (settings == null || string.IsNullOrEmpty(settings.cloudBackupFolder))
                return null;
            if (!Directory.Exists(settings.cloudBackupFolder))
                Directory.CreateDirectory(settings.cloudBackupFolder);
            string target = Path.Combine(settings.cloudBackupFolder, "LumiNote-Backup-Latest.zip");
            ExportBackupZip(store, settings, target);
            settings.lastCloudBackupUtc = DateTime.UtcNow.ToString("o");
            SaveSettings(settings);
            return target;
        }
    }
}
