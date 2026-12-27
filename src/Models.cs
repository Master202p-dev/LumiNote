using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace LumiNote
{
    public static class AppMeta
    {
        public const string AppName = "LumiNote";
        public const string Version = "1.1.0";
        public const string Author = "Master202p";
        public const string RepoUrl = "https://github.com/Master202p-dev/LumiNote";
        public const string SiteUrl = "https://master202p-dev.github.io/LumiNote/";
        public const string ManifestUrl = "https://master202p-dev.github.io/LumiNote/manifest.json";
    }

    public class ThemeInfo
    {
        public string Id;
        public string NameRu;
        public string NameEn;
        public string CardBgHex;
        public string CardBorderHex;
        public string AccentHex;
        public string EditorTintHex;
        public string SwatchHex;

        public string DisplayName { get { return Loc.T(NameRu, NameEn); } }

        public Color ToColor(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        public SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = new SolidColorBrush(ToColor(hex));
            b.Freeze();
            return b;
        }
    }

    public static class NoteThemes
    {
        public static readonly ThemeInfo[] All = new ThemeInfo[]
        {
            new ThemeInfo { Id = "graphite", NameRu = "Графит", NameEn = "Graphite", CardBgHex = "#241E2230", CardBorderHex = "#2AFFFFFF", AccentHex = "#0A84FF", EditorTintHex = "#141620", SwatchHex = "#3A3F54" },
            new ThemeInfo { Id = "amber", NameRu = "Янтарь", NameEn = "Amber", CardBgHex = "#2B3B2B14", CardBorderHex = "#52FF9F0A", AccentHex = "#FF9F0A", EditorTintHex = "#1F1910", SwatchHex = "#FF9F0A" },
            new ThemeInfo { Id = "sapphire", NameRu = "Сапфир", NameEn = "Sapphire", CardBgHex = "#2B102847", CardBorderHex = "#520A84FF", AccentHex = "#0A84FF", EditorTintHex = "#101A29", SwatchHex = "#0A84FF" },
            new ThemeInfo { Id = "lavender", NameRu = "Лаванда", NameEn = "Lavender", CardBgHex = "#2B2D1845", CardBorderHex = "#52BF5AF2", AccentHex = "#BF5AF2", EditorTintHex = "#1B1326", SwatchHex = "#BF5AF2" },
            new ThemeInfo { Id = "emerald", NameRu = "Изумруд", NameEn = "Emerald", CardBgHex = "#2B103326", CardBorderHex = "#5230D158", AccentHex = "#30D158", EditorTintHex = "#101F1A", SwatchHex = "#30D158" },
            new ThemeInfo { Id = "rose", NameRu = "Роза", NameEn = "Rose", CardBgHex = "#2B3B1626", CardBorderHex = "#52FF375F", AccentHex = "#FF375F", EditorTintHex = "#21121A", SwatchHex = "#FF375F" },
            new ThemeInfo { Id = "sunset", NameRu = "Закат", NameEn = "Sunset", CardBgHex = "#2B3E1F14", CardBorderHex = "#52FF6961", AccentHex = "#FF6961", EditorTintHex = "#221512", SwatchHex = "#FF6961" },
            new ThemeInfo { Id = "sage", NameRu = "Шалфей", NameEn = "Sage", CardBgHex = "#2B1A3336", CardBorderHex = "#5264D2FF", AccentHex = "#64D2FF", EditorTintHex = "#121E21", SwatchHex = "#64D2FF" }
        };

        public static ThemeInfo Get(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < All.Length; i++)
                {
                    if (All[i].Id == id) return All[i];
                }
            }
            return All[0];
        }
    }

    public class FolderItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ColorHex { get; set; }
        public string Icon { get; set; }
        public bool IsSystem { get; set; }

        public FolderItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "";
            ColorHex = "#0A84FF";
            Icon = "📁";
            IsSystem = false;
        }
    }

    public class ChecklistItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public bool IsChecked { get; set; }

        public ChecklistItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Text = "";
            IsChecked = false;
        }
    }

    public class NoteImage
    {
        public string Id { get; set; }
        public string FileName { get; set; }
        public string OriginalName { get; set; }
        public bool IsEncrypted { get; set; }

        public NoteImage()
        {
            Id = Guid.NewGuid().ToString("N");
            FileName = "";
            OriginalName = "";
            IsEncrypted = false;
        }
    }

    public class NoteAudio
    {
        public string Id { get; set; }
        public string FileName { get; set; }
        public string Title { get; set; }
        public int DurationSeconds { get; set; }
        public bool IsEncrypted { get; set; }

        public NoteAudio()
        {
            Id = Guid.NewGuid().ToString("N");
            FileName = "";
            Title = "";
            DurationSeconds = 0;
            IsEncrypted = false;
        }
    }

    public class MindMapNode
    {
        public string Id { get; set; }
        public string ParentId { get; set; }
        public string Text { get; set; }
        public string ColorHex { get; set; }

        public MindMapNode()
        {
            Id = Guid.NewGuid().ToString("N");
            ParentId = "";
            Text = "";
            ColorHex = "#0A84FF";
        }
    }

    public class NotePayload
    {
        public string Title { get; set; }
        public string BodyText { get; set; }
        public string BodyRtfBase64 { get; set; }
        public List<ChecklistItem> Checklist { get; set; }
        public List<NoteImage> Images { get; set; }
        public List<NoteAudio> Audios { get; set; }
        public List<MindMapNode> MindMap { get; set; }
        public List<string> Tags { get; set; }

        public NotePayload()
        {
            Title = "";
            BodyText = "";
            BodyRtfBase64 = "";
            Checklist = new List<ChecklistItem>();
            Images = new List<NoteImage>();
            Audios = new List<NoteAudio>();
            MindMap = new List<MindMapNode>();
            Tags = new List<string>();
        }
    }

    public class NoteItem
    {
        public string Id { get; set; }
        public string FolderId { get; set; }
        public string ThemeId { get; set; }
        public bool IsPinned { get; set; }
        public bool IsHidden { get; set; }
        public bool IsTrashed { get; set; }
        public long CreatedUtcTicks { get; set; }
        public long UpdatedUtcTicks { get; set; }
        public long? TrashedUtcTicks { get; set; }

        // Reminder (UTC ticks when set)
        public long? ReminderUtcTicks { get; set; }
        public string ReminderRepeat { get; set; } // none, daily, weekdays, weekly, monthly
        public bool ReminderNotified { get; set; }

        // Plain fields (used when IsHidden == false; cleared when saved encrypted!)
        public string Title { get; set; }
        public string BodyText { get; set; }
        public string BodyRtfBase64 { get; set; }
        public List<ChecklistItem> Checklist { get; set; }
        public List<NoteImage> Images { get; set; }
        public List<NoteAudio> Audios { get; set; }
        public List<MindMapNode> MindMap { get; set; }
        public List<string> Tags { get; set; }

        // Encrypted JSON blob of NotePayload when IsHidden == true
        public string EncryptedPayload { get; set; }

        public NoteItem()
        {
            Id = Guid.NewGuid().ToString("N");
            FolderId = "personal";
            ThemeId = "graphite";
            CreatedUtcTicks = DateTime.UtcNow.Ticks;
            UpdatedUtcTicks = DateTime.UtcNow.Ticks;
            ReminderRepeat = "none";
            Title = "";
            BodyText = "";
            BodyRtfBase64 = "";
            Checklist = new List<ChecklistItem>();
            Images = new List<NoteImage>();
            Audios = new List<NoteAudio>();
            MindMap = new List<MindMapNode>();
            Tags = new List<string>();
            EncryptedPayload = "";
        }

        public DateTime CreatedUtc { get { return new DateTime(CreatedUtcTicks, DateTimeKind.Utc); } }
        public DateTime UpdatedUtc { get { return new DateTime(UpdatedUtcTicks, DateTimeKind.Utc); } }
        public DateTime? ReminderLocal
        {
            get
            {
                if (!ReminderUtcTicks.HasValue) return null;
                return new DateTime(ReminderUtcTicks.Value, DateTimeKind.Utc).ToLocalTime();
            }
        }
    }

    public class TaskItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public bool IsCompleted { get; set; }
        public int Priority { get; set; } // 0=normal, 1=medium, 2=high
        public long CreatedUtcTicks { get; set; }
        public long? DueUtcTicks { get; set; }
        public string Repeat { get; set; } // none, daily, weekdays, weekly, monthly
        public bool ReminderNotified { get; set; }

        public TaskItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Text = "";
            Priority = 0;
            CreatedUtcTicks = DateTime.UtcNow.Ticks;
            Repeat = "none";
        }

        public DateTime? DueLocal
        {
            get
            {
                if (!DueUtcTicks.HasValue) return null;
                return new DateTime(DueUtcTicks.Value, DateTimeKind.Utc).ToLocalTime();
            }
        }
    }

    public class VaultConfig
    {
        public bool IsConfigured { get; set; }
        public string SaltBase64 { get; set; }
        public string HashBase64 { get; set; }
        public int Iterations { get; set; }

        public VaultConfig()
        {
            IsConfigured = false;
            SaltBase64 = "";
            HashBase64 = "";
            Iterations = 50000;
        }
    }

    public class AppDataStore
    {
        public int SchemaVersion { get; set; }
        public List<FolderItem> Folders { get; set; }
        public List<NoteItem> Notes { get; set; }
        public List<TaskItem> Tasks { get; set; }
        public VaultConfig Vault { get; set; }

        public AppDataStore()
        {
            SchemaVersion = 1;
            Folders = new List<FolderItem>();
            Notes = new List<NoteItem>();
            Tasks = new List<TaskItem>();
            Vault = new VaultConfig();
        }
    }

    public class AppSettings
    {
        public string lang { get; set; }
        public string viewMode { get; set; } // grid | list
        public bool topMost { get; set; }
        public bool minimizeToTray { get; set; }
        public bool autoLockVault { get; set; }
        public bool autoCloudBackup { get; set; }
        public string cloudBackupFolder { get; set; }
        public string lastCloudBackupUtc { get; set; }
        public string sortMode { get; set; } // updated | created | title
        public double windowWidth { get; set; }
        public double windowHeight { get; set; }

        public AppSettings()
        {
            lang = "ru";
            viewMode = "grid";
            topMost = false;
            minimizeToTray = true;
            autoLockVault = true;
            autoCloudBackup = false;
            cloudBackupFolder = "";
            lastCloudBackupUtc = "";
            sortMode = "updated";
            windowWidth = 1320;
            windowHeight = 820;
        }
    }

    public class UpdateManifestInfo
    {
        public string app { get; set; }
        public string version { get; set; }
        public string released { get; set; }
        public string siteUrl { get; set; }
        public string repoUrl { get; set; }
        public string installerUrl { get; set; }
        public long installerSize { get; set; }
        public string installerSha256 { get; set; }
        public List<string> notes { get; set; }
        public List<string> notes_en { get; set; }
    }
}
