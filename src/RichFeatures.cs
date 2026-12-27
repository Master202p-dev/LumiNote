using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LumiNote
{
    // ====== 1. Interactive Sketch / Drawing Pad ======
    public class SketchDialog : GlassDialogBase
    {
        public string SavedPngPath { get; private set; }

        private readonly Canvas _canvas;
        private readonly List<Polyline> _strokes = new List<Polyline>();
        private Polyline _currentStroke;
        private string _colorHex = "#FF9F0A";
        private double _thickness = 4.0;
        private bool _isHighlighter = false;
        private bool _isEraser = false;
        private readonly Color _bgColor = UiTheme.ColorFrom("#141724");

        public SketchDialog(Window owner)
            : base(owner, Loc.T("🎨 Рисунок / Набросок", "🎨 Sketch & Drawing"), 860, 620)
        {
            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top Toolbar
            WrapPanel tools = new WrapPanel { Margin = new Thickness(0, 0, 0, 12), VerticalAlignment = VerticalAlignment.Center };
            Button bPen = UiTheme.MakePillButton(Loc.T("✒ Перо", "✒ Pen"), UiTheme.B("#440A84FF"), Brushes.White, UiTheme.B("#AA0A84FF"), new Thickness(12, 6, 12, 6), 12.5);
            Button bHi = UiTheme.MakePillButton(Loc.T("🖍 Маркер", "🖍 Highlighter"), UiTheme.B("#1AFFFFFF"), Brushes.White, UiTheme.B("#24FFFFFF"), new Thickness(12, 6, 12, 6), 12.5);
            Button bEr = UiTheme.MakePillButton(Loc.T("⌫ Ластик", "⌫ Eraser"), UiTheme.B("#1AFFFFFF"), Brushes.White, UiTheme.B("#24FFFFFF"), new Thickness(12, 6, 12, 6), 12.5);
            bPen.Margin = bHi.Margin = bEr.Margin = new Thickness(0, 0, 6, 4);

            Action updateToolUi = delegate
            {
                bPen.Background = UiTheme.B(!_isHighlighter && !_isEraser ? "#500A84FF" : "#1AFFFFFF");
                bHi.Background = UiTheme.B(_isHighlighter ? "#50FF9F0A" : "#1AFFFFFF");
                bEr.Background = UiTheme.B(_isEraser ? "#50FF453A" : "#1AFFFFFF");
            };
            bPen.Click += delegate { _isHighlighter = false; _isEraser = false; updateToolUi(); };
            bHi.Click += delegate { _isHighlighter = true; _isEraser = false; updateToolUi(); };
            bEr.Click += delegate { _isHighlighter = false; _isEraser = true; updateToolUi(); };
            tools.Children.Add(bPen); tools.Children.Add(bHi); tools.Children.Add(bEr);

            tools.Children.Add(new Border { Width = 1, Height = 22, Background = UiTheme.B("#24FFFFFF"), Margin = new Thickness(6, 0, 10, 4) });

            string[] colors = new string[] { "#FFFFFF", "#FF9F0A", "#0A84FF", "#BF5AF2", "#30D158", "#FF453A", "#64D2FF", "#FFD60A" };
            List<Border> colorDots = new List<Border>();
            foreach (string col in colors)
            {
                string cap = col;
                Border dot = new Border
                {
                    Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
                    Background = UiTheme.B(cap), Margin = new Thickness(0, 0, 6, 4),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(cap == _colorHex ? 2.5 : 1),
                    BorderBrush = UiTheme.B(cap == _colorHex ? "#FFFFFFFF" : "#35FFFFFF"),
                    Tag = cap
                };
                dot.MouseLeftButtonDown += delegate
                {
                    _colorHex = cap;
                    _isEraser = false;
                    updateToolUi();
                    foreach (Border d in colorDots)
                    {
                        bool sel = (string)d.Tag == _colorHex;
                        d.BorderThickness = new Thickness(sel ? 2.5 : 1);
                        d.BorderBrush = UiTheme.B(sel ? "#FFFFFFFF" : "#35FFFFFF");
                    }
                };
                colorDots.Add(dot);
                tools.Children.Add(dot);
            }

            tools.Children.Add(new Border { Width = 1, Height = 22, Background = UiTheme.B("#24FFFFFF"), Margin = new Thickness(6, 0, 10, 4) });
            double[] sizes = new double[] { 2.5, 5.0, 10.0, 18.0 };
            foreach (double sz in sizes)
            {
                double cap = sz;
                Button sb = UiTheme.MakePillButton(cap == 2.5 ? "S" : cap == 5.0 ? "M" : cap == 10.0 ? "L" : "XL",
                    UiTheme.B(cap == _thickness ? "#38FFFFFF" : "#16FFFFFF"), Brushes.White, UiTheme.B("#24FFFFFF"), new Thickness(9, 5, 9, 5), 11.5);
                sb.Margin = new Thickness(0, 0, 5, 4);
                sb.Click += delegate { _thickness = cap; };
                tools.Children.Add(sb);
            }
            Grid.SetRow(tools, 0);
            layout.Children.Add(tools);

            // Drawing Canvas
            Border canvasFrame = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderBrush = UiTheme.B("#32FFFFFF"),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Background = UiTheme.B(_bgColor)
            };
            _canvas = new Canvas { Background = UiTheme.B(_bgColor), ClipToBounds = true, Cursor = Cursors.Cross };
            _canvas.MouseLeftButtonDown += OnDrawStart;
            _canvas.MouseMove += OnDrawMove;
            _canvas.MouseLeftButtonUp += OnDrawEnd;
            _canvas.MouseLeave += OnDrawEnd;
            canvasFrame.Child = _canvas;
            Grid.SetRow(canvasFrame, 1);
            layout.Children.Add(canvasFrame);

            // Bottom Footer
            DockPanel footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal };
            Button undo = UiTheme.MakeGlassButton(Loc.T("↶ Отменить", "↶ Undo"), 13);
            undo.Margin = new Thickness(0, 0, 8, 0);
            undo.Click += delegate
            {
                if (_strokes.Count > 0)
                {
                    Polyline last = _strokes[_strokes.Count - 1];
                    _strokes.RemoveAt(_strokes.Count - 1);
                    _canvas.Children.Remove(last);
                }
            };
            Button clear = UiTheme.MakeDangerButton(Loc.T("Очистить", "Clear"), 13);
            clear.Click += delegate { _strokes.Clear(); _canvas.Children.Clear(); };
            left.Children.Add(undo);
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
        }

        private void OnDrawStart(object sender, MouseButtonEventArgs e)
        {
            Color col = _isEraser ? _bgColor : UiTheme.ColorFrom(_colorHex);
            if (_isHighlighter) col = Color.FromArgb(95, col.R, col.G, col.B);
            SolidColorBrush brush = new SolidColorBrush(col);
            brush.Freeze();

            _currentStroke = new Polyline
            {
                Stroke = brush,
                StrokeThickness = _isEraser ? Math.Max(14, _thickness * 2.2) : (_isHighlighter ? Math.Max(16, _thickness * 2.4) : _thickness),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            _currentStroke.Points.Add(e.GetPosition(_canvas));
            _strokes.Add(_currentStroke);
            _canvas.Children.Add(_currentStroke);
            _canvas.CaptureMouse();
        }

        private void OnDrawMove(object sender, MouseEventArgs e)
        {
            if (_currentStroke == null || e.LeftButton != MouseButtonState.Pressed) return;
            _currentStroke.Points.Add(e.GetPosition(_canvas));
        }

        private void OnDrawEnd(object sender, MouseEventArgs e)
        {
            if (_currentStroke != null)
            {
                _currentStroke = null;
                _canvas.ReleaseMouseCapture();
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
            : base(owner, Loc.T("🎙 Голосовая заметка", "🎙 Voice Memo"), 460, 350)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Border ring = new Border
            {
                Width = 76, Height = 76, CornerRadius = new CornerRadius(38),
                Background = UiTheme.B("#24FF453A"), BorderBrush = UiTheme.B("#66FF453A"), BorderThickness = new Thickness(2),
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
                Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12.5,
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
                        statusLbl.Foreground = UiTheme.B("#FF8A80");
                        statusLbl.Text = Loc.T("Микрофон недоступен или занят другим приложением.", "Microphone is unavailable or busy.");
                        return;
                    }
                    _isRecording = true;
                    _elapsed = 0;
                    timeLbl.Text = "00:00";
                    _timer.Start();
                    ring.Background = UiTheme.B("#55FF453A");
                    statusLbl.Foreground = UiTheme.B("#FF8A80");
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
            : base(owner, Loc.T("📑 Шаблоны заметок", "📑 Note Templates"), 680, 490)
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
                    DescRu = "Готовый чек-лист с зелёной темой", DescEn = "Ready checklist with emerald theme",
                    ThemeId = "emerald", FolderId = "shopping",
                    BodyRu = "Магазин / бюджет:", BodyEn = "Store / budget:",
                    CheckRu = new string[] { "Овощи и фрукты", "Кофе / чай", "Хлеб и молочное", "Бытовые мелочи" },
                    CheckEn = new string[] { "Fruits & vegetables", "Coffee / tea", "Bread & dairy", "Household essentials" }
                },
                new NoteTemplate
                {
                    Icon = "💼", NameRu = "Конспект встречи", NameEn = "Meeting Notes",
                    DescRu = "Повестка, решения и следующие шаги", DescEn = "Agenda, decisions & action items",
                    ThemeId = "sapphire", FolderId = "work",
                    BodyRu = "Участники:\n\nПовестка:\n• \n\nПринятые решения:\n• ",
                    BodyEn = "Attendees:\n\nAgenda:\n• \n\nDecisions:\n• ",
                    CheckRu = new string[] { "Отправить итоги участникам", "Поставить напоминание на дедлайн" },
                    CheckEn = new string[] { "Share summary with team", "Set deadline reminder" }
                },
                new NoteTemplate
                {
                    Icon = "🧠", NameRu = "Карта мыслей (Схема)", NameEn = "Mind Map Outline",
                    DescRu = "Структурированная схема идей и этапов", DescEn = "Structured outline for ideas and milestones",
                    ThemeId = "lavender", FolderId = "ideas",
                    BodyRu = "Ключевая идея проекта:", BodyEn = "Core project idea:",
                    AddMindMap = true
                },
                new NoteTemplate
                {
                    Icon = "✈️", NameRu = "Чек-лист поездки", NameEn = "Travel Checklist",
                    DescRu = "Документы, вещи и бронирования", DescEn = "Documents, packing & bookings",
                    ThemeId = "sage", FolderId = "personal",
                    BodyRu = "Маршрут и даты:\n\nОтель / билеты:", BodyEn = "Route & dates:\n\nHotel / tickets:",
                    CheckRu = new string[] { "Паспорт и билеты", "Зарядка и пауэрбанк", "Аптечка", "Скачать офлайн-карты" },
                    CheckEn = new string[] { "Passport & tickets", "Charger & powerbank", "First-aid kit", "Download offline maps" }
                },
                new NoteTemplate
                {
                    Icon = "✨", NameRu = "Личный дневник", NameEn = "Journal Entry",
                    DescRu = "Уютная карточка для записей и мыслей", DescEn = "Cozy rose card for daily reflection",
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
