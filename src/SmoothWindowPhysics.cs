using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace LumiNote
{
    public sealed class SmoothWindowPhysics
    {
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const double STIFFNESS = 250.0;
        private const double DAMPING = 24.0;
        private const double SUB_STEP = 1.0 / 240.0;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
        }

        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        private static bool _fpsUnlocked;
        public static int TargetFps { get; private set; }

        public static bool ReducedMotion
        {
            get
            {
                try { return !SystemParameters.ClientAreaAnimation; }
                catch { return false; }
            }
        }

        public static void UnlockHighRefreshRate()
        {
            if (_fpsUnlocked) return;
            _fpsUnlocked = true;
            int hz = 144;
            try
            {
                DEVMODE dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm) && dm.dmDisplayFrequency > hz)
                    hz = dm.dmDisplayFrequency;
            }
            catch { }
            TargetFps = Math.Max(144, hz);
            try
            {
                Timeline.DesiredFrameRateProperty.OverrideMetadata(
                    typeof(Timeline), new FrameworkPropertyMetadata { DefaultValue = TargetFps });
            }
            catch { }
        }

        private readonly Window _win;
        private readonly UIElement _dragHandle;
        private readonly Func<bool> _canDrag;
        private readonly Stopwatch _sw = new Stopwatch();
        private IntPtr _hwnd;
        private bool _dragging;
        private bool _loopActive;
        private double _x;
        private double _y;
        private double _vx;
        private double _vy;
        private double _tx;
        private double _ty;
        private double _offX;
        private double _offY;
        private double _lastSec;

        // Smooth bounds interpolation for WorkArea maximize/restore
        private bool _rectAnimActive;
        private Rect _rectFrom;
        private Rect _rectTo;
        private double _rectElapsed;
        private const double RECT_DURATION = 0.28;
        private readonly Stopwatch _rectSw = new Stopwatch();

        public SmoothWindowPhysics(Window win, UIElement dragHandle, Func<bool> canDrag)
        {
            _win = win;
            _dragHandle = dragHandle;
            _canDrag = canDrag;
            _win.SourceInitialized += delegate { _hwnd = new WindowInteropHelper(_win).Handle; };
            _win.Closed += delegate { StopLoop(); StopRectLoop(); };
            _dragHandle.MouseLeftButtonDown += OnDown;
            _dragHandle.MouseMove += OnMove;
            _dragHandle.MouseLeftButtonUp += OnUp;
            _dragHandle.LostMouseCapture += delegate { _dragging = false; };
        }

        private static bool IsInteractiveSource(DependencyObject src)
        {
            while (src != null)
            {
                if (src is System.Windows.Controls.Primitives.ButtonBase ||
                    src is System.Windows.Controls.Primitives.TextBoxBase ||
                    src is PasswordBox)
                    return true;
                try { src = VisualTreeHelper.GetParent(src); }
                catch { break; }
            }
            return false;
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2 || e.LeftButton != MouseButtonState.Pressed) return;
            if (e.OriginalSource is DependencyObject && IsInteractiveSource((DependencyObject)e.OriginalSource)) return;
            if (_canDrag != null && !_canDrag()) return;

            if (ReducedMotion)
            {
                try { _win.DragMove(); } catch { }
                return;
            }
            if (_hwnd == IntPtr.Zero) _hwnd = new WindowInteropHelper(_win).Handle;
            if (_hwnd == IntPtr.Zero) return;

            POINT pt;
            RECT rc;
            if (!GetCursorPos(out pt) || !GetWindowRect(_hwnd, out rc)) return;
            _x = _tx = rc.Left;
            _y = _ty = rc.Top;
            _vx = _vy = 0;
            _offX = pt.X - rc.Left;
            _offY = pt.Y - rc.Top;
            _dragging = true;
            _dragHandle.CaptureMouse();
            StartLoop();
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            POINT pt;
            if (GetCursorPos(out pt))
            {
                _tx = pt.X - _offX;
                _ty = pt.Y - _offY;
            }
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            if (_dragHandle.IsMouseCaptured) _dragHandle.ReleaseMouseCapture();
        }

        private void StartLoop()
        {
            if (_loopActive) return;
            _loopActive = true;
            _sw.Restart();
            _lastSec = 0;
            CompositionTarget.Rendering += OnRenderFrame;
        }

        private void StopLoop()
        {
            if (!_loopActive) return;
            _loopActive = false;
            CompositionTarget.Rendering -= OnRenderFrame;
            _sw.Stop();
        }

        private void OnRenderFrame(object sender, EventArgs e)
        {
            if (_hwnd == IntPtr.Zero) { StopLoop(); return; }
            double now = _sw.Elapsed.TotalSeconds;
            double rem = Math.Min(0.05, Math.Max(0.001, now - _lastSec));
            _lastSec = now;
            while (rem > 0)
            {
                double dt = Math.Min(SUB_STEP, rem);
                rem -= dt;
                double ax = (_tx - _x) * STIFFNESS - _vx * DAMPING;
                double ay = (_ty - _y) * STIFFNESS - _vy * DAMPING;
                _vx += ax * dt;
                _vy += ay * dt;
                _x += _vx * dt;
                _y += _vy * dt;
            }
            SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(_x), (int)Math.Round(_y), 0, 0,
                SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

            if (!_dragging && Math.Abs(_tx - _x) < 0.35 && Math.Abs(_ty - _y) < 0.35
                && Math.Abs(_vx) < 2.0 && Math.Abs(_vy) < 2.0)
            {
                SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(_tx), (int)Math.Round(_ty), 0, 0,
                    SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                StopLoop();
            }
        }

        public void AnimateBoundsTo(Rect target)
        {
            if (ReducedMotion)
            {
                _win.Left = target.Left;
                _win.Top = target.Top;
                _win.Width = target.Width;
                _win.Height = target.Height;
                return;
            }
            _rectFrom = new Rect(_win.Left, _win.Top, _win.Width, _win.Height);
            _rectTo = target;
            _rectElapsed = 0;
            _rectSw.Restart();
            if (!_rectAnimActive)
            {
                _rectAnimActive = true;
                CompositionTarget.Rendering += OnRectFrame;
            }
        }

        private void StopRectLoop()
        {
            if (!_rectAnimActive) return;
            _rectAnimActive = false;
            CompositionTarget.Rendering -= OnRectFrame;
            _rectSw.Stop();
        }

        private void OnRectFrame(object sender, EventArgs e)
        {
            _rectElapsed = _rectSw.Elapsed.TotalSeconds;
            double t = Math.Min(1.0, _rectElapsed / RECT_DURATION);
            double ease = 1.0 - Math.Pow(1.0 - t, 3.0);
            _win.Left = _rectFrom.Left + (_rectTo.Left - _rectFrom.Left) * ease;
            _win.Top = _rectFrom.Top + (_rectTo.Top - _rectFrom.Top) * ease;
            _win.Width = _rectFrom.Width + (_rectTo.Width - _rectFrom.Width) * ease;
            _win.Height = _rectFrom.Height + (_rectTo.Height - _rectFrom.Height) * ease;
            if (t >= 1.0) StopRectLoop();
        }

        public static TransformGroup EnsureLifecycleTransforms(FrameworkElement root)
        {
            root.RenderTransformOrigin = new Point(0.5, 0.5);
            TransformGroup tg = root.RenderTransform as TransformGroup;
            if (tg == null || tg.Children.Count < 2 || !(tg.Children[0] is ScaleTransform) || !(tg.Children[1] is TranslateTransform))
            {
                tg = new TransformGroup();
                tg.Children.Add(new ScaleTransform(1.0, 1.0));
                tg.Children.Add(new TranslateTransform(0.0, 0.0));
                root.RenderTransform = tg;
            }
            return tg;
        }

        public static void PlayOpen(FrameworkElement root, bool skipAnimation)
        {
            TransformGroup tg = EnsureLifecycleTransforms(root);
            ScaleTransform sc = (ScaleTransform)tg.Children[0];
            TranslateTransform tr = (TranslateTransform)tg.Children[1];

            if (skipAnimation || ReducedMotion)
            {
                root.BeginAnimation(UIElement.OpacityProperty, null);
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                tr.BeginAnimation(TranslateTransform.YProperty, null);
                root.Opacity = 1.0;
                sc.ScaleX = 1.0;
                sc.ScaleY = 1.0;
                tr.Y = 0.0;
                return;
            }

            root.Opacity = 0.0;
            sc.ScaleX = 0.90;
            sc.ScaleY = 0.90;
            tr.Y = 24.0;

            DoubleAnimation fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(260));
            fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            root.BeginAnimation(UIElement.OpacityProperty, fade);

            DoubleAnimation sx = new DoubleAnimation(0.90, 1.0, TimeSpan.FromMilliseconds(320));
            sx.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.30 };
            DoubleAnimation sy = new DoubleAnimation(0.90, 1.0, TimeSpan.FromMilliseconds(320));
            sy.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.30 };
            DoubleAnimation ty = new DoubleAnimation(24.0, 0.0, TimeSpan.FromMilliseconds(300));
            ty.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };

            sc.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            tr.BeginAnimation(TranslateTransform.YProperty, ty);
        }

        public static void PlayClose(FrameworkElement root, Action onCompleted)
        {
            if (ReducedMotion)
            {
                if (onCompleted != null) onCompleted();
                return;
            }
            TransformGroup tg = EnsureLifecycleTransforms(root);
            ScaleTransform sc = (ScaleTransform)tg.Children[0];
            TranslateTransform tr = (TranslateTransform)tg.Children[1];

            DoubleAnimation fade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(150));
            fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };
            fade.Completed += delegate { if (onCompleted != null) onCompleted(); };

            DoubleAnimation sx = new DoubleAnimation(0.92, TimeSpan.FromMilliseconds(150));
            sx.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation sy = new DoubleAnimation(0.92, TimeSpan.FromMilliseconds(150));
            sy.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation ty = new DoubleAnimation(10.0, TimeSpan.FromMilliseconds(150));
            ty.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };

            root.BeginAnimation(UIElement.OpacityProperty, fade);
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            tr.BeginAnimation(TranslateTransform.YProperty, ty);
        }

        public static void PlayMinimize(Window win, FrameworkElement root)
        {
            if (ReducedMotion)
            {
                win.WindowState = WindowState.Minimized;
                return;
            }
            TransformGroup tg = EnsureLifecycleTransforms(root);
            ScaleTransform sc = (ScaleTransform)tg.Children[0];
            TranslateTransform tr = (TranslateTransform)tg.Children[1];

            DoubleAnimation fade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180));
            fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };
            fade.Completed += delegate { win.WindowState = WindowState.Minimized; };

            DoubleAnimation sx = new DoubleAnimation(0.80, TimeSpan.FromMilliseconds(180));
            sx.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation sy = new DoubleAnimation(0.80, TimeSpan.FromMilliseconds(180));
            sy.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation ty = new DoubleAnimation(38.0, TimeSpan.FromMilliseconds(180));
            ty.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };

            root.BeginAnimation(UIElement.OpacityProperty, fade);
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            tr.BeginAnimation(TranslateTransform.YProperty, ty);
        }

        public static void PlayRestoreFromMinimize(FrameworkElement root)
        {
            if (ReducedMotion)
            {
                TransformGroup tg0 = EnsureLifecycleTransforms(root);
                ScaleTransform s0 = (ScaleTransform)tg0.Children[0];
                TranslateTransform t0 = (TranslateTransform)tg0.Children[1];
                root.Opacity = 1.0; s0.ScaleX = 1.0; s0.ScaleY = 1.0; t0.Y = 0.0;
                return;
            }
            TransformGroup tg = EnsureLifecycleTransforms(root);
            ScaleTransform sc = (ScaleTransform)tg.Children[0];
            TranslateTransform tr = (TranslateTransform)tg.Children[1];

            DoubleAnimation fade = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220));
            fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation sx = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(280));
            sx.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
            DoubleAnimation sy = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(280));
            sy.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
            DoubleAnimation ty = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(260));
            ty.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };

            root.BeginAnimation(UIElement.OpacityProperty, fade);
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            tr.BeginAnimation(TranslateTransform.YProperty, ty);
        }
    }
}
