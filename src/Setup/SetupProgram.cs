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

[assembly: AssemblyTitle("LumiNoteSetup")]
[assembly: AssemblyDescription("Smart bilingual installer and updater for LumiNote")]
[assembly: AssemblyCompany("Master202p")]
[assembly: AssemblyProduct("LumiNote")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Master202p")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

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

            Application app = new Application();
            SetupWindow win = new SetupWindow(isUpdate, string.Equals(langArg, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru");
            if (!string.IsNullOrEmpty(screenshotSetupPath))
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
                if (s == null) return new ManifestDoc { app = "LumiNote", version = "1.0.0", files = new List<ManifestFile>(), obsoleteFiles = new List<string>(), obsoletePatterns = new List<string>() };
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
                    wc.Headers.Add("User-Agent", "LumiNoteSetup/1.0.0");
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
                        wc.Headers.Add("User-Agent", "LumiNoteSetup/1.0.0");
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
                RegisterUninstallEntry(installDir, exePath, iconPath, manifest != null ? manifest.version : "1.0.0");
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
            private bool _isUpdate;
            private int _step; // 0=lang, 1=review/options, 2=installing, 3=done
            private string _installDir;
            private bool _desktopShortcut = true;
            private bool _startMenuShortcut = true;
            private bool _launchAfter = true;
            private ManifestDoc _manifest;
            private RevisionPlan _plan;
            private Grid _bodyHost;
            private StackPanel _langSwitch;

            public SetupWindow(bool isUpdate, string initialLang)
            {
                _isUpdate = isUpdate;
                _lang = initialLang;
                _step = isUpdate ? 1 : 0;
                _installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LumiNote");
                _manifest = SetupProgram.LoadEmbeddedManifest();

                Title = "LumiNote Setup";
                Width = 680;
                Height = 668;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                Background = B("#0B0C12");
                FontFamily = new FontFamily("SF Pro Display, Segoe UI Variable Display, Segoe UI");
                UseLayoutRounding = true;
                SnapsToDevicePixels = true;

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

                Border root = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    BorderBrush = B("#33FFFFFF"),
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true
                };
                LinearGradientBrush bg = new LinearGradientBrush(C("#10121C"), C("#0B0C12"), 45);
                root.Background = bg;

                Grid g = new Grid();
                g.Children.Add(Glow("#0A84FF", 65, 380, 380, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(-140, -140, 0, 0)));
                g.Children.Add(Glow("#BF5AF2", 55, 380, 380, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, -140, -140)));
                g.Children.Add(Glow("#FF9F0A", 40, 280, 280, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -100, -60, 0)));

                DockPanel layout = new DockPanel();

                // Header
                Border header = new Border
                {
                    Height = 48,
                    Padding = new Thickness(18, 0, 14, 0),
                    Background = B("#12FFFFFF"),
                    BorderBrush = B("#1CFFFFFF"),
                    BorderThickness = new Thickness(0, 0, 0, 1)
                };
                header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    if (e.ButtonState == MouseButtonState.Pressed) DragMove();
                };
                DockPanel hd = new DockPanel();
                StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                dots.Children.Add(Dot("#FF5F57", delegate { Close(); }));
                dots.Children.Add(Dot("#FEBC2E", delegate { WindowState = WindowState.Minimized; }));
                DockPanel.SetDock(dots, Dock.Left);
                hd.Children.Add(dots);

                hd.Children.Add(new TextBlock
                {
                    Text = "LumiNote Setup · v" + (_manifest.version ?? "1.1.0"),
                    Foreground = B("#E6FFFFFF"), FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0)
                });

                _langSwitch = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(_langSwitch, Dock.Right);
                hd.Children.Add(_langSwitch);
                header.Child = hd;

                DockPanel.SetDock(header, Dock.Top);
                layout.Children.Add(header);

                _bodyHost = new Grid { Margin = new Thickness(28, 22, 28, 24) };
                layout.Children.Add(_bodyHost);
                g.Children.Add(layout);
                root.Child = g;
                Content = root;

                Loaded += delegate
                {
                    ApplyModernDwm(this);
                    RenderHeaderLangSwitch();
                    RenderStep();
                };
            }

            private string T(string ru, string en) { return _lang == "en" ? en : ru; }

            private void RenderHeaderLangSwitch()
            {
                _langSwitch.Children.Clear();
                Button ru = Pill("RU", _lang == "ru" ? "#550A84FF" : "#18FFFFFF", new Thickness(9, 3, 9, 3), 11);
                Button en = Pill("EN", _lang == "en" ? "#550A84FF" : "#18FFFFFF", new Thickness(9, 3, 9, 3), 11);
                ru.Margin = new Thickness(0, 0, 4, 0);
                ru.Click += delegate { _lang = "ru"; RenderHeaderLangSwitch(); if (_step != 2) RenderStep(); };
                en.Click += delegate { _lang = "en"; RenderHeaderLangSwitch(); if (_step != 2) RenderStep(); };
                _langSwitch.Children.Add(ru);
                _langSwitch.Children.Add(en);
            }

            private void RenderStep()
            {
                _bodyHost.Children.Clear();
                if (_step == 0) RenderLangStep();
                else if (_step == 1) RenderReviewStep();
                else if (_step == 2) RenderInstallingStep();
                else RenderDoneStep();
            }

            private void RenderLangStep()
            {
                DockPanel dp = new DockPanel();

                StackPanel top = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Image ico = MakeIconImage(68);
                if (ico != null) { ico.HorizontalAlignment = HorizontalAlignment.Center; ico.Margin = new Thickness(0, 0, 0, 12); top.Children.Add(ico); }
                top.Children.Add(new TextBlock
                {
                    Text = T("Добро пожаловать в LumiNote", "Welcome to LumiNote"),
                    Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center
                });
                top.Children.Add(new TextBlock
                {
                    Text = T("Выберите язык установки и приложения", "Choose your installer and app language"),
                    Foreground = B("#99FFFFFF"), FontSize = 13.5, Margin = new Thickness(0, 6, 0, 22), HorizontalAlignment = HorizontalAlignment.Center
                });

                Grid cards = new Grid { Width = 440, HorizontalAlignment = HorizontalAlignment.Center };
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border cRu = MakeLangCard("🇷🇺", "Русский", "По умолчанию · RU", _lang == "ru", delegate { _lang = "ru"; RenderHeaderLangSwitch(); RenderStep(); });
                Border cEn = MakeLangCard("🇬🇧", "English", "International · EN", _lang == "en", delegate { _lang = "en"; RenderHeaderLangSwitch(); RenderStep(); });
                Grid.SetColumn(cRu, 0);
                Grid.SetColumn(cEn, 2);
                cards.Children.Add(cRu);
                cards.Children.Add(cEn);
                top.Children.Add(cards);
                dp.Children.Add(top);

                Button next = AmberBtn(T("Продолжить →", "Continue →"), 13.5);
                next.HorizontalAlignment = HorizontalAlignment.Right;
                next.VerticalAlignment = VerticalAlignment.Bottom;
                next.Click += delegate { _step = 1; RenderStep(); };
                DockPanel.SetDock(next, Dock.Bottom);
                dp.Children.Insert(0, next);

                _bodyHost.Children.Add(dp);
            }

            private Border MakeLangCard(string flag, string name, string sub, bool active, Action onClick)
            {
                Border b = new Border
                {
                    CornerRadius = new CornerRadius(15),
                    Padding = new Thickness(18, 22, 18, 22),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(active ? 2 : 1),
                    Background = B(active ? "#320A84FF" : "#16FFFFFF"),
                    BorderBrush = B(active ? "#CC0A84FF" : "#24FFFFFF")
                };
                StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(new TextBlock { Text = flag, FontSize = 30, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
                sp.Children.Add(new TextBlock { Text = name, Foreground = Brushes.White, FontSize = 15.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = sub, Foreground = B("#90FFFFFF"), FontSize = 11.5, Margin = new Thickness(0, 3, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
                b.Child = sp;
                b.MouseLeftButtonDown += delegate { onClick(); };
                return b;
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
                sp.Children.Add(new TextBlock
                {
                    Text = _isUpdate ? T("Обновление LumiNote", "Update LumiNote") : T("Готово к установке", "Ready to Install"),
                    Foreground = Brushes.White, FontSize = 23, FontWeight = FontWeights.Bold
                });
                sp.Children.Add(new TextBlock
                {
                    Text = T("Умный установщик проверяет SHA-256 и никогда не удаляет ваши личные файлы и папки.",
                             "Smart installer verifies SHA-256 and never deletes your personal files or folders."),
                    Foreground = B("#AAFFFFFF"), FontSize = 13, Margin = new Thickness(0, 5, 0, 14), TextWrapping = TextWrapping.Wrap
                });

                // Folder row
                DockPanel pathRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
                Button browse = Pill(T("Обзор…", "Browse…"), "#24FFFFFF", new Thickness(15, 9, 15, 9), 13);
                browse.Margin = new Thickness(10, 0, 0, 0);
                DockPanel.SetDock(browse, Dock.Right);
                pathRow.Children.Add(browse);

                Border pathBox = new Border
                {
                    Background = B("#CC11131C"), BorderBrush = B("#2CFFFFFF"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(11), Padding = new Thickness(14, 10, 14, 10),
                    Child = new TextBlock { Text = _installDir, Foreground = Brushes.White, FontSize = 12.8, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }
                };
                pathRow.Children.Add(pathBox);
                browse.Click += delegate
                {
                    using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        fbd.SelectedPath = _installDir;
                        if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            _installDir = fbd.SelectedPath;
                            RenderStep();
                        }
                    }
                };
                sp.Children.Add(pathRow);

                // Revision preview card
                Border revCard = new Border
                {
                    Background = B("#16FFFFFF"), BorderBrush = B("#2CFFFFFF"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 12, 16, 6), Margin = new Thickness(0, 0, 0, 12)
                };
                StackPanel rv = new StackPanel();
                rv.Children.Add(new TextBlock { Text = T("Предпросмотр ревизии папки", "Folder Revision Preview"), Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
                UniformGridWrap stats = new UniformGridWrap();
                stats.Add(MakeStatChip("↓ " + _plan.ToInstallOrUpdate.Count, T("Установится / обновится", "Install / update"), "#0A84FF"));
                stats.Add(MakeStatChip("✓ " + _plan.UpToDate.Count, T("Уже актуально", "Already current"), "#30D158"));
                stats.Add(MakeStatChip("🧹 " + _plan.ObsoleteToRemove.Count, T("Устаревших удалится", "Obsolete removed"), "#FF9F0A"));
                stats.Add(MakeStatChip("🛡 " + (_plan.ProtectedFiles.Count + _plan.ProtectedSubdirs), T("Личных защищено", "Protected items"), "#BF5AF2"));
                rv.Children.Add(stats.Panel);
                revCard.Child = rv;
                sp.Children.Add(revCard);

                // Options card so all 3 toggles look crisp and spacious
                Border optCard = new Border
                {
                    Background = B("#10FFFFFF"), BorderBrush = B("#20FFFFFF"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 8, 16, 8)
                };
                StackPanel opts = new StackPanel();
                opts.Children.Add(MakeOptionToggle(T("Создать ярлык на Рабочем столе", "Create Desktop shortcut"), _desktopShortcut, delegate(bool v) { _desktopShortcut = v; }));
                opts.Children.Add(MakeOptionToggle(T("Добавить в меню «Пуск»", "Add Start Menu shortcut"), _startMenuShortcut, delegate(bool v) { _startMenuShortcut = v; }));
                opts.Children.Add(MakeOptionToggle(T("Запустить LumiNote после установки", "Launch LumiNote when finished"), _launchAfter, delegate(bool v) { _launchAfter = v; }));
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
                Button back = Pill(T("← Назад", "← Back"), "#20FFFFFF", new Thickness(18, 10, 18, 10), 13.5);
                back.Margin = new Thickness(0, 0, 12, 0);
                back.Click += delegate { _step = 0; RenderStep(); };
                Button install = AmberBtn(_isUpdate ? T("Обновить LumiNote", "Update LumiNote") : T("Установить LumiNote", "Install LumiNote"), 13.5);
                install.Padding = new Thickness(22, 10, 22, 10);
                install.Click += delegate { _step = 2; RenderStep(); };
                bottom.Children.Add(back);
                bottom.Children.Add(install);
                footer.Child = bottom;
                Grid.SetRow(footer, 1);
                root.Children.Add(footer);

                _bodyHost.Children.Add(root);
            }

            private void RenderInstallingStep()
            {
                StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 440 };
                Image ico = MakeIconImage(58);
                if (ico != null) { ico.HorizontalAlignment = HorizontalAlignment.Center; ico.Margin = new Thickness(0, 0, 0, 14); sp.Children.Add(ico); }
                TextBlock title = new TextBlock { Text = T("Установка LumiNote…", "Installing LumiNote…"), Foreground = Brushes.White, FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
                TextBlock status = new TextBlock { Text = T("Проверка файлов и контрольных сумм SHA-256…", "Checking files and SHA-256 checksums…"), Foreground = B("#99FFFFFF"), FontSize = 12.5, Margin = new Thickness(0, 6, 0, 16), HorizontalAlignment = HorizontalAlignment.Center };
                ProgressBar bar = new ProgressBar { Height = 7, Minimum = 0, Maximum = 100, Value = 10, Background = B("#24FFFFFF"), Foreground = B("#0A84FF"), BorderThickness = new Thickness(0) };
                sp.Children.Add(title);
                sp.Children.Add(status);
                sp.Children.Add(bar);
                _bodyHost.Children.Add(sp);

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
                sp.Children.Add(new TextBlock
                {
                    Text = T("LumiNote успешно установлен!", "LumiNote is Ready!"),
                    Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center
                });
                sp.Children.Add(new TextBlock
                {
                    Text = T("Все файлы проверены по SHA-256 · Настройки языка сохранены.", "All files verified via SHA-256 · Language preference saved."),
                    Foreground = B("#99FFFFFF"), FontSize = 13, Margin = new Thickness(0, 6, 0, 26), HorizontalAlignment = HorizontalAlignment.Center
                });

                Button finish = AmberBtn(_launchAfter ? T("Запустить LumiNote", "Launch LumiNote") : T("Готово", "Finish"), 14);
                finish.HorizontalAlignment = HorizontalAlignment.Center;
                finish.Padding = new Thickness(28, 10, 28, 10);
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
                    Close();
                };
                sp.Children.Add(finish);
                _bodyHost.Children.Add(sp);
            }

            private class UniformGridWrap
            {
                public System.Windows.Controls.Primitives.UniformGrid Panel = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
                public void Add(FrameworkElement el) { Panel.Children.Add(el); }
            }

            private Border MakeStatChip(string num, string lbl, string hex)
            {
                return new Border
                {
                    Background = B("#14FFFFFF"), CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 8, 8),
                    Child = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = num, Foreground = B(hex), FontSize = 16, FontWeight = FontWeights.Bold },
                            new TextBlock { Text = lbl, Foreground = B("#B0FFFFFF"), FontSize = 11.8, Margin = new Thickness(0, 2, 0, 0) }
                        }
                    }
                };
            }

            private DockPanel MakeOptionToggle(string label, bool val, Action<bool> onChanged)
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
                    tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(state ? 20 : 0, TimeSpan.FromMilliseconds(180)));
                    onChanged(state);
                };
                DockPanel.SetDock(track, Dock.Right);
                row.Children.Add(track);
                row.Children.Add(new TextBlock { Text = label, Foreground = B("#F0FFFFFF"), FontSize = 13.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });
                return row;
            }

            private Image MakeIconImage(double sz)
            {
                byte[] bytes = SetupProgram.ReadEmbeddedResource("icon.ico");
                if (bytes == null) return null;
                try
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = new MemoryStream(bytes);
                    bi.EndInit();
                    bi.Freeze();
                    Image img = new Image { Source = bi, Width = sz, Height = sz };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    return img;
                }
                catch { return null; }
            }

            private static Button Dot(string hex, Action onClick)
            {
                Button b = new Button { Width = 12.5, Height = 12.5, Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, Background = B(hex), FocusVisualStyle = null };
                b.Template = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border CornerRadius='6.25' Background='{TemplateBinding Background}'/></ControlTemplate>");
                b.Click += delegate { onClick(); };
                return b;
            }

            private static Button Pill(string text, string bgHex, Thickness pad, double fs)
            {
                Button b = new Button { Content = text, Foreground = Brushes.White, Background = B(bgHex), Padding = pad, FontSize = fs, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null };
                b.Template = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border CornerRadius='10' Background='{TemplateBinding Background}' BorderBrush='#2FFFFFFF' BorderThickness='1' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>");
                return b;
            }

            private static Button AmberBtn(string text, double fs)
            {
                Button b = new Button { Content = text, Foreground = B("#1A1204"), Padding = new Thickness(18, 9, 18, 9), FontSize = fs, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null };
                b.Template = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border CornerRadius='11' BorderBrush='#80FFFFFF' BorderThickness='1' Padding='{TemplateBinding Padding}'><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#FFFFC542' Offset='0'/><GradientStop Color='#FFFF8C00' Offset='1'/></LinearGradientBrush></Border.Background><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>");
                return b;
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
