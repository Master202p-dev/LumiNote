using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace LumiNote
{
    public static class AppMeta
    {
        public const string AppName = "LumiNote";
        public const string Version = VersionInfo.Current;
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
        public string DarkCardBg;
        public string DarkEditorBg;
        public string DarkBorder;
        public string LightCardBg;
        public string LightEditorBg;
        public string LightBorder;
        public string AccentHex;
        public string SwatchHex;

        public string DisplayName { get { return Loc.T(NameRu, NameEn); } }
    }

    public static class NoteThemes
    {
        // Calm minimalist paper skins (Light + Dark) — single amber hierarchy
        public static readonly ThemeInfo[] All = new ThemeInfo[]
        {
            new ThemeInfo { Id = "default",  NameRu = "Стандарт", NameEn = "Default",
                DarkCardBg = "#1C1C1F", DarkEditorBg = "#161618", DarkBorder = "#1EFFFFFF",
                LightCardBg = "#FFFFFF", LightEditorBg = "#FFFFFF", LightBorder = "#14000000",
                AccentHex = "#FF9F0A", SwatchHex = "#8E8E93" },
            new ThemeInfo { Id = "cream",    NameRu = "Бумага",   NameEn = "Paper",
                DarkCardBg = "#24211A", DarkEditorBg = "#1D1B15", DarkBorder = "#2BFFE4A8",
                LightCardBg = "#FFFBF0", LightEditorBg = "#FFFDF7", LightBorder = "#24C9A44C",
                AccentHex = "#FF9F0A", SwatchHex = "#F5DFAD" },
            new ThemeInfo { Id = "amber",    NameRu = "Янтарь",   NameEn = "Amber",
                DarkCardBg = "#2A2115", DarkEditorBg = "#211A11", DarkBorder = "#3BFF9F0A",
                LightCardBg = "#FFF3DC", LightEditorBg = "#FFF8EB", LightBorder = "#2EFF9F0A",
                AccentHex = "#FF9F0A", SwatchHex = "#FFB84D" },
            new ThemeInfo { Id = "mint",     NameRu = "Мята",     NameEn = "Mint",
                DarkCardBg = "#182420", DarkEditorBg = "#141D1A", DarkBorder = "#2B7BD6AA",
                LightCardBg = "#EEF8F3", LightEditorBg = "#F5FBF8", LightBorder = "#2246A678",
                AccentHex = "#30B87A", SwatchHex = "#A7DFC4" },
            new ThemeInfo { Id = "sky",      NameRu = "Небо",     NameEn = "Sky",
                DarkCardBg = "#182029", DarkEditorBg = "#131921", DarkBorder = "#2B7BB4FF",
                LightCardBg = "#EEF5FE", LightEditorBg = "#F5F9FF", LightBorder = "#224B89E0",
                AccentHex = "#3B82F6", SwatchHex = "#A8C9F8" },
            new ThemeInfo { Id = "lavender", NameRu = "Лаванда",  NameEn = "Lavender",
                DarkCardBg = "#211C28", DarkEditorBg = "#1A1620", DarkBorder = "#2BC49AF2",
                LightCardBg = "#F5F0FC", LightEditorBg = "#F9F6FE", LightBorder = "#228E5FD6",
                AccentHex = "#A870E8", SwatchHex = "#CDB4F0" },
            new ThemeInfo { Id = "rose",     NameRu = "Персик",   NameEn = "Blush",
                DarkCardBg = "#291C1F", DarkEditorBg = "#201618", DarkBorder = "#2BFF9AAA",
                LightCardBg = "#FEF1F3", LightEditorBg = "#FFF7F8", LightBorder = "#22D96B7F",
                AccentHex = "#E86C82", SwatchHex = "#F5B8C3" },
            new ThemeInfo { Id = "graphite", NameRu = "Сланец",   NameEn = "Slate",
                DarkCardBg = "#1E2024", DarkEditorBg = "#17181B", DarkBorder = "#24FFFFFF",
                LightCardBg = "#F0F2F5", LightEditorBg = "#F7F8FA", LightBorder = "#1C000000",
                AccentHex = "#FF9F0A", SwatchHex = "#C2C8D1" }
        };

        public static ThemeInfo Get(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < All.Length; i++)
                {
                    if (All[i].Id == id) return All[i];
                }
                if (id == "sapphire") return All[4];
                if (id == "emerald") return All[3];
                if (id == "sage") return All[3];
                if (id == "sunset") return All[6];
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
        public bool IsCollapsed { get; set; }

        public MindMapNode()
        {
            Id = Guid.NewGuid().ToString("N");
            ParentId = "";
            Text = "";
            ColorHex = "#FF9F0A";
            IsCollapsed = false;
        }
    }

    public class MindMapDiagram
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public List<MindMapNode> Nodes { get; set; }

        public MindMapDiagram()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "";
            Nodes = new List<MindMapNode>();
        }

        public static MindMapDiagram CreateStarter(string rootText, bool isEnglish)
        {
            MindMapDiagram d = new MindMapDiagram();
            d.Title = string.IsNullOrEmpty(rootText) ? (isEnglish ? "Mind Map" : "Древо мыслей") : rootText;
            MindMapNode root = new MindMapNode
            {
                ParentId = "",
                Text = string.IsNullOrEmpty(rootText) ? (isEnglish ? "Main Idea" : "Главная идея") : rootText,
                ColorHex = "#FF9F0A"
            };
            MindMapNode b1 = new MindMapNode { ParentId = root.Id, Text = isEnglish ? "Idea 1" : "Идея 1", ColorHex = "#3B82F6" };
            MindMapNode b2 = new MindMapNode { ParentId = root.Id, Text = isEnglish ? "Idea 2" : "Идея 2", ColorHex = "#30B87A" };
            d.Nodes.Add(root);
            d.Nodes.Add(b1);
            d.Nodes.Add(b2);
            return d;
        }

        public MindMapDiagram Clone()
        {
            MindMapDiagram copy = new MindMapDiagram { Id = Id, Title = Title };
            if (Nodes != null)
            {
                foreach (MindMapNode n in Nodes)
                {
                    copy.Nodes.Add(new MindMapNode
                    {
                        Id = n.Id,
                        ParentId = n.ParentId,
                        Text = n.Text,
                        ColorHex = n.ColorHex,
                        IsCollapsed = n.IsCollapsed
                    });
                }
            }
            return copy;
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
        public List<MindMapDiagram> MindMaps { get; set; }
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
            MindMaps = new List<MindMapDiagram>();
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
        public List<MindMapDiagram> MindMaps { get; set; }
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
            MindMaps = new List<MindMapDiagram>();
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
        public string theme { get; set; } // dark | light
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
            theme = "dark";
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
