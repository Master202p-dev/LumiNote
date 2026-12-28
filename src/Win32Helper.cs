using System;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace LumiNote
{
    public static class Win32Helper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int DWMWCP_ROUND = 2;

        private const int SW_SHOW = 5;
        private const int SW_RESTORE = 9;
        private const uint ASFW_ANY = 0xFFFFFFFF;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(uint dwProcessId);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int mciSendString(string command, StringBuilder buffer, int bufferSize, IntPtr hwndCallback);

        public static void AllowAnyForegroundWindow()
        {
            try { AllowSetForegroundWindow(ASFW_ANY); } catch { }
        }

        public static void BringWindowToFront(Window window)
        {
            try
            {
                if (window == null) return;
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;
                ShowWindow(hwnd, IsIconic(hwnd) ? SW_RESTORE : SW_SHOW);
                SetForegroundWindow(hwnd);
            }
            catch { }
        }

        public static void EnableTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
            }
            catch (Exception ex) { LogError("EnableTls12", ex); }
        }

        public static void ApplyModernChrome(Window window)
        {
            ApplyModernChrome(window, true);
        }

        public static void ApplyModernChrome(Window window, bool isDark)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
                if (hwnd == IntPtr.Zero) return;

                int dark = isDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int roundPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));

                // Windows 11 subtle Acrylic backdrop hint (gracefully ignored on Windows 10)
                int backdrop = 1; // Auto/None keeping custom painted crisp surface
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            }
            catch { }
        }

        public static void LogError(string context, Exception ex)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LumiNote");
                Directory.CreateDirectory(dir);
                string line = DateTime.Now.ToString("o") + " [" + context + "] " + (ex != null ? ex.ToString() : "null") + Environment.NewLine;
                File.AppendAllText(Path.Combine(dir, "error.log"), line, new UTF8Encoding(false));
            }
            catch { }
        }

        public static bool StartVoiceRecording()
        {
            try
            {
                mciSendString("close luminote_rec", null, 0, IntPtr.Zero);
                int r1 = mciSendString("open new Type waveaudio Alias luminote_rec", null, 0, IntPtr.Zero);
                if (r1 != 0) return false;
                mciSendString("set luminote_rec bitspersample 16 channels 1 samplespersec 22050", null, 0, IntPtr.Zero);
                int r2 = mciSendString("record luminote_rec", null, 0, IntPtr.Zero);
                return r2 == 0;
            }
            catch (Exception ex) { LogError("StartVoiceRecording", ex); return false; }
        }

        public static bool StopAndSaveVoiceRecording(string wavPath)
        {
            try
            {
                mciSendString("stop luminote_rec", null, 0, IntPtr.Zero);
                int r = mciSendString("save luminote_rec \"" + wavPath + "\"", null, 0, IntPtr.Zero);
                mciSendString("close luminote_rec", null, 0, IntPtr.Zero);
                return r == 0;
            }
            catch (Exception ex)
            {
                LogError("StopAndSaveVoiceRecording", ex);
                try { mciSendString("close luminote_rec", null, 0, IntPtr.Zero); } catch { }
                return false;
            }
        }

        public static void CancelVoiceRecording()
        {
            try { mciSendString("close luminote_rec", null, 0, IntPtr.Zero); } catch { }
        }
    }
}
