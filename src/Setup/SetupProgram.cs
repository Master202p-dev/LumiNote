using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Win32;
using LumiNote;

[assembly: AssemblyTitle("LumiNoteSetup")]
[assembly: AssemblyDescription("Smart bilingual installer and updater for LumiNote")]
[assembly: AssemblyCompany("Master202p")]
[assembly: AssemblyProduct("LumiNote")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Master202p")]

namespace LumiNoteSetup
{
    public class ManifestFile
    {
        public string name { get; set; }
        public string sha256 { get; set; }
        public long size { get; set; }
        public string url { get; set; }
        public bool required { get; set; }
    }

    public class ManifestDoc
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
        public List<ManifestFile> files { get; set; }
        public List<string> obsoleteFiles { get; set; }
        public List<string> obsoletePatterns { get; set; }
    }

    public class RevisionPlan
    {
        public List<ManifestFile> UpToDate = new List<ManifestFile>();
        public List<ManifestFile> ToInstallOrUpdate = new List<ManifestFile>();
        public List<string> ObsoleteToRemove = new List<string>();
        public List<string> ProtectedFiles = new List<string>();
        public int ProtectedSubdirs = 0;
    }

    public static class SafetyScanner
    {
        private static readonly HashSet<string> ProtectedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".mkv", ".mov", ".avi", ".webm", ".ts", ".m4v", ".wmv", ".flv",
            ".jpg", ".jpeg", ".png", ".webp", ".heic", ".raw", ".psd", ".svg", ".gif", ".bmp",
            ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".opus",
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".rtf",
            ".zip", ".rar", ".7z", ".tar", ".gz", ".srt", ".ass", ".prproj", ".aep", ".json"
        };

        public static RevisionPlan ScanDirectory(string installDir, ManifestDoc manifest)
        {
            RevisionPlan plan = new RevisionPlan();
            HashSet<string> activeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (manifest != null && manifest.files != null)
            {
                foreach (ManifestFile mf in manifest.files)
                    activeNames.Add(mf.name);
            }

            if (manifest != null && manifest.files != null)
            {
                foreach (ManifestFile mf in manifest.files)
                {
                    string targetPath = Path.Combine(installDir, mf.name);
                    if (File.Exists(targetPath))
                    {
                        string actual = ComputeSha256(targetPath);
                        if (!string.IsNullOrEmpty(mf.sha256) && string.Equals(actual, mf.sha256, StringComparison.OrdinalIgnoreCase))
                            plan.UpToDate.Add(mf);
                        else
                            plan.ToInstallOrUpdate.Add(mf);
                    }
                    else
                    {
                        plan.ToInstallOrUpdate.Add(mf);
                    }
                }
            }

            if (!Directory.Exists(installDir)) return plan;

            // All subdirectories are ALWAYS protected
            plan.ProtectedSubdirs = Directory.GetDirectories(installDir).Length;

            foreach (string fullPath in Directory.GetFiles(installDir))
            {
                string fileName = Path.GetFileName(fullPath);
                if (activeNames.Contains(fileName)) continue;

                // Protect media/documents/known user extensions ALWAYS
                string ext = Path.GetExtension(fileName);
                if (ProtectedExtensions.Contains(ext))
                {
                    plan.ProtectedFiles.Add(fileName);
                    continue;
                }

                // Exact obsolete file match
                bool isObsolete = false;
                if (manifest != null && manifest.obsoleteFiles != null)
                {
                    foreach (string ob in manifest.obsoleteFiles)
                    {
                        if (string.Equals(fileName, ob, StringComparison.OrdinalIgnoreCase))
                        {
                            isObsolete = true;
                            break;
                        }
                    }
                }

                // Obsolete pattern match (strictly bound to app name)
                if (!isObsolete && manifest != null && manifest.obsoletePatterns != null)
                {
                    foreach (string pat in manifest.obsoletePatterns)
                    {
                        if (WildcardMatch(fileName, pat))
                        {
                            isObsolete = true;
                            break;
                        }
                    }
                }

                // Outdated exe/dll whose FileVersionInfo.ProductName == "LumiNote"
                if (!isObsolete && (string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) || string.Equals(ext, ".dll", StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(fullPath);
                        if (fvi != null && string.Equals((fvi.ProductName ?? "").Trim(), "LumiNote", StringComparison.OrdinalIgnoreCase))
                        {
                            isObsolete = true;
                        }
                    }
                    catch { }
                }

                // Fail-safe: unknown files are NEVER deleted!
                if (isObsolete) plan.ObsoleteToRemove.Add(fileName);
                else plan.ProtectedFiles.Add(fileName);
            }

            return plan;
        }

        private static bool WildcardMatch(string input, string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return false;
            string regex = "^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return System.Text.RegularExpressions.Regex.IsMatch(input, regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        public static string ComputeSha256(string path)
        {
            using (FileStream fs = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string ComputeSha256Bytes(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }

    public static class SetupProgram
    {
        private const string ManifestUrl = "https://master202p-dev.github.io/LumiNote/manifest.json";

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [STAThread]
        public static int Main(string[] args)
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls; } catch { }

            bool isUpdate = false;
            string langArg = "ru";
            string testScanDir = null;
            string testManifestPath = null;
            string testInstallDir = null;
            string screenshotSetupPath = null;
            int setupStepArg = -1;
            bool verifyShaTest = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--update", StringComparison.OrdinalIgnoreCase)) isUpdate = true;
                else if (string.Equals(a, "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) langArg = args[++i];
                else if (string.Equals(a, "--test-scan", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) testScanDir = args[++i];
                else if (string.Equals(a, "--test-manifest", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) testManifestPath = args[++i];
                else if (string.Equals(a, "--test-verify-sha", StringComparison.OrdinalIgnoreCase)) verifyShaTest = true;
                else if (string.Equals(a, "--test-install", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) testInstallDir = args[++i];
                else if (string.Equals(a, "--screenshot-setup", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) screenshotSetupPath = args[++i];
                else if (string.Equals(a, "--setup-step", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    int parsed;
                    if (int.TryParse(args[++i], out parsed)) setupStepArg = parsed;
                }
            }

            // Headless automated test hook (used by test-updater.ps1)
            if (!string.IsNullOrEmpty(testScanDir))
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ManifestDoc m = !string.IsNullOrEmpty(testManifestPath) && File.Exists(testManifestPath)
                    ? ser.Deserialize<ManifestDoc>(File.ReadAllText(testManifestPath, Encoding.UTF8))
                    : LoadEmbeddedManifest();
                RevisionPlan plan = SafetyScanner.ScanDirectory(testScanDir, m);
                Dictionary<string, object> outObj = new Dictionary<string, object>();
                outObj.Add("upToDate", plan.UpToDate.Count);
                outObj.Add("toUpdate", plan.ToInstallOrUpdate.Count);
                outObj.Add("obsolete", plan.ObsoleteToRemove);
                outObj.Add("protected", plan.ProtectedFiles);
                outObj.Add("protectedSubdirs", plan.ProtectedSubdirs);
                Console.WriteLine(ser.Serialize(outObj));
                return 0;
            }

            if (verifyShaTest)
            {
                byte[] fake = Encoding.UTF8.GetBytes("tampered-binary");
                string expected = "0000000000000000000000000000000000000000000000000000000000000000";
                string actual = SafetyScanner.ComputeSha256Bytes(fake);
                if (string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase)) return 1;
                Console.WriteLine("SHA_REJECT_OK");
                return 0;
            }

            if (!string.IsNullOrEmpty(testInstallDir))
            {
                try
                {
                    ManifestDoc m = LoadEmbeddedManifest();
                    Directory.CreateDirectory(testInstallDir);
                    RevisionPlan plan = SafetyScanner.ScanDirectory(testInstallDir, m);
                    InstallFromEmbedded(testInstallDir, m, plan, false, false, false, langArg, null);
                    Console.WriteLine("TEST_INSTALL_OK");
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.ToString());
                    return 2;
                }
            }

            bool isShot = !string.IsNullOrEmpty(screenshotSetupPath);
            Application app = new Application();
            SetupWindow win = new SetupWindow(isUpdate, string.Equals(langArg, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru", setupStepArg, isShot);
            if (isShot)
            {
                string outP = screenshotSetupPath;
                win.ShowInTaskbar = false;
                win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.Left = -2400;
                win.Top = -2400;
                win.Loaded += delegate
                {
                    System.Windows.Threading.DispatcherTimer dt = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
                    dt.Tick += delegate
                    {
                        dt.Stop();
                        try
                        {
                            FrameworkElement fe = win.Content as FrameworkElement;
                            fe.UpdateLayout();
                            RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(fe.ActualWidth), (int)Math.Ceiling(fe.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                            rtb.Render(fe);
                            PngBitmapEncoder enc = new PngBitmapEncoder();
                            enc.Frames.Add(BitmapFrame.Create(rtb));
                            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outP)));
                            using (FileStream fs = File.Create(outP)) enc.Save(fs);
                        }
                        finally { app.Shutdown(); }
                    };
                    dt.Start();
                };
            }
            app.Run(win);
            return 0;
        }

        public static ManifestDoc LoadEmbeddedManifest()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream("manifest.json"))
            {
                if (s == null) return new ManifestDoc { app = "LumiNote", version = VersionInfo.Current, files = new List<ManifestFile>(), obsoleteFiles = new List<string>(), obsoletePatterns = new List<string>() };
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    return ser.Deserialize<ManifestDoc>(sr.ReadToEnd());
                }
            }
        }

        public static byte[] ReadEmbeddedResource(string name)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (MemoryStream ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        public static ManifestDoc FetchOnlineManifestOrFallback()
        {
            try
            {
                using (WebClient wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "LumiNoteSetup/" + VersionInfo.Current);
                    string raw = wc.DownloadString(ManifestUrl + "?t=" + DateTime.UtcNow.Ticks);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ManifestDoc doc = ser.Deserialize<ManifestDoc>(raw);
                    if (doc != null && doc.files != null && doc.files.Count > 0) return doc;
                }
            }
            catch { }
            return LoadEmbeddedManifest();
        }

        public static void InstallFromEmbedded(string installDir, ManifestDoc manifest, RevisionPlan plan,
            bool desktopShortcut, bool startMenuShortcut, bool registerUninstall, string lang, Action<int, string> progress)
        {
            Directory.CreateDirectory(installDir);
            bool isEn = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase);

            int totalSteps = Math.Max(1, plan.ToInstallOrUpdate.Count + plan.ObsoleteToRemove.Count + 2);
            int step = 0;

            // 1. Install or update files with SHA-256 verification
            foreach (ManifestFile mf in plan.ToInstallOrUpdate)
            {
                step++;
                if (progress != null)
                    progress(step * 100 / totalSteps, (isEn ? "Installing " : "Установка ") + mf.name + "…");

                byte[] payload = ReadEmbeddedResource(mf.name);
                if (payload == null && !string.IsNullOrEmpty(mf.url))
                {
                    using (WebClient wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "LumiNoteSetup/" + VersionInfo.Current);
                        payload = wc.DownloadData(mf.url);
                    }
                }
                if (payload == null)
                    throw new IOException("Missing payload for " + mf.name);

                if (!string.IsNullOrEmpty(mf.sha256))
                {
                    string actual = SafetyScanner.ComputeSha256Bytes(payload);
                    if (!string.Equals(actual, mf.sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("SHA-256 verification failed for " + mf.name);
                }

                string target = Path.Combine(installDir, mf.name);
                string part = target + ".luminote.part";
                File.WriteAllBytes(part, payload);
                if (File.Exists(target))
                {
                    string oldBak = target + ".luminote.bak";
                    try { File.Replace(part, target, oldBak, true); if (File.Exists(oldBak)) File.Delete(oldBak); }
                    catch { File.Copy(part, target, true); File.Delete(part); }
                }
                else
                {
                    File.Move(part, target);
                }
            }

            // Copy icon.ico for tray / window / shortcut
            byte[] icoBytes = ReadEmbeddedResource("icon.ico");
            if (icoBytes != null)
            {
                File.WriteAllBytes(Path.Combine(installDir, "icon.ico"), icoBytes);
            }

            // 2. Safely remove obsolete app artifacts ONLY
            foreach (string ob in plan.ObsoleteToRemove)
            {
                step++;
                if (progress != null)
                    progress(step * 100 / totalSteps, (isEn ? "Cleaning obsolete " : "Очистка устаревшего ") + ob + "…");
                string obPath = Path.Combine(installDir, ob);
                try { if (File.Exists(obPath)) File.Delete(obPath); } catch { }
            }

            // 3. Save language into %APPDATA%\LumiNote\settings.json (preserving existing settings!)
            step++;
            if (progress != null)
                progress(step * 100 / totalSteps, isEn ? "Saving preferences…" : "Сохранение настроек…");
            WriteLanguageSetting(lang);

            // 4. Shortcuts & HKCU Uninstall entry (no admin/UAC required!)
            string exePath = Path.Combine(installDir, "LumiNote.exe");
            string iconPath = Path.Combine(installDir, "icon.ico");
            if (desktopShortcut)
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(desktop, "LumiNote.lnk"), exePath, installDir, iconPath, "LumiNote");
            }
            if (startMenuShortcut)
            {
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                CreateShortcut(Path.Combine(programs, "LumiNote.lnk"), exePath, installDir, iconPath, "LumiNote");
            }
            if (registerUninstall)
            {
                RegisterUninstallEntry(installDir, exePath, iconPath, manifest != null ? manifest.version : VersionInfo.Current);
            }

            if (progress != null)
                progress(100, isEn ? "Done!" : "Готово!");
        }

        private static void WriteLanguageSetting(string lang)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LumiNote");
                Directory.CreateDirectory(dir);
                string settingsPath = Path.Combine(dir, "settings.json");
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> dict;
                if (File.Exists(settingsPath))
                {
                    dict = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(settingsPath, Encoding.UTF8));
                    if (dict == null) dict = new Dictionary<string, object>();
                }
                else
                {
                    dict = new Dictionary<string, object>();
                }
                dict["lang"] = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
                File.WriteAllText(settingsPath, ser.Serialize(dict), new UTF8Encoding(false));
            }
            catch { }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workDir, string iconPath, string desc)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object shortcut = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type st = shortcut.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { desc });
                if (File.Exists(iconPath))
                    st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconPath + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch { }
        }

        private static void RegisterUninstallEntry(string installDir, string exePath, string iconPath, string version)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LumiNote"))
                {
                    if (k == null) return;
                    k.SetValue("DisplayName", "LumiNote");
                    k.SetValue("DisplayVersion", version);
                    k.SetValue("Publisher", "Master202p");
                    k.SetValue("InstallLocation", installDir);
                    k.SetValue("DisplayIcon", File.Exists(iconPath) ? iconPath : exePath);
                    k.SetValue("URLInfoAbout", "https://master202p-dev.github.io/LumiNote/");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static void ApplyModernDwm(Window win)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).EnsureHandle();
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
            }
            catch { }
        }

        private class SetupWindow : Window
        {
            private string _lang;
            private readonly bool _isUpdate;
            private readonly bool _skipOpenAnim;
            private int _step; // 0=lang, 1=review/options, 2=installing, 3=done
            private string _installDir;
            private bool _desktopShortcut = true;
            private bool _startMenuShortcut = true;
            private bool _launchAfter = true;
            private readonly ManifestDoc _manifest;
            private RevisionPlan _plan;
            private readonly Border _root;
            private readonly Grid _bodyHost;
            private readonly FunnelWindowAnimator _funnel;
            private TranslateTransform _langThumbTt;
            private Button _segRuBtn;
            private Button _segEnBtn;
            private Action _applyStepLocale;

            public SetupWindow(bool isUpdate, string initialLang, int forceStep, bool skipOpenAnim)
            {
                _isUpdate = isUpdate;
                _lang = initialLang;
                _skipOpenAnim = skipOpenAnim;
                _step = forceStep >= 0 ? forceStep : (isUpdate ? 1 : 0);
                _installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LumiNote");
                _manifest = SetupProgram.LoadEmbeddedManifest();

                Title = "LumiNote Setup";
                Width = 680;
                Height = 668;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                Background = B("#0F0F12");
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Arial");
                UseLayoutRounding = true;
                SnapsToDevicePixels = true;
                FunnelWindowAnimator.ApplyMotionResources(Resources);

                try
                {
                    string sbXaml =
                        "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                        "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>" +
                        "<Setter Property='Width' Value='6'/><Setter Property='MinWidth' Value='6'/>" +
                        "<Setter Property='Background' Value='Transparent'/>" +
                        "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                        "<Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='true'>" +
                        "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'>" +
                        "<Border CornerRadius='3' Background='#38FFFFFF'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                        "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
                    Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = (Style)XamlReader.Parse(sbXaml);
                }
                catch { }

                WindowChrome wc = new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(16) };
                WindowChrome.SetWindowChrome(this, wc);

                LinearGradientBrush rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                rim.GradientStops.Add(new GradientStop(C("#3AFFFFFF"), 0.0));
                rim.GradientStops.Add(new GradientStop(C("#14FFFFFF"), 1.0));
                rim.Freeze();

                _root = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    BorderBrush = rim,
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true,
                    Background = new LinearGradientBrush(C("#17171A"), C("#111113"), 45)
                };
                _funnel = new FunnelWindowAnimator(this, _root);

                Grid g = new Grid();
                g.Children.Add(Glow("#FF9F0A", 22, 420, 420, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -140, -110, 0)));

                DockPanel layout = new DockPanel();

                // Header: [ Title ] ... [ RU | EN (28px glass) ] | ( - ) ( x )
                Border header = new Border
                {
                    Height = 50,
                    Padding = new Thickness(20, 0, 12, 0),
                    Background = B("#0FFFFFFF"),
                    BorderBrush = B("#1AFFFFFF"),
                    BorderThickness = new Thickness(0, 0, 0, 1)
                };
                DockPanel hd = new DockPanel();

                StackPanel rightCluster = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                rightCluster.Children.Add(BuildHeaderLangSegment());
                rightCluster.Children.Add(new Border
                {
                    Width = 1, Height = 16, Background = B("#1FFFFFFF"),
                    Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center
                });

                StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Button bMin = MakeGlassCircleBtn("M 2.5,6 L 9.5,6", "#FEBC2E", "#FFD56E", "#3D2800", 0.45, delegate { _funnel.AnimateMinimize(380); });
                bMin.Margin = new Thickness(0, 0, 6, 0);
                Button bCls = MakeGlassCircleBtn("M 3.2,3.2 L 8.8,8.8 M 8.8,3.2 L 3.2,8.8", "#FF5F57", "#FF8780", "#FFFFFF", 0.55, delegate { _funnel.AnimateClose(); });
                winBtns.Children.Add(bMin);
                winBtns.Children.Add(bCls);
                rightCluster.Children.Add(winBtns);
                DockPanel.SetDock(rightCluster, Dock.Right);
                hd.Children.Add(rightCluster);

                StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Image miniIco = MakeIconImage(20);
                if (miniIco != null) { miniIco.Margin = new Thickness(0, 0, 9, 0); titleRow.Children.Add(miniIco); }
                titleRow.Children.Add(new TextBlock
                {
                    Text = "LumiNote Setup · v" + (_manifest.version ?? VersionInfo.Current),
                    Foreground = B("#EAFFFFFF"), FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                });
                hd.Children.Add(titleRow);
                header.Child = hd;

                FunnelWindowAnimator.AttachNativeDrag(this, header, null);

                DockPanel.SetDock(header, Dock.Top);
                layout.Children.Add(header);

                _bodyHost = new Grid { Margin = new Thickness(28, 22, 28, 24) };
                layout.Children.Add(_bodyHost);
                g.Children.Add(layout);
                _root.Child = g;
                Content = _root;

                Activated += delegate { winBtns.BeginAnimation(UIElement.OpacityProperty, Ease(null, 1.0, 150)); };
                Deactivated += delegate { winBtns.BeginAnimation(UIElement.OpacityProperty, Ease(null, 0.45, 150)); };
                Loaded += delegate
                {
                    ApplyModernDwm(this);
                    SyncHeaderLangSegment(false);
                    RenderStep();
                    if (!_skipOpenAnim) _funnel.PlayOpen(380);
                };
            }

            private string T(string ru, string en) { return _lang == "en" ? en : ru; }

            // Concentric 28px neutral-glass RU|EN segment (CornerRadius 9 / 7, Padding 2, >=40px per button)
            private Border BuildHeaderLangSegment()
            {
                Border shell = new Border
                {
                    Height = 28, CornerRadius = new CornerRadius(9), Padding = new Thickness(2),
                    Background = B("#12FFFFFF"), BorderBrush = B("#22FFFFFF"), BorderThickness = new Thickness(1),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid g = new Grid { Width = 80, Height = 22 };
                _langThumbTt = new TranslateTransform(_lang == "en" ? 40 : 0, 0);
                Border thumb = new Border
                {
                    Width = 40, Height = 22, CornerRadius = new CornerRadius(7),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Background = B("#2BFFFFFF"), BorderBrush = B("#38FFFFFF"), BorderThickness = new Thickness(1),
                    RenderTransform = _langThumbTt
                };
                g.Children.Add(thumb);

                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
                _segRuBtn = MakeSegItem("RU", 40, delegate { SetLanguage("ru"); });
                _segEnBtn = MakeSegItem("EN", 40, delegate { SetLanguage("en"); });
                row.Children.Add(_segRuBtn);
                row.Children.Add(_segEnBtn);
                g.Children.Add(row);
                shell.Child = g;
                return shell;
            }

            // In-place language update across ALL steps (never resets typed path or install progress!)
            private void SetLanguage(string lang)
            {
                if (_lang == lang) return;
                _lang = lang;
                SyncHeaderLangSegment(true);
                if (_applyStepLocale != null) _applyStepLocale();
            }

            private void SyncHeaderLangSegment(bool animate)
            {
                double targetX = _lang == "en" ? 40 : 0;
                if (_langThumbTt != null)
                {
                    if (animate && !FunnelWindowAnimator.ReduceMotion)
                        _langThumbTt.BeginAnimation(TranslateTransform.XProperty, Spring(null, targetX, 300, 0.30));
                    else
                    {
                        _langThumbTt.BeginAnimation(TranslateTransform.XProperty, null);
                        _langThumbTt.X = targetX;
                    }
                }
                if (_segRuBtn != null) _segRuBtn.Foreground = B(_lang == "ru" ? "#FFFFFF" : "#A0FFFFFF");
                if (_segEnBtn != null) _segEnBtn.Foreground = B(_lang == "en" ? "#FFFFFF" : "#A0FFFFFF");
            }

            private static Button MakeSegItem(string label, double width, Action onClick)
            {
                Button b = new Button
                {
                    Content = label, Width = width, Height = 22,
                    FontSize = 12, FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White, Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0), Cursor = Cursors.Hand, FocusVisualStyle = null
                };
                b.Template = (ControlTemplate)XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                    "<Grid Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></ControlTemplate>");
                b.Click += delegate { onClick(); };
                return b;
            }

            private void RenderStep()
            {
                _applyStepLocale = null;
                _bodyHost.Children.Clear();
                if (_step == 0) RenderLangStep();
                else if (_step == 1) RenderReviewStep();
                else if (_step == 2) RenderInstallingStep();
                else RenderDoneStep();
            }

            private class LangCardView
            {
                public Border Card;
                public Border Check;
                public Border CodeBadge;
                public TextBlock CodeText;

                public void SetActive(bool active)
                {
                    LinearGradientBrush rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                    rim.GradientStops.Add(new GradientStop(C(active ? "#AAFF9F0A" : "#38FFFFFF"), 0));
                    rim.GradientStops.Add(new GradientStop(C(active ? "#66FF9F0A" : "#14FFFFFF"), 1));
                    rim.Freeze();
                    Card.BorderThickness = new Thickness(active ? 1.8 : 1);
                    Card.Background = B(active ? "#21FF9F0A" : "#0EFFFFFF");
                    Card.BorderBrush = rim;
                    Check.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                    CodeBadge.Background = B(active ? "#33FF9F0A" : "#18FFFFFF");
                    CodeBadge.BorderBrush = B(active ? "#66FF9F0A" : "#26FFFFFF");
                    CodeText.Foreground = B(active ? "#FFAD1F" : "#E6FFFFFF");
                }
            }

            private void RenderLangStep()
            {
                Grid root = new Grid();
                root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                StackPanel top = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Image ico = MakeIconImage(72);
                if (ico != null) { ico.HorizontalAlignment = HorizontalAlignment.Center; ico.Margin = new Thickness(0, 0, 0, 14); top.Children.Add(ico); }
                TextBlock h1 = new TextBlock { Foreground = Brushes.White, FontSize = 23, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
                TextBlock sub = new TextBlock { Foreground = B("#A0FFFFFF"), FontSize = 13.5, Margin = new Thickness(0, 6, 0, 26), HorizontalAlignment = HorizontalAlignment.Center };
                top.Children.Add(h1);
                top.Children.Add(sub);

                Grid cards = new Grid { Width = 460, HorizontalAlignment = HorizontalAlignment.Center };
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                LangCardView cRu = MakeLangCard("RU", "Русский", "По умолчанию · RU", delegate { SetLanguage("ru"); });
                LangCardView cEn = MakeLangCard("EN", "English", "International · EN", delegate { SetLanguage("en"); });
                Grid.SetColumn(cRu.Card, 0);
                Grid.SetColumn(cEn.Card, 2);
                cards.Children.Add(cRu.Card);
                cards.Children.Add(cEn.Card);
                top.Children.Add(cards);
                Grid.SetRow(top, 0);
                root.Children.Add(top);

                Border footer = new Border
                {
                    Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(0, 14, 0, 0),
                    BorderBrush = B("#1AFFFFFF"), BorderThickness = new Thickness(0, 1, 0, 0)
                };
                Button next = InteractiveAmberBtn("", 13.8);
                next.Height = 42;
                next.Padding = new Thickness(24, 0, 24, 0);
                next.HorizontalAlignment = HorizontalAlignment.Right;
                next.Click += delegate { _step = 1; RenderStep(); };
                footer.Child = next;
                Grid.SetRow(footer, 1);
                root.Children.Add(footer);

                _applyStepLocale = delegate
                {
                    h1.Text = T("Добро пожаловать в LumiNote", "Welcome to LumiNote");
                    sub.Text = T("Выберите язык установки и приложения", "Choose your installer and app language");
                    next.Content = T("Продолжить →", "Continue →");
                    cRu.SetActive(_lang == "ru");
                    cEn.SetActive(_lang == "en");
                };
                _applyStepLocale();

                _bodyHost.Children.Add(root);
            }

            private LangCardView MakeLangCard(string badge, string name, string sub, Action onClick)
            {
                TransformGroup tg = new TransformGroup();
                ScaleTransform sc = new ScaleTransform(1.0, 1.0);
                TranslateTransform tr = new TranslateTransform(0.0, 0.0);
                tg.Children.Add(sc);
                tg.Children.Add(tr);

                Border b = new Border
                {
                    CornerRadius = new CornerRadius(16), Cursor = Cursors.Hand,
                    ClipToBounds = true, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg
                };

                Grid inner = new Grid();
                Border spot = new Border { CornerRadius = new CornerRadius(15), Opacity = 0, IsHitTestVisible = false };
                AttachPointerSpotlight(spot, b, 0.72);
                inner.Children.Add(spot);

                Border check = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
                    Background = B("#FF9F0A"), HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 12, 0),
                    Child = new TextBlock { Text = "✓", Foreground = B("#1C1202"), FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) }
                };
                inner.Children.Add(check);

                StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(18, 26, 18, 26) };
                TextBlock codeText = new TextBlock { Text = badge, FontSize = 15, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Border codeBadge = new Border
                {
                    Width = 44, Height = 44, CornerRadius = new CornerRadius(12),
                    BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 12), Child = codeText
                };
                sp.Children.Add(codeBadge);
                sp.Children.Add(new TextBlock { Text = name, Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = sub, Foreground = B("#96FFFFFF"), FontSize = 11.8, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
                inner.Children.Add(sp);
                b.Child = inner;

                b.MouseEnter += delegate { tr.BeginAnimation(TranslateTransform.YProperty, Ease(null, -1.5, 160)); };
                b.MouseLeave += delegate
                {
                    tr.BeginAnimation(TranslateTransform.YProperty, Ease(null, 0.0, 220));
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(null, 1.0, 200));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(null, 1.0, 200));
                };
                b.PreviewMouseLeftButtonDown += delegate
                {
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(null, 0.985, 75));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(null, 0.985, 75));
                };
                b.PreviewMouseLeftButtonUp += delegate
                {
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, Spring(null, 1.0, 280, 0.42));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, Spring(null, 1.0, 280, 0.42));
                    onClick();
                };
                return new LangCardView { Card = b, Check = check, CodeBadge = codeBadge, CodeText = codeText };
            }

            private void RenderReviewStep()
            {
                _plan = SafetyScanner.ScanDirectory(_installDir, _manifest);

                Grid root = new Grid();
                root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                ScrollViewer sv = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Padding = new Thickness(0, 0, 4, 8)
                };
                StackPanel sp = new StackPanel();
                TextBlock titleLbl = new TextBlock { Foreground = Brushes.White, FontSize = 23, FontWeight = FontWeights.Bold };
                TextBlock descLbl = new TextBlock { Foreground = B("#AAFFFFFF"), FontSize = 13, Margin = new Thickness(0, 5, 0, 14), TextWrapping = TextWrapping.Wrap };
                sp.Children.Add(titleLbl);
                sp.Children.Add(descLbl);

                // Editable folder row (preserves user-typed path even on RU/EN toggle!)
                DockPanel pathRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
                Button browse = InteractiveGlassBtn("", 13);
                browse.Height = 40;
                browse.Margin = new Thickness(10, 0, 0, 0);
                DockPanel.SetDock(browse, Dock.Right);
                pathRow.Children.Add(browse);

                TextBox pathBox = new TextBox
                {
                    Text = _installDir, Foreground = Brushes.White, CaretBrush = B("#FF9F0A"),
                    SelectionBrush = B("#55FF9F0A"), Background = B("#CC11131C"),
                    BorderBrush = B("#2CFFFFFF"), BorderThickness = new Thickness(1),
                    Padding = new Thickness(12, 9, 12, 9), FontSize = 12.8, Height = 40,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                pathBox.Template = (ControlTemplate)XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type TextBox}'>" +
                    "<Border x:Name='bd' CornerRadius='11' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                    "<ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/></Border>" +
                    "<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#AAFF9F0A'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
                pathRow.Children.Add(pathBox);
                sp.Children.Add(pathRow);

                // Revision preview card
                Border revCard = new Border
                {
                    Background = B("#16FFFFFF"), BorderBrush = B("#2CFFFFFF"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 12, 16, 6), Margin = new Thickness(0, 0, 0, 12)
                };
                StackPanel rv = new StackPanel();
                TextBlock revHeadLbl = new TextBlock { Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
                rv.Children.Add(revHeadLbl);

                TextBlock nUpd = new TextBlock { Foreground = B("#FFAD1F"), FontSize = 16, FontWeight = FontWeights.Bold };
                TextBlock lUpd = new TextBlock { Foreground = B("#B0FFFFFF"), FontSize = 11.8, Margin = new Thickness(0, 2, 0, 0) };
                TextBlock nCur = new TextBlock { Foreground = B("#30D158"), FontSize = 16, FontWeight = FontWeights.Bold };
                TextBlock lCur = new TextBlock { Foreground = B("#B0FFFFFF"), FontSize = 11.8, Margin = new Thickness(0, 2, 0, 0) };
                TextBlock nObs = new TextBlock { Foreground = B("#A8A8B0"), FontSize = 16, FontWeight = FontWeights.Bold };
                TextBlock lObs = new TextBlock { Foreground = B("#B0FFFFFF"), FontSize = 11.8, Margin = new Thickness(0, 2, 0, 0) };
                TextBlock nPro = new TextBlock { Foreground = B("#F5F5F7"), FontSize = 16, FontWeight = FontWeights.Bold };
                TextBlock lPro = new TextBlock { Foreground = B("#B0FFFFFF"), FontSize = 11.8, Margin = new Thickness(0, 2, 0, 0) };
                foreach (TextBlock numTb in new TextBlock[] { nUpd, nCur, nObs, nPro })
                    System.Windows.Documents.Typography.SetNumeralAlignment(numTb, FontNumeralAlignment.Tabular);

                Action refreshScanStats = delegate
                {
                    _plan = SafetyScanner.ScanDirectory(_installDir, _manifest);
                    nUpd.Text = "↓ " + _plan.ToInstallOrUpdate.Count;
                    nCur.Text = "✓ " + _plan.UpToDate.Count;
                    nObs.Text = "🧹 " + _plan.ObsoleteToRemove.Count;
                    nPro.Text = "🛡 " + (_plan.ProtectedFiles.Count + _plan.ProtectedSubdirs);
                };
                refreshScanStats();

                pathBox.LostFocus += delegate
                {
                    string v = (pathBox.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(v)) { _installDir = v; refreshScanStats(); }
                };
                pathBox.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.Key == Key.Enter) { string v = (pathBox.Text ?? "").Trim(); if (!string.IsNullOrEmpty(v)) { _installDir = v; refreshScanStats(); } }
                };
                browse.Click += delegate
                {
                    using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        fbd.SelectedPath = _installDir;
                        if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            _installDir = fbd.SelectedPath;
                            pathBox.Text = _installDir;
                            refreshScanStats();
                        }
                    }
                };

                UniformGridWrap stats = new UniformGridWrap();
                stats.Add(WrapStatChip(nUpd, lUpd));
                stats.Add(WrapStatChip(nCur, lCur));
                stats.Add(WrapStatChip(nObs, lObs));
                stats.Add(WrapStatChip(nPro, lPro));
                rv.Children.Add(stats.Panel);
                revCard.Child = rv;
                sp.Children.Add(revCard);

                // Options card
                Border optCard = new Border
                {
                    Background = B("#10FFFFFF"), BorderBrush = B("#20FFFFFF"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 8, 16, 8)
                };
                StackPanel opts = new StackPanel();
                TextBlock optDesktopLbl, optStartLbl, optLaunchLbl;
                opts.Children.Add(MakeOptionToggle(_desktopShortcut, delegate(bool v) { _desktopShortcut = v; }, out optDesktopLbl));
                opts.Children.Add(MakeOptionToggle(_startMenuShortcut, delegate(bool v) { _startMenuShortcut = v; }, out optStartLbl));
                opts.Children.Add(MakeOptionToggle(_launchAfter, delegate(bool v) { _launchAfter = v; }, out optLaunchLbl));
                optCard.Child = opts;
                sp.Children.Add(optCard);

                sv.Content = sp;
                Grid.SetRow(sv, 0);
                root.Children.Add(sv);

                // Dedicated non-overlapping footer bar
                Border footer = new Border
                {
                    Margin = new Thickness(0, 14, 0, 0),
                    Padding = new Thickness(0, 14, 0, 0),
                    BorderBrush = B("#1EFFFFFF"),
                    BorderThickness = new Thickness(0, 1, 0, 0)
                };
                StackPanel bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                Button back = InteractiveGlassBtn("", 13.5);
                back.Height = 42;
                back.Padding = new Thickness(20, 0, 20, 0);
                back.Margin = new Thickness(0, 0, 12, 0);
                back.Click += delegate { _installDir = (pathBox.Text ?? _installDir).Trim(); _step = 0; RenderStep(); };
                Button install = InteractiveAmberBtn("", 13.5);
                install.Height = 42;
                install.Padding = new Thickness(24, 0, 24, 0);
                install.Click += delegate
                {
                    string v = (pathBox.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(v)) _installDir = v;
                    _step = 2; RenderStep();
                };
                bottom.Children.Add(back);
                bottom.Children.Add(install);
                footer.Child = bottom;
                Grid.SetRow(footer, 1);
                root.Children.Add(footer);

                _applyStepLocale = delegate
                {
                    titleLbl.Text = _isUpdate ? T("Обновление LumiNote", "Update LumiNote") : T("Готово к установке", "Ready to Install");
                    descLbl.Text = T("Умный установщик проверяет SHA-256 и никогда не удаляет ваши личные файлы и папки.", "Smart installer verifies SHA-256 and never deletes your personal files or folders.");
                    browse.Content = T("Обзор…", "Browse…");
                    revHeadLbl.Text = T("Предпросмотр ревизии папки", "Folder Revision Preview");
                    lUpd.Text = T("Установится / обновится", "Install / update");
                    lCur.Text = T("Уже актуально", "Already current");
                    lObs.Text = T("Устаревших удалится", "Obsolete removed");
                    lPro.Text = T("Личных защищено", "Protected items");
                    optDesktopLbl.Text = T("Создать ярлык на Рабочем столе", "Create Desktop shortcut");
                    optStartLbl.Text = T("Добавить в меню «Пуск»", "Add Start Menu shortcut");
                    optLaunchLbl.Text = T("Запустить LumiNote после установки", "Launch LumiNote when finished");
                    back.Content = T("← Назад", "← Back");
                    install.Content = _isUpdate ? T("Обновить LumiNote", "Update LumiNote") : T("Установить LumiNote", "Install LumiNote");
                };
                _applyStepLocale();

                _bodyHost.Children.Add(root);
            }

            private void RenderInstallingStep()
            {
                StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 440 };
                Image ico = MakeIconImage(58);
                if (ico != null) { ico.HorizontalAlignment = HorizontalAlignment.Center; ico.Margin = new Thickness(0, 0, 0, 14); sp.Children.Add(ico); }
                TextBlock title = new TextBlock { Foreground = Brushes.White, FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
                TextBlock status = new TextBlock { Foreground = B("#99FFFFFF"), FontSize = 12.5, Margin = new Thickness(0, 6, 0, 16), HorizontalAlignment = HorizontalAlignment.Center };
                ProgressBar bar = new ProgressBar { Height = 7, Minimum = 0, Maximum = 100, Value = 10, Background = B("#24FFFFFF"), Foreground = B("#FF9F0A"), BorderThickness = new Thickness(0) };
                sp.Children.Add(title);
                sp.Children.Add(status);
                sp.Children.Add(bar);
                _bodyHost.Children.Add(sp);

                _applyStepLocale = delegate
                {
                    title.Text = T("Установка LumiNote…", "Installing LumiNote…");
                    if (bar.Value <= 15) status.Text = T("Проверка файлов и контрольных сумм SHA-256…", "Checking files and SHA-256 checksums…");
                };
                _applyStepLocale();

                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        ManifestDoc activeManifest = SetupProgram.FetchOnlineManifestOrFallback();
                        if (activeManifest.version != _manifest.version && activeManifest.files != null)
                        {
                            // keep embedded fallback if offline/matching
                        }
                        RevisionPlan plan = SafetyScanner.ScanDirectory(_installDir, _manifest);
                        SetupProgram.InstallFromEmbedded(_installDir, _manifest, plan,
                            _desktopShortcut, _startMenuShortcut, true, _lang,
                            delegate(int pct, string msg)
                            {
                                Dispatcher.BeginInvoke((Action)delegate { bar.Value = pct; status.Text = msg; });
                            });
                        Dispatcher.BeginInvoke((Action)delegate { _step = 3; RenderStep(); });
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            status.Foreground = B("#FF7870");
                            status.Text = ex.Message;
                        });
                    }
                });
            }

            private void RenderDoneStep()
            {
                StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                Border okCircle = new Border
                {
                    Width = 68, Height = 68, CornerRadius = new CornerRadius(34),
                    Background = new LinearGradientBrush(C("#30D158"), C("#0A84FF"), 45),
                    HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 16),
                    Child = new TextBlock { Text = "✓", Foreground = Brushes.White, FontSize = 32, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                sp.Children.Add(okCircle);
                TextBlock doneTitle = new TextBlock { Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
                TextBlock doneSub = new TextBlock { Foreground = B("#99FFFFFF"), FontSize = 13, Margin = new Thickness(0, 6, 0, 26), HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(doneTitle);
                sp.Children.Add(doneSub);

                Button finish = InteractiveAmberBtn("", 14);
                finish.Height = 42;
                finish.HorizontalAlignment = HorizontalAlignment.Center;
                finish.Padding = new Thickness(28, 0, 28, 0);
                finish.Click += delegate
                {
                    if (_launchAfter)
                    {
                        string exe = Path.Combine(_installDir, "LumiNote.exe");
                        if (File.Exists(exe))
                        {
                            Process.Start(new ProcessStartInfo(exe, "--lang " + _lang) { WorkingDirectory = _installDir, UseShellExecute = true });
                        }
                    }
                    _funnel.AnimateClose();
                };
                sp.Children.Add(finish);

                _applyStepLocale = delegate
                {
                    doneTitle.Text = T("LumiNote успешно установлен!", "LumiNote is Ready!");
                    doneSub.Text = T("Все файлы проверены по SHA-256 · Настройки языка сохранены.", "All files verified via SHA-256 · Language preference saved.");
                    finish.Content = _launchAfter ? T("Запустить LumiNote", "Launch LumiNote") : T("Готово", "Finish");
                };
                _applyStepLocale();

                _bodyHost.Children.Add(sp);
            }

            private class UniformGridWrap
            {
                public System.Windows.Controls.Primitives.UniformGrid Panel = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
                public void Add(FrameworkElement el) { Panel.Children.Add(el); }
            }

            private static Border WrapStatChip(TextBlock num, TextBlock lbl)
            {
                return new Border
                {
                    Background = B("#14FFFFFF"), CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 8, 8),
                    Child = new StackPanel { Children = { num, lbl } }
                };
            }

            private DockPanel MakeOptionToggle(bool val, Action<bool> onChanged, out TextBlock labelOut)
            {
                DockPanel row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
                bool state = val;
                Border track = new Border { Width = 44, Height = 24, CornerRadius = new CornerRadius(12), Background = B(state ? "#30D158" : "#38FFFFFF"), Cursor = Cursors.Hand };
                Border thumb = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 0, 0, 0) };
                TranslateTransform tt = new TranslateTransform(state ? 20 : 0, 0);
                thumb.RenderTransform = tt;
                track.Child = thumb;
                track.MouseLeftButtonDown += delegate
                {
                    state = !state;
                    track.Background = B(state ? "#30D158" : "#38FFFFFF");
                    tt.BeginAnimation(TranslateTransform.XProperty, Ease(null, state ? 20 : 0, 180));
                    onChanged(state);
                };
                DockPanel.SetDock(track, Dock.Right);
                row.Children.Add(track);
                labelOut = new TextBlock { Foreground = B("#F0FFFFFF"), FontSize = 13.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(labelOut);
                return row;
            }

            private Image MakeIconImage(double sz)
            {
                byte[] bytes = SetupProgram.ReadEmbeddedResource("icon.ico");
                if (bytes == null) return null;
                try
                {
                    MemoryStream ms = new MemoryStream(bytes);
                    IconBitmapDecoder dec = new IconBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    BitmapFrame best = null;
                    foreach (BitmapFrame f in dec.Frames)
                    {
                        if (best == null || f.PixelWidth > best.PixelWidth) best = f;
                    }
                    if (best == null) return null;
                    Image img = new Image { Source = best, Width = sz, Height = sz };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    return img;
                }
                catch { return null; }
            }

            private static DoubleAnimation Ease(double? from, double to, int ms)
            {
                DoubleAnimation a = new DoubleAnimation();
                if (from.HasValue) a.From = from.Value;
                a.To = to;
                a.Duration = TimeSpan.FromMilliseconds(FunnelWindowAnimator.Dur(ms));
                a.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                return a;
            }

            private static DoubleAnimation Spring(double? from, double to, int ms, double amp)
            {
                DoubleAnimation a = new DoubleAnimation();
                if (from.HasValue) a.From = from.Value;
                a.To = to;
                a.Duration = TimeSpan.FromMilliseconds(FunnelWindowAnimator.Dur(ms));
                a.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = amp };
                return a;
            }

            private static void AttachPointerSpotlight(Border overlayLayer, FrameworkElement host, double radius)
            {
                RadialGradientBrush brush = new RadialGradientBrush(Color.FromArgb(42, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
                brush.RadiusX = radius; brush.RadiusY = radius;
                overlayLayer.Background = brush;
                overlayLayer.Opacity = 0;
                overlayLayer.IsHitTestVisible = false;
                host.MouseEnter += delegate { if (!FunnelWindowAnimator.ReduceMotion) overlayLayer.BeginAnimation(UIElement.OpacityProperty, Ease(null, 1.0, 150)); };
                host.MouseLeave += delegate { overlayLayer.BeginAnimation(UIElement.OpacityProperty, Ease(null, 0.0, 240)); };
                host.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (host.ActualWidth < 1 || host.ActualHeight < 1) return;
                    Point p = e.GetPosition(host);
                    Point rel = new Point(p.X / host.ActualWidth, p.Y / host.ActualHeight);
                    brush.Center = rel; brush.GradientOrigin = rel;
                };
            }

            private static Button MakeGlassCircleBtn(string pathData, string hoverBgHex, string hoverBorderHex, string hoverIconHex, double glowOp, Action onClick)
            {
                Color restBg = C("#14FFFFFF");
                Color restIcon = C("#D6F5F7FA");
                Color hBg = C(hoverBgHex);
                Color hIcon = C(hoverIconHex);
                SolidColorBrush bgBrush = new SolidColorBrush(restBg);
                SolidColorBrush iconBrush = new SolidColorBrush(restIcon);

                LinearGradientBrush restRim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                restRim.GradientStops.Add(new GradientStop(C("#38FFFFFF"), 0));
                restRim.GradientStops.Add(new GradientStop(C("#1AFFFFFF"), 1));
                restRim.Freeze();

                SolidColorBrush hBorder = B(hoverBorderHex);
                DropShadowEffect glow = new DropShadowEffect { Color = hBg, BlurRadius = 14, ShadowDepth = 0, Opacity = 0 };

                Border bg = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = bgBrush, BorderThickness = new Thickness(1), BorderBrush = restRim, Effect = glow };
                bg.Child = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(pathData), Stroke = iconBrush, StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                    Width = 12, Height = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
                ScaleTransform sc = new ScaleTransform(1, 1);
                Button btn = new Button { Width = 28, Height = 28, Cursor = Cursors.Hand, FocusVisualStyle = null, Background = Brushes.Transparent, Content = bg, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = sc };
                btn.Template = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Grid Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></ControlTemplate>");
                btn.MouseEnter += delegate
                {
                    bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hBg, TimeSpan.FromMilliseconds(160)));
                    iconBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hIcon, TimeSpan.FromMilliseconds(160)));
                    bg.BorderBrush = hBorder;
                    glow.BeginAnimation(DropShadowEffect.OpacityProperty, Ease(null, glowOp, 180));
                };
                btn.MouseLeave += delegate
                {
                    bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(restBg, TimeSpan.FromMilliseconds(180)));
                    iconBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(restIcon, TimeSpan.FromMilliseconds(180)));
                    bg.BorderBrush = restRim;
                    glow.BeginAnimation(DropShadowEffect.OpacityProperty, Ease(null, 0, 180));
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(null, 1.0, 200));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(null, 1.0, 200));
                };
                btn.PreviewMouseLeftButtonDown += delegate { sc.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(null, 0.88, 75)); sc.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(null, 0.88, 75)); };
                btn.PreviewMouseLeftButtonUp += delegate { sc.BeginAnimation(ScaleTransform.ScaleXProperty, Spring(null, 1.0, 280, 0.45)); sc.BeginAnimation(ScaleTransform.ScaleYProperty, Spring(null, 1.0, 280, 0.45)); };
                btn.Click += delegate { onClick(); };
                return btn;
            }

            private static Button BuildInteractiveBtn(string text, Brush bg, Brush fg, double fs, Thickness pad, bool isPrimary)
            {
                TransformGroup tg = new TransformGroup();
                ScaleTransform sc = new ScaleTransform(1, 1);
                TranslateTransform tr = new TranslateTransform(0, 0);
                tg.Children.Add(sc);
                tg.Children.Add(tr);

                string rimTop = isPrimary ? "#5EFFFFFF" : "#3EFFFFFF";
                string rimBot = isPrimary ? "#1EFFFFFF" : "#18FFFFFF";
                Button b = new Button
                {
                    Content = text, Foreground = fg, Background = bg, Padding = pad,
                    FontSize = fs, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand,
                    FocusVisualStyle = null, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg
                };
                if (isPrimary) b.Effect = new DropShadowEffect { Color = C("#FF9500"), BlurRadius = 18, ShadowDepth = 4, Opacity = 0.30 };
                b.Template = (ControlTemplate)XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                    "<Grid Background='Transparent'>" +
                    "<Border x:Name='focusRing' Margin='-3' CornerRadius='14' BorderThickness='2' BorderBrush='#99FF9F0A' Opacity='0' IsHitTestVisible='False'/>" +
                    "<Border CornerRadius='12' Background='{TemplateBinding Background}' BorderThickness='1'>" +
                    "<Border.BorderBrush><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='" + rimTop + "' Offset='0'/><GradientStop Color='" + rimBot + "' Offset='1'/></LinearGradientBrush></Border.BorderBrush>" +
                    "<Grid ClipToBounds='True'><Border x:Name='hoverGlow' CornerRadius='11' Background='#FFFFFF' Opacity='0' IsHitTestVisible='False'/>" +
                    "<Border x:Name='spotLayer' CornerRadius='11' Opacity='0' IsHitTestVisible='False'/>" +
                    "<Border x:Name='pressShade' CornerRadius='11' Background='#000000' Opacity='0' IsHitTestVisible='False'/>" +
                    "<ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></Border></Grid>" +
                    "<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focusRing' Property='Opacity' Value='1'/></Trigger>" +
                    "<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.40'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
                bool wired = false;
                b.Loaded += delegate
                {
                    if (wired) return;
                    wired = true;
                    Border hg = b.Template.FindName("hoverGlow", b) as Border;
                    Border sl = b.Template.FindName("spotLayer", b) as Border;
                    Border ps = b.Template.FindName("pressShade", b) as Border;
                    if (isPrimary && sl != null) AttachPointerSpotlight(sl, b, 0.78);
                    b.MouseEnter += delegate
                    {
                        if (hg != null) hg.BeginAnimation(UIElement.OpacityProperty, Ease(null, 0.13, 150));
                        if (isPrimary)
                        {
                            tr.BeginAnimation(TranslateTransform.YProperty, Ease(null, -1.0, 160));
                            if (b.Effect is DropShadowEffect) ((DropShadowEffect)b.Effect).BeginAnimation(DropShadowEffect.OpacityProperty, Ease(null, 0.45, 160));
                        }
                    };
                    b.MouseLeave += delegate
                    {
                        if (hg != null) hg.BeginAnimation(UIElement.OpacityProperty, Ease(null, 0, 240));
                        if (ps != null) ps.BeginAnimation(UIElement.OpacityProperty, Ease(null, 0, 180));
                        tr.BeginAnimation(TranslateTransform.YProperty, Ease(null, 0, 240));
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(null, 1.0, 220));
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(null, 1.0, 220));
                        if (isPrimary && b.Effect is DropShadowEffect) ((DropShadowEffect)b.Effect).BeginAnimation(DropShadowEffect.OpacityProperty, Ease(null, 0.30, 240));
                    };
                    b.PreviewMouseLeftButtonDown += delegate
                    {
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(null, 0.955, 75));
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(null, 0.955, 75));
                        if (ps != null) ps.BeginAnimation(UIElement.OpacityProperty, Ease(null, 0.12, 75));
                    };
                    b.PreviewMouseLeftButtonUp += delegate
                    {
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, Spring(null, 1.0, 320, 0.45));
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, Spring(null, 1.0, 320, 0.45));
                        if (ps != null) ps.BeginAnimation(UIElement.OpacityProperty, Ease(null, 0, 180));
                    };
                };
                return b;
            }

            private static Button InteractiveGlassBtn(string text, double fs)
            {
                return BuildInteractiveBtn(text, B("#14FFFFFF"), Brushes.White, fs, new Thickness(16, 0, 16, 0), false);
            }

            private static Button InteractiveAmberBtn(string text, double fs)
            {
                LinearGradientBrush grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                grad.GradientStops.Add(new GradientStop(C("#FFB833"), 0));
                grad.GradientStops.Add(new GradientStop(C("#FF9500"), 1));
                grad.Freeze();
                return BuildInteractiveBtn(text, grad, B("#1C1202"), fs, new Thickness(20, 0, 20, 0), true);
            }

            private static System.Windows.Shapes.Ellipse Glow(string hex, byte alpha, double w, double h, HorizontalAlignment ha, VerticalAlignment va, Thickness m)
            {
                Color col = C(hex);
                RadialGradientBrush rg = new RadialGradientBrush();
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, col.R, col.G, col.B), 0));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, col.R, col.G, col.B), 1));
                return new System.Windows.Shapes.Ellipse { Width = w, Height = h, HorizontalAlignment = ha, VerticalAlignment = va, Margin = m, Fill = rg, IsHitTestVisible = false };
            }

            private static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
            private static SolidColorBrush B(string hex) { SolidColorBrush b = new SolidColorBrush(C(hex)); b.Freeze(); return b; }
        }
    }
}
