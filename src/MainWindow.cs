using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace LumiNote
{
    public class MainWindow : Window
    {
        private readonly StorageService _storage;
        private readonly AppDataStore _store;
        private readonly AppSettings _settings;
        private readonly bool _demoMode;

        // UI State
        private string _activeTab = "notes"; // notes | tasks
        private string _selectedFolderId = "all"; // all | personal | work | ... | hidden | trash
        private string _selectedNoteId = null;
        private string _searchQuery = "";
        private bool _selectMode = false;
        private readonly HashSet<string> _selectedNoteIds = new HashSet<string>();
        private bool _vaultUnlocked = false;
        private byte[] _vaultKey = null;
        private bool _showCompletedTasks = true;
        private bool _showFormatBar = true;
        private bool _isExiting = false;
        private bool _suppressEditorEvents = false;
        private bool _isDirty = false;
        private int _newTaskPriority = 0;
        private DateTime? _newTaskDueLocal = null;
        private string _newTaskRepeat = "none";
        private NotePayload _activePayload = null;
        private SoundPlayer _soundPlayer = null;
        private string _playingAudioId = null;

        // Timers & Tray
        private DispatcherTimer _autosaveTimer;
        private DispatcherTimer _reminderTimer;
        private DispatcherTimer _toastTimer;
        private System.Windows.Forms.NotifyIcon _trayIcon;

        // Root dynamic layout hosts
        private Grid _outerGrid;
        private Border _rootBorder;
        private DockPanel _mainLayout;
        private Border _headerBar;
        private Border _segPill;
        private Grid _contentArea;
        private Grid _notesSplitView;
        private Grid _tasksView;
        private Border _toastBorder;
        private TextBlock _toastText;
        private Border _toastDot;
        private Border _dockBar;

        // Notes Pane refs
        private TextBox _searchBox;
        private StackPanel _folderStrip;
        private Panel _notesListHost;
        private TextBlock _notesCountLbl;
        private Border _batchBar;
        private TextBlock _batchCountLbl;
        private Button _btnGridView;
        private Button _btnListView;

        // Editor Pane refs
        private Border _editorCard;
        private TextBox _editorTitleBox;
        private TextBlock _editorTitlePlaceholder;
        private RichTextBox _editorBodyBox;
        private TextBlock _editorBodyPlaceholder;
        private TextBlock _editorMetaLbl;
        private WrapPanel _tagsStrip;
        private StackPanel _checklistHost;
        private TextBlock _checklistBadge;
        private StackPanel _mindMapHost;
        private Border _mindMapSection;
        private StackPanel _audioHost;
        private Border _audioSection;
        private WrapPanel _mediaStrip;
        private Border _formatBar;
        private Border _editorEmptyState;
        private Grid _editorContentGrid;
        private Button _btnPinNote;
        private Button _btnRemindNote;
        private Button _btnHideNote;
        private Button _btnFolderMove;
        private Button _btnTrashOrRestore;
        private StackPanel _themeSwatchesRow;

        // Tasks refs
        private TextBox _newTaskBox;
        private StackPanel _activeTasksHost;
        private StackPanel _completedTasksHost;
        private Button _newTaskRemBtn;
        private List<Border> _prioDots = new List<Border>();

        public MainWindow(StorageService storage, AppDataStore store, AppSettings settings, bool demoMode)
        {
            _storage = storage;
            _store = store;
            _settings = settings;
            _demoMode = demoMode;

            Title = "LumiNote";
            Width = settings.windowWidth >= 980 ? settings.windowWidth : 1340;
            Height = settings.windowHeight >= 640 ? settings.windowHeight : 820;
            MinWidth = 980;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            Background = UiTheme.B("#0A0B11");
            Topmost = settings.topMost;
            AllowDrop = true;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = UiTheme.AppFont();
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            BitmapImage appIcon = UiTheme.LoadAppIcon();
            if (appIcon != null) Icon = appIcon;

            UiTheme.ApplySlimScrollbars(Resources);

            WindowChrome wc = new WindowChrome();
            wc.CaptionHeight = 0;
            wc.ResizeBorderThickness = new Thickness(6);
            wc.GlassFrameThickness = new Thickness(0);
            wc.CornerRadius = new CornerRadius(18);
            WindowChrome.SetWindowChrome(this, wc);

            NoteItem firstVisible = _store.Notes.FirstOrDefault(n => !n.IsHidden && !n.IsTrashed);
            if (firstVisible != null) _selectedNoteId = firstVisible.Id;

            BuildShell();
            SetupTimers();
            if (!demoMode) SetupTray();
            BindGlobalShortcuts();

            Loaded += delegate
            {
                Win32Helper.ApplyModernChrome(this);
                RefreshAll();
                UiTheme.AnimateFadeSlide(_contentArea, 10, 260);
            };
            StateChanged += delegate
            {
                if (WindowState == WindowState.Minimized && _settings.autoLockVault && _vaultUnlocked)
                {
                    LockVault(false);
                }
                UpdateMaximizedMargin();
            };
            SizeChanged += delegate
            {
                if (!_demoMode && WindowState == WindowState.Normal)
                {
                    _settings.windowWidth = ActualWidth;
                    _settings.windowHeight = ActualHeight;
                }
            };
            Closing += OnWindowClosing;
            DragOver += OnWindowDragOver;
            Drop += OnWindowDrop;
        }

        private void UpdateMaximizedMargin()
        {
            if (WindowState == WindowState.Maximized)
            {
                _rootBorder.CornerRadius = new CornerRadius(0);
                _rootBorder.Margin = new Thickness(6);
            }
            else
            {
                _rootBorder.CornerRadius = new CornerRadius(16);
                _rootBorder.Margin = new Thickness(0);
            }
        }

        private void BuildShell()
        {
            _rootBorder = new Border();
            _rootBorder.Background = UiTheme.MakeBackdropBrush();
            _rootBorder.BorderBrush = UiTheme.B("#2FFFFFFF");
            _rootBorder.BorderThickness = new Thickness(1);
            _rootBorder.CornerRadius = new CornerRadius(16);
            _rootBorder.ClipToBounds = true;

            _outerGrid = new Grid();
            _outerGrid.Children.Add(new EllipseGlow("#0A84FF", 62, 680, 680, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(-240, -250, 0, 0)).View);
            _outerGrid.Children.Add(new EllipseGlow("#BF5AF2", 52, 700, 700, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, -240, -240)).View);
            _outerGrid.Children.Add(new EllipseGlow("#FF9F0A", 38, 500, 500, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, -180, -120, 0)).View);

            _mainLayout = new DockPanel();
            BuildHeader();
            DockPanel.SetDock(_headerBar, Dock.Top);
            _mainLayout.Children.Add(_headerBar);

            _contentArea = new Grid { Margin = new Thickness(16, 12, 16, 80) };
            BuildNotesSplitView();
            BuildTasksView();
            _contentArea.Children.Add(_notesSplitView);
            _contentArea.Children.Add(_tasksView);
            _mainLayout.Children.Add(_contentArea);

            _outerGrid.Children.Add(_mainLayout);

            BuildFloatingDock();
            _outerGrid.Children.Add(_dockBar);

            BuildToastHud();
            _outerGrid.Children.Add(_toastBorder);

            _rootBorder.Child = _outerGrid;
            Content = _rootBorder;
        }

        private void RebuildLocalizedUi()
        {
            FlushActiveNoteIfDirty();
            _mainLayout.Children.Clear();
            BuildHeader();
            DockPanel.SetDock(_headerBar, Dock.Top);
            _mainLayout.Children.Add(_headerBar);

            _contentArea = new Grid { Margin = new Thickness(16, 12, 16, 80) };
            BuildNotesSplitView();
            BuildTasksView();
            _contentArea.Children.Add(_notesSplitView);
            _contentArea.Children.Add(_tasksView);
            _mainLayout.Children.Add(_contentArea);

            _outerGrid.Children.Remove(_dockBar);
            BuildFloatingDock();
            _outerGrid.Children.Insert(_outerGrid.Children.IndexOf(_toastBorder), _dockBar);

            RefreshAll();
        }

        private void BuildHeader()
        {
            _headerBar = new Border
            {
                Height = 62,
                Padding = new Thickness(20, 0, 18, 0),
                Background = UiTheme.B("#12FFFFFF"),
                BorderBrush = UiTheme.B("#1EFFFFFF"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            _headerBar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                    return;
                }
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // LEFT: macOS traffic lights + Pin + Brand
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(UiTheme.MakeTrafficDot("#FF5F57", Loc.T("Закрыть", "Close"), delegate { Close(); }));
            left.Children.Add(UiTheme.MakeTrafficDot("#FEBC2E", Loc.T("Свернуть", "Minimize"), delegate { WindowState = WindowState.Minimized; }));
            left.Children.Add(UiTheme.MakeTrafficDot("#28C840", Loc.T("Развернуть", "Maximize"), delegate
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }));

            Button pinWinBtn = UiTheme.MakeFlatIconButton("📌", Loc.T("Поверх всех окон", "Always on top"), 32, 14);
            pinWinBtn.Margin = new Thickness(6, 0, 12, 0);
            pinWinBtn.Foreground = UiTheme.B(_settings.topMost ? "#FF9F0A" : "#88FFFFFF");
            pinWinBtn.Click += delegate
            {
                _settings.topMost = !_settings.topMost;
                Topmost = _settings.topMost;
                pinWinBtn.Foreground = UiTheme.B(_settings.topMost ? "#FF9F0A" : "#88FFFFFF");
                _storage.SaveSettings(_settings);
                ShowToast(_settings.topMost ? Loc.T("Окно закреплено поверх всех", "Pinned always on top") : Loc.T("Закрепление окна снято", "Unpinned window"), "#FF9F0A");
            };
            left.Children.Add(pinWinBtn);

            BitmapImage ico = UiTheme.LoadAppIcon();
            if (ico != null)
            {
                Image mini = new Image { Source = ico, Width = 28, Height = 28, Margin = new Thickness(0, 0, 9, 0) };
                RenderOptions.SetBitmapScalingMode(mini, BitmapScalingMode.HighQuality);
                left.Children.Add(mini);
            }
            left.Children.Add(new TextBlock
            {
                Text = "LumiNote",
                Foreground = Brushes.White,
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(left, 0);
            row.Children.Add(left);

            // CENTER: Generous Spring Segmented Control (Заметки | Задачи)
            Border segOuter = new Border
            {
                Background = UiTheme.B("#2C000000"),
                BorderBrush = UiTheme.B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(3),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid segGrid = new Grid { Width = 280, Height = 34 };
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _segPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Width = 136,
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = new LinearGradientBrush(UiTheme.ColorFrom("#48FFFFFF"), UiTheme.ColorFrom("#22FFFFFF"), 90),
                BorderBrush = UiTheme.B("#46FFFFFF"),
                BorderThickness = new Thickness(0.8),
                RenderTransform = new TranslateTransform(_activeTab == "tasks" ? 140 : 0, 0)
            };
            Grid.SetColumnSpan(_segPill, 2);
            segGrid.Children.Add(_segPill);

            Button tabNotes = MakeSegTabButton(Loc.T("📝  Заметки", "📝  Notes"), _activeTab == "notes");
            Button tabTasks = MakeSegTabButton(Loc.T("✓  Задачи", "✓  Tasks"), _activeTab == "tasks");
            tabNotes.Click += delegate { SwitchTab("notes", tabNotes, tabTasks); };
            tabTasks.Click += delegate { SwitchTab("tasks", tabNotes, tabTasks); };
            Grid.SetColumn(tabNotes, 0);
            Grid.SetColumn(tabTasks, 1);
            segGrid.Children.Add(tabNotes);
            segGrid.Children.Add(tabTasks);
            segOuter.Child = segGrid;
            Grid.SetColumn(segOuter, 1);
            row.Children.Add(segOuter);

            // RIGHT: RU | EN switch + Transfer + Settings
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            Border langWrap = new Border
            {
                Background = UiTheme.B("#20000000"),
                BorderBrush = UiTheme.B("#28FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(2.5),
                Margin = new Thickness(0, 0, 12, 0)
            };
            StackPanel langStack = new StackPanel { Orientation = Orientation.Horizontal };
            Button bRu = UiTheme.MakePillButton("RU",
                UiTheme.B(!Loc.IsEnglish ? "#5E0A84FF" : "#00000000"),
                UiTheme.B(!Loc.IsEnglish ? "#FFFFFFFF" : "#A0FFFFFF"),
                Brushes.Transparent, new Thickness(11, 4, 11, 4), 12.2);
            Button bEn = UiTheme.MakePillButton("EN",
                UiTheme.B(Loc.IsEnglish ? "#5E0A84FF" : "#00000000"),
                UiTheme.B(Loc.IsEnglish ? "#FFFFFFFF" : "#A0FFFFFF"),
                Brushes.Transparent, new Thickness(11, 4, 11, 4), 12.2);
            bRu.Click += delegate { SwitchLanguage("ru"); };
            bEn.Click += delegate { SwitchLanguage("en"); };
            langStack.Children.Add(bRu);
            langStack.Children.Add(bEn);
            langWrap.Child = langStack;
            right.Children.Add(langWrap);

            Button trBtn = UiTheme.MakeFlatIconButton("⇄", Loc.T("Перенос, экспорт и облако", "Transfer, Export & Cloud"), 36, 17);
            trBtn.Margin = new Thickness(0, 0, 6, 0);
            trBtn.Click += delegate { OpenTransferDialog(); };
            right.Children.Add(trBtn);

            Button setBtn = UiTheme.MakeFlatIconButton("⚙", Loc.T("Настройки и о приложении", "Settings & About"), 36, 17);
            setBtn.Click += delegate { OpenSettingsDialog(); };
            right.Children.Add(setBtn);

            Grid.SetColumn(right, 2);
            row.Children.Add(right);

            _headerBar.Child = row;
        }

        private Button MakeSegTabButton(string label, bool active)
        {
            Button btn = new Button
            {
                Content = label,
                Foreground = UiTheme.B(active ? "#FFFFFFFF" : "#B0FFFFFF"),
                FontSize = 13.8,
                FontWeight = FontWeights.SemiBold,
                FontFamily = UiTheme.AppFont(),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };
            btn.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                "<Grid Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></ControlTemplate>");
            return btn;
        }

        private void SwitchTab(string tab, Button tabNotes, Button tabTasks)
        {
            if (_activeTab == tab) return;
            FlushActiveNoteIfDirty();
            _activeTab = tab;

            TranslateTransform tt = _segPill.RenderTransform as TranslateTransform;
            if (tt != null)
            {
                DoubleAnimation anim = new DoubleAnimation(tab == "tasks" ? 140 : 0, TimeSpan.FromMilliseconds(260));
                anim.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 };
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            tabNotes.Foreground = UiTheme.B(tab == "notes" ? "#FFFFFFFF" : "#B0FFFFFF");
            tabTasks.Foreground = UiTheme.B(tab == "tasks" ? "#FFFFFFFF" : "#B0FFFFFF");

            if (tab == "notes")
            {
                _tasksView.Visibility = Visibility.Collapsed;
                _notesSplitView.Visibility = Visibility.Visible;
                RefreshNotesView();
                UiTheme.AnimateFadeSlide(_notesSplitView, 8, 220);
            }
            else
            {
                _notesSplitView.Visibility = Visibility.Collapsed;
                _tasksView.Visibility = Visibility.Visible;
                RefreshTasksView();
                UiTheme.AnimateFadeSlide(_tasksView, 8, 220);
            }
        }

        private void SwitchLanguage(string lang)
        {
            if (string.Equals(Loc.CurrentLang, lang, StringComparison.OrdinalIgnoreCase)) return;
            Loc.SetLang(lang);
            _settings.lang = lang;
            _storage.SaveSettings(_settings);
            RebuildLocalizedUi();
            ShowToast(lang == "ru" ? "Язык переключён на русский" : "Switched to English", "#0A84FF");
        }

        // ====== Notes Master-Detail View ======
        private void BuildNotesSplitView()
        {
            _notesSplitView = new Grid
            {
                Visibility = _activeTab == "notes" ? Visibility.Visible : Visibility.Collapsed
            };
            _notesSplitView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(426), MinWidth = 340, MaxWidth = 560 });
            _notesSplitView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            _notesSplitView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // LEFT GLASS PANE
            Border leftCard = new Border
            {
                Background = UiTheme.B("#A6121420"),
                BorderBrush = UiTheme.B("#26FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(15, 15, 15, 12),
                ClipToBounds = true
            };
            Grid leftGrid = new Grid();
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Folders strip
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List/Grid
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Batch bar

            // Search Box (Bigger 40px!)
            Grid searchRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            _searchBox = UiTheme.MakeGlassTextBox(_searchQuery, 13.5, false);
            _searchBox.Height = 40;
            _searchBox.Padding = new Thickness(34, 0, 32, 0);
            _searchBox.TextChanged += delegate
            {
                _searchQuery = _searchBox.Text ?? "";
                RefreshNotesList();
            };
            TextBlock searchIcon = new TextBlock { Text = "⌕", Foreground = UiTheme.B("#90FFFFFF"), FontSize = 17, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0), IsHitTestVisible = false };
            TextBlock searchPlaceholder = new TextBlock
            {
                Text = Loc.T("Поиск заметок, тегов и списков… (Ctrl+K)", "Search notes, tags & checklists… (Ctrl+K)"),
                Foreground = UiTheme.B("#60FFFFFF"),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(35, 0, 0, 0),
                IsHitTestVisible = false
            };
            _searchBox.TextChanged += delegate
            {
                searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Visible : Visibility.Collapsed;

            Button clearSearch = UiTheme.MakeFlatIconButton("×", Loc.T("Очистить", "Clear"), 28, 16);
            clearSearch.HorizontalAlignment = HorizontalAlignment.Right;
            clearSearch.Margin = new Thickness(0, 0, 6, 0);
            clearSearch.Click += delegate { _searchBox.Text = ""; _searchBox.Focus(); };

            searchRow.Children.Add(_searchBox);
            searchRow.Children.Add(searchIcon);
            searchRow.Children.Add(searchPlaceholder);
            searchRow.Children.Add(clearSearch);
            Grid.SetRow(searchRow, 0);
            leftGrid.Children.Add(searchRow);

            // Folder Pills Strip
            ScrollViewer folderScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 0, 12)
            };
            _folderStrip = new StackPanel { Orientation = Orientation.Horizontal };
            folderScroll.Content = _folderStrip;
            Grid.SetRow(folderScroll, 1);
            leftGrid.Children.Add(folderScroll);

            // Toolbar: count + templates + sort + select mode + Grid/List switch
            DockPanel toolbar = new DockPanel { Margin = new Thickness(2, 0, 2, 12) };
            _notesCountLbl = new TextBlock
            {
                Foreground = UiTheme.B("#A8FFFFFF"),
                FontSize = 12.8,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            toolbar.Children.Add(_notesCountLbl);

            StackPanel toolRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            Button tplBtn = UiTheme.MakeGlassButton(Loc.T("📑 Шаблон", "📑 Template"), 12);
            tplBtn.Padding = new Thickness(10, 5, 10, 5);
            tplBtn.Margin = new Thickness(0, 0, 6, 0);
            tplBtn.Click += delegate { OpenTemplatesDialog(); };
            toolRight.Children.Add(tplBtn);

            Button sortBtn = UiTheme.MakeFlatIconButton("⇅", Loc.T("Сортировка: обновлено / создано / имя", "Sort: updated / created / title"), 32, 14);
            sortBtn.Click += delegate
            {
                if (_settings.sortMode == "updated") _settings.sortMode = "created";
                else if (_settings.sortMode == "created") _settings.sortMode = "title";
                else _settings.sortMode = "updated";
                _storage.SaveSettings(_settings);
                string lbl = _settings.sortMode == "updated" ? Loc.T("По обновлению", "By updated")
                           : _settings.sortMode == "created" ? Loc.T("По дате создания", "By created")
                           : Loc.T("По алфавиту", "By title");
                ShowToast(Loc.T("Сортировка: ", "Sort: ") + lbl, "#0A84FF");
                RefreshNotesList();
            };
            toolRight.Children.Add(sortBtn);

            Button multiBtn = UiTheme.MakeFlatIconButton("☐", Loc.T("Выбрать несколько заметок", "Select multiple notes"), 32, 14.5);
            multiBtn.Margin = new Thickness(2, 0, 5, 0);
            multiBtn.Click += delegate
            {
                _selectMode = !_selectMode;
                if (!_selectMode) _selectedNoteIds.Clear();
                RefreshNotesList();
                UpdateBatchBar();
            };
            toolRight.Children.Add(multiBtn);

            Border viewToggleWrap = new Border
            {
                Background = UiTheme.B("#1EFFFFFF"),
                BorderBrush = UiTheme.B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(2)
            };
            StackPanel vt = new StackPanel { Orientation = Orientation.Horizontal };
            _btnGridView = UiTheme.MakePillButton("▦", UiTheme.B(_settings.viewMode == "grid" ? "#58FF9F0A" : "#00000000"), Brushes.White, Brushes.Transparent, new Thickness(9, 4, 9, 4), 13);
            _btnGridView.ToolTip = Loc.T("Сетка (плитка)", "Grid view");
            _btnListView = UiTheme.MakePillButton("☰", UiTheme.B(_settings.viewMode == "list" ? "#58FF9F0A" : "#00000000"), Brushes.White, Brushes.Transparent, new Thickness(9, 4, 9, 4), 13);
            _btnListView.ToolTip = Loc.T("Список", "List view");
            _btnGridView.Click += delegate { SetViewMode("grid"); };
            _btnListView.Click += delegate { SetViewMode("list"); };
            vt.Children.Add(_btnGridView);
            vt.Children.Add(_btnListView);
            viewToggleWrap.Child = vt;
            toolRight.Children.Add(viewToggleWrap);

            toolbar.Children.Add(toolRight);
            Grid.SetRow(toolbar, 2);
            leftGrid.Children.Add(toolbar);

            ScrollViewer notesScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 2, 12)
            };
            _notesListHost = new StackPanel();
            notesScroll.Content = _notesListHost;
            Grid.SetRow(notesScroll, 3);
            leftGrid.Children.Add(notesScroll);

            // Multi-select Batch Bar
            _batchBar = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = UiTheme.B("#EE1C2032"),
                BorderBrush = UiTheme.B("#480A84FF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 8, 0, 0)
            };
            DockPanel batchDock = new DockPanel();
            _batchCountLbl = new TextBlock { Foreground = Brushes.White, FontSize = 12.8, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            batchDock.Children.Add(_batchCountLbl);
            StackPanel batchBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button bPin = UiTheme.MakeGlassButton(Loc.T("Закрепить", "Pin"), 12);
            bPin.Margin = new Thickness(0, 0, 6, 0);
            bPin.Click += delegate { BatchPin(); };
            Button bHide = UiTheme.MakeGlassButton(Loc.T("Скрыть", "Hide"), 12);
            bHide.Margin = new Thickness(0, 0, 6, 0);
            bHide.Click += delegate { BatchHideOrUnhide(); };
            Button bDel = UiTheme.MakeDangerButton(Loc.T("Удалить", "Trash"), 12);
            bDel.Click += delegate { BatchTrash(); };
            batchBtns.Children.Add(bPin);
            batchBtns.Children.Add(bHide);
            batchBtns.Children.Add(bDel);
            batchDock.Children.Add(batchBtns);
            _batchBar.Child = batchDock;
            Grid.SetRow(_batchBar, 4);
            leftGrid.Children.Add(_batchBar);

            // Bigger Iconic Xiaomi Amber '+' Floating Action Button (56x56!)
            Button fabPlus = new Button
            {
                Content = "+",
                Width = 56,
                Height = 56,
                FontSize = 28,
                FontWeight = FontWeights.Light,
                Foreground = UiTheme.B("#1C1304"),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 10, 12),
                ToolTip = Loc.T("Новая заметка (Ctrl+N)", "New note (Ctrl+N)"),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1),
                Effect = new DropShadowEffect { Color = UiTheme.ColorFrom("#FF9F0A"), BlurRadius = 24, ShadowDepth = 4, Opacity = 0.55 }
            };
            fabPlus.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                "<Border CornerRadius='28' BorderBrush='#88FFFFFF' BorderThickness='1'>" +
                "<Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'>" +
                "<GradientStop Color='#FFFFC542' Offset='0'/><GradientStop Color='#FFFF8C00' Offset='1'/>" +
                "</LinearGradientBrush></Border.Background>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='0,-2,0,0'/>" +
                "</Border></ControlTemplate>");
            UiTheme.AttachSpringPress(fabPlus);
            fabPlus.Click += delegate { CreateNewNote(); };
            Grid.SetRow(fabPlus, 3);
            leftGrid.Children.Add(fabPlus);

            leftCard.Child = leftGrid;
            Grid.SetColumn(leftCard, 0);
            _notesSplitView.Children.Add(leftCard);

            // RIGHT GLASS EDITOR PANE
            _editorCard = new Border
            {
                Background = UiTheme.B("#B8141620"),
                BorderBrush = UiTheme.B("#26FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                ClipToBounds = true
            };
            Grid editorHost = new Grid();
            BuildEditorEmptyState();
            BuildEditorContent();
            editorHost.Children.Add(_editorEmptyState);
            editorHost.Children.Add(_editorContentGrid);
            _editorCard.Child = editorHost;

            Grid.SetColumn(_editorCard, 2);
            _notesSplitView.Children.Add(_editorCard);
        }

        private void BuildEditorEmptyState()
        {
            _editorEmptyState = new Border { Visibility = Visibility.Collapsed };
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = "✨", FontSize = 48, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) });
            sp.Children.Add(new TextBlock
            {
                Text = Loc.T("Выберите заметку или создайте новую", "Select a note or create a new one"),
                Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            sp.Children.Add(new TextBlock
            {
                Text = Loc.T("Поддержка рисунков, голосовых заметок, схем, чек-листов и перетаскивания фото / .txt / .md.", "Supports sketches, voice memos, mind maps, checklists, and drag-and-drop photos / .txt / .md."),
                Foreground = UiTheme.B(UiTheme.TextMuted),
                FontSize = 13.5,
                Margin = new Thickness(0, 8, 0, 22),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            Button create = UiTheme.MakeAmberButton(Loc.T("+ Создать заметку", "+ New Note"), 14);
            create.Padding = new Thickness(20, 10, 20, 10);
            create.Margin = new Thickness(0, 0, 10, 0);
            create.Click += delegate { CreateNewNote(); };
            Button tpl = UiTheme.MakeGlassButton(Loc.T("📑 Выбрать шаблон", "📑 Pick Template"), 14);
            tpl.Padding = new Thickness(18, 10, 18, 10);
            tpl.Click += delegate { OpenTemplatesDialog(); };
            row.Children.Add(create);
            row.Children.Add(tpl);
            sp.Children.Add(row);
            _editorEmptyState.Child = sp;
        }

        private void BuildEditorContent()
        {
            _editorContentGrid = new Grid();
            _editorContentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Top action bar
            _editorContentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Insert rich tools strip
            _editorContentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Formatting bar
            _editorContentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body scroll

            // ROW 0: Top action bar (Generous 36px labeled buttons!)
            Border topBar = new Border
            {
                Padding = new Thickness(18, 12, 18, 12),
                Background = UiTheme.B("#12FFFFFF"),
                BorderBrush = UiTheme.B("#1AFFFFFF"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            DockPanel td = new DockPanel();

            StackPanel tLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnFolderMove = UiTheme.MakeGlassButton(Loc.T("📁 Папка ▾", "📁 Folder ▾"), 13);
            _btnFolderMove.Padding = new Thickness(13, 7, 13, 7);
            _btnFolderMove.Click += delegate { ShowMoveFolderMenu(); };
            tLeft.Children.Add(_btnFolderMove);

            _themeSwatchesRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            foreach (ThemeInfo ti in NoteThemes.All)
            {
                ThemeInfo cap = ti;
                Border dot = new Border
                {
                    Width = 21, Height = 21, CornerRadius = new CornerRadius(10.5),
                    Background = UiTheme.B(cap.SwatchHex),
                    BorderBrush = UiTheme.B("#48FFFFFF"),
                    BorderThickness = new Thickness(1.2),
                    Margin = new Thickness(0, 0, 6, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = Loc.T("Тема фона: ", "Note theme: ") + cap.DisplayName,
                    Tag = cap.Id
                };
                dot.MouseLeftButtonDown += delegate { ApplyThemeToActiveNote(cap.Id); };
                _themeSwatchesRow.Children.Add(dot);
            }
            tLeft.Children.Add(_themeSwatchesRow);
            td.Children.Add(tLeft);

            StackPanel tRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _btnPinNote = UiTheme.MakeFlatIconButton("📌", Loc.T("Закрепить заметку", "Pin note"), 36, 15.5);
            _btnPinNote.Click += delegate { TogglePinActiveNote(); };
            _btnRemindNote = UiTheme.MakeFlatIconButton("⏰", Loc.T("Напоминание", "Reminder"), 36, 16);
            _btnRemindNote.Click += delegate { OpenReminderForActiveNote(); };
            _btnHideNote = UiTheme.MakeFlatIconButton("🔒", Loc.T("Скрыть в сейф AES-256", "Move to Hidden Vault"), 36, 15.5);
            _btnHideNote.Click += delegate { ToggleHideActiveNote(); };
            Button dupBtn = UiTheme.MakeFlatIconButton("⧉", Loc.T("Дублировать заметку", "Duplicate note"), 36, 15.5);
            dupBtn.Click += delegate { DuplicateActiveNote(); };
            Button shareBtn = UiTheme.MakeFlatIconButton("↗", Loc.T("Экспорт / поделиться", "Export / Share"), 36, 17);
            shareBtn.Click += delegate { OpenTransferDialog(); };
            _btnTrashOrRestore = UiTheme.MakeFlatIconButton("🗑", Loc.T("В корзину", "Move to Trash"), 36, 15.5);
            _btnTrashOrRestore.Click += delegate { TrashOrRestoreActiveNote(); };

            Button doneBtn = UiTheme.MakeAmberButton(Loc.T("✓ Готово", "✓ Done"), 13.5);
            doneBtn.Padding = new Thickness(18, 7, 18, 7);
            doneBtn.Margin = new Thickness(8, 0, 0, 0);
            doneBtn.Click += delegate
            {
                FlushActiveNoteIfDirty();
                ShowToast(Loc.T("Заметка сохранена ✓", "Note saved ✓"), "#30D158");
            };

            tRight.Children.Add(_btnPinNote);
            tRight.Children.Add(_btnRemindNote);
            tRight.Children.Add(_btnHideNote);
            tRight.Children.Add(dupBtn);
            tRight.Children.Add(shareBtn);
            tRight.Children.Add(_btnTrashOrRestore);
            tRight.Children.Add(doneBtn);
            td.Children.Add(tRight);

            topBar.Child = td;
            Grid.SetRow(topBar, 0);
            _editorContentGrid.Children.Add(topBar);

            // ROW 1: Big Labeled Xiaomi Notes Superpowers / Insert Bar!
            Border insertBar = new Border
            {
                Padding = new Thickness(18, 8, 18, 8),
                Background = UiTheme.B("#0CFFFFFF"),
                BorderBrush = UiTheme.B("#16FFFFFF"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            WrapPanel ib = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            ib.Children.Add(MakeToolChip("☑", Loc.T("Чек-лист", "Checklist"), "#30D158", delegate { AddChecklistItem(""); }));
            ib.Children.Add(MakeToolChip("🖼", Loc.T("Фото", "Photo"), "#64D2FF", delegate { AttachPhotoToActiveNote(); }));
            ib.Children.Add(MakeToolChip("🎨", Loc.T("Рисунок", "Sketch"), "#FF9F0A", delegate { OpenSketchDialog(); }));
            ib.Children.Add(MakeToolChip("🎙", Loc.T("Голос", "Voice"), "#FF453A", delegate { OpenVoiceRecorderDialog(); }));
            ib.Children.Add(MakeToolChip("🧠", Loc.T("Схема", "Mind Map"), "#BF5AF2", delegate { AddOrFocusMindMap(); }));
            ib.Children.Add(MakeToolChip("📑", Loc.T("Шаблон", "Template"), "#0A84FF", delegate { OpenTemplatesDialog(); }));
            ib.Children.Add(MakeToolChip("#", Loc.T("Тег", "Tag"), "#FFD60A", delegate { PromptAddTag(); }));
            ib.Children.Add(MakeToolChip("Aa", Loc.T("Шрифт", "Format"), "#C8FFFFFF", delegate
            {
                _showFormatBar = !_showFormatBar;
                _formatBar.Visibility = _showFormatBar ? Visibility.Visible : Visibility.Collapsed;
            }));
            insertBar.Child = ib;
            Grid.SetRow(insertBar, 1);
            _editorContentGrid.Children.Add(insertBar);

            // ROW 2: Spacious Rich Formatting Bar (32-34px readable buttons!)
            _formatBar = new Border
            {
                Visibility = _showFormatBar ? Visibility.Visible : Visibility.Collapsed,
                Padding = new Thickness(18, 7, 18, 7),
                Background = UiTheme.B("#08FFFFFF"),
                BorderBrush = UiTheme.B("#14FFFFFF"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            WrapPanel fb = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            fb.Children.Add(MakeFmtBtn("↶", Loc.T("Отменить (Ctrl+Z)", "Undo (Ctrl+Z)"), FontWeights.Normal, delegate { _editorBodyBox.Undo(); }));
            fb.Children.Add(MakeFmtBtn("↷", Loc.T("Повторить (Ctrl+Y)", "Redo (Ctrl+Y)"), FontWeights.Normal, delegate { _editorBodyBox.Redo(); }));
            fb.Children.Add(MakeFmtSep());
            fb.Children.Add(MakeFmtBtn("B", Loc.T("Жирный (Ctrl+B)", "Bold (Ctrl+B)"), FontWeights.Bold, delegate { ApplyTextToggle(TextElement.FontWeightProperty, FontWeights.Bold, FontWeights.Normal); }));
            fb.Children.Add(MakeFmtBtn("I", Loc.T("Курсив (Ctrl+I)", "Italic (Ctrl+I)"), FontWeights.Normal, delegate { ApplyTextToggle(TextElement.FontStyleProperty, FontStyles.Italic, FontStyles.Normal); }));
            fb.Children.Add(MakeFmtBtn("U", Loc.T("Подчёркнутый", "Underline"), FontWeights.Normal, delegate { ApplyTextDecoration(TextDecorations.Underline); }));
            fb.Children.Add(MakeFmtBtn("S", Loc.T("Зачёркнутый", "Strikethrough"), FontWeights.Normal, delegate { ApplyTextDecoration(TextDecorations.Strikethrough); }));
            fb.Children.Add(MakeFmtSep());
            fb.Children.Add(MakeFmtBtn("H1", Loc.T("Крупный заголовок", "Heading 1"), FontWeights.Bold, delegate { ApplyFontSize(24); }));
            fb.Children.Add(MakeFmtBtn("H2", Loc.T("Подзаголовок", "Heading 2"), FontWeights.SemiBold, delegate { ApplyFontSize(19); }));
            fb.Children.Add(MakeFmtBtn("T", Loc.T("Обычный текст", "Normal text"), FontWeights.Normal, delegate { ApplyFontSize(15.5); }));
            fb.Children.Add(MakeFmtBtn("A−", Loc.T("Уменьшить шрифт", "Smaller font"), FontWeights.SemiBold, delegate { StepFontSize(-2); }));
            fb.Children.Add(MakeFmtBtn("A+", Loc.T("Увеличить шрифт", "Larger font"), FontWeights.SemiBold, delegate { StepFontSize(2); }));
            fb.Children.Add(MakeFmtSep());
            fb.Children.Add(MakeFmtBtn("•", Loc.T("Маркированный список", "Bullet list"), FontWeights.Bold, delegate { EditingCommands.ToggleBullets.Execute(null, _editorBodyBox); MarkDirty(); }));
            fb.Children.Add(MakeFmtBtn("1.", Loc.T("Нумерованный список", "Numbered list"), FontWeights.SemiBold, delegate { EditingCommands.ToggleNumbering.Execute(null, _editorBodyBox); MarkDirty(); }));
            fb.Children.Add(MakeFmtBtn("❝", Loc.T("Вставить цитату", "Insert quote"), FontWeights.Bold, delegate { InsertBlockSnippet("❝ "); }));
            fb.Children.Add(MakeFmtBtn("</>", Loc.T("Вставить блок кода", "Insert code snippet"), FontWeights.SemiBold, delegate { InsertBlockSnippet("\n// code\n"); }));
            fb.Children.Add(MakeFmtBtn("─", Loc.T("Разделитель", "Horizontal divider"), FontWeights.Bold, delegate { InsertBlockSnippet("\n────────────────────────\n"); }));
            fb.Children.Add(MakeFmtSep());
            string[] textColors = new string[] { "#F5F5F7", "#FF9F0A", "#64D2FF", "#30D158", "#FF6961", "#BF5AF2" };
            foreach (string tc in textColors)
            {
                string cap = tc;
                Border cd = new Border
                {
                    Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                    Background = UiTheme.B(cap), Margin = new Thickness(3, 0, 3, 0),
                    Cursor = Cursors.Hand, ToolTip = Loc.T("Цвет выделенного текста", "Selected text color"),
                    BorderBrush = UiTheme.B("#40FFFFFF"), BorderThickness = new Thickness(1)
                };
                cd.MouseLeftButtonDown += delegate { ApplyTextColor(cap); };
                fb.Children.Add(cd);
            }
            _formatBar.Child = fb;
            Grid.SetRow(_formatBar, 2);
            _editorContentGrid.Children.Add(_formatBar);

            // ROW 3: Scrollable Editor Body
            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(30, 20, 30, 44)
            };
            StackPanel body = new StackPanel();

            // Title with VISIBLE placeholder!
            Grid titleWrap = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            _editorTitlePlaceholder = new TextBlock
            {
                Text = Loc.T("Заголовок заметки…", "Note title…"),
                Foreground = UiTheme.B("#48FFFFFF"),
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                FontFamily = UiTheme.AppFont(),
                IsHitTestVisible = false,
                Margin = new Thickness(2, 0, 0, 0)
            };
            _editorTitleBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Brushes.White,
                CaretBrush = UiTheme.B(UiTheme.AppleAmber),
                SelectionBrush = UiTheme.B("#66FF9F0A"),
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                FontFamily = UiTheme.AppFont(),
                TextWrapping = TextWrapping.Wrap
            };
            _editorTitleBox.TextChanged += delegate
            {
                _editorTitlePlaceholder.Visibility = string.IsNullOrEmpty(_editorTitleBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                if (_suppressEditorEvents) return;
                MarkDirty();
            };
            _editorTitleBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; _editorBodyBox.Focus(); }
            };
            titleWrap.Children.Add(_editorTitlePlaceholder);
            titleWrap.Children.Add(_editorTitleBox);
            body.Children.Add(titleWrap);

            _editorMetaLbl = new TextBlock
            {
                Foreground = UiTheme.B("#82FFFFFF"),
                FontSize = 12.8,
                Margin = new Thickness(2, 0, 0, 10)
            };
            body.Children.Add(_editorMetaLbl);

            // Inline #Tags Strip
            _tagsStrip = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            body.Children.Add(_tagsStrip);

            // RichTextBox with VISIBLE placeholder!
            Grid bodyWrap = new Grid { MinHeight = 148 };
            _editorBodyPlaceholder = new TextBlock
            {
                Text = Loc.T("Начните писать текст, нажмите Ctrl+V для вставки фото или выберите инструмент выше (Чек-лист, Рисунок, Голос, Схема)…",
                             "Start writing, press Ctrl+V to paste a photo, or pick a tool above (Checklist, Sketch, Voice, Mind Map)…"),
                Foreground = UiTheme.B("#42FFFFFF"),
                FontSize = 15.5,
                FontFamily = UiTheme.AppFont(),
                TextWrapping = TextWrapping.Wrap,
                IsHitTestVisible = false,
                Margin = new Thickness(3, 2, 0, 0),
                LineHeight = 25
            };
            _editorBodyBox = new RichTextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = UiTheme.B("#F0FFFFFF"),
                CaretBrush = UiTheme.B(UiTheme.AppleBlue),
                SelectionBrush = UiTheme.B("#660A84FF"),
                FontSize = 15.5,
                FontFamily = UiTheme.AppFont(),
                MinHeight = 148,
                AcceptsTab = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _editorBodyBox.Document.PagePadding = new Thickness(0);
            _editorBodyBox.Document.LineHeight = 25;
            _editorBodyBox.TextChanged += delegate
            {
                UpdateBodyPlaceholder();
                if (_suppressEditorEvents) return;
                MarkDirty();
                UpdateEditorMeta();
            };
            DataObject.AddPastingHandler(_editorBodyBox, OnEditorPaste);
            bodyWrap.Children.Add(_editorBodyPlaceholder);
            bodyWrap.Children.Add(_editorBodyBox);
            body.Children.Add(bodyWrap);

            // Checklist Section (Bigger, crystal clear!)
            Border clHeader = new Border
            {
                Margin = new Thickness(0, 20, 0, 10),
                Padding = new Thickness(0, 14, 0, 0),
                BorderBrush = UiTheme.B("#1CFFFFFF"),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            DockPanel clDock = new DockPanel();
            StackPanel clLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            clLeft.Children.Add(new TextBlock
            {
                Text = Loc.T("Список дел", "Checklist"),
                Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold
            });
            _checklistBadge = new TextBlock
            {
                Foreground = UiTheme.B(UiTheme.AppleAmber),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            clLeft.Children.Add(_checklistBadge);
            clDock.Children.Add(clLeft);

            Button addCheckBtn = UiTheme.MakeGlassButton(Loc.T("+ Добавить пункт", "+ Add item"), 12.8);
            addCheckBtn.Padding = new Thickness(13, 6, 13, 6);
            addCheckBtn.HorizontalAlignment = HorizontalAlignment.Right;
            addCheckBtn.Click += delegate { AddChecklistItem(""); };
            clDock.Children.Add(addCheckBtn);
            clHeader.Child = clDock;
            body.Children.Add(clHeader);

            _checklistHost = new StackPanel();
            body.Children.Add(_checklistHost);

            // Mind Map Section (Xiaomi HyperOS signature feature!)
            _mindMapSection = new Border
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 20, 0, 0),
                Padding = new Thickness(16, 14, 16, 14),
                CornerRadius = new CornerRadius(14),
                Background = UiTheme.B("#16BF5AF2"),
                BorderBrush = UiTheme.B("#40BF5AF2"),
                BorderThickness = new Thickness(1)
            };
            StackPanel mmWrap = new StackPanel();
            DockPanel mmHead = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            mmHead.Children.Add(new TextBlock
            {
                Text = Loc.T("🧠 Карта мыслей (Схема)", "🧠 Mind Map Outline"),
                Foreground = Brushes.White, FontSize = 14.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
            });
            Button addBranchBtn = UiTheme.MakeGlassButton(Loc.T("+ Ветка", "+ Branch"), 12);
            addBranchBtn.Padding = new Thickness(11, 5, 11, 5);
            addBranchBtn.HorizontalAlignment = HorizontalAlignment.Right;
            addBranchBtn.Click += delegate { AddMindMapBranch(); };
            mmHead.Children.Add(addBranchBtn);
            mmWrap.Children.Add(mmHead);
            _mindMapHost = new StackPanel();
            mmWrap.Children.Add(_mindMapHost);
            _mindMapSection.Child = mmWrap;
            body.Children.Add(_mindMapSection);

            // Voice Memos Section
            _audioSection = new Border
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 18, 0, 0)
            };
            StackPanel auWrap = new StackPanel();
            auWrap.Children.Add(new TextBlock
            {
                Text = Loc.T("🎙 Голосовые заметки", "🎙 Voice Memos"),
                Foreground = Brushes.White, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8)
            });
            _audioHost = new StackPanel();
            auWrap.Children.Add(_audioHost);
            _audioSection.Child = auWrap;
            body.Children.Add(_audioSection);

            // Attached Photos & Sketches Strip
            _mediaStrip = new WrapPanel { Margin = new Thickness(0, 18, 0, 0) };
            body.Children.Add(_mediaStrip);

            sv.Content = body;
            Grid.SetRow(sv, 3);
            _editorContentGrid.Children.Add(sv);
        }

        private Button MakeToolChip(string icon, string label, string accentHex, Action onClick)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = icon, Foreground = UiTheme.B(accentHex), FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = label, Foreground = UiTheme.B("#F0FFFFFF"), FontSize = 12.8, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });

            Button b = new Button
            {
                Content = sp,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 7, 3),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                Background = UiTheme.B("#16FFFFFF"),
                BorderBrush = UiTheme.B("#26FFFFFF"),
                BorderThickness = new Thickness(1),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' CornerRadius='10' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='#28FFFFFF'/>" +
                "<Setter TargetName='bd' Property='BorderBrush' Value='#48FFFFFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            UiTheme.AttachSpringPress(b);
            b.Click += delegate { onClick(); };
            return b;
        }

        private Button MakeFmtBtn(string label, string tip, FontWeight weight, Action onClick)
        {
            Button b = new Button
            {
                Content = label,
                ToolTip = tip,
                MinWidth = 34,
                Height = 32,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(0, 0, 4, 0),
                Foreground = UiTheme.B("#E8FFFFFF"),
                FontSize = 13.5,
                FontWeight = weight,
                FontFamily = UiTheme.AppFont(),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };
            b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' CornerRadius='8' Background='Transparent' Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='#26FFFFFF'/>" +
                "<Setter Property='Foreground' Value='#FFFFFFFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            b.Click += delegate { onClick(); _editorBodyBox.Focus(); };
            return b;
        }

        private FrameworkElement MakeFmtSep()
        {
            return new Border { Width = 1, Height = 20, Background = UiTheme.B("#26FFFFFF"), Margin = new Thickness(7, 0, 7, 0) };
        }

        private void UpdateBodyPlaceholder()
        {
            string txt = GetPlainTextFromEditor();
            _editorBodyPlaceholder.Visibility = string.IsNullOrEmpty(txt) ? Visibility.Visible : Visibility.Collapsed;
        }

        // ====== Tasks View ======
        private void BuildTasksView()
        {
            _tasksView = new Grid
            {
                Visibility = _activeTab == "tasks" ? Visibility.Visible : Visibility.Collapsed,
                MaxWidth = 880,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _tasksView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _tasksView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border addCard = new Border
            {
                Background = UiTheme.B("#B8141724"),
                BorderBrush = UiTheme.B("#2EFFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20, 18, 20, 18),
                Margin = new Thickness(0, 6, 0, 16)
            };
            StackPanel ac = new StackPanel();
            ac.Children.Add(new TextBlock
            {
                Text = Loc.T("Новая задача с напоминанием", "New task with reminder"),
                Foreground = Brushes.White,
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12)
            });

            DockPanel inputRow = new DockPanel();
            Button addBtn = UiTheme.MakeAmberButton(Loc.T("Добавить", "Add"), 13.8);
            addBtn.Padding = new Thickness(20, 9, 20, 9);
            addBtn.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(addBtn, Dock.Right);
            inputRow.Children.Add(addBtn);

            _newTaskBox = UiTheme.MakeGlassTextBox("", 14.5, false);
            _newTaskBox.Height = 44;
            inputRow.Children.Add(_newTaskBox);
            ac.Children.Add(inputRow);

            DockPanel opts = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            StackPanel pRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pRow.Children.Add(new TextBlock { Text = Loc.T("Приоритет:", "Priority:"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 13, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
            _prioDots.Clear();
            string[] pColors = new string[] { "#0A84FF", "#FF9F0A", "#FF453A" };
            string[] pTips = new string[] { Loc.T("Обычный", "Normal"), Loc.T("Средний", "Medium"), Loc.T("Высокий", "High") };
            for (int i = 0; i < 3; i++)
            {
                int cap = i;
                Border pd = new Border
                {
                    Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                    Background = UiTheme.B(pColors[i]),
                    Margin = new Thickness(0, 0, 10, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = pTips[i],
                    BorderThickness = new Thickness(cap == _newTaskPriority ? 2.5 : 1),
                    BorderBrush = UiTheme.B(cap == _newTaskPriority ? "#FFFFFFFF" : "#35FFFFFF"),
                    Tag = cap
                };
                pd.MouseLeftButtonDown += delegate
                {
                    _newTaskPriority = cap;
                    foreach (Border d in _prioDots)
                    {
                        bool sel = (int)d.Tag == _newTaskPriority;
                        d.BorderThickness = new Thickness(sel ? 2.5 : 1);
                        d.BorderBrush = UiTheme.B(sel ? "#FFFFFFFF" : "#35FFFFFF");
                    }
                };
                _prioDots.Add(pd);
                pRow.Children.Add(pd);
            }
            opts.Children.Add(pRow);

            _newTaskRemBtn = UiTheme.MakeGlassButton(Loc.T("⏰ Добавить напоминание", "⏰ Add reminder"), 12.8);
            _newTaskRemBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _newTaskRemBtn.Click += delegate
            {
                ReminderDialog rd = new ReminderDialog(this, _newTaskDueLocal, _newTaskRepeat);
                if (rd.ShowDialog() == true)
                {
                    if (rd.ClearRequested) { _newTaskDueLocal = null; _newTaskRepeat = "none"; }
                    else { _newTaskDueLocal = rd.SelectedLocalDateTime; _newTaskRepeat = rd.SelectedRepeat; }
                    _newTaskRemBtn.Content = _newTaskDueLocal.HasValue
                        ? "⏰ " + Loc.FormatReminder(_newTaskDueLocal.Value)
                        : Loc.T("⏰ Добавить напоминание", "⏰ Add reminder");
                }
            };
            opts.Children.Add(_newTaskRemBtn);
            ac.Children.Add(opts);

            Action submitTask = delegate
            {
                string txt = (_newTaskBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(txt)) { UiTheme.ShakeElement(_newTaskBox); return; }
                TaskItem t = new TaskItem
                {
                    Text = txt,
                    Priority = _newTaskPriority,
                    DueUtcTicks = _newTaskDueLocal.HasValue ? (long?)_newTaskDueLocal.Value.ToUniversalTime().Ticks : null,
                    Repeat = _newTaskRepeat
                };
                _store.Tasks.Insert(0, t);
                SaveStoreAndMaybeSync();
                _newTaskBox.Text = "";
                _newTaskDueLocal = null;
                _newTaskRepeat = "none";
                _newTaskRemBtn.Content = Loc.T("⏰ Добавить напоминание", "⏰ Add reminder");
                RefreshTasksView();
                ShowToast(Loc.T("Задача добавлена ✓", "Task added ✓"), "#30D158");
            };
            addBtn.Click += delegate { submitTask(); };
            _newTaskBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submitTask(); };

            addCard.Child = ac;
            Grid.SetRow(addCard, 0);
            _tasksView.Children.Add(addCard);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 2, 16) };
            StackPanel lists = new StackPanel();
            _activeTasksHost = new StackPanel();
            lists.Children.Add(_activeTasksHost);

            DockPanel compHeader = new DockPanel { Margin = new Thickness(4, 20, 4, 10) };
            Button toggleComp = UiTheme.MakeGlassButton(Loc.T("Выполненные ▾", "Completed ▾"), 12.8);
            toggleComp.Click += delegate
            {
                _showCompletedTasks = !_showCompletedTasks;
                _completedTasksHost.Visibility = _showCompletedTasks ? Visibility.Visible : Visibility.Collapsed;
            };
            compHeader.Children.Add(toggleComp);

            Button clrComp = UiTheme.MakeDangerButton(Loc.T("Очистить выполненные", "Clear completed"), 12.2);
            clrComp.HorizontalAlignment = HorizontalAlignment.Right;
            clrComp.Click += delegate
            {
                _store.Tasks.RemoveAll(x => x.IsCompleted);
                SaveStoreAndMaybeSync();
                RefreshTasksView();
            };
            compHeader.Children.Add(clrComp);
            lists.Children.Add(compHeader);

            _completedTasksHost = new StackPanel { Visibility = _showCompletedTasks ? Visibility.Visible : Visibility.Collapsed };
            lists.Children.Add(_completedTasksHost);
            sv.Content = lists;
            Grid.SetRow(sv, 1);
            _tasksView.Children.Add(sv);
        }

        // ====== Spacious Floating Bottom Dock ======
        private void BuildFloatingDock()
        {
            _dockBar = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 14),
                CornerRadius = new CornerRadius(19),
                Background = UiTheme.B("#DC181B2A"),
                BorderBrush = UiTheme.B("#36FFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 7),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 26, ShadowDepth = 6, Opacity = 0.55 }
            };
            StackPanel dock = new StackPanel { Orientation = Orientation.Horizontal };
            dock.Children.Add(MakeDockItem("+", Loc.T("Заметка", "Note"), "#FF9F0A", delegate
            {
                if (_activeTab != "notes") RebuildToNotesTab();
                CreateNewNote();
            }));
            dock.Children.Add(MakeDockItem("📑", Loc.T("Шаблон", "Template"), "#64D2FF", delegate { OpenTemplatesDialog(); }));
            dock.Children.Add(MakeDockItem("✓", Loc.T("Задача", "Task"), "#30D158", delegate
            {
                if (_activeTab != "tasks") RebuildLocalizedOrSwitchToTasks();
                else _newTaskBox.Focus();
            }));
            dock.Children.Add(MakeDockItem("⌕", Loc.T("Поиск", "Search"), "#0A84FF", delegate
            {
                if (_activeTab != "notes") RebuildToNotesTab();
                _searchBox.Focus();
            }));
            dock.Children.Add(MakeDockItem("⇄", Loc.T("Перенос", "Transfer"), "#64D2FF", delegate { OpenTransferDialog(); }));
            dock.Children.Add(MakeDockItem("🔒", Loc.T("Сейф", "Vault"), "#BF5AF2", delegate
            {
                if (_activeTab != "notes") RebuildToNotesTab();
                SelectFolder("hidden");
            }));
            dock.Children.Add(MakeDockItem("⚙", Loc.T("Настройки", "Settings"), "#C8FFFFFF", delegate { OpenSettingsDialog(); }));

            _dockBar.Child = dock;
        }

        private void RebuildToNotesTab() { _activeTab = "notes"; RebuildLocalizedUi(); }
        private void RebuildLocalizedOrSwitchToTasks() { _activeTab = "tasks"; RebuildLocalizedUi(); _newTaskBox.Focus(); }

        private Button MakeDockItem(string glyph, string label, string accentHex, Action onClick)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = glyph, Foreground = UiTheme.B(accentHex), FontSize = 15.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = label, Foreground = UiTheme.B("#F2FFFFFF"), FontSize = 13.2, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });

            Button b = new Button
            {
                Content = sp,
                Padding = new Thickness(13, 8, 13, 8),
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' CornerRadius='12' Background='Transparent' Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='#26FFFFFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            UiTheme.AttachSpringPress(b);
            b.Click += delegate { onClick(); };
            return b;
        }

        private void BuildToastHud()
        {
            _toastBorder = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 84),
                CornerRadius = new CornerRadius(14),
                Background = UiTheme.B("#EE1C2032"),
                BorderBrush = UiTheme.B("#3AFFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 10, 16, 10),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 20, ShadowDepth = 4, Opacity = 0.5 }
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            _toastDot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(4.5), Background = UiTheme.B("#30D158"), Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            _toastText = new TextBlock { Foreground = Brushes.White, FontSize = 13.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(_toastDot);
            sp.Children.Add(_toastText);
            _toastBorder.Child = sp;
        }

        public void ShowToast(string message, string dotHex)
        {
            _toastDot.Background = UiTheme.B(dotHex ?? "#0A84FF");
            _toastText.Text = message;
            _toastBorder.Visibility = Visibility.Visible;
            UiTheme.AnimateFadeSlide(_toastBorder, 10, 200);
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        // ====== Refresh Views ======
        private void RefreshAll() { RefreshNotesView(); RefreshTasksView(); }
        private void RefreshNotesView() { RefreshFolderStrip(); RefreshNotesList(); LoadActiveNoteIntoEditor(); }

        private void RefreshFolderStrip()
        {
            _folderStrip.Children.Clear();
            int allCount = _store.Notes.Count(n => !n.IsHidden && !n.IsTrashed);
            _folderStrip.Children.Add(MakeFolderPill("all", "📑", Loc.T("Все", "All"), "#0A84FF", allCount, null));

            foreach (FolderItem f in _store.Folders)
            {
                int cnt = _store.Notes.Count(n => !n.IsHidden && !n.IsTrashed && n.FolderId == f.Id);
                _folderStrip.Children.Add(MakeFolderPill(f.Id, f.Icon, Loc.FolderDisplayName(f.Id, f.Name), f.ColorHex, cnt, f));
            }

            Button addFolder = UiTheme.MakePillButton("+", UiTheme.B("#18FFFFFF"), UiTheme.B("#E0FFFFFF"), UiTheme.B("#26FFFFFF"), new Thickness(12, 6, 12, 6), 14);
            addFolder.ToolTip = Loc.T("Создать папку", "New folder");
            addFolder.Margin = new Thickness(0, 0, 7, 0);
            addFolder.Click += delegate
            {
                FolderDialog fd = new FolderDialog(this, null);
                if (fd.ShowDialog() == true)
                {
                    FolderItem nf = new FolderItem { Name = fd.FolderName, Icon = fd.SelectedIcon, ColorHex = fd.SelectedColor };
                    _store.Folders.Add(nf);
                    SaveStoreAndMaybeSync();
                    RefreshFolderStrip();
                    ShowToast(Loc.T("Папка создана: ", "Folder created: ") + nf.Name, nf.ColorHex);
                }
            };
            _folderStrip.Children.Add(addFolder);

            int hiddenCount = _store.Notes.Count(n => n.IsHidden && !n.IsTrashed);
            _folderStrip.Children.Add(MakeFolderPill("hidden", _vaultUnlocked ? "🔓" : "🔒", Loc.T("Скрытые", "Hidden"), "#BF5AF2", hiddenCount, null));

            int trashCount = _store.Notes.Count(n => n.IsTrashed);
            _folderStrip.Children.Add(MakeFolderPill("trash", "🗑", Loc.T("Корзина", "Trash"), "#FF453A", trashCount, null));
        }

        private Border MakeFolderPill(string id, string icon, string label, string colorHex, int count, FolderItem customFolder)
        {
            bool active = _selectedFolderId == id;
            Border b = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 6.5, 12, 6.5),
                Margin = new Thickness(0, 0, 7, 0),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                Background = active ? UiTheme.B("#3C" + colorHex.TrimStart('#')) : UiTheme.B("#18FFFFFF"),
                BorderBrush = active ? UiTheme.B("#B8" + colorHex.TrimStart('#')) : UiTheme.B("#20FFFFFF")
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = icon, FontSize = 12.5, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = label, Foreground = UiTheme.B(active ? "#FFFFFFFF" : "#D4FFFFFF"), FontSize = 12.8, FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });
            if (count > 0)
            {
                sp.Children.Add(new TextBlock { Text = " " + count, Foreground = UiTheme.B(active ? "#EBFFFFFF" : "#80FFFFFF"), FontSize = 11.8, VerticalAlignment = VerticalAlignment.Center });
            }
            b.Child = sp;
            b.MouseLeftButtonDown += delegate { SelectFolder(id); };

            if (customFolder != null && !customFolder.IsSystem)
            {
                ContextMenu cm = new ContextMenu();
                MenuItem edit = new MenuItem { Header = Loc.T("Редактировать папку", "Edit folder") };
                edit.Click += delegate
                {
                    FolderDialog fd = new FolderDialog(this, customFolder);
                    if (fd.ShowDialog() == true)
                    {
                        customFolder.Name = fd.FolderName;
                        customFolder.Icon = fd.SelectedIcon;
                        customFolder.ColorHex = fd.SelectedColor;
                        SaveStoreAndMaybeSync();
                        RefreshAll();
                    }
                };
                MenuItem del = new MenuItem { Header = Loc.T("Удалить папку (заметки останутся)", "Delete folder (keep notes)") };
                del.Click += delegate
                {
                    foreach (NoteItem n in _store.Notes)
                        if (n.FolderId == customFolder.Id) n.FolderId = "personal";
                    _store.Folders.Remove(customFolder);
                    if (_selectedFolderId == customFolder.Id) _selectedFolderId = "all";
                    SaveStoreAndMaybeSync();
                    RefreshAll();
                };
                cm.Items.Add(edit);
                cm.Items.Add(del);
                b.ContextMenu = cm;
            }
            return b;
        }

        private void SelectFolder(string folderId)
        {
            FlushActiveNoteIfDirty();
            _selectedFolderId = folderId;
            _selectedNoteIds.Clear();
            _selectMode = false;

            if (folderId == "hidden" && !_vaultUnlocked)
            {
                RefreshFolderStrip();
                RefreshNotesList();
                LoadActiveNoteIntoEditor();
                return;
            }

            List<NoteItem> vis = GetFilteredNotes();
            if (vis.Count > 0 && !vis.Any(n => n.Id == _selectedNoteId))
                _selectedNoteId = vis[0].Id;
            else if (vis.Count == 0)
                _selectedNoteId = null;

            RefreshNotesView();
        }

        private List<NoteItem> GetFilteredNotes()
        {
            IEnumerable<NoteItem> q;
            if (_selectedFolderId == "trash") q = _store.Notes.Where(n => n.IsTrashed);
            else if (_selectedFolderId == "hidden")
            {
                if (!_vaultUnlocked) return new List<NoteItem>();
                q = _store.Notes.Where(n => !n.IsTrashed && n.IsHidden);
            }
            else if (_selectedFolderId == "all") q = _store.Notes.Where(n => !n.IsTrashed && !n.IsHidden);
            else q = _store.Notes.Where(n => !n.IsTrashed && !n.IsHidden && n.FolderId == _selectedFolderId);

            string sq = (_searchQuery ?? "").Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(sq))
            {
                q = q.Where(delegate(NoteItem n)
                {
                    NotePayload p = GetPreviewPayload(n);
                    if ((p.Title ?? "").ToLowerInvariant().Contains(sq)) return true;
                    if ((p.BodyText ?? "").ToLowerInvariant().Contains(sq)) return true;
                    if (p.Checklist != null && p.Checklist.Any(c => (c.Text ?? "").ToLowerInvariant().Contains(sq))) return true;
                    if (p.Tags != null && p.Tags.Any(t => ("#" + t).ToLowerInvariant().Contains(sq))) return true;
                    if (p.MindMap != null && p.MindMap.Any(m => (m.Text ?? "").ToLowerInvariant().Contains(sq))) return true;
                    return false;
                });
            }

            if (_settings.sortMode == "created")
                return q.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.CreatedUtcTicks).ToList();
            if (_settings.sortMode == "title")
                return q.OrderByDescending(n => n.IsPinned).ThenBy(n => (GetPreviewPayload(n).Title ?? "").ToLowerInvariant()).ToList();

            return q.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.UpdatedUtcTicks).ToList();
        }

        private NotePayload GetPreviewPayload(NoteItem n)
        {
            if (n.IsHidden)
            {
                if (_vaultUnlocked && _vaultKey != null && !string.IsNullOrEmpty(n.EncryptedPayload))
                {
                    try { return _storage.DecryptNotePayload(n, _vaultKey); }
                    catch { return new NotePayload { Title = Loc.T("Ошибка расшифровки", "Decryption error") }; }
                }
                return new NotePayload { Title = Loc.T("Скрытая заметка", "Hidden note") };
            }
            return _storage.ExtractPayload(n);
        }

        private void RefreshNotesList()
        {
            _notesListHost.Children.Clear();
            UpdateBatchBar();

            if (_selectedFolderId == "hidden" && !_vaultUnlocked)
            {
                _notesCountLbl.Text = _store.Vault.IsConfigured ? Loc.T("Сейф заблокирован", "Vault locked") : Loc.T("Сейф не настроен", "Vault not set");
                Border lockCard = new Border
                {
                    Background = UiTheme.B("#20201432"),
                    BorderBrush = UiTheme.B("#50BF5AF2"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(26, 34, 26, 34),
                    Margin = new Thickness(0, 12, 0, 0)
                };
                StackPanel lp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                lp.Children.Add(new TextBlock { Text = "🔐", FontSize = 44, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) });
                lp.Children.Add(new TextBlock
                {
                    Text = Loc.T("Приватный сейф «Скрытые»", "Private Hidden Vault"),
                    Foreground = Brushes.White, FontSize = 16.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center
                });
                lp.Children.Add(new TextBlock
                {
                    Text = Loc.T("Заметки, рисунки, голосовые записи и фото внутри зашифрованы AES-256-CBC.", "Notes, sketches, voice memos, and photos inside are AES-256-CBC encrypted."),
                    Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12.8, TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 7, 0, 18)
                });
                Button unlockBtn = UiTheme.MakeAmberButton(
                    _store.Vault.IsConfigured ? Loc.T("Открыть сейф", "Unlock Vault") : Loc.T("Создать пароль сейфа", "Set Vault Password"), 13.5);
                unlockBtn.HorizontalAlignment = HorizontalAlignment.Center;
                unlockBtn.Click += delegate { PromptUnlockOrSetupVault(); };
                lp.Children.Add(unlockBtn);
                lockCard.Child = lp;
                _notesListHost.Children.Add(lockCard);
                return;
            }

            if (_selectedFolderId == "hidden" && _vaultUnlocked)
            {
                Border banner = new Border
                {
                    Background = UiTheme.B("#24BF5AF2"), BorderBrush = UiTheme.B("#52BF5AF2"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12), Padding = new Thickness(13, 9, 13, 9), Margin = new Thickness(0, 0, 0, 10)
                };
                DockPanel bd = new DockPanel();
                bd.Children.Add(new TextBlock { Text = Loc.T("🔓 Сейф открыт", "🔓 Vault unlocked"), Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                Button lk = UiTheme.MakeGlassButton(Loc.T("Заблокировать", "Lock"), 12);
                lk.Padding = new Thickness(11, 4, 11, 4);
                lk.HorizontalAlignment = HorizontalAlignment.Right;
                lk.Click += delegate { LockVault(true); };
                bd.Children.Add(lk);
                banner.Child = bd;
                _notesListHost.Children.Add(banner);
            }

            if (_selectedFolderId == "trash" && _store.Notes.Any(n => n.IsTrashed))
            {
                Border tb = new Border
                {
                    Background = UiTheme.B("#22FF453A"), BorderBrush = UiTheme.B("#48FF453A"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12), Padding = new Thickness(13, 9, 13, 9), Margin = new Thickness(0, 0, 0, 10)
                };
                DockPanel td = new DockPanel();
                td.Children.Add(new TextBlock { Text = Loc.T("Корзина", "Trash"), Foreground = UiTheme.B("#FF8A80"), FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                Button empty = UiTheme.MakeDangerButton(Loc.T("Очистить", "Empty Trash"), 12);
                empty.Padding = new Thickness(11, 4, 11, 4);
                empty.HorizontalAlignment = HorizontalAlignment.Right;
                empty.Click += delegate
                {
                    if (ConfirmDialog.Ask(this, Loc.T("Очистить корзину?", "Empty Trash?"),
                        Loc.T("Все заметки в корзине будут удалены безвозвратно.", "All notes in Trash will be permanently deleted."),
                        Loc.T("Удалить навсегда", "Delete Forever"), true))
                    {
                        _store.Notes.RemoveAll(n => n.IsTrashed);
                        _selectedNoteId = null;
                        SaveStoreAndMaybeSync();
                        RefreshNotesView();
                        ShowToast(Loc.T("Корзина очищена", "Trash emptied"), "#FF453A");
                    }
                };
                td.Children.Add(empty);
                tb.Child = td;
                _notesListHost.Children.Add(tb);
            }

            List<NoteItem> items = GetFilteredNotes();
            _notesCountLbl.Text = string.Format("{0} {1}", items.Count, Loc.T(RuNoteWord(items.Count), items.Count == 1 ? "note" : "notes"));

            if (items.Count == 0)
            {
                Border emp = new Border
                {
                    Background = UiTheme.B("#10FFFFFF"), BorderBrush = UiTheme.B("#1CFFFFFF"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 30, 20, 30), Margin = new Thickness(0, 10, 0, 0)
                };
                emp.Child = new TextBlock
                {
                    Text = string.IsNullOrEmpty(_searchQuery)
                        ? Loc.T("Здесь пока пусто — нажмите «+» или выберите шаблон.", "Nothing here yet — press '+' or pick a template.")
                        : Loc.T("По запросу ничего не найдено.", "No matching notes found."),
                    Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 13.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap
                };
                _notesListHost.Children.Add(emp);
                return;
            }

            List<NoteItem> pinned = items.Where(n => n.IsPinned).ToList();
            List<NoteItem> regular = items.Where(n => !n.IsPinned).ToList();

            if (pinned.Count > 0)
            {
                _notesListHost.Children.Add(MakeGroupHeader(Loc.T("📌 Закреплённые", "📌 Pinned")));
                RenderNotesGroup(pinned);
            }
            if (regular.Count > 0)
            {
                if (pinned.Count > 0) _notesListHost.Children.Add(MakeGroupHeader(Loc.T("Заметки", "Notes")));
                RenderNotesGroup(regular);
            }
        }

        private TextBlock MakeGroupHeader(string text)
        {
            return new TextBlock
            {
                Text = text, Foreground = UiTheme.B("#90FFFFFF"), FontSize = 12,
                FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 5, 0, 7)
            };
        }

        private void RenderNotesGroup(List<NoteItem> group)
        {
            if (_settings.viewMode == "grid")
            {
                UniformGrid ug = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 10) };
                foreach (NoteItem n in group) ug.Children.Add(MakeNoteCard(n, true));
                _notesListHost.Children.Add(ug);
            }
            else
            {
                StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
                foreach (NoteItem n in group) sp.Children.Add(MakeNoteCard(n, false));
                _notesListHost.Children.Add(sp);
            }
        }

        private Border MakeNoteCard(NoteItem n, bool isGrid)
        {
            ThemeInfo th = NoteThemes.Get(n.ThemeId);
            NotePayload p = GetPreviewPayload(n);
            bool isSelected = n.Id == _selectedNoteId && !_selectMode;
            bool isChecked = _selectedNoteIds.Contains(n.Id);

            Border card = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = UiTheme.B(th.CardBgHex),
                BorderBrush = (isSelected || isChecked) ? UiTheme.B(th.AccentHex) : UiTheme.B(th.CardBorderHex),
                BorderThickness = new Thickness((isSelected || isChecked) ? 1.8 : 1),
                Padding = new Thickness(14, 13, 14, 12),
                Margin = isGrid ? new Thickness(3, 0, 5, 9) : new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand,
                MinHeight = isGrid ? 128 : 70
            };

            StackPanel sp = new StackPanel();
            DockPanel titleRow = new DockPanel();
            if (_selectMode)
            {
                Border cb = new Border
                {
                    Width = 20, Height = 20, CornerRadius = new CornerRadius(10),
                    Background = isChecked ? UiTheme.B(th.AccentHex) : Brushes.Transparent,
                    BorderBrush = UiTheme.B(isChecked ? th.AccentHex : "#78FFFFFF"),
                    BorderThickness = new Thickness(1.6),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = isChecked ? new TextBlock { Text = "✓", Foreground = Brushes.White, FontSize = 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null
                };
                DockPanel.SetDock(cb, Dock.Left);
                titleRow.Children.Add(cb);
            }

            if (n.IsPinned)
            {
                TextBlock pin = new TextBlock { Text = "📌", FontSize = 11.5, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(pin, Dock.Right);
                titleRow.Children.Add(pin);
            }

            string displayTitle = string.IsNullOrEmpty(p.Title) ? Loc.T("Без названия", "Untitled") : p.Title;
            titleRow.Children.Add(new TextBlock
            {
                Text = displayTitle,
                Foreground = string.IsNullOrEmpty(p.Title) ? UiTheme.B("#99FFFFFF") : Brushes.White,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            sp.Children.Add(titleRow);

            string snippet = (p.BodyText ?? "").Replace("\r\n", " ").Replace("\n", " ").Trim();
            if (string.IsNullOrEmpty(snippet) && p.Checklist != null && p.Checklist.Count > 0)
            {
                snippet = (p.Checklist[0].IsChecked ? "☑ " : "☐ ") + (string.IsNullOrEmpty(p.Checklist[0].Text) ? Loc.T("Пункт списка", "Checklist item") : p.Checklist[0].Text);
            }
            if (!string.IsNullOrEmpty(snippet))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = snippet,
                    Foreground = UiTheme.B("#B0FFFFFF"),
                    FontSize = 12.6,
                    Margin = new Thickness(0, 6, 0, 0),
                    MaxHeight = isGrid ? 52 : 20,
                    TextWrapping = isGrid ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    LineHeight = 17
                });
            }

            WrapPanel meta = new WrapPanel { Margin = new Thickness(0, 9, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock
            {
                Text = Loc.FormatRelativeDate(n.UpdatedUtc),
                Foreground = UiTheme.B("#75FFFFFF"),
                FontSize = 11.2,
                Margin = new Thickness(0, 0, 7, 2)
            });

            if (p.Checklist != null && p.Checklist.Count > 0)
            {
                int done = p.Checklist.Count(c => c.IsChecked);
                meta.Children.Add(MakeTinyChip(string.Format("✓ {0}/{1}", done, p.Checklist.Count), th.AccentHex));
            }
            if (p.Images != null && p.Images.Count > 0)
                meta.Children.Add(MakeTinyChip("🖼 " + p.Images.Count, "#64D2FF"));
            if (p.Audios != null && p.Audios.Count > 0)
                meta.Children.Add(MakeTinyChip("🎙 " + p.Audios.Count, "#FF453A"));
            if (p.MindMap != null && p.MindMap.Count > 0)
                meta.Children.Add(MakeTinyChip("🧠 " + p.MindMap.Count, "#BF5AF2"));
            if (n.ReminderLocal.HasValue)
                meta.Children.Add(MakeTinyChip("⏰ " + n.ReminderLocal.Value.ToString("dd.MM"), "#FF9F0A"));
            if (p.Tags != null && p.Tags.Count > 0)
                meta.Children.Add(MakeTinyChip("#" + p.Tags[0], "#FFD60A"));

            sp.Children.Add(meta);
            card.Child = sp;

            card.MouseEnter += delegate { if (!isSelected && !isChecked) card.BorderBrush = UiTheme.B("#5CFFFFFF"); };
            card.MouseLeave += delegate { if (!isSelected && !isChecked) card.BorderBrush = UiTheme.B(th.CardBorderHex); };
            card.MouseLeftButtonDown += delegate
            {
                if (_selectMode)
                {
                    if (_selectedNoteIds.Contains(n.Id)) _selectedNoteIds.Remove(n.Id);
                    else _selectedNoteIds.Add(n.Id);
                    RefreshNotesList();
                    UpdateBatchBar();
                    return;
                }
                FlushActiveNoteIfDirty();
                _selectedNoteId = n.Id;
                RefreshNotesList();
                LoadActiveNoteIntoEditor();
                UiTheme.AnimateFadeSlide(_editorContentGrid, 6, 170);
            };
            return card;
        }

        private Border MakeTinyChip(string text, string accentHex)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = UiTheme.B("#28" + accentHex.TrimStart('#')),
                Padding = new Thickness(6, 1.5, 6, 1.5),
                Margin = new Thickness(0, 0, 5, 2),
                Child = new TextBlock { Text = text, Foreground = UiTheme.B("#F0FFFFFF"), FontSize = 10.6, FontWeight = FontWeights.SemiBold }
            };
        }

        private void SetViewMode(string mode)
        {
            _settings.viewMode = mode;
            _storage.SaveSettings(_settings);
            _btnGridView.Background = UiTheme.B(mode == "grid" ? "#58FF9F0A" : "#00000000");
            _btnListView.Background = UiTheme.B(mode == "list" ? "#58FF9F0A" : "#00000000");
            RefreshNotesList();
        }

        // ====== Active Note Editor ======
        private NoteItem GetActiveNote()
        {
            if (string.IsNullOrEmpty(_selectedNoteId)) return null;
            return _store.Notes.FirstOrDefault(n => n.Id == _selectedNoteId);
        }

        private void LoadActiveNoteIntoEditor()
        {
            NoteItem n = GetActiveNote();
            if (n == null || (n.IsHidden && !_vaultUnlocked))
            {
                _activePayload = null;
                _editorEmptyState.Visibility = Visibility.Visible;
                _editorContentGrid.Visibility = Visibility.Collapsed;
                _editorCard.Background = UiTheme.B("#B8141620");
                _editorCard.BorderBrush = UiTheme.B("#26FFFFFF");
                return;
            }

            _suppressEditorEvents = true;
            _editorEmptyState.Visibility = Visibility.Collapsed;
            _editorContentGrid.Visibility = Visibility.Visible;

            if (n.IsHidden)
            {
                try { _activePayload = _storage.DecryptNotePayload(n, _vaultKey); }
                catch { _activePayload = new NotePayload(); }
            }
            else
            {
                _activePayload = _storage.ExtractPayload(n);
            }

            ThemeInfo th = NoteThemes.Get(n.ThemeId);
            _editorCard.Background = UiTheme.B("#DC" + th.EditorTintHex.TrimStart('#'));
            _editorCard.BorderBrush = UiTheme.B(th.CardBorderHex);
            foreach (UIElement child in _themeSwatchesRow.Children)
            {
                Border dot = child as Border;
                if (dot == null) continue;
                bool active = (string)dot.Tag == th.Id;
                dot.BorderThickness = new Thickness(active ? 2.5 : 1.2);
                dot.BorderBrush = UiTheme.B(active ? "#FFFFFFFF" : "#44FFFFFF");
            }

            FolderItem f = _store.Folders.FirstOrDefault(x => x.Id == n.FolderId);
            _btnFolderMove.Content = (f != null ? f.Icon + " " + Loc.FolderDisplayName(f.Id, f.Name) : Loc.T("📁 Папка", "📁 Folder")) + " ▾";

            _btnPinNote.Foreground = UiTheme.B(n.IsPinned ? "#FF9F0A" : "#B0FFFFFF");
            _btnRemindNote.Foreground = UiTheme.B(n.ReminderLocal.HasValue ? "#FF9F0A" : "#B0FFFFFF");
            _btnHideNote.Content = n.IsHidden ? "🔓" : "🔒";
            _btnHideNote.ToolTip = n.IsHidden ? Loc.T("Вернуть из сейфа", "Restore from Hidden Vault") : Loc.T("Скрыть в сейф AES-256", "Move to Hidden Vault");
            _btnTrashOrRestore.Content = n.IsTrashed ? "↺" : "🗑";
            _btnTrashOrRestore.ToolTip = n.IsTrashed ? Loc.T("Восстановить из корзины", "Restore from Trash") : Loc.T("В корзину", "Move to Trash");

            _editorTitleBox.Text = _activePayload.Title ?? "";
            _editorTitlePlaceholder.Visibility = string.IsNullOrEmpty(_editorTitleBox.Text) ? Visibility.Visible : Visibility.Collapsed;

            FlowDocument doc = new FlowDocument();
            doc.PagePadding = new Thickness(0);
            doc.LineHeight = 25;
            bool loadedRtf = false;
            if (!string.IsNullOrEmpty(_activePayload.BodyRtfBase64))
            {
                try
                {
                    byte[] rtfBytes = Convert.FromBase64String(_activePayload.BodyRtfBase64);
                    using (MemoryStream ms = new MemoryStream(rtfBytes))
                    {
                        TextRange tr = new TextRange(doc.ContentStart, doc.ContentEnd);
                        tr.Load(ms, DataFormats.Rtf);
                        loadedRtf = true;
                    }
                }
                catch { loadedRtf = false; }
            }
            if (!loadedRtf)
            {
                Paragraph para = new Paragraph(new Run(_activePayload.BodyText ?? ""));
                para.Foreground = UiTheme.B("#F0FFFFFF");
                doc.Blocks.Add(para);
            }
            _editorBodyBox.Document = doc;
            UpdateBodyPlaceholder();

            RefreshTagsUI();
            RefreshChecklistUI(th);
            RefreshMindMapUI();
            RefreshAudioUI();
            RefreshMediaUI();
            UpdateEditorMeta();
            _isDirty = false;
            _suppressEditorEvents = false;
        }

        private void UpdateEditorMeta()
        {
            NoteItem n = GetActiveNote();
            if (n == null) { _editorMetaLbl.Text = ""; return; }
            string plain = GetPlainTextFromEditor();
            int chars = plain.Length;
            int words = plain.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
            StringBuilder sb = new StringBuilder();
            sb.Append(Loc.FormatRelativeDate(n.UpdatedUtc));
            sb.Append("  ·  ");
            sb.Append(string.Format("{0} {1}", words, Loc.T("слов", "words")));
            sb.Append("  ·  ");
            sb.Append(string.Format("{0} {1}", chars, Loc.T("симв.", "chars")));
            if (n.IsHidden) sb.Append("  ·  🔐 AES-256");
            if (n.ReminderLocal.HasValue)
            {
                sb.Append("  ·  ⏰ ");
                sb.Append(Loc.FormatReminder(n.ReminderLocal.Value));
                if (n.ReminderRepeat != "none") sb.Append(" (" + Loc.RepeatLabel(n.ReminderRepeat) + ")");
            }
            _editorMetaLbl.Text = sb.ToString();
        }

        private string GetPlainTextFromEditor()
        {
            TextRange tr = new TextRange(_editorBodyBox.Document.ContentStart, _editorBodyBox.Document.ContentEnd);
            return (tr.Text ?? "").TrimEnd('\r', '\n');
        }

        private string GetRtfBase64FromEditor()
        {
            try
            {
                TextRange tr = new TextRange(_editorBodyBox.Document.ContentStart, _editorBodyBox.Document.ContentEnd);
                using (MemoryStream ms = new MemoryStream())
                {
                    tr.Save(ms, DataFormats.Rtf);
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
            catch { return ""; }
        }

        private void MarkDirty()
        {
            _isDirty = true;
            _autosaveTimer.Stop();
            _autosaveTimer.Start();
        }

        private void FlushActiveNoteIfDirty()
        {
            _autosaveTimer.Stop();
            if (!_isDirty || _suppressEditorEvents) return;
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null) { _isDirty = false; return; }

            _activePayload.Title = _editorTitleBox.Text ?? "";
            _activePayload.BodyText = GetPlainTextFromEditor();
            _activePayload.BodyRtfBase64 = GetRtfBase64FromEditor();

            if (n.IsHidden && _vaultUnlocked && _vaultKey != null)
            {
                _storage.SaveNoteEncrypted(n, _activePayload, _vaultKey);
            }
            else if (!n.IsHidden)
            {
                n.Title = _activePayload.Title;
                n.BodyText = _activePayload.BodyText;
                n.BodyRtfBase64 = _activePayload.BodyRtfBase64;
                n.Checklist = _activePayload.Checklist;
                n.Images = _activePayload.Images;
                n.Audios = _activePayload.Audios;
                n.MindMap = _activePayload.MindMap;
                n.Tags = _activePayload.Tags;
                n.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
            }

            _isDirty = false;
            SaveStoreAndMaybeSync();
            RefreshNotesList();
            UpdateEditorMeta();
        }

        private void SaveStoreAndMaybeSync()
        {
            if (_demoMode) return;
            _storage.SaveStore(_store);
            if (_settings.autoCloudBackup && !string.IsNullOrEmpty(_settings.cloudBackupFolder))
            {
                try { _storage.SyncToCloudFolder(_store, _settings); } catch { }
            }
        }

        // ====== Inline #Tags ======
        private void RefreshTagsUI()
        {
            _tagsStrip.Children.Clear();
            if (_activePayload == null || _activePayload.Tags == null) return;
            foreach (string tg in _activePayload.Tags)
            {
                string cap = tg;
                Border chip = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Background = UiTheme.B("#24FFD60A"),
                    BorderBrush = UiTheme.B("#48FFD60A"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 3, 6, 3),
                    Margin = new Thickness(0, 0, 6, 4)
                };
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = "#" + cap, Foreground = UiTheme.B("#FFE066"), FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                Button rm = new Button { Content = "×", Foreground = UiTheme.B("#B8FFFFFF"), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(5, 0, 0, 0), FontSize = 12, Cursor = Cursors.Hand };
                rm.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><ContentPresenter/></ControlTemplate>");
                rm.Click += delegate
                {
                    _activePayload.Tags.Remove(cap);
                    MarkDirty();
                    RefreshTagsUI();
                    FlushActiveNoteIfDirty();
                };
                sp.Children.Add(rm);
                chip.Child = sp;
                _tagsStrip.Children.Add(chip);
            }
        }

        private void PromptAddTag()
        {
            if (_activePayload == null) return;
            GlassDialogBase dlg = new GlassDialogBase(this, Loc.T("Добавить тег", "Add Tag"), 380, 210);
            StackPanel sp = new StackPanel();
            TextBox tb = UiTheme.MakeGlassTextBox("", 14, false);
            tb.Height = 40;
            sp.Children.Add(new TextBlock { Text = Loc.T("Введите название тега (без #):", "Enter tag name (without #):"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12.5, Margin = new Thickness(0, 0, 0, 6) });
            sp.Children.Add(tb);
            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Button ok = UiTheme.MakeAmberButton(Loc.T("Добавить", "Add"), 13);
            Action submit = delegate
            {
                string tag = (tb.Text ?? "").Trim().TrimStart('#');
                if (string.IsNullOrEmpty(tag)) return;
                if (!_activePayload.Tags.Contains(tag)) _activePayload.Tags.Add(tag);
                MarkDirty();
                RefreshTagsUI();
                FlushActiveNoteIfDirty();
                dlg.Close();
            };
            ok.Click += delegate { submit(); };
            tb.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submit(); };
            btns.Children.Add(ok);
            sp.Children.Add(btns);
            dlg.ContentHost.Children.Add(sp);
            dlg.Loaded += delegate { tb.Focus(); };
            dlg.ShowDialog();
        }

        // ====== Checklist (Bigger 24px circles + visible placeholders!) ======
        private void RefreshChecklistUI(ThemeInfo th)
        {
            _checklistHost.Children.Clear();
            if (_activePayload == null || _activePayload.Checklist == null)
            {
                _checklistBadge.Text = "";
                return;
            }
            int total = _activePayload.Checklist.Count;
            int done = _activePayload.Checklist.Count(c => c.IsChecked);
            _checklistBadge.Text = total > 0 ? string.Format("{0}/{1}", done, total) : "";
            _checklistBadge.Foreground = UiTheme.B(th.AccentHex);

            for (int i = 0; i < total; i++)
            {
                ChecklistItem item = _activePayload.Checklist[i];
                Border rowWrap = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(-8, 2, -8, 2),
                    Background = UiTheme.B("#0AFFFFFF")
                };
                DockPanel row = new DockPanel();

                Border cb = new Border
                {
                    Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = item.IsChecked ? UiTheme.B(th.AccentHex) : Brushes.Transparent,
                    BorderBrush = UiTheme.B(item.IsChecked ? th.AccentHex : "#78FFFFFF"),
                    BorderThickness = new Thickness(1.8),
                    Child = item.IsChecked ? new TextBlock { Text = "✓", Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) } : null
                };
                DockPanel.SetDock(cb, Dock.Left);
                row.Children.Add(cb);

                Button del = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить пункт", "Remove item"), 28, 16);
                del.Opacity = 0.7;
                DockPanel.SetDock(del, Dock.Right);
                row.Children.Add(del);

                Grid tbWrap = new Grid { VerticalAlignment = VerticalAlignment.Center };
                TextBlock ph = new TextBlock
                {
                    Text = Loc.T("Новый пункт списка… (Enter — добавить ещё)", "New checklist item… (Enter to add another)"),
                    Foreground = UiTheme.B("#44FFFFFF"),
                    FontSize = 14.8,
                    IsHitTestVisible = false,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = string.IsNullOrEmpty(item.Text) ? Visibility.Visible : Visibility.Collapsed
                };
                TextBox tb = new TextBox
                {
                    Text = item.Text ?? "",
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = UiTheme.B(item.IsChecked ? "#68FFFFFF" : "#F2FFFFFF"),
                    CaretBrush = UiTheme.B(th.AccentHex),
                    FontSize = 14.8,
                    FontFamily = UiTheme.AppFont(),
                    TextDecorations = item.IsChecked ? TextDecorations.Strikethrough : null,
                    VerticalAlignment = VerticalAlignment.Center
                };
                tb.TextChanged += delegate
                {
                    ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
                    if (_suppressEditorEvents) return;
                    item.Text = tb.Text;
                    MarkDirty();
                };
                tb.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.Key == Key.Enter) { e.Handled = true; AddChecklistItem(""); }
                };
                tbWrap.Children.Add(ph);
                tbWrap.Children.Add(tb);
                row.Children.Add(tbWrap);

                cb.MouseLeftButtonDown += delegate
                {
                    item.IsChecked = !item.IsChecked;
                    MarkDirty();
                    RefreshChecklistUI(th);
                    FlushActiveNoteIfDirty();
                };
                del.Click += delegate
                {
                    _activePayload.Checklist.Remove(item);
                    MarkDirty();
                    RefreshChecklistUI(th);
                };

                rowWrap.Child = row;
                _checklistHost.Children.Add(rowWrap);
            }
        }

        private void AddChecklistItem(string initialText)
        {
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null) return;
            _activePayload.Checklist.Add(new ChecklistItem { Text = initialText, IsChecked = false });
            MarkDirty();
            RefreshChecklistUI(NoteThemes.Get(n.ThemeId));
            if (_checklistHost.Children.Count > 0)
            {
                Border lastWrap = _checklistHost.Children[_checklistHost.Children.Count - 1] as Border;
                DockPanel last = lastWrap != null ? lastWrap.Child as DockPanel : null;
                if (last != null)
                {
                    foreach (UIElement el in last.Children)
                    {
                        Grid g = el as Grid;
                        if (g != null)
                        {
                            foreach (UIElement c in g.Children)
                            {
                                TextBox tb = c as TextBox;
                                if (tb != null) { tb.Focus(); break; }
                            }
                        }
                    }
                }
            }
        }

        // ====== Mind Map Outline (Xiaomi HyperOS signature feature!) ======
        private void AddOrFocusMindMap()
        {
            if (_activePayload == null) return;
            if (_activePayload.MindMap == null) _activePayload.MindMap = new List<MindMapNode>();
            if (_activePayload.MindMap.Count == 0)
            {
                MindMapNode root = new MindMapNode { ParentId = "", Text = string.IsNullOrEmpty(_editorTitleBox.Text) ? Loc.T("Главная тема", "Central Topic") : _editorTitleBox.Text, ColorHex = "#FF9F0A" };
                _activePayload.MindMap.Add(root);
                _activePayload.MindMap.Add(new MindMapNode { ParentId = root.Id, Text = Loc.T("Идея 1", "Idea 1"), ColorHex = "#0A84FF" });
                _activePayload.MindMap.Add(new MindMapNode { ParentId = root.Id, Text = Loc.T("Идея 2", "Idea 2"), ColorHex = "#30D158" });
            }
            MarkDirty();
            RefreshMindMapUI();
            FlushActiveNoteIfDirty();
            ShowToast(Loc.T("Схема / карта мыслей готова 🧠", "Mind Map added 🧠"), "#BF5AF2");
        }

        private void AddMindMapBranch()
        {
            if (_activePayload == null) return;
            if (_activePayload.MindMap.Count == 0) { AddOrFocusMindMap(); return; }
            string rootId = _activePayload.MindMap[0].Id;
            string[] colors = new string[] { "#0A84FF", "#30D158", "#FF9F0A", "#BF5AF2", "#64D2FF", "#FF6961" };
            string col = colors[_activePayload.MindMap.Count % colors.Length];
            _activePayload.MindMap.Add(new MindMapNode { ParentId = rootId, Text = Loc.T("Новая ветка", "New branch"), ColorHex = col });
            MarkDirty();
            RefreshMindMapUI();
        }

        private void RefreshMindMapUI()
        {
            _mindMapHost.Children.Clear();
            if (_activePayload == null || _activePayload.MindMap == null || _activePayload.MindMap.Count == 0)
            {
                _mindMapSection.Visibility = Visibility.Collapsed;
                return;
            }
            _mindMapSection.Visibility = Visibility.Visible;

            for (int i = 0; i < _activePayload.MindMap.Count; i++)
            {
                MindMapNode node = _activePayload.MindMap[i];
                bool isRoot = string.IsNullOrEmpty(node.ParentId);
                Border row = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = UiTheme.B(isRoot ? "#32FF9F0A" : "#18FFFFFF"),
                    BorderBrush = UiTheme.B(isRoot ? "#88FF9F0A" : "#30" + node.ColorHex.TrimStart('#')),
                    BorderThickness = new Thickness(1.2),
                    Padding = new Thickness(12, 7, 8, 7),
                    Margin = new Thickness(isRoot ? 0 : 28, 0, 0, 7)
                };
                DockPanel dp = new DockPanel();
                Border dot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = UiTheme.B(node.ColorHex), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(dot, Dock.Left);
                dp.Children.Add(dot);

                Button rm = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить узел", "Remove node"), 24, 14);
                DockPanel.SetDock(rm, Dock.Right);
                dp.Children.Add(rm);
                rm.Click += delegate
                {
                    if (isRoot) _activePayload.MindMap.Clear();
                    else _activePayload.MindMap.Remove(node);
                    MarkDirty();
                    RefreshMindMapUI();
                };

                TextBox tb = new TextBox
                {
                    Text = node.Text ?? "", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Foreground = Brushes.White, FontSize = isRoot ? 14.5 : 13.5,
                    FontWeight = isRoot ? FontWeights.Bold : FontWeights.Medium,
                    CaretBrush = UiTheme.B(node.ColorHex), VerticalAlignment = VerticalAlignment.Center
                };
                tb.TextChanged += delegate { if (_suppressEditorEvents) return; node.Text = tb.Text; MarkDirty(); };
                dp.Children.Add(tb);
                row.Child = dp;
                _mindMapHost.Children.Add(row);
            }
        }

        // ====== Voice Memos ======
        private void OpenVoiceRecorderDialog()
        {
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null || _demoMode) return;
            VoiceRecorderDialog dlg = new VoiceRecorderDialog(this);
            if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.SavedWavPath))
            {
                NoteAudio na = _storage.SaveAudioFileToMedia(dlg.SavedWavPath, dlg.MemoTitle, dlg.DurationSeconds, n.IsHidden && _vaultUnlocked, _vaultKey);
                try { File.Delete(dlg.SavedWavPath); } catch { }
                if (na != null)
                {
                    _activePayload.Audios.Add(na);
                    MarkDirty();
                    RefreshAudioUI();
                    FlushActiveNoteIfDirty();
                    ShowToast(Loc.T("Голосовая заметка сохранена 🎙", "Voice memo saved 🎙"), "#30D158");
                }
            }
        }

        private void RefreshAudioUI()
        {
            _audioHost.Children.Clear();
            if (_activePayload == null || _activePayload.Audios == null || _activePayload.Audios.Count == 0)
            {
                _audioSection.Visibility = Visibility.Collapsed;
                return;
            }
            _audioSection.Visibility = Visibility.Visible;
            foreach (NoteAudio aud in _activePayload.Audios)
            {
                NoteAudio cap = aud;
                Border card = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Background = UiTheme.B("#20FF453A"),
                    BorderBrush = UiTheme.B("#44FF453A"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(12, 9, 10, 9),
                    Margin = new Thickness(0, 0, 0, 7)
                };
                DockPanel dp = new DockPanel();
                bool isPlaying = _playingAudioId == cap.Id;
                Button play = UiTheme.MakePillButton(isPlaying ? "■" : "▶", UiTheme.B("#55FF453A"), Brushes.White, Brushes.Transparent, new Thickness(11, 5, 11, 5), 12);
                play.Margin = new Thickness(0, 0, 12, 0);
                DockPanel.SetDock(play, Dock.Left);
                dp.Children.Add(play);

                Button rm = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить запись", "Remove memo"), 26, 15);
                DockPanel.SetDock(rm, Dock.Right);
                dp.Children.Add(rm);

                StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                mid.Children.Add(new TextBlock { Text = cap.Title, Foreground = Brushes.White, FontSize = 13.5, FontWeight = FontWeights.SemiBold });
                mid.Children.Add(new TextBlock
                {
                    Text = string.Format("{0:00}:{1:00}", cap.DurationSeconds / 60, cap.DurationSeconds % 60) + (cap.IsEncrypted ? " · 🔐 AES-256" : ""),
                    Foreground = UiTheme.B("#A8FFFFFF"), FontSize = 11.5
                });
                dp.Children.Add(mid);

                play.Click += delegate
                {
                    try
                    {
                        if (_soundPlayer != null) { _soundPlayer.Stop(); _soundPlayer.Dispose(); _soundPlayer = null; }
                        if (_playingAudioId == cap.Id) { _playingAudioId = null; RefreshAudioUI(); return; }
                        byte[] wav = _storage.LoadAudioBytes(cap, _vaultKey);
                        if (wav != null)
                        {
                            _soundPlayer = new SoundPlayer(new MemoryStream(wav));
                            _soundPlayer.Play();
                            _playingAudioId = cap.Id;
                            RefreshAudioUI();
                        }
                    }
                    catch { ShowToast(Loc.T("Не удалось воспроизвести запись", "Playback failed"), "#FF453A"); }
                };
                rm.Click += delegate
                {
                    _activePayload.Audios.Remove(cap);
                    MarkDirty();
                    RefreshAudioUI();
                    FlushActiveNoteIfDirty();
                };

                card.Child = dp;
                _audioHost.Children.Add(card);
            }
        }

        // ====== Sketch / Templates / Duplicate ======
        private void OpenSketchDialog()
        {
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null || _demoMode) return;
            SketchDialog sd = new SketchDialog(this);
            if (sd.ShowDialog() == true && !string.IsNullOrEmpty(sd.SavedPngPath))
            {
                AddImageFilesToActiveNote(new string[] { sd.SavedPngPath });
                try { File.Delete(sd.SavedPngPath); } catch { }
            }
        }

        private void OpenTemplatesDialog()
        {
            TemplateDialog td = new TemplateDialog(this);
            if (td.ShowDialog() == true && td.SelectedTemplate != null)
            {
                FlushActiveNoteIfDirty();
                NoteTemplate t = td.SelectedTemplate;
                NoteItem ni = new NoteItem
                {
                    FolderId = t.FolderId,
                    ThemeId = t.ThemeId,
                    Title = Loc.T(t.NameRu, t.NameEn),
                    BodyText = Loc.T(t.BodyRu, t.BodyEn)
                };
                string[] checks = Loc.IsEnglish ? t.CheckEn : t.CheckRu;
                if (checks != null)
                {
                    foreach (string c in checks) ni.Checklist.Add(new ChecklistItem { Text = c });
                }
                if (t.AddMindMap)
                {
                    MindMapNode root = new MindMapNode { ParentId = "", Text = ni.Title, ColorHex = "#FF9F0A" };
                    ni.MindMap.Add(root);
                    ni.MindMap.Add(new MindMapNode { ParentId = root.Id, Text = Loc.T("Ключевой этап 1", "Milestone 1"), ColorHex = "#0A84FF" });
                    ni.MindMap.Add(new MindMapNode { ParentId = root.Id, Text = Loc.T("Ключевой этап 2", "Milestone 2"), ColorHex = "#30D158" });
                }
                _store.Notes.Insert(0, ni);
                _selectedNoteId = ni.Id;
                if (_activeTab != "notes") RebuildToNotesTab();
                _selectedFolderId = "all";
                SaveStoreAndMaybeSync();
                RefreshNotesView();
                ShowToast(Loc.T("Создано по шаблону: ", "Created from template: ") + ni.Title, "#0A84FF");
            }
        }

        private void DuplicateActiveNote()
        {
            NoteItem src = GetActiveNote();
            if (src == null || _activePayload == null) return;
            FlushActiveNoteIfDirty();
            NoteItem copy = new NoteItem
            {
                FolderId = src.FolderId,
                ThemeId = src.ThemeId,
                Title = (string.IsNullOrEmpty(_activePayload.Title) ? Loc.T("Без названия", "Untitled") : _activePayload.Title) + Loc.T(" (копия)", " (copy)"),
                BodyText = _activePayload.BodyText,
                BodyRtfBase64 = _activePayload.BodyRtfBase64
            };
            foreach (ChecklistItem c in _activePayload.Checklist)
                copy.Checklist.Add(new ChecklistItem { Text = c.Text, IsChecked = c.IsChecked });
            foreach (MindMapNode mm in _activePayload.MindMap)
                copy.MindMap.Add(new MindMapNode { Id = mm.Id, ParentId = mm.ParentId, Text = mm.Text, ColorHex = mm.ColorHex });
            foreach (string tg in _activePayload.Tags)
                copy.Tags.Add(tg);

            _store.Notes.Insert(0, copy);
            _selectedNoteId = copy.Id;
            SaveStoreAndMaybeSync();
            RefreshNotesView();
            ShowToast(Loc.T("Заметка продублирована ⧉", "Note duplicated ⧉"), "#0A84FF");
        }

        // ====== Photos / Lightbox ======
        private void RefreshMediaUI()
        {
            _mediaStrip.Children.Clear();
            if (_activePayload == null || _activePayload.Images == null || _activePayload.Images.Count == 0) return;

            foreach (NoteImage img in _activePayload.Images)
            {
                NoteImage cap = img;
                BitmapImage bmp = _storage.LoadNoteBitmap(cap, _vaultKey, 320);
                Border card = new Border
                {
                    Width = 172, Height = 120, CornerRadius = new CornerRadius(12),
                    Margin = new Thickness(0, 0, 12, 12),
                    Background = UiTheme.B("#24000000"), BorderBrush = UiTheme.B("#2CFFFFFF"), BorderThickness = new Thickness(1),
                    ClipToBounds = true, Cursor = Cursors.Hand
                };
                Grid g = new Grid();
                if (bmp != null)
                {
                    Image view = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                    RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.HighQuality);
                    g.Children.Add(view);
                }
                else
                {
                    g.Children.Add(new TextBlock { Text = "🖼 " + cap.OriginalName, Foreground = UiTheme.B("#99FFFFFF"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8) });
                }

                Button rm = new Button
                {
                    Content = "×", Width = 24, Height = 24, FontSize = 14, Foreground = Brushes.White,
                    Background = UiTheme.B("#CC000000"), BorderThickness = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 6, 6, 0), Cursor = Cursors.Hand,
                    ToolTip = Loc.T("Убрать фото из заметки", "Remove photo from note")
                };
                rm.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                    "<Border CornerRadius='12' Background='{TemplateBinding Background}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>");
                rm.Click += delegate(object s, RoutedEventArgs e)
                {
                    e.Handled = true;
                    _activePayload.Images.Remove(cap);
                    MarkDirty();
                    RefreshMediaUI();
                    FlushActiveNoteIfDirty();
                };
                g.Children.Add(rm);
                card.Child = g;

                card.MouseLeftButtonDown += delegate
                {
                    BitmapImage full = _storage.LoadNoteBitmap(cap, _vaultKey, 0);
                    if (full != null)
                    {
                        ImageLightboxDialog lb = new ImageLightboxDialog(this, full, cap.OriginalName);
                        lb.ShowDialog();
                    }
                };
                _mediaStrip.Children.Add(card);
            }
        }

        private void AttachPhotoToActiveNote()
        {
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null) return;
            Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
            ofd.Filter = "Images (*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif";
            ofd.Multiselect = true;
            if (ofd.ShowDialog(this) == true) AddImageFilesToActiveNote(ofd.FileNames);
        }

        private void AddImageFilesToActiveNote(string[] files)
        {
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null || _demoMode) return;
            int added = 0;
            foreach (string path in files)
            {
                NoteImage img = _storage.CopyImageToMedia(path, n.IsHidden && _vaultUnlocked, _vaultKey);
                if (img != null) { _activePayload.Images.Add(img); added++; }
            }
            if (added > 0)
            {
                MarkDirty();
                RefreshMediaUI();
                FlushActiveNoteIfDirty();
                ShowToast(string.Format(Loc.T("Добавлено изображений: {0} (оригиналы не изменены)", "Images added: {0} (originals untouched)"), added), "#64D2FF");
            }
        }

        private void OnEditorPaste(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetDataPresent(DataFormats.Bitmap))
            {
                BitmapSource bmp = e.DataObject.GetData(DataFormats.Bitmap) as BitmapSource;
                NoteItem n = GetActiveNote();
                if (bmp != null && n != null && _activePayload != null && !_demoMode)
                {
                    NoteImage ni = _storage.SaveBitmapSourceToMedia(bmp, n.IsHidden && _vaultUnlocked, _vaultKey);
                    if (ni != null)
                    {
                        _activePayload.Images.Add(ni);
                        MarkDirty();
                        RefreshMediaUI();
                        FlushActiveNoteIfDirty();
                        ShowToast(Loc.T("Снимок вставлен из буфера ✓", "Image pasted from clipboard ✓"), "#64D2FF");
                        e.CancelCommand();
                    }
                }
            }
        }

        // ====== Formatting helpers ======
        private void ApplyTextToggle(DependencyProperty prop, object onVal, object offVal)
        {
            object cur = _editorBodyBox.Selection.GetPropertyValue(prop);
            object next = (cur != DependencyProperty.UnsetValue && cur.Equals(onVal)) ? offVal : onVal;
            _editorBodyBox.Selection.ApplyPropertyValue(prop, next);
            MarkDirty();
        }

        private void ApplyTextDecoration(TextDecorationCollection dec)
        {
            object cur = _editorBodyBox.Selection.GetPropertyValue(Inline.TextDecorationsProperty);
            TextDecorationCollection col = cur as TextDecorationCollection;
            if (col != null && col.Count > 0 && col == dec) _editorBodyBox.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, null);
            else _editorBodyBox.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, dec);
            MarkDirty();
        }

        private void ApplyFontSize(double size) { _editorBodyBox.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, size); MarkDirty(); }

        private void StepFontSize(double delta)
        {
            object cur = _editorBodyBox.Selection.GetPropertyValue(TextElement.FontSizeProperty);
            double sz = cur is double ? (double)cur : 15.5;
            sz = Math.Max(11, Math.Min(36, sz + delta));
            _editorBodyBox.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, sz);
            MarkDirty();
        }

        private void ApplyTextColor(string hex) { _editorBodyBox.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, UiTheme.B(hex)); MarkDirty(); }

        private void InsertBlockSnippet(string text)
        {
            _editorBodyBox.CaretPosition.InsertTextInRun(text);
            UpdateBodyPlaceholder();
            MarkDirty();
        }

        // ====== Note Actions ======
        private void CreateNewNote()
        {
            FlushActiveNoteIfDirty();
            if (_selectedFolderId == "hidden" && !_vaultUnlocked) { PromptUnlockOrSetupVault(); return; }
            string targetFolder = (_selectedFolderId == "all" || _selectedFolderId == "hidden" || _selectedFolderId == "trash") ? "personal" : _selectedFolderId;
            NoteItem n = new NoteItem { FolderId = targetFolder, ThemeId = "graphite", Title = "", BodyText = "" };
            if (_selectedFolderId == "hidden" && _vaultUnlocked && _vaultKey != null)
                _storage.SaveNoteEncrypted(n, new NotePayload(), _vaultKey);
            _store.Notes.Insert(0, n);
            _selectedNoteId = n.Id;
            if (_selectedFolderId == "trash") _selectedFolderId = "all";
            SaveStoreAndMaybeSync();
            RefreshNotesView();
            _editorTitleBox.Focus();
            UiTheme.AnimateFadeSlide(_editorContentGrid, 8, 200);
        }

        private void ApplyThemeToActiveNote(string themeId)
        {
            NoteItem n = GetActiveNote();
            if (n == null) return;
            n.ThemeId = themeId;
            n.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
            SaveStoreAndMaybeSync();
            LoadActiveNoteIntoEditor();
            RefreshNotesList();
        }

        private void ShowMoveFolderMenu()
        {
            NoteItem n = GetActiveNote();
            if (n == null) return;
            ContextMenu cm = new ContextMenu();
            foreach (FolderItem f in _store.Folders)
            {
                FolderItem cap = f;
                MenuItem mi = new MenuItem { Header = cap.Icon + "  " + Loc.FolderDisplayName(cap.Id, cap.Name) };
                mi.Click += delegate
                {
                    n.FolderId = cap.Id;
                    n.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
                    SaveStoreAndMaybeSync();
                    RefreshNotesView();
                    ShowToast(Loc.T("Перенесено в: ", "Moved to: ") + Loc.FolderDisplayName(cap.Id, cap.Name), cap.ColorHex);
                };
                cm.Items.Add(mi);
            }
            cm.PlacementTarget = _btnFolderMove;
            cm.IsOpen = true;
        }

        private void TogglePinActiveNote()
        {
            NoteItem n = GetActiveNote();
            if (n == null) return;
            n.IsPinned = !n.IsPinned;
            SaveStoreAndMaybeSync();
            _btnPinNote.Foreground = UiTheme.B(n.IsPinned ? "#FF9F0A" : "#B0FFFFFF");
            RefreshNotesList();
            ShowToast(n.IsPinned ? Loc.T("Заметка закреплена", "Note pinned") : Loc.T("Откреплено", "Unpinned"), "#FF9F0A");
        }

        private void OpenReminderForActiveNote()
        {
            NoteItem n = GetActiveNote();
            if (n == null) return;
            ReminderDialog rd = new ReminderDialog(this, n.ReminderLocal, n.ReminderRepeat);
            if (rd.ShowDialog() == true)
            {
                if (rd.ClearRequested) { n.ReminderUtcTicks = null; n.ReminderRepeat = "none"; n.ReminderNotified = false; ShowToast(Loc.T("Напоминание удалено", "Reminder removed"), "#0A84FF"); }
                else { n.ReminderUtcTicks = rd.SelectedLocalDateTime.Value.ToUniversalTime().Ticks; n.ReminderRepeat = rd.SelectedRepeat; n.ReminderNotified = false; ShowToast(Loc.T("Напоминание: ", "Reminder: ") + Loc.FormatReminder(rd.SelectedLocalDateTime.Value), "#FF9F0A"); }
                SaveStoreAndMaybeSync();
                RefreshNotesList();
                UpdateEditorMeta();
                _btnRemindNote.Foreground = UiTheme.B(n.ReminderLocal.HasValue ? "#FF9F0A" : "#B0FFFFFF");
            }
        }

        private void PromptUnlockOrSetupVault()
        {
            if (!_store.Vault.IsConfigured)
            {
                VaultPasswordDialog dlg = new VaultPasswordDialog(this, VaultPasswordDialog.Mode.Setup, _store.Vault);
                if (dlg.ShowDialog() == true)
                {
                    _store.Vault = CryptoVault.CreateConfig(dlg.ResultPassword);
                    _vaultKey = CryptoVault.DeriveSessionKey(_store.Vault, dlg.ResultPassword);
                    _vaultUnlocked = true;
                    SaveStoreAndMaybeSync();
                    RefreshNotesView();
                    ShowToast(Loc.T("Сейф AES-256 создан и открыт ✓", "AES-256 Vault created & unlocked ✓"), "#30D158");
                }
            }
            else
            {
                VaultPasswordDialog dlg = new VaultPasswordDialog(this, VaultPasswordDialog.Mode.Unlock, _store.Vault);
                if (dlg.ShowDialog() == true)
                {
                    _vaultKey = CryptoVault.DeriveSessionKey(_store.Vault, dlg.ResultPassword);
                    _vaultUnlocked = true;
                    List<NoteItem> hidden = _store.Notes.Where(x => x.IsHidden && !x.IsTrashed).ToList();
                    if (hidden.Count > 0) _selectedNoteId = hidden[0].Id;
                    RefreshNotesView();
                    ShowToast(Loc.T("Сейф открыт", "Vault unlocked"), "#BF5AF2");
                }
            }
        }

        private void LockVault(bool showToast)
        {
            if (_vaultUnlocked && _selectedFolderId == "hidden") FlushActiveNoteIfDirty();
            _vaultUnlocked = false;
            if (_vaultKey != null) { Array.Clear(_vaultKey, 0, _vaultKey.Length); _vaultKey = null; }
            _activePayload = null;
            if (_selectedFolderId == "hidden") _selectedNoteId = null;
            RefreshNotesView();
            if (showToast) ShowToast(Loc.T("Сейф заблокирован 🔒", "Vault locked 🔒"), "#BF5AF2");
        }

        private void ToggleHideActiveNote()
        {
            NoteItem n = GetActiveNote();
            if (n == null) return;
            FlushActiveNoteIfDirty();
            if (!n.IsHidden)
            {
                if (!_store.Vault.IsConfigured || !_vaultUnlocked) { PromptUnlockOrSetupVault(); if (!_vaultUnlocked) return; }
                _storage.SaveNoteEncrypted(n, _storage.ExtractPayload(n), _vaultKey);
                SaveStoreAndMaybeSync();
                ShowToast(Loc.T("Заметка скрыта и зашифрована AES-256 🔒", "Note hidden & AES-256 encrypted 🔒"), "#BF5AF2");
                if (_selectedFolderId != "hidden") _selectedNoteId = null;
                RefreshNotesView();
            }
            else
            {
                if (!_vaultUnlocked) return;
                _storage.UnhideNote(n, _vaultKey);
                SaveStoreAndMaybeSync();
                ShowToast(Loc.T("Заметка возвращена из сейфа", "Note restored from vault"), "#30D158");
                RefreshNotesView();
            }
        }

        private void TrashOrRestoreActiveNote()
        {
            NoteItem n = GetActiveNote();
            if (n == null) return;
            if (n.IsTrashed)
            {
                n.IsTrashed = false; n.TrashedUtcTicks = null;
                SaveStoreAndMaybeSync(); RefreshNotesView();
                ShowToast(Loc.T("Заметка восстановлена", "Note restored"), "#30D158");
            }
            else
            {
                n.IsTrashed = true; n.TrashedUtcTicks = DateTime.UtcNow.Ticks; _selectedNoteId = null;
                SaveStoreAndMaybeSync(); RefreshNotesView();
                ShowToast(Loc.T("Перемещено в корзину", "Moved to Trash"), "#FF453A");
            }
        }

        private void UpdateBatchBar()
        {
            _batchBar.Visibility = _selectMode ? Visibility.Visible : Visibility.Collapsed;
            _batchCountLbl.Text = string.Format(Loc.T("Выбрано: {0}", "Selected: {0}"), _selectedNoteIds.Count);
        }

        private void BatchPin()
        {
            foreach (NoteItem n in _store.Notes.Where(x => _selectedNoteIds.Contains(x.Id))) n.IsPinned = !n.IsPinned;
            SaveStoreAndMaybeSync(); _selectMode = false; _selectedNoteIds.Clear(); RefreshNotesView();
        }

        private void BatchHideOrUnhide()
        {
            if (!_vaultUnlocked) { PromptUnlockOrSetupVault(); if (!_vaultUnlocked) return; }
            foreach (NoteItem n in _store.Notes.Where(x => _selectedNoteIds.Contains(x.Id)).ToList())
            {
                if (!n.IsHidden) _storage.SaveNoteEncrypted(n, _storage.ExtractPayload(n), _vaultKey);
                else _storage.UnhideNote(n, _vaultKey);
            }
            SaveStoreAndMaybeSync(); _selectMode = false; _selectedNoteIds.Clear(); _selectedNoteId = null; RefreshNotesView();
        }

        private void BatchTrash()
        {
            foreach (NoteItem n in _store.Notes.Where(x => _selectedNoteIds.Contains(x.Id))) n.IsTrashed = true;
            SaveStoreAndMaybeSync(); _selectMode = false; _selectedNoteIds.Clear(); _selectedNoteId = null; RefreshNotesView();
            ShowToast(Loc.T("Перемещено в корзину", "Moved to Trash"), "#FF453A");
        }

        // ====== Tasks Refresh ======
        private void RefreshTasksView()
        {
            _activeTasksHost.Children.Clear();
            _completedTasksHost.Children.Clear();
            List<TaskItem> active = _store.Tasks.Where(t => !t.IsCompleted).OrderByDescending(t => t.Priority).ThenByDescending(t => t.CreatedUtcTicks).ToList();
            List<TaskItem> done = _store.Tasks.Where(t => t.IsCompleted).OrderByDescending(t => t.CreatedUtcTicks).ToList();
            if (active.Count == 0)
            {
                _activeTasksHost.Children.Add(new Border
                {
                    Background = UiTheme.B("#10FFFFFF"), CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 26, 20, 26),
                    Child = new TextBlock { Text = Loc.T("Все задачи выполнены! ✨", "All caught up! ✨"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 14.5, HorizontalAlignment = HorizontalAlignment.Center }
                });
            }
            foreach (TaskItem t in active) _activeTasksHost.Children.Add(MakeTaskRow(t));
            foreach (TaskItem t in done) _completedTasksHost.Children.Add(MakeTaskRow(t));
        }

        private Border MakeTaskRow(TaskItem t)
        {
            string prioHex = t.Priority == 2 ? "#FF453A" : (t.Priority == 1 ? "#FF9F0A" : "#0A84FF");
            Border card = new Border
            {
                Background = UiTheme.B(t.IsCompleted ? "#10FFFFFF" : "#181C2234"),
                BorderBrush = UiTheme.B(t.IsCompleted ? "#14FFFFFF" : "#26FFFFFF"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 13, 14, 13), Margin = new Thickness(0, 0, 0, 9)
            };
            DockPanel row = new DockPanel();
            Border cb = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = t.IsCompleted ? UiTheme.B("#30D158") : Brushes.Transparent,
                BorderBrush = UiTheme.B(t.IsCompleted ? "#30D158" : prioHex), BorderThickness = new Thickness(2),
                Child = t.IsCompleted ? new TextBlock { Text = "✓", Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null
            };
            cb.MouseLeftButtonDown += delegate { t.IsCompleted = !t.IsCompleted; SaveStoreAndMaybeSync(); RefreshTasksView(); };
            DockPanel.SetDock(cb, Dock.Left); row.Children.Add(cb);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button remBtn = UiTheme.MakeFlatIconButton("⏰", Loc.T("Изменить напоминание", "Edit reminder"), 32, 14.5);
            remBtn.Foreground = UiTheme.B(t.DueLocal.HasValue ? "#FF9F0A" : "#80FFFFFF");
            remBtn.Click += delegate
            {
                ReminderDialog rd = new ReminderDialog(this, t.DueLocal, t.Repeat);
                if (rd.ShowDialog() == true)
                {
                    if (rd.ClearRequested) { t.DueUtcTicks = null; t.Repeat = "none"; t.ReminderNotified = false; }
                    else { t.DueUtcTicks = rd.SelectedLocalDateTime.Value.ToUniversalTime().Ticks; t.Repeat = rd.SelectedRepeat; t.ReminderNotified = false; }
                    SaveStoreAndMaybeSync(); RefreshTasksView();
                }
            };
            Button delBtn = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить задачу", "Delete task"), 32, 17);
            delBtn.Click += delegate { _store.Tasks.Remove(t); SaveStoreAndMaybeSync(); RefreshTasksView(); };
            right.Children.Add(remBtn); right.Children.Add(delBtn);
            DockPanel.SetDock(right, Dock.Right); row.Children.Add(right);

            StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock { Text = t.Text, Foreground = UiTheme.B(t.IsCompleted ? "#60FFFFFF" : "#F5F5F7"), FontSize = 14.8, FontWeight = FontWeights.Medium, TextDecorations = t.IsCompleted ? TextDecorations.Strikethrough : null, TextWrapping = TextWrapping.Wrap });
            if (t.DueLocal.HasValue)
            {
                bool overdue = !t.IsCompleted && t.DueLocal.Value < DateTime.Now;
                string rep = t.Repeat != "none" ? " · " + Loc.RepeatLabel(t.Repeat) : "";
                mid.Children.Add(new TextBlock { Text = "⏰ " + Loc.FormatReminder(t.DueLocal.Value) + rep, Foreground = UiTheme.B(overdue ? "#FF6961" : "#FF9F0A"), FontSize = 12, Margin = new Thickness(0, 3, 0, 0) });
            }
            row.Children.Add(mid);
            card.Child = row;
            return card;
        }

        // ====== Dialogs ======
        private void OpenTransferDialog()
        {
            FlushActiveNoteIfDirty();
            NoteItem active = GetActiveNote();
            FolderItem f = active != null ? _store.Folders.FirstOrDefault(x => x.Id == active.FolderId) : null;
            string fn = f != null ? Loc.FolderDisplayName(f.Id, f.Name) : Loc.T("Личное", "Personal");
            TransferBackupDialog dlg = new TransferBackupDialog(
                this, _storage, _store, _settings, active, _activePayload, fn,
                delegate(string msg) { ShowToast(msg, "#0A84FF"); },
                delegate { RefreshAll(); });
            dlg.ShowDialog();
        }

        private void OpenSettingsDialog()
        {
            FlushActiveNoteIfDirty();
            SettingsAboutDialog dlg = new SettingsAboutDialog(
                this, _storage, _settings,
                delegate { Topmost = _settings.topMost; RebuildLocalizedUi(); },
                delegate
                {
                    if (!_store.Vault.IsConfigured) PromptUnlockOrSetupVault();
                    else
                    {
                        VaultPasswordDialog ch = new VaultPasswordDialog(this, VaultPasswordDialog.Mode.Change, _store.Vault);
                        if (ch.ShowDialog() == true)
                        {
                            byte[] oldKey = CryptoVault.DeriveSessionKey(_store.Vault, ch.ResultOldPassword);
                            VaultConfig newCfg = CryptoVault.CreateConfig(ch.ResultPassword);
                            byte[] realNewKey = CryptoVault.DeriveSessionKey(newCfg, ch.ResultPassword);
                            _storage.ReencryptVault(_store, oldKey, realNewKey, ch.ResultPassword);
                            _store.Vault = newCfg;
                            _vaultKey = realNewKey;
                            _vaultUnlocked = true;
                            SaveStoreAndMaybeSync();
                            ShowToast(Loc.T("Пароль сейфа обновлён, все заметки перешифрованы ✓", "Vault password updated & notes re-encrypted ✓"), "#30D158");
                        }
                    }
                },
                delegate(string msg) { ShowToast(msg, "#FF9F0A"); });
            dlg.ShowDialog();
        }

        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnWindowDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            List<string> imgs = new List<string>();
            int importedNotes = 0;
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".webp" || ext == ".bmp" || ext == ".gif") imgs.Add(f);
                else if (ext == ".txt" || ext == ".md") { NoteItem ni = _storage.ImportTextFile(f, _selectedFolderId); _store.Notes.Insert(0, ni); _selectedNoteId = ni.Id; importedNotes++; }
            }
            if (imgs.Count > 0) AddImageFilesToActiveNote(imgs.ToArray());
            if (importedNotes > 0) { SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(string.Format(Loc.T("Импортировано заметок: {0}", "Imported notes: {0}"), importedNotes), "#30D158"); }
        }

        private void BindGlobalShortcuts()
        {
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (Keyboard.Modifiers == ModifierKeys.Control)
                {
                    if (e.Key == Key.N) { e.Handled = true; CreateNewNote(); }
                    else if (e.Key == Key.K || e.Key == Key.F) { e.Handled = true; if (_activeTab != "notes") RebuildToNotesTab(); _searchBox.Focus(); _searchBox.SelectAll(); }
                    else if (e.Key == Key.S) { e.Handled = true; FlushActiveNoteIfDirty(); ShowToast(Loc.T("Сохранено ✓", "Saved ✓"), "#30D158"); }
                    else if (e.Key == Key.D1) { e.Handled = true; if (_activeTab != "notes") RebuildToNotesTab(); }
                    else if (e.Key == Key.D2) { e.Handled = true; if (_activeTab != "tasks") RebuildLocalizedOrSwitchToTasks(); }
                }
                else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.H)
                {
                    e.Handled = true;
                    if (_vaultUnlocked) LockVault(true);
                    else SelectFolder("hidden");
                }
            };
        }

        private void SetupTimers()
        {
            _autosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _autosaveTimer.Tick += delegate { FlushActiveNoteIfDirty(); };

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2600) };
            _toastTimer.Tick += delegate { _toastTimer.Stop(); _toastBorder.Visibility = Visibility.Collapsed; };

            _reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _reminderTimer.Tick += delegate { CheckDueReminders(); };
            if (!_demoMode) _reminderTimer.Start();
        }

        private void CheckDueReminders()
        {
            DateTime nowUtc = DateTime.UtcNow;
            bool changed = false;
            foreach (NoteItem n in _store.Notes)
            {
                if (n.IsTrashed || !n.ReminderUtcTicks.HasValue || n.ReminderNotified) continue;
                DateTime due = new DateTime(n.ReminderUtcTicks.Value, DateTimeKind.Utc);
                if (due <= nowUtc)
                {
                    string title = n.IsHidden ? Loc.T("Скрытое напоминание", "Hidden Reminder") : (string.IsNullOrEmpty(n.Title) ? Loc.T("Напоминание LumiNote", "LumiNote Reminder") : n.Title);
                    NotifyReminder(title, Loc.T("Нажмите на LumiNote, чтобы открыть заметку", "Open LumiNote to view note"));
                    DateTime? next = ComputeNextRepeat(due.ToLocalTime(), n.ReminderRepeat);
                    if (next.HasValue) { n.ReminderUtcTicks = next.Value.ToUniversalTime().Ticks; n.ReminderNotified = false; }
                    else n.ReminderNotified = true;
                    changed = true;
                }
            }
            foreach (TaskItem t in _store.Tasks)
            {
                if (t.IsCompleted || !t.DueUtcTicks.HasValue || t.ReminderNotified) continue;
                DateTime due = new DateTime(t.DueUtcTicks.Value, DateTimeKind.Utc);
                if (due <= nowUtc)
                {
                    NotifyReminder(Loc.T("Задача: ", "Task: ") + t.Text, Loc.T("Пора выполнить запланированную задачу", "Scheduled task is due now"));
                    DateTime? next = ComputeNextRepeat(due.ToLocalTime(), t.Repeat);
                    if (next.HasValue) { t.DueUtcTicks = next.Value.ToUniversalTime().Ticks; t.ReminderNotified = false; }
                    else t.ReminderNotified = true;
                    changed = true;
                }
            }
            if (changed) { SaveStoreAndMaybeSync(); RefreshTasksView(); }
        }

        private static DateTime? ComputeNextRepeat(DateTime fromLocal, string repeat)
        {
            if (repeat == "daily") return fromLocal.AddDays(1);
            if (repeat == "weekly") return fromLocal.AddDays(7);
            if (repeat == "monthly") return fromLocal.AddMonths(1);
            if (repeat == "weekdays")
            {
                DateTime d = fromLocal.AddDays(1);
                while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1);
                return d;
            }
            return null;
        }

        private void NotifyReminder(string title, string body)
        {
            ShowToast("⏰ " + title, "#FF9F0A");
            if (_trayIcon != null) { try { _trayIcon.ShowBalloonTip(6000, title, body, System.Windows.Forms.ToolTipIcon.Info); } catch { } }
        }

        private void SetupTray()
        {
            try
            {
                _trayIcon = new System.Windows.Forms.NotifyIcon();
                using (Stream icoStream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
                {
                    if (icoStream != null) _trayIcon.Icon = new System.Drawing.Icon(icoStream);
                }
                if (_trayIcon.Icon == null)
                {
                    string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icon.ico");
                    if (!File.Exists(icoPath)) icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "build", "icon.ico");
                    if (File.Exists(icoPath)) _trayIcon.Icon = new System.Drawing.Icon(icoPath);
                    else _trayIcon.Icon = System.Drawing.SystemIcons.Application;
                }
                _trayIcon.Text = "LumiNote";
                _trayIcon.Visible = true;
                _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
                System.Windows.Forms.ContextMenuStrip cm = new System.Windows.Forms.ContextMenuStrip();
                cm.Items.Add(Loc.T("Открыть LumiNote", "Open LumiNote"), null, delegate { RestoreFromTray(); });
                cm.Items.Add(Loc.T("Новая заметка", "New Note"), null, delegate { RestoreFromTray(); CreateNewNote(); });
                cm.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                cm.Items.Add(Loc.T("Выход", "Exit"), null, delegate { _isExiting = true; Close(); });
                _trayIcon.ContextMenuStrip = cm;
            }
            catch { }
        }

        private void RestoreFromTray() { Show(); WindowState = WindowState.Normal; Activate(); }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            FlushActiveNoteIfDirty();
            if (_soundPlayer != null) { try { _soundPlayer.Stop(); _soundPlayer.Dispose(); } catch { } _soundPlayer = null; }
            if (!_demoMode && !_isExiting && _settings.minimizeToTray && _trayIcon != null)
            {
                e.Cancel = true; Hide();
                if (_settings.autoLockVault && _vaultUnlocked) LockVault(false);
                return;
            }
            if (!_demoMode) _storage.SaveSettings(_settings);
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
        }

        private static string RuNoteWord(int n)
        {
            int m100 = Math.Abs(n) % 100;
            int m10 = m100 % 10;
            if (m100 >= 11 && m100 <= 14) return "заметок";
            if (m10 == 1) return "заметка";
            if (m10 >= 2 && m10 <= 4) return "заметки";
            return "заметок";
        }
    }
}
