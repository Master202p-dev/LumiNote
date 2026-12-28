using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LumiNote
{
    // ====== 1. Interactive Sketch / Drawing Pad (Light & Dark theme-aware, Pen / Highlighter / Line / Rect / Eraser + Undo/Redo) ======
    public class SketchDialog : GlassDialogBase
    {
        public string SavedPngPath { get; private set; }

        private enum DrawTool { Pen, Highlighter, Line, Rect, Eraser }

        private readonly Canvas _canvas;
        private readonly Canvas _cursorOverlay;
        private readonly Grid _eraserCursor;
        private readonly Ellipse _eraserOuterRing;
        private readonly Ellipse _eraserInnerRing;
        private readonly Ellipse _eraserCenterDot;
        private readonly Border _canvasFrame;
        private readonly List<UIElement> _items = new List<UIElement>();
        private readonly Stack<UIElement> _redoStack = new Stack<UIElement>();
        private readonly List<Button> _sizeBtns = new List<Button>();
        private readonly double[] _brushSizes = new double[] { 2.5, 4.0, 9.0, 16.0 };
        private Polyline _currentStroke;
        private Line _currentLine;
        private Rectangle _currentRect;
        private Point _shapeStart;
        private Point _lastCursorPos;
        private bool _pointerInCanvas;
        private DispatcherTimer _previewHideTimer;
        private string _colorHex;
        private double _thickness = 4.0;
        private DrawTool _tool = DrawTool.Pen;
        private bool _lightPaper;

        public static double GetEraserDiameter(double thickness)
        {
            if (thickness <= 3.0) return 14.0;
            if (thickness <= 5.0) return 24.0;
            if (thickness <= 11.0) return 38.0;
            return 56.0;
        }

        private static double GetToolStrokeDiameter(DrawTool tool, double thickness)
        {
            if (tool == DrawTool.Eraser) return GetEraserDiameter(thickness);
            if (tool == DrawTool.Highlighter) return Math.Max(16.0, thickness * 2.4);
            return thickness;
        }

        public SketchDialog(Window owner)
            : base(owner, Loc.T("Рисунок / Набросок", "Sketch & Drawing"), 880, 640)
        {
            _lightPaper = UiTheme.IsLight;
            _colorHex = _lightPaper ? "#1A1A1C" : "#FF9F0A";

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top Toolbar
            WrapPanel tools = new WrapPanel { Margin = new Thickness(0, 0, 0, 12), VerticalAlignment = VerticalAlignment.Center };
            Button bPen = MakeToolChip(Loc.T("Перо", "Pen"), true);
            Button bHi = MakeToolChip(Loc.T("Маркер", "Marker"), false);
            Button bLine = MakeToolChip(Loc.T("Линия", "Line"), false);
            Button bRect = MakeToolChip(Loc.T("Рамка", "Box"), false);
            Button bEr = MakeToolChip(Loc.T("Ластик", "Eraser"), false);
            Button[] toolBtns = new Button[] { bPen, bHi, bLine, bRect, bEr };
            foreach (Button tb in toolBtns) tb.Margin = new Thickness(0, 0, 6, 4);

            Action updateToolUi = delegate
            {
                SetChipActive(bPen, _tool == DrawTool.Pen);
                SetChipActive(bHi, _tool == DrawTool.Highlighter);
                SetChipActive(bLine, _tool == DrawTool.Line);
                SetChipActive(bRect, _tool == DrawTool.Rect);
                SetChipActive(bEr, _tool == DrawTool.Eraser);
                UpdateToolCursorStyle(!_pointerInCanvas);
            };
            bPen.Click += delegate { _tool = DrawTool.Pen; updateToolUi(); };
            bHi.Click += delegate { _tool = DrawTool.Highlighter; updateToolUi(); };
            bLine.Click += delegate { _tool = DrawTool.Line; updateToolUi(); };
            bRect.Click += delegate { _tool = DrawTool.Rect; updateToolUi(); };
            bEr.Click += delegate { _tool = DrawTool.Eraser; updateToolUi(); };
            foreach (Button tb in toolBtns) tools.Children.Add(tb);

            tools.Children.Add(new Border { Width = 1, Height = 22, Background = UiTheme.B(UiTheme.Divider), Margin = new Thickness(4, 0, 8, 4) });

            string[] colors = new string[] { "#1A1A1C", "#FFFFFF", "#FF9F0A", "#3B82F6", "#A870E8", "#30B87A", "#E53935" };
            List<Border> colorDots = new List<Border>();
            foreach (string col in colors)
            {
                string cap = col;
                Border dot = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
                    Background = UiTheme.B(cap), Margin = new Thickness(0, 0, 5, 4),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(cap == _colorHex ? 2.5 : 1),
                    BorderBrush = UiTheme.B(cap == _colorHex ? UiTheme.AccentAmber : UiTheme.BorderStrong),
                    Tag = cap
                };
                dot.MouseLeftButtonDown += delegate
                {
                    _colorHex = cap;
                    if (_tool == DrawTool.Eraser) _tool = DrawTool.Pen;
                    updateToolUi();
                    foreach (Border d in colorDots)
                    {
                        bool sel = (string)d.Tag == _colorHex;
                        d.BorderThickness = new Thickness(sel ? 2.5 : 1);
                        d.BorderBrush = UiTheme.B(sel ? UiTheme.AccentAmber : UiTheme.BorderStrong);
                    }
                };
                colorDots.Add(dot);
                tools.Children.Add(dot);
            }

            tools.Children.Add(new Border { Width = 1, Height = 22, Background = UiTheme.B(UiTheme.Divider), Margin = new Thickness(5, 0, 8, 4) });
            foreach (double sz in _brushSizes)
            {
                double cap = sz;
                Button sb = MakeToolChip(cap == 2.5 ? "S" : cap == 4.0 ? "M" : cap == 9.0 ? "L" : "XL", cap == _thickness);
                sb.Margin = new Thickness(0, 0, 4, 4);
                sb.Tag = cap;
                sb.Click += delegate
                {
                    _thickness = cap;
                    SyncSizeChips();
                    UpdateToolCursorStyle(!_pointerInCanvas);
                };
                _sizeBtns.Add(sb);
                tools.Children.Add(sb);
            }

            tools.Children.Add(new Border { Width = 1, Height = 22, Background = UiTheme.B(UiTheme.Divider), Margin = new Thickness(5, 0, 8, 4) });
            Button paperToggle = MakeToolChip(_lightPaper ? Loc.T("☀ Бумага", "☀ Paper") : Loc.T("☾ Графит", "☾ Dark"), false);
            paperToggle.Margin = new Thickness(0, 0, 0, 4);
            paperToggle.Click += delegate
            {
                _lightPaper = !_lightPaper;
                Color bg = CanvasBgColor();
                SolidColorBrush bgBrush = UiTheme.B(bg);
                _canvas.Background = bgBrush;
                _canvasFrame.Background = bgBrush;
                paperToggle.Content = _lightPaper ? Loc.T("☀ Бумага", "☀ Paper") : Loc.T("☾ Графит", "☾ Dark");

                // Re-color all existing eraser strokes (and redo stack) so switching canvas theme never reveals ghost strokes
                foreach (UIElement el in _items)
                {
                    Polyline pl = el as Polyline;
                    if (pl != null && string.Equals(pl.Tag as string, "eraser", StringComparison.Ordinal))
                        pl.Stroke = bgBrush;
                }
                foreach (UIElement el in _redoStack)
                {
                    Polyline pl = el as Polyline;
                    if (pl != null && string.Equals(pl.Tag as string, "eraser", StringComparison.Ordinal))
                        pl.Stroke = bgBrush;
                }

                // Adapt active tool preview outline colors immediately to the new canvas theme
                UpdateToolCursorStyle(!_pointerInCanvas);
            };
            tools.Children.Add(paperToggle);

            Grid.SetRow(tools, 0);
            layout.Children.Add(tools);

            // Drawing Canvas + Non-Exported Cursor Overlay (eraser edges stay crisp and never bake into saved PNG!)
            Color initBg = CanvasBgColor();
            _canvasFrame = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderBrush = UiTheme.B(UiTheme.BorderStrong),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Background = UiTheme.B(initBg)
            };
            Grid canvasHost = new Grid { ClipToBounds = true };
            _canvas = new Canvas { Background = UiTheme.B(initBg), ClipToBounds = true, Cursor = Cursors.Cross };
            _canvas.MouseLeftButtonDown += OnDrawStart;
            _canvas.MouseMove += OnDrawMove;
            _canvas.MouseLeftButtonUp += OnDrawEnd;
            _canvas.MouseEnter += OnCanvasMouseEnter;
            _canvas.MouseLeave += OnCanvasMouseLeave;
            _canvas.PreviewMouseWheel += OnCanvasMouseWheel;

            _cursorOverlay = new Canvas { IsHitTestVisible = false, ClipToBounds = true, Background = Brushes.Transparent };
            _eraserOuterRing = new Ellipse { StrokeThickness = 1.6, IsHitTestVisible = false };
            _eraserInnerRing = new Ellipse { StrokeThickness = 1.0, IsHitTestVisible = false, Margin = new Thickness(1.4) };
            _eraserCenterDot = new Ellipse { Width = 3, Height = 3, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            _eraserCursor = new Grid { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            _eraserCursor.Children.Add(_eraserOuterRing);
            _eraserCursor.Children.Add(_eraserInnerRing);
            _eraserCursor.Children.Add(_eraserCenterDot);
            _cursorOverlay.Children.Add(_eraserCursor);

            canvasHost.Children.Add(_canvas);
            canvasHost.Children.Add(_cursorOverlay);
            _canvasFrame.Child = canvasHost;
            Grid.SetRow(_canvasFrame, 1);
            layout.Children.Add(_canvasFrame);

            Closed += delegate
            {
                if (_previewHideTimer != null) { try { _previewHideTimer.Stop(); } catch { } _previewHideTimer = null; }
            };

            // Bottom Footer
            DockPanel footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal };
            Button undo = UiTheme.MakeGlassButton(Loc.T("↶ Отменить", "↶ Undo"), 12.8);
            undo.Margin = new Thickness(0, 0, 6, 0);
            undo.Click += delegate
            {
                if (_items.Count > 0)
                {
                    UIElement last = _items[_items.Count - 1];
                    _items.RemoveAt(_items.Count - 1);
                    _canvas.Children.Remove(last);
                    _redoStack.Push(last);
                }
            };
            Button redo = UiTheme.MakeGlassButton(Loc.T("↷ Вернуть", "↷ Redo"), 12.8);
            redo.Margin = new Thickness(0, 0, 8, 0);
            redo.Click += delegate
            {
                if (_redoStack.Count > 0)
                {
                    UIElement el = _redoStack.Pop();
                    Polyline pl = el as Polyline;
                    if (pl != null && string.Equals(pl.Tag as string, "eraser", StringComparison.Ordinal))
                        pl.Stroke = UiTheme.B(CanvasBgColor());
                    _items.Add(el);
                    _canvas.Children.Add(el);
                }
            };
            Button clear = UiTheme.MakeDangerButton(Loc.T("Очистить", "Clear"), 12.8);
            clear.Click += delegate { _items.Clear(); _redoStack.Clear(); _canvas.Children.Clear(); };
            left.Children.Add(undo);
            left.Children.Add(redo);
            left.Children.Add(clear);
            footer.Children.Add(left);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };
            Button insert = UiTheme.MakeAmberButton(Loc.T("Вставить рисунок в заметку", "Insert Sketch into Note"), 13);
            insert.Click += delegate { SaveAndClose(); };
            right.Children.Add(cancel);
            right.Children.Add(insert);
            footer.Children.Add(right);
            Grid.SetRow(footer, 2);
            layout.Children.Add(footer);

            ContentHost.Children.Add(layout);
            UpdateToolCursorStyle(false);
        }

        private void SyncSizeChips()
        {
            foreach (Button o in _sizeBtns) SetChipActive(o, ((double)o.Tag) == _thickness);
        }

        private double GetCurrentCursorBoxSize()
        {
            double strokeD = GetToolStrokeDiameter(_tool, _thickness);
            return Math.Max(strokeD, _tool == DrawTool.Eraser ? 14.0 : 14.0);
        }

        private void UpdateToolCursorStyle(bool flashCenterPreview)
        {
            if (_canvas == null || _eraserCursor == null) return;
            _canvas.Cursor = Cursors.None;

            double strokeD = GetToolStrokeDiameter(_tool, _thickness);
            double boxD = GetCurrentCursorBoxSize();
            _eraserCursor.Width = boxD;
            _eraserCursor.Height = boxD;
            _eraserOuterRing.Width = boxD;
            _eraserOuterRing.Height = boxD;
            double inner = Math.Max(4.0, boxD - 2.8);
            _eraserInnerRing.Width = inner;
            _eraserInnerRing.Height = inner;

            Color outerStroke = _lightPaper ? UiTheme.ColorFrom("#D81A1A1C") : UiTheme.ColorFrom("#EBFFFFFF");
            Color innerStroke = _lightPaper ? UiTheme.ColorFrom("#C8FFFFFF") : UiTheme.ColorFrom("#88000000");

            if (_tool == DrawTool.Eraser)
            {
                _eraserOuterRing.Stroke = UiTheme.B(outerStroke);
                _eraserOuterRing.Fill = UiTheme.B(_lightPaper ? "#121A1A1C" : "#16FFFFFF");
                _eraserInnerRing.Stroke = UiTheme.B(innerStroke);
                _eraserCenterDot.Width = 3;
                _eraserCenterDot.Height = 3;
                _eraserCenterDot.Fill = UiTheme.B(_lightPaper ? "#CC1A1A1C" : "#D8FFFFFF");
            }
            else if (_tool == DrawTool.Highlighter)
            {
                Color c = UiTheme.ColorFrom(_colorHex);
                _eraserOuterRing.Stroke = UiTheme.B(outerStroke);
                _eraserOuterRing.Fill = UiTheme.B(Color.FromArgb(95, c.R, c.G, c.B));
                _eraserInnerRing.Stroke = UiTheme.B(innerStroke);
                _eraserCenterDot.Width = 3;
                _eraserCenterDot.Height = 3;
                _eraserCenterDot.Fill = UiTheme.B(outerStroke);
            }
            else
            {
                // Pen, Line, Box: show exact color stroke diameter inside a high-contrast outer guide ring
                Color c = UiTheme.ColorFrom(_colorHex);
                _eraserOuterRing.Stroke = UiTheme.B(outerStroke);
                _eraserOuterRing.Fill = UiTheme.B(_lightPaper ? "#0E1A1A1C" : "#12FFFFFF");
                _eraserInnerRing.Stroke = UiTheme.B(innerStroke);
                double dotD = Math.Max(2.5, Math.Min(boxD - 2.0, strokeD));
                _eraserCenterDot.Width = dotD;
                _eraserCenterDot.Height = dotD;
                _eraserCenterDot.Fill = UiTheme.B(c);
            }

            if (_pointerInCanvas)
            {
                StopPreviewTimer();
                PositionEraserCursor(_lastCursorPos);
                _eraserCursor.Visibility = Visibility.Visible;
            }
            else if (flashCenterPreview && _canvas.ActualWidth > 20 && _canvas.ActualHeight > 20)
            {
                PositionEraserCursor(new Point(_canvas.ActualWidth * 0.5, _canvas.ActualHeight * 0.5));
                _eraserCursor.Visibility = Visibility.Visible;
                StopPreviewTimer();
                _previewHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(950) };
                _previewHideTimer.Tick += delegate
                {
                    StopPreviewTimer();
                    if (!_pointerInCanvas) _eraserCursor.Visibility = Visibility.Collapsed;
                };
                _previewHideTimer.Start();
            }
        }

        private void StopPreviewTimer()
        {
            if (_previewHideTimer != null)
            {
                try { _previewHideTimer.Stop(); } catch { }
                _previewHideTimer = null;
            }
        }

        private void PositionEraserCursor(Point pt)
        {
            double d = GetCurrentCursorBoxSize();
            Canvas.SetLeft(_eraserCursor, pt.X - d * 0.5);
            Canvas.SetTop(_eraserCursor, pt.Y - d * 0.5);
        }

        private void OnCanvasMouseEnter(object sender, MouseEventArgs e)
        {
            _pointerInCanvas = true;
            _lastCursorPos = e.GetPosition(_canvas);
            StopPreviewTimer();
            PositionEraserCursor(_lastCursorPos);
            _eraserCursor.Visibility = Visibility.Visible;
        }

        private void OnCanvasMouseLeave(object sender, MouseEventArgs e)
        {
            _pointerInCanvas = false;
            StopPreviewTimer();
            _eraserCursor.Visibility = Visibility.Collapsed;
            OnDrawEnd(sender, e);
        }

        private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            int idx = Array.IndexOf(_brushSizes, _thickness);
            if (idx < 0) idx = 1;
            int next = Math.Max(0, Math.Min(_brushSizes.Length - 1, idx + (e.Delta > 0 ? 1 : -1)));
            if (next != idx)
            {
                _thickness = _brushSizes[next];
                SyncSizeChips();
                UpdateToolCursorStyle(false);
            }
        }

        private Color CanvasBgColor()
        {
            return _lightPaper ? UiTheme.ColorFrom("#FFFDF8") : UiTheme.ColorFrom("#15161B");
        }

        private static Button MakeToolChip(string text, bool active)
        {
            return UiTheme.MakeInteractiveButton(
                text,
                UiTheme.B(active ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput),
                UiTheme.B(active ? UiTheme.AccentText : UiTheme.TextPrimary),
                UiTheme.B(active ? UiTheme.AccentBorder : UiTheme.BorderSubtle),
                new Thickness(10, 5, 10, 5), 12.0, 9.0, false, false, false);
        }

        private static void SetChipActive(Button btn, bool active)
        {
            btn.Background = UiTheme.B(active ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput);
            btn.Foreground = UiTheme.B(active ? UiTheme.AccentText : UiTheme.TextPrimary);
            btn.BorderBrush = UiTheme.B(active ? UiTheme.AccentBorder : UiTheme.BorderSubtle);
        }

        private void OnDrawStart(object sender, MouseButtonEventArgs e)
        {
            Point pt = e.GetPosition(_canvas);
            _lastCursorPos = pt;
            _pointerInCanvas = true;
            PositionEraserCursor(pt);
            _eraserCursor.Visibility = Visibility.Visible;
            _shapeStart = pt;
            _redoStack.Clear();

            Color col = _tool == DrawTool.Eraser ? CanvasBgColor() : UiTheme.ColorFrom(_colorHex);
            if (_tool == DrawTool.Highlighter) col = Color.FromArgb(95, col.R, col.G, col.B);
            SolidColorBrush brush = new SolidColorBrush(col);
            brush.Freeze();

            if (_tool == DrawTool.Line)
            {
                _currentLine = new Line
                {
                    X1 = pt.X, Y1 = pt.Y, X2 = pt.X, Y2 = pt.Y,
                    Stroke = brush, StrokeThickness = _thickness,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                };
                _items.Add(_currentLine);
                _canvas.Children.Add(_currentLine);
            }
            else if (_tool == DrawTool.Rect)
            {
                _currentRect = new Rectangle
                {
                    Width = 0, Height = 0, RadiusX = 6, RadiusY = 6,
                    Stroke = brush, StrokeThickness = _thickness, Fill = Brushes.Transparent
                };
                Canvas.SetLeft(_currentRect, pt.X);
                Canvas.SetTop(_currentRect, pt.Y);
                _items.Add(_currentRect);
                _canvas.Children.Add(_currentRect);
            }
            else
            {
                _currentStroke = new Polyline
                {
                    Stroke = brush,
                    StrokeThickness = GetToolStrokeDiameter(_tool, _thickness),
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Tag = _tool == DrawTool.Eraser ? "eraser" : null
                };
                _currentStroke.Points.Add(pt);
                _currentStroke.Points.Add(new Point(pt.X + 0.1, pt.Y + 0.1));
                _items.Add(_currentStroke);
                _canvas.Children.Add(_currentStroke);
            }
            _canvas.CaptureMouse();
        }

        private void OnDrawMove(object sender, MouseEventArgs e)
        {
            Point pt = e.GetPosition(_canvas);
            _lastCursorPos = pt;
            PositionEraserCursor(pt);
            if (_pointerInCanvas) _eraserCursor.Visibility = Visibility.Visible;
            if (e.LeftButton != MouseButtonState.Pressed) return;
            if (_currentStroke != null)
            {
                _currentStroke.Points.Add(pt);
            }
            else if (_currentLine != null)
            {
                _currentLine.X2 = pt.X;
                _currentLine.Y2 = pt.Y;
            }
            else if (_currentRect != null)
            {
                double x = Math.Min(_shapeStart.X, pt.X);
                double y = Math.Min(_shapeStart.Y, pt.Y);
                Canvas.SetLeft(_currentRect, x);
                Canvas.SetTop(_currentRect, y);
                _currentRect.Width = Math.Abs(pt.X - _shapeStart.X);
                _currentRect.Height = Math.Abs(pt.Y - _shapeStart.Y);
            }
        }

        private void OnDrawEnd(object sender, MouseEventArgs e)
        {
            if (_currentStroke != null || _currentLine != null || _currentRect != null)
            {
                _currentStroke = null;
                _currentLine = null;
                _currentRect = null;
                if (_canvas.IsMouseCaptured) _canvas.ReleaseMouseCapture();
            }
        }

        private void SaveAndClose()
        {
            int w = (int)Math.Max(640, Math.Ceiling(_canvas.ActualWidth));
            int h = (int)Math.Max(400, Math.Ceiling(_canvas.ActualHeight));
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(_canvas);
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "luminote_sketch_" + Guid.NewGuid().ToString("N") + ".png");
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(tmp)) enc.Save(fs);
            SavedPngPath = tmp;
            DialogResult = true;
            Close();
        }
    }

    // ====== 2. Voice Memo Recorder (Windows built-in winmm.dll MCI) ======
    public class VoiceRecorderDialog : GlassDialogBase
    {
        public string SavedWavPath { get; private set; }
        public int DurationSeconds { get; private set; }
        public string MemoTitle { get; private set; }

        private bool _isRecording = false;
        private readonly DispatcherTimer _timer;
        private int _elapsed = 0;

        public VoiceRecorderDialog(Window owner)
            : base(owner, Loc.T("Голосовая заметка", "Voice Memo"), 460, 355)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Border ring = new Border
            {
                Width = 76, Height = 76, CornerRadius = new CornerRadius(38),
                Background = UiTheme.B(UiTheme.IsLight ? "#1AE53935" : "#24FF453A"),
                BorderBrush = UiTheme.B(UiTheme.IsLight ? "#55E53935" : "#66FF453A"),
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14),
                Child = new TextBlock { Text = "🎙", FontSize = 30, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            TextBlock timeLbl = new TextBlock
            {
                Text = "00:00",
                Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 34, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            System.Windows.Documents.Typography.SetNumeralAlignment(timeLbl, FontNumeralAlignment.Tabular);
            TextBlock statusLbl = new TextBlock
            {
                Text = Loc.T("Нажмите «Начать запись», чтобы записать голосовую заметку.", "Click Start Recording to capture a voice memo."),
                Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.5,
                HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 14)
            };
            TextBox nameBox = UiTheme.MakeGlassTextBox(Loc.T("Голосовая заметка ", "Voice memo ") + DateTime.Now.ToString("HH:mm"), 13, false);
            nameBox.Width = 310;
            center.Children.Add(ring);
            center.Children.Add(timeLbl);
            center.Children.Add(statusLbl);
            center.Children.Add(nameBox);
            layout.Children.Add(center);

            _timer.Tick += delegate
            {
                _elapsed++;
                timeLbl.Text = string.Format("{0:00}:{1:00}", _elapsed / 60, _elapsed % 60);
            };

            StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate
            {
                _timer.Stop();
                if (_isRecording) Win32Helper.CancelVoiceRecording();
                DialogResult = false;
                Close();
            };

            Button recBtn = UiTheme.MakeAmberButton(Loc.T("● Начать запись", "● Start Recording"), 13);
            recBtn.Click += delegate
            {
                if (!_isRecording)
                {
                    if (!Win32Helper.StartVoiceRecording())
                    {
                        statusLbl.Foreground = UiTheme.B(UiTheme.StatusRed);
                        statusLbl.Text = Loc.T("Микрофон недоступен или занят другим приложением.", "Microphone is unavailable or busy.");
                        return;
                    }
                    _isRecording = true;
                    _elapsed = 0;
                    timeLbl.Text = "00:00";
                    _timer.Start();
                    ring.Background = UiTheme.B(UiTheme.IsLight ? "#36E53935" : "#55FF453A");
                    statusLbl.Foreground = UiTheme.B(UiTheme.StatusRed);
                    statusLbl.Text = Loc.T("Идёт запись… нажмите «Остановить и сохранить».", "Recording… click Stop & Save when finished.");
                    recBtn.Content = Loc.T("■ Остановить и сохранить", "■ Stop & Save");
                }
                else
                {
                    _timer.Stop();
                    _isRecording = false;
                    string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "luminote_voice_" + Guid.NewGuid().ToString("N") + ".wav");
                    if (Win32Helper.StopAndSaveVoiceRecording(tmp) && File.Exists(tmp))
                    {
                        SavedWavPath = tmp;
                        DurationSeconds = Math.Max(1, _elapsed);
                        MemoTitle = string.IsNullOrEmpty(nameBox.Text.Trim()) ? Loc.T("Голосовая заметка", "Voice memo") : nameBox.Text.Trim();
                        DialogResult = true;
                        Close();
                    }
                    else
                    {
                        statusLbl.Foreground = UiTheme.B(UiTheme.StatusRed);
                        statusLbl.Text = Loc.T("Не удалось сохранить запись.", "Failed to save recording.");
                    }
                }
            };
            footer.Children.Add(cancel);
            footer.Children.Add(recBtn);
            Grid.SetRow(footer, 1);
            layout.Children.Add(footer);

            Closed += delegate
            {
                _timer.Stop();
                if (_isRecording) Win32Helper.CancelVoiceRecording();
            };

            ContentHost.Children.Add(layout);
        }
    }

    // ====== 3. Note Templates Gallery ======
    public class NoteTemplate
    {
        public string Icon;
        public string NameRu;
        public string NameEn;
        public string DescRu;
        public string DescEn;
        public string ThemeId;
        public string FolderId;
        public string BodyRu;
        public string BodyEn;
        public string[] CheckRu;
        public string[] CheckEn;
        public bool AddMindMap;
    }

    public class TemplateDialog : GlassDialogBase
    {
        public NoteTemplate SelectedTemplate { get; private set; }

        public TemplateDialog(Window owner)
            : base(owner, Loc.T("Шаблоны заметок", "Note Templates"), 680, 496)
        {
            NoteTemplate[] all = new NoteTemplate[]
            {
                new NoteTemplate
                {
                    Icon = "📅", NameRu = "План на день", NameEn = "Daily Plan",
                    DescRu = "Главные цели, задачи и итоги дня", DescEn = "Top goals, tasks & daily reflection",
                    ThemeId = "amber", FolderId = "personal",
                    BodyRu = "Главный фокус дня:\n\nЗаметки и мысли:", BodyEn = "Main focus today:\n\nNotes & thoughts:",
                    CheckRu = new string[] { "Задача №1 (самая важная)", "Задача №2", "Задача №3", "Подвести итоги вечером" },
                    CheckEn = new string[] { "Top priority task #1", "Task #2", "Task #3", "Evening review" }
                },
                new NoteTemplate
                {
                    Icon = "🛒", NameRu = "Список покупок", NameEn = "Shopping List",
                    DescRu = "Готовый чек-лист с мятной темой", DescEn = "Ready checklist with mint paper theme",
                    ThemeId = "mint", FolderId = "shopping",
                    BodyRu = "Магазин / бюджет:", BodyEn = "Store / budget:",
                    CheckRu = new string[] { "Овощи и фрукты", "Кофе / чай", "Хлеб и молочное", "Бытовые мелочи" },
                    CheckEn = new string[] { "Fruits & vegetables", "Coffee / tea", "Bread & dairy", "Household essentials" }
                },
                new NoteTemplate
                {
                    Icon = "💼", NameRu = "Конспект встречи", NameEn = "Meeting Notes",
                    DescRu = "Повестка, решения и следующие шаги", DescEn = "Agenda, decisions & action items",
                    ThemeId = "sky", FolderId = "work",
                    BodyRu = "Участники:\n\nПовестка:\n• \n\nПринятые решения:\n• ",
                    BodyEn = "Attendees:\n\nAgenda:\n• \n\nDecisions:\n• ",
                    CheckRu = new string[] { "Отправить итоги участникам", "Поставить напоминание на дедлайн" },
                    CheckEn = new string[] { "Share summary with team", "Set deadline reminder" }
                },
                new NoteTemplate
                {
                    Icon = "🧠", NameRu = "Древо мыслей", NameEn = "Mind Map Project",
                    DescRu = "Интерактивная схема идей, этапов и веток", DescEn = "Interactive tree canvas for ideas and milestones",
                    ThemeId = "cream", FolderId = "ideas",
                    BodyRu = "Ключевая цель и заметки к схеме:", BodyEn = "Core goal and notes for the diagram:",
                    AddMindMap = true
                },
                new NoteTemplate
                {
                    Icon = "✈️", NameRu = "Чек-лист поездки", NameEn = "Travel Checklist",
                    DescRu = "Документы, вещи и бронирования", DescEn = "Documents, packing & bookings",
                    ThemeId = "mint", FolderId = "personal",
                    BodyRu = "Маршрут и даты:\n\nОтель / билеты:", BodyEn = "Route & dates:\n\nHotel / tickets:",
                    CheckRu = new string[] { "Паспорт и билеты", "Зарядка и пауэрбанк", "Аптечка", "Скачать офлайн-карты" },
                    CheckEn = new string[] { "Passport & tickets", "Charger & powerbank", "First-aid kit", "Download offline maps" }
                },
                new NoteTemplate
                {
                    Icon = "✨", NameRu = "Личный дневник", NameEn = "Journal Entry",
                    DescRu = "Уютная карточка для записей и мыслей", DescEn = "Cozy card for daily reflection",
                    ThemeId = "rose", FolderId = "personal",
                    BodyRu = "Как прошёл день?\n\nЗа что я благодарен сегодня:\n• \n\nИдея или план на завтра:",
                    BodyEn = "How was today?\n\nGrateful for today:\n• \n\nPlan for tomorrow:"
                }
            };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            System.Windows.Controls.Primitives.UniformGrid ug = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            foreach (NoteTemplate t in all)
            {
                NoteTemplate cap = t;
                ThemeInfo th = NoteThemes.Get(cap.ThemeId);
                Border card = new Border
                {
                    CornerRadius = new CornerRadius(14),
                    Background = UiTheme.B(UiTheme.IsLight ? th.LightCardBg : th.DarkCardBg),
                    BorderBrush = UiTheme.B(UiTheme.IsLight ? th.LightBorder : th.DarkBorder),
                    BorderThickness = new Thickness(1.2),
                    Padding = new Thickness(16, 15, 16, 15),
                    Margin = new Thickness(0, 0, 10, 10),
                    Cursor = Cursors.Hand
                };
                Grid cardGrid = new Grid { ClipToBounds = true };
                Border spot = new Border { CornerRadius = new CornerRadius(13), Opacity = 0, IsHitTestVisible = false };
                StackPanel sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = cap.Icon + "  " + Loc.T(cap.NameRu, cap.NameEn), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 15, FontWeight = FontWeights.SemiBold });
                sp.Children.Add(new TextBlock { Text = Loc.T(cap.DescRu, cap.DescEn), Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.5, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
                cardGrid.Children.Add(spot);
                cardGrid.Children.Add(sp);
                card.Child = cardGrid;
                card.RenderTransformOrigin = new Point(0.5, 0.5);
                card.RenderTransform = new ScaleTransform(1.0, 1.0);
                UiTheme.AttachPointerSpotlight(spot, card, 0.72);
                UiTheme.AttachSpringPress(card, 0.985);
                card.MouseEnter += delegate { card.BorderBrush = UiTheme.B(UiTheme.AccentAmber); };
                card.MouseLeave += delegate { card.BorderBrush = UiTheme.B(UiTheme.IsLight ? th.LightBorder : th.DarkBorder); };
                card.MouseLeftButtonDown += delegate { SelectedTemplate = cap; DialogResult = true; Close(); };
                ug.Children.Add(card);
            }
            sv.Content = ug;
            layout.Children.Add(sv);

            Button cancel = UiTheme.MakeGlassButton(Loc.T("Закрыть", "Close"), 13);
            cancel.HorizontalAlignment = HorizontalAlignment.Right;
            cancel.Margin = new Thickness(0, 12, 0, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };
            Grid.SetRow(cancel, 1);
            layout.Children.Add(cancel);

            ContentHost.Children.Add(layout);
        }
    }
}
