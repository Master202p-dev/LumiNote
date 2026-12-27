using System;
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
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int mciSendString(string command, StringBuilder buffer, int bufferSize, IntPtr hwndCallback);

        public static void EnableTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        public static void ApplyModernChrome(Window window)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
                if (hwnd == IntPtr.Zero) return;

                int dark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int roundPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));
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
            catch { return false; }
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
            catch
            {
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
