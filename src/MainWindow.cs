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
        private readonly string _updatedFromVersion;

        // State
        private string _activeTab = "notes"; // notes | tasks
        private string _selectedFolderId = "all";
        private string _selectedNoteId = null;
        private string _searchQuery = "";
        private bool _selectMode = false;
        private readonly HashSet<string> _selectedNoteIds = new HashSet<string>();
        private bool _vaultUnlocked = false;
        private byte[] _vaultKey = null;
        private bool _showCompletedTasks = true;
        private bool _showFormatSheet = false;
        private bool _showSkinSheet = false;
        private bool _isExiting = false;
        private bool _suppressEditorEvents = false;
        private bool _isDirty = false;
        private int _newTaskPriority = 0;
        private DateTime? _newTaskDueLocal = null;
        private string _newTaskRepeat = "none";
        private NotePayload _activePayload = null;
        private SoundPlayer _soundPlayer = null;
        private string _playingAudioId = null;
        private bool _firstListRender = true;

        // Timers & Tray
        private DispatcherTimer _autosaveTimer;
        private DispatcherTimer _reminderTimer;
        private DispatcherTimer _toastTimer;
        private System.Windows.Forms.NotifyIcon _trayIcon;

        // Layout hosts
        private FunnelWindowAnimator _funnel;
        private bool _isMaximized = false;
        private Rect _restoreBounds;
        private Grid _outerGrid;
        private Border _rootBorder;
        private DockPanel _mainLayout;
        private Border _headerBar;
        private Border _tabIndicator;
        private Grid _contentArea;
        private Grid _notesSplitView;
        private Grid _tasksView;
        private Border _toastBorder;
        private TextBlock _toastText;
        private Border _toastDot;

        // Notes pane
        private TextBox _searchBox;
        private TextBlock _folderHeadingText;
        private ScrollViewer _folderScroll;
        private Border _folderFadeLeft;
        private Border _folderFadeRight;
        private double _folderScrollTarget;
        private bool _folderScrollAnimating;
        private long _folderScrollLastTicks;
        private EventHandler _folderScrollTick;
        private StackPanel _folderStrip;
        private ScrollViewer _notesScroll;
        private Panel _notesListHost;
        private TextBlock _notesCountLbl;
        private Border _batchBar;
        private TextBlock _batchCountLbl;
        private Button _btnGridView;
        private Button _btnListView;

        // Editor pane
        private Border _editorCard;
        private ScrollViewer _editorScroll;
        private Border _trashBanner;
        private TextBox _editorTitleBox;
        private TextBlock _editorTitlePlaceholder;
        private RichTextBox _editorBodyBox;
        private TextBlock _editorBodyPlaceholder;
        private TextBlock _editorMetaLbl;
        private WrapPanel _tagsStrip;
        private StackPanel _checklistHost;
        private TextBlock _checklistBadge;
        private Border _checklistSection;
        private StackPanel _mindMapHost;
        private Border _mindMapSection;
        private StackPanel _audioHost;
        private Border _audioSection;
        private WrapPanel _mediaStrip;
        private Border _formatPopover;
        private Border _skinPopover;
        private Border _editorEmptyState;
        private Grid _editorContentGrid;
        private Button _btnPinNote;
        private Button _btnFolderMove;
        private Button _btnMoreMenu;
        private Button _btnToolAa;
        private Button _btnToolSkin;
        private StackPanel _skinDotsRow;

        // Tasks
        private TextBox _newTaskBox;
        private StackPanel _activeTasksHost;
        private StackPanel _completedTasksHost;
        private TextBlock _activeTasksTitle;
        private Button _toggleCompBtn;
        private Button _newTaskRemBtn;
        private List<Button> _prioButtons = new List<Button>();

        public MainWindow(StorageService storage, AppDataStore store, AppSettings settings, bool demoMode, string updatedFromVersion)
        {
            _storage = storage;
            _store = store;
            _settings = settings;
            _demoMode = demoMode;
            _updatedFromVersion = updatedFromVersion;
            UiTheme.IsLight = string.Equals(settings.theme, "light", StringComparison.OrdinalIgnoreCase);

            Title = "LumiNote";
            Width = settings.windowWidth >= 980 ? settings.windowWidth : 1280;
            Height = settings.windowHeight >= 640 ? settings.windowHeight : 800;
            MinWidth = 920;
            MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            Background = UiTheme.B(UiTheme.BgBase);
            Topmost = settings.topMost;
            AllowDrop = true;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = UiTheme.AppFont();
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            BitmapImage appIcon = UiTheme.LoadAppIcon();
            if (appIcon != null) Icon = appIcon;

            UiTheme.ApplySlimScrollbars(Resources);

            WindowChrome wc = new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(16) };
            WindowChrome.SetWindowChrome(this, wc);

            NoteItem firstVisible = _store.Notes.FirstOrDefault(n => !n.IsHidden && !n.IsTrashed);
            if (firstVisible != null) _selectedNoteId = firstVisible.Id;

            BuildShell();
            SetupTimers();
            if (!demoMode) SyncTrayIcon();
            BindGlobalShortcuts();

            Loaded += delegate
            {
                Win32Helper.ApplyModernChrome(this, !UiTheme.IsLight);
                RefreshAll();
                UpdateLayout();
                TelemetryClient.SetContextProvider(CollectTelemetryContext);
                if (!_demoMode && _settings.telemetryEnabled)
                    TelemetryClient.TrackEventAsync("start", "app_start", null, 0, true, null);

                Action afterOpen = delegate
                {
                    if (!_demoMode && !_settings.telemetryPromptShown)
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isExiting || !IsVisible) return;
                            TelemetryConsentDialog dlg = new TelemetryConsentDialog(this);
                            dlg.ShowDialog();
                            string nextId;
                            TelemetryClient.SetEnabled(dlg.OptInEnabled, out nextId);
                            _settings.telemetryEnabled = dlg.OptInEnabled;
                            _settings.telemetryPromptShown = true;
                            _settings.telemetryInstallId = nextId;
                            _storage.SaveSettings(_settings);
                            if (dlg.OptInEnabled)
                            {
                                TelemetryClient.RecordAction("telemetry_opt_in", true, 0, "first_run");
                                TelemetryClient.TrackEventAsync("start", "first_run_opt_in", null, 0, true, null);
                            }
                        }, DispatcherPriority.ApplicationIdle);
                    }
                };

                if (!_demoMode && _funnel != null) _funnel.PlayOpen(380);
                afterOpen();
                if (!_demoMode && !string.IsNullOrEmpty(_updatedFromVersion))
                {
                    ShowToast(string.Format(Loc.T("LumiNote обновлён до v{0} ✓", "LumiNote updated to v{0} ✓"), AppMeta.Version));
                }
            };
            Closed += delegate
            {
                CleanupTimersAndHandles();
                if (Application.Current != null)
                {
                    try { Application.Current.Shutdown(0); } catch { }
                }
            };
            StateChanged += delegate
            {
                if (WindowState == WindowState.Minimized && _settings.autoLockVault && _vaultUnlocked)
                    LockVault(false);
            };
            SizeChanged += delegate
            {
                if (!_demoMode && !_isMaximized && WindowState == WindowState.Normal)
                {
                    _settings.windowWidth = ActualWidth;
                    _settings.windowHeight = ActualHeight;
                }
            };
            Closing += OnWindowClosing;
            DragOver += OnWindowDragOver;
            Drop += OnWindowDrop;
        }

        private void ToggleMaximizeWorkArea()
        {
            Rect work = FunnelWindowAnimator.GetCurrentMonitorWorkArea(this);
            if (!_isMaximized)
            {
                _restoreBounds = new Rect(Left, Top, ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height);
                _isMaximized = true;
                _rootBorder.CornerRadius = new CornerRadius(0);
                _rootBorder.BorderThickness = new Thickness(0);
                Left = work.Left;
                Top = work.Top;
                Width = work.Width;
                Height = work.Height;
            }
            else
            {
                _isMaximized = false;
                _rootBorder.CornerRadius = new CornerRadius(16);
                _rootBorder.BorderThickness = new Thickness(1);
                if (_restoreBounds.Width >= MinWidth && _restoreBounds.Height >= MinHeight)
                {
                    Left = _restoreBounds.Left;
                    Top = _restoreBounds.Top;
                    Width = _restoreBounds.Width;
                    Height = _restoreBounds.Height;
                }
            }
        }

        private void MinimizeSmooth()
        {
            if (_funnel != null) _funnel.AnimateMinimize(380);
            else WindowState = WindowState.Minimized;
        }

        private void RequestCloseSmooth()
        {
            FlushActiveNoteIfDirty();
            if (!_demoMode && !_isExiting && _settings.minimizeToTray && _trayIcon != null)
            {
                if (_funnel != null)
                {
                    _funnel.AnimateHide(delegate
                    {
                        Hide();
                        if (_settings.autoLockVault && _vaultUnlocked) LockVault(false);
                    });
                }
                else
                {
                    Hide();
                    if (_settings.autoLockVault && _vaultUnlocked) LockVault(false);
                }
                return;
            }
            if (_funnel != null) _funnel.AnimateClose();
            else Close();
        }

        private void BuildShell()
        {
            _rootBorder = new Border
            {
                Background = UiTheme.B(UiTheme.BgBase),
                BorderBrush = UiTheme.MakeSpecularBorder(),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                ClipToBounds = true
            };
            _funnel = new FunnelWindowAnimator(this, _rootBorder);

            _outerGrid = new Grid();
            _mainLayout = new DockPanel();
            BuildHeader();
            DockPanel.SetDock(_headerBar, Dock.Top);
            _mainLayout.Children.Add(_headerBar);

            _contentArea = new Grid { Margin = new Thickness(16, 12, 16, 16) };
            BuildNotesSplitView();
            BuildTasksView();
            _contentArea.Children.Add(_notesSplitView);
            _contentArea.Children.Add(_tasksView);
            _mainLayout.Children.Add(_contentArea);

            _outerGrid.Children.Add(_mainLayout);

            BuildToastHud();
            _outerGrid.Children.Add(_toastBorder);

            _rootBorder.Child = _outerGrid;
            Content = _rootBorder;
        }

        private void RebuildUiPreservingState()
        {
            FlushActiveNoteIfDirty();
            StopFolderScrollAnimation();
            Background = UiTheme.B(UiTheme.BgBase);
            _rootBorder.Background = UiTheme.B(UiTheme.BgBase);
            _rootBorder.BorderBrush = UiTheme.MakeSpecularBorder();
            UiTheme.ApplySlimScrollbars(Resources);
            Win32Helper.ApplyModernChrome(this, !UiTheme.IsLight);

            _mainLayout.Children.Clear();
            BuildHeader();
            DockPanel.SetDock(_headerBar, Dock.Top);
            _mainLayout.Children.Add(_headerBar);

            _contentArea = new Grid { Margin = new Thickness(16, 12, 16, 16) };
            BuildNotesSplitView();
            BuildTasksView();
            _contentArea.Children.Add(_notesSplitView);
            _contentArea.Children.Add(_tasksView);
            _mainLayout.Children.Add(_contentArea);

            _toastBorder.Background = UiTheme.B(UiTheme.IsLight ? "#F8FFFFFF" : "#F2242428");
            _toastBorder.BorderBrush = UiTheme.B(UiTheme.BorderStrong);
            _toastText.Foreground = UiTheme.B(UiTheme.TextPrimary);

            _firstListRender = false;
            RefreshAll();
        }

        private void BuildHeader()
        {
            _headerBar = new Border
            {
                Height = 56,
                Padding = new Thickness(18, 0, 12, 0),
                Background = UiTheme.B(UiTheme.IsLight ? "#F7F7F9" : "#151518"),
                BorderBrush = UiTheme.B(UiTheme.Divider),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            FunnelWindowAnimator.AttachNativeDrag(this, _headerBar, delegate { ToggleMaximizeWorkArea(); });

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // LEFT: LumiNote icon + title + Always-on-top pin
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            BitmapImage ico = UiTheme.LoadAppIcon();
            if (ico != null)
            {
                Image mini = new Image { Source = ico, Width = 24, Height = 24, Margin = new Thickness(0, 0, 9, 0) };
                RenderOptions.SetBitmapScalingMode(mini, BitmapScalingMode.HighQuality);
                left.Children.Add(mini);
            }
            left.Children.Add(new TextBlock
            {
                Text = "LumiNote", Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 15.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center
            });

            Button pinWinBtn = UiTheme.MakeFlatIconButton("📌", Loc.T("Поверх всех окон", "Always on top"), 30, 13);
            pinWinBtn.Margin = new Thickness(8, 0, 0, 0);
            pinWinBtn.Foreground = UiTheme.B(_settings.topMost ? UiTheme.AccentText : UiTheme.TextMuted);
            pinWinBtn.Click += delegate
            {
                _settings.topMost = !_settings.topMost;
                Topmost = _settings.topMost;
                pinWinBtn.Foreground = UiTheme.B(_settings.topMost ? UiTheme.AccentText : UiTheme.TextMuted);
                _storage.SaveSettings(_settings);
                ShowToast(_settings.topMost ? Loc.T("Окно закреплено поверх всех", "Pinned always on top") : Loc.T("Закрепление снято", "Unpinned"));
            };
            left.Children.Add(pinWinBtn);
            Grid.SetColumn(left, 0); row.Children.Add(left);

            // CENTER: Clean 2-tab switch with spring amber bar
            Grid tabHost = new Grid { Width = 228, Height = 56, VerticalAlignment = VerticalAlignment.Center };
            tabHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tabHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button tabNotes = MakeTopTabButton(Loc.T("Заметки", "Notes"), _activeTab == "notes");
            Button tabTasks = MakeTopTabButton(Loc.T("Задачи", "Tasks"), _activeTab == "tasks");
            tabNotes.Click += delegate { SwitchTab("notes", tabNotes, tabTasks); };
            tabTasks.Click += delegate { SwitchTab("tasks", tabNotes, tabTasks); };
            Grid.SetColumn(tabNotes, 0); Grid.SetColumn(tabTasks, 1);
            tabHost.Children.Add(tabNotes); tabHost.Children.Add(tabTasks);

            _tabIndicator = new Border
            {
                Width = 42, Height = 3, CornerRadius = new CornerRadius(1.5),
                Background = UiTheme.B(UiTheme.AccentAmber),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(36, 0, 0, 4),
                RenderTransform = new TranslateTransform(_activeTab == "tasks" ? 114 : 0, 0)
            };
            Grid.SetColumnSpan(_tabIndicator, 2);
            tabHost.Children.Add(_tabIndicator);

            Grid.SetColumn(tabHost, 1); row.Children.Add(tabHost);

            // RIGHT: Theme toggle + Menu (with Language inside Settings) | Glass Circles (Min -> Max -> Close)
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            Button themeBtn = UiTheme.MakeFlatIconButton(UiTheme.IsLight ? "☾" : "☀", Loc.T("Светлая / тёмная тема", "Light / Dark theme"), 32, 15);
            themeBtn.Margin = new Thickness(0, 0, 4, 0);
            themeBtn.Click += delegate
            {
                _settings.theme = UiTheme.IsLight ? "dark" : "light";
                UiTheme.IsLight = _settings.theme == "light";
                _storage.SaveSettings(_settings);
                RebuildUiPreservingState();
                ShowToast(UiTheme.IsLight ? Loc.T("Светлая тема (бумага)", "Light paper theme") : Loc.T("Тёмная тема", "Dark theme"));
            };
            right.Children.Add(themeBtn);

            Button menuBtn = UiTheme.MakeFlatIconButton("⋮", Loc.T("Меню и настройки", "Menu & Settings"), 32, 17.5);
            menuBtn.Click += delegate { ShowAppMenu(menuBtn); };
            right.Children.Add(menuBtn);

            right.Children.Add(new Border
            {
                Width = 1, Height = 16, Margin = new Thickness(12, 0, 12, 0),
                Background = UiTheme.B(UiTheme.Divider), VerticalAlignment = VerticalAlignment.Center
            });

            right.Children.Add(UiTheme.MakeGlassCircleControls(
                this, true, true,
                delegate { MinimizeSmooth(); },
                delegate { ToggleMaximizeWorkArea(); },
                delegate { RequestCloseSmooth(); }));

            Grid.SetColumn(right, 2); row.Children.Add(right);
            _headerBar.Child = row;
        }

        private Button MakeTopTabButton(string label, bool active)
        {
            Button btn = new Button
            {
                Content = label,
                Foreground = UiTheme.B(active ? UiTheme.TextPrimary : UiTheme.TextMuted),
                FontSize = active ? 16 : 15,
                FontWeight = active ? FontWeights.Bold : FontWeights.Medium,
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

        private Dictionary<string, object> CollectTelemetryContext()
        {
            Dictionary<string, object> ctx = new Dictionary<string, object>();
            ctx["platform"] = "windows-wpf";
            ctx["tab"] = _activeTab;
            ctx["mode"] = _settings.viewMode;
            ctx["ui"] = (_settings.theme == "light" ? "light" : "dark") + " / " + Loc.CurrentLang;
            ctx["notes"] = _store.Notes.Count(n => !n.IsTrashed).ToString();
            ctx["groups"] = _store.Folders.Count.ToString();
            ctx["tasks"] = _store.Tasks.Count(t => !t.IsCompleted).ToString();
            ctx["vault"] = _store.Vault.IsConfigured ? (_vaultUnlocked ? "unlocked" : "locked") : "none";
            return ctx;
        }

        private void SwitchTab(string tab, Button tabNotes, Button tabTasks)
        {
            if (_activeTab == tab) return;
            FlushActiveNoteIfDirty();
            string prev = _activeTab;
            _activeTab = tab;
            TelemetryClient.RecordAction("tab_open", true, 0, prev + " -> " + tab);

            TranslateTransform tt = _tabIndicator.RenderTransform as TranslateTransform;
            if (tt != null)
                tt.BeginAnimation(TranslateTransform.XProperty, UiTheme.MakeSpring(null, tab == "tasks" ? 114 : 0, 310, 0.32));

            tabNotes.Foreground = UiTheme.B(tab == "notes" ? UiTheme.TextPrimary : UiTheme.TextMuted);
            tabNotes.FontWeight = tab == "notes" ? FontWeights.Bold : FontWeights.Medium;
            tabNotes.FontSize = tab == "notes" ? 16 : 15;

            tabTasks.Foreground = UiTheme.B(tab == "tasks" ? UiTheme.TextPrimary : UiTheme.TextMuted);
            tabTasks.FontWeight = tab == "tasks" ? FontWeights.Bold : FontWeights.Medium;
            tabTasks.FontSize = tab == "tasks" ? 16 : 15;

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

        private void ShowAppMenu(Button anchor)
        {
            ContextMenu cm = new ContextMenu();
            MenuItem tpl = new MenuItem { Header = Loc.T("📑  Шаблоны заметок", "📑  Note Templates") };
            tpl.Click += delegate { OpenTemplatesDialog(); };
            MenuItem tr = new MenuItem { Header = Loc.T("⇄  Перенос и бэкап (.zip)", "⇄  Transfer & Backup (.zip)") };
            tr.Click += delegate { OpenTransferDialog(); };
            MenuItem vault = new MenuItem { Header = _vaultUnlocked ? Loc.T("🔒  Заблокировать сейф", "🔒  Lock Hidden Vault") : Loc.T("🔐  Открыть сейф «Скрытые»", "🔐  Open Hidden Vault") };
            vault.Click += delegate
            {
                if (_vaultUnlocked) LockVault(true);
                else { if (_activeTab != "notes") { _activeTab = "notes"; RebuildUiPreservingState(); } SelectFolder("hidden"); }
            };
            MenuItem set = new MenuItem { Header = Loc.T("⚙  Настройки и обновления", "⚙  Settings & Updates") };
            set.Click += delegate { OpenSettingsDialog(); };
            cm.Items.Add(tpl); cm.Items.Add(tr); cm.Items.Add(vault); cm.Items.Add(set);
            cm.PlacementTarget = anchor; cm.IsOpen = true;
        }

        private void SwitchLanguage(string lang)
        {
            if (string.Equals(Loc.CurrentLang, lang, StringComparison.OrdinalIgnoreCase)) return;
            Loc.SetLang(lang);
            TelemetryClient.SetLang(lang);
            _settings.lang = lang;
            _storage.SaveSettings(_settings);
            TelemetryClient.RecordAction("lang_change", true, 0, lang);
            RebuildUiPreservingState();
            ShowToast(lang == "ru" ? "Язык: Русский" : "Language: English");
        }

        // ====== Clean Split Layout ======
        private void BuildNotesSplitView()
        {
            _notesSplitView = new Grid { Visibility = _activeTab == "notes" ? Visibility.Visible : Visibility.Collapsed };
            _notesSplitView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(436), MinWidth = 340, MaxWidth = 540 });
            _notesSplitView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            _notesSplitView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // LEFT COLUMN: Notes Feed
            Grid leftGrid = new Grid();
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Big folder heading + view icons
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Pill search bar
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Quiet folder strip
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2-col masonry cards + Amber FAB
            leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Batch bar

            // Row 0: Folder title dropdown + view toggle + multi-select
            DockPanel headRow = new DockPanel { Margin = new Thickness(4, 2, 2, 10) };
            StackPanel titleClick = new StackPanel { Orientation = Orientation.Horizontal, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            _folderHeadingText = new TextBlock
            {
                Text = Loc.T("Все заметки ▾", "All notes ▾"),
                Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 21, FontWeight = FontWeights.Bold
            };
            titleClick.Children.Add(_folderHeadingText);
            titleClick.MouseLeftButtonDown += delegate { ShowFolderSwitcherMenu(titleClick); };
            headRow.Children.Add(titleClick);

            StackPanel headIcons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _btnGridView = UiTheme.MakeFlatIconButton("▦", Loc.T("Сетка", "Grid view"), 32, 14);
            _btnListView = UiTheme.MakeFlatIconButton("☰", Loc.T("Список", "List view"), 32, 14);
            _btnGridView.Foreground = UiTheme.B(_settings.viewMode == "grid" ? UiTheme.AccentText : UiTheme.TextMuted);
            _btnListView.Foreground = UiTheme.B(_settings.viewMode == "list" ? UiTheme.AccentText : UiTheme.TextMuted);
            _btnGridView.Click += delegate { SetViewMode("grid"); };
            _btnListView.Click += delegate { SetViewMode("list"); };

            Button multiBtn = UiTheme.MakeFlatIconButton("☐", Loc.T("Выбрать несколько", "Select multiple"), 32, 14);
            multiBtn.Click += delegate { _selectMode = !_selectMode; if (!_selectMode) _selectedNoteIds.Clear(); RefreshNotesList(); UpdateBatchBar(); };

            Button sortBtn = UiTheme.MakeFlatIconButton("⇅", Loc.T("Сортировка", "Sort"), 32, 13.5);
            sortBtn.Click += delegate
            {
                _settings.sortMode = _settings.sortMode == "updated" ? "created" : (_settings.sortMode == "created" ? "title" : "updated");
                _storage.SaveSettings(_settings);
                ShowToast(Loc.T("Сортировка: ", "Sort: ") + (_settings.sortMode == "updated" ? Loc.T("по обновлению", "updated") : _settings.sortMode == "created" ? Loc.T("по созданию", "created") : Loc.T("по имени", "title")));
                RefreshNotesList();
            };
            headIcons.Children.Add(sortBtn);
            headIcons.Children.Add(multiBtn);
            headIcons.Children.Add(_btnGridView);
            headIcons.Children.Add(_btnListView);
            headRow.Children.Add(headIcons);
            Grid.SetRow(headRow, 0); leftGrid.Children.Add(headRow);

            // Row 1: Rounded pill search bar
            Grid searchWrap = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            _searchBox = UiTheme.MakeGlassTextBox(_searchQuery, 13.5, false);
            _searchBox.Height = 40;
            _searchBox.Padding = new Thickness(34, 0, 30, 0);
            _searchBox.TextChanged += delegate { _searchQuery = _searchBox.Text ?? ""; RefreshNotesList(); };
            _searchBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    string cmd = (_searchBox.Text ?? "").Trim().ToLowerInvariant();
                    if (cmd == "/sendlogs" || cmd == "/logs")
                    {
                        e.Handled = true;
                        _searchBox.Text = "";
                        ShowToast(Loc.T("Отправляем лог действий…", "Sending action log…"));
                        System.Threading.ThreadPool.QueueUserWorkItem(delegate
                        {
                            bool ok = TelemetryClient.SendActionLogNow("command_sendlogs");
                            Dispatcher.BeginInvoke((Action)delegate
                            {
                                ShowToast(ok ? Loc.T("Лог действий отправлен ✓", "Action log sent ✓") : Loc.T("Не удалось отправить лог", "Could not send action log"));
                            });
                        });
                    }
                }
            };
            TextBlock sIcon = new TextBlock { Text = "⌕", Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 17, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0), IsHitTestVisible = false };
            TextBlock sPh = new TextBlock { Text = Loc.T("Поиск заметок", "Search notes"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(35, 0, 0, 0), IsHitTestVisible = false };
            _searchBox.TextChanged += delegate { sPh.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed; };
            sPh.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Visible : Visibility.Collapsed;
            Button sClr = UiTheme.MakeFlatIconButton("×", Loc.T("Очистить", "Clear"), 26, 15);
            sClr.HorizontalAlignment = HorizontalAlignment.Right; sClr.Margin = new Thickness(0, 0, 6, 0);
            sClr.Click += delegate { _searchBox.Text = ""; _searchBox.Focus(); };
            searchWrap.Children.Add(_searchBox); searchWrap.Children.Add(sIcon); searchWrap.Children.Add(sPh); searchWrap.Children.Add(sClr);
            Grid.SetRow(searchWrap, 1); leftGrid.Children.Add(searchWrap);

            // Row 2: Mouse-wheel scrollable group strip + edge fades + pinned '+' button
            _notesCountLbl = new TextBlock { Visibility = Visibility.Collapsed };
            Grid folderRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid stripWrap = new Grid { ClipToBounds = true };
            _folderScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false,
                Background = Brushes.Transparent
            };
            _folderStrip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _folderScroll.Content = _folderStrip;
            _folderScroll.PreviewMouseWheel += OnFolderStripMouseWheel;
            _folderScroll.ScrollChanged += delegate { UpdateFolderStripFades(); };
            stripWrap.Children.Add(_folderScroll);

            Color fadeBg = UiTheme.BgBase;
            Color fadeZero = Color.FromArgb(0, fadeBg.R, fadeBg.G, fadeBg.B);
            LinearGradientBrush leftFadeBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            leftFadeBrush.GradientStops.Add(new GradientStop(fadeBg, 0.0));
            leftFadeBrush.GradientStops.Add(new GradientStop(fadeZero, 1.0));
            leftFadeBrush.Freeze();
            _folderFadeLeft = new Border
            {
                Width = 18, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false,
                Background = leftFadeBrush, Visibility = Visibility.Collapsed
            };

            LinearGradientBrush rightFadeBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            rightFadeBrush.GradientStops.Add(new GradientStop(fadeZero, 0.0));
            rightFadeBrush.GradientStops.Add(new GradientStop(fadeBg, 1.0));
            rightFadeBrush.Freeze();
            _folderFadeRight = new Border
            {
                Width = 22, HorizontalAlignment = HorizontalAlignment.Right, IsHitTestVisible = false,
                Background = rightFadeBrush, Visibility = Visibility.Collapsed
            };
            stripWrap.Children.Add(_folderFadeLeft);
            stripWrap.Children.Add(_folderFadeRight);
            Grid.SetColumn(stripWrap, 0);
            folderRow.Children.Add(stripWrap);

            Button addGroupBtn = UiTheme.MakePillButton("+", UiTheme.B(UiTheme.SurfaceInput), UiTheme.B(UiTheme.TextSecondary), UiTheme.B(UiTheme.BorderSubtle), new Thickness(9, 4, 9, 4), 12.5);
            addGroupBtn.ToolTip = Loc.T("Добавить группу", "Add group");
            addGroupBtn.Margin = new Thickness(6, 0, 0, 0);
            addGroupBtn.VerticalAlignment = VerticalAlignment.Center;
            addGroupBtn.Click += delegate { CreateNewFolderDialog(); };
            Grid.SetColumn(addGroupBtn, 1);
            folderRow.Children.Add(addGroupBtn);

            Grid.SetRow(folderRow, 2); leftGrid.Children.Add(folderRow);

            // Row 3: Scrollable Masonry-like Cards + Iconic Round Amber '+' FAB
            _notesScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 2, 74) };
            _notesListHost = new StackPanel();
            _notesScroll.Content = _notesListHost;
            Grid.SetRow(_notesScroll, 3); leftGrid.Children.Add(_notesScroll);

            Button fabPlus = MakeAmberFab(Loc.T("Новая заметка (Ctrl+N)", "New note (Ctrl+N)"), delegate { CreateNewNote(); });
            fabPlus.HorizontalAlignment = HorizontalAlignment.Right;
            fabPlus.VerticalAlignment = VerticalAlignment.Bottom;
            fabPlus.Margin = new Thickness(0, 0, 8, 10);
            Grid.SetRow(fabPlus, 3); leftGrid.Children.Add(fabPlus);

            // Row 4: Multi-select Batch Bar
            _batchBar = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = UiTheme.B(UiTheme.SurfaceElevated), BorderBrush = UiTheme.B(UiTheme.AccentBorder),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 8, 0, 0)
            };
            DockPanel bd = new DockPanel();
            _batchCountLbl = new TextBlock { Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            bd.Children.Add(_batchCountLbl);
            StackPanel bBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button bPin = UiTheme.MakeGlassButton(Loc.T("Закрепить", "Pin"), 12); bPin.Margin = new Thickness(0, 0, 6, 0); bPin.Click += delegate { BatchPin(); };
            Button bHide = UiTheme.MakeGlassButton(Loc.T("Скрыть", "Hide"), 12); bHide.Margin = new Thickness(0, 0, 6, 0); bHide.Click += delegate { BatchHideOrUnhide(); };
            Button bDel = UiTheme.MakeDangerButton(Loc.T("Удалить", "Trash"), 12); bDel.Click += delegate { BatchTrash(); };
            bBtns.Children.Add(bPin); bBtns.Children.Add(bHide); bBtns.Children.Add(bDel);
            bd.Children.Add(bBtns); _batchBar.Child = bd;
            Grid.SetRow(_batchBar, 4); leftGrid.Children.Add(_batchBar);

            Grid.SetColumn(leftGrid, 0); _notesSplitView.Children.Add(leftGrid);

            // RIGHT COLUMN: Clean Paper Sheet Editor
            _editorCard = new Border
            {
                Background = UiTheme.B(UiTheme.Surface),
                BorderBrush = UiTheme.MakeSpecularBorder(),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                ClipToBounds = true
            };
            Grid eHost = new Grid();
            BuildEditorEmptyState();
            BuildEditorContent();
            eHost.Children.Add(_editorEmptyState);
            eHost.Children.Add(_editorContentGrid);
            _editorCard.Child = eHost;

            Grid.SetColumn(_editorCard, 2); _notesSplitView.Children.Add(_editorCard);
        }

        private Button MakeAmberFab(string tooltip, Action onClick)
        {
            DropShadowEffect fabGlow = new DropShadowEffect { Color = UiTheme.ColorFrom("#FF9500"), BlurRadius = 22, ShadowDepth = 6, Opacity = UiTheme.IsLight ? 0.32 : 0.44 };
            Button fab = new Button
            {
                Content = "+", Width = 56, Height = 56, FontSize = 30, FontWeight = FontWeights.Light,
                Foreground = UiTheme.B(UiTheme.AccentOnBtn), Cursor = Cursors.Hand, ToolTip = tooltip,
                FocusVisualStyle = null,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1),
                Effect = fabGlow
            };
            fab.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Grid><Border x:Name='focusRing' Margin='-3' CornerRadius='31' BorderThickness='2' BorderBrush='#99FF9F0A' Opacity='0' IsHitTestVisible='False'/>" +
                "<Border CornerRadius='28' BorderBrush='#52FFFFFF' BorderThickness='1'>" +
                "<Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>" +
                "<GradientStop Color='#FFB833' Offset='0'/><GradientStop Color='#FF9500' Offset='1'/>" +
                "</LinearGradientBrush></Border.Background>" +
                "<Grid ClipToBounds='True'><Border x:Name='spot' CornerRadius='27' Opacity='0' IsHitTestVisible='False'/>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='0,-3,0,0'/></Grid></Border></Grid>" +
                "<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focusRing' Property='Opacity' Value='1'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            fab.Loaded += delegate
            {
                Border spot = fab.Template.FindName("spot", fab) as Border;
                if (spot != null) UiTheme.AttachPointerSpotlight(spot, fab, 0.85);
            };
            fab.MouseEnter += delegate { fabGlow.BeginAnimation(DropShadowEffect.OpacityProperty, UiTheme.MakeEase(null, UiTheme.IsLight ? 0.48 : 0.62, 160)); };
            fab.MouseLeave += delegate { fabGlow.BeginAnimation(DropShadowEffect.OpacityProperty, UiTheme.MakeEase(null, UiTheme.IsLight ? 0.32 : 0.44, 240)); };
            UiTheme.AttachSpringPress(fab, 0.90);
            fab.Click += delegate { onClick(); };
            return fab;
        }

        private void ShowFolderSwitcherMenu(FrameworkElement anchor)
        {
            ContextMenu cm = new ContextMenu();
            Func<string, string, int, MenuItem> mk = delegate(string id, string label, int cnt)
            {
                MenuItem mi = new MenuItem { Header = label + (cnt > 0 ? "  (" + cnt + ")" : "") };
                mi.Click += delegate { SelectFolder(id); };
                return mi;
            };
            cm.Items.Add(mk("all", Loc.T("Все заметки", "All notes"), _store.Notes.Count(n => !n.IsHidden && !n.IsTrashed)));
            foreach (FolderItem f in _store.Folders)
                cm.Items.Add(mk(f.Id, f.Icon + "  " + Loc.FolderDisplayName(f.Id, f.Name), _store.Notes.Count(n => !n.IsHidden && !n.IsTrashed && n.FolderId == f.Id)));
            cm.Items.Add(new Separator());
            MenuItem addF = new MenuItem { Header = Loc.T("+  Добавить группу…", "+  Add group…") };
            addF.Click += delegate { CreateNewFolderDialog(); };
            cm.Items.Add(addF);
            MenuItem manageF = new MenuItem { Header = Loc.T("⚙  Управление группами…", "⚙  Manage groups…") };
            manageF.Click += delegate { OpenManageGroupsDialog(); };
            cm.Items.Add(manageF);
            cm.Items.Add(new Separator());
            cm.Items.Add(mk("hidden", Loc.T("🔒  Скрытые (сейф)", "🔒  Hidden vault"), _store.Notes.Count(n => n.IsHidden && !n.IsTrashed)));
            cm.Items.Add(mk("trash", Loc.T("🗑  Корзина", "🗑  Trash"), _store.Notes.Count(n => n.IsTrashed)));
            cm.PlacementTarget = anchor; cm.IsOpen = true;
        }

        private void BuildEditorEmptyState()
        {
            _editorEmptyState = new Border { Visibility = Visibility.Collapsed };
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = "📝", FontSize = 44, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) });
            sp.Children.Add(new TextBlock { Text = Loc.T("Нет выбранной заметки", "No note selected"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = Loc.T("Нажмите «+» слева или создайте заметку из шаблона.", "Click '+' on the left or start from a template."), Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 13.5, Margin = new Thickness(0, 6, 0, 20), HorizontalAlignment = HorizontalAlignment.Center });
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            Button c1 = UiTheme.MakeAmberButton(Loc.T("+ Новая заметка", "+ New note"), 13.5); c1.Margin = new Thickness(0, 0, 10, 0); c1.Click += delegate { CreateNewNote(); };
            Button c2 = UiTheme.MakeGlassButton(Loc.T("Шаблоны", "Templates"), 13.5); c2.Click += delegate { OpenTemplatesDialog(); };
            row.Children.Add(c1); row.Children.Add(c2); sp.Children.Add(row);
            _editorEmptyState.Child = sp;
        }

        private void BuildEditorContent()
        {
            _editorContentGrid = new Grid();
            _editorContentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Minimalist single-row top bar
            _editorContentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Clean spacious paper canvas

            // TOP BAR (folder / undo / redo  |  pin / share / more / Done ✓)
            Border topBar = new Border
            {
                Height = 52, Padding = new Thickness(18, 0, 16, 0),
                BorderBrush = UiTheme.B(UiTheme.Divider), BorderThickness = new Thickness(0, 0, 0, 1)
            };
            DockPanel td = new DockPanel();
            StackPanel tLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnFolderMove = UiTheme.MakeGlassButton(Loc.T("Личное ▾", "Personal ▾"), 12.5);
            _btnFolderMove.Padding = new Thickness(11, 5, 11, 5);
            _btnFolderMove.Click += delegate { ShowMoveFolderMenu(); };
            tLeft.Children.Add(_btnFolderMove);

            Button undoBtn = UiTheme.MakeFlatIconButton("↶", Loc.T("Отменить (Ctrl+Z)", "Undo (Ctrl+Z)"), 34, 17);
            undoBtn.Margin = new Thickness(8, 0, 0, 0);
            undoBtn.Click += delegate { _editorBodyBox.Undo(); };
            Button redoBtn = UiTheme.MakeFlatIconButton("↷", Loc.T("Повторить (Ctrl+Y)", "Redo (Ctrl+Y)"), 34, 17);
            redoBtn.Click += delegate { _editorBodyBox.Redo(); };
            tLeft.Children.Add(undoBtn); tLeft.Children.Add(redoBtn);
            td.Children.Add(tLeft);

            StackPanel tRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _btnPinNote = UiTheme.MakeFlatIconButton("📌", Loc.T("Закрепить", "Pin"), 34, 14.5);
            _btnPinNote.Click += delegate { TogglePinActiveNote(); };
            Button shareBtn = UiTheme.MakeFlatIconButton("↗", Loc.T("Экспорт / перенос", "Export / Transfer"), 34, 16.5);
            shareBtn.Click += delegate { OpenTransferDialog(); };
            _btnMoreMenu = UiTheme.MakeFlatIconButton("⋯", Loc.T("Ещё действия", "More actions"), 34, 19);
            _btnMoreMenu.Click += delegate { ShowEditorMoreMenu(); };

            Button doneBtn = UiTheme.MakeAmberButton(Loc.T("✓ Готово", "✓ Done"), 12.8);
            doneBtn.Padding = new Thickness(14, 6, 14, 6);
            doneBtn.Margin = new Thickness(8, 0, 0, 0);
            doneBtn.Click += delegate { FlushActiveNoteIfDirty(); ShowToast(Loc.T("Сохранено ✓", "Saved ✓")); };

            tRight.Children.Add(_btnPinNote); tRight.Children.Add(shareBtn); tRight.Children.Add(_btnMoreMenu); tRight.Children.Add(doneBtn);
            td.Children.Add(tRight);
            topBar.Child = td;
            Grid.SetRow(topBar, 0); _editorContentGrid.Children.Add(topBar);

            // PAPER CANVAS + FLOATING BOTTOM TOOLBAR + POPOVERS
            Grid canvasHost = new Grid();

            _editorScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(32, 22, 32, 118)
            };
            StackPanel body = new StackPanel { MaxWidth = 960, HorizontalAlignment = HorizontalAlignment.Stretch };

            // Trash warning banner (only shown when viewing a Trashed note)
            _trashBanner = new Border
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 14),
                Padding = new Thickness(14, 10, 14, 10),
                CornerRadius = new CornerRadius(12),
                Background = UiTheme.B(UiTheme.IsLight ? "#14E53935" : "#24FF453A"),
                BorderBrush = UiTheme.B(UiTheme.IsLight ? "#44E53935" : "#55FF453A"),
                BorderThickness = new Thickness(1)
            };
            DockPanel tbDock = new DockPanel();
            StackPanel tbBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button tbRestore = UiTheme.MakeAmberButton(Loc.T("↺ Восстановить", "↺ Restore"), 12);
            tbRestore.Padding = new Thickness(12, 5, 12, 5); tbRestore.Margin = new Thickness(0, 0, 8, 0);
            tbRestore.Click += delegate { TrashOrRestoreActiveNote(); };
            Button tbPermDel = UiTheme.MakeDangerButton(Loc.T("Удалить навсегда", "Delete Forever"), 12);
            tbPermDel.Padding = new Thickness(12, 5, 12, 5);
            tbPermDel.Click += delegate { DeleteActiveNotePermanently(); };
            tbBtns.Children.Add(tbRestore); tbBtns.Children.Add(tbPermDel);
            DockPanel.SetDock(tbBtns, Dock.Right); tbDock.Children.Add(tbBtns);
            tbDock.Children.Add(new TextBlock
            {
                Text = Loc.T("Заметка в корзине — восстановите её, чтобы вернуть в папки.", "This note is in Trash — restore it to bring it back to your folders."),
                Foreground = UiTheme.B(UiTheme.StatusRed), FontSize = 12.6, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
            });
            _trashBanner.Child = tbDock;
            body.Children.Add(_trashBanner);

            // Bold Title with visible placeholder
            Grid titleWrap = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            _editorTitlePlaceholder = new TextBlock
            {
                Text = Loc.T("Заголовок", "Title"),
                Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 28, FontWeight = FontWeights.Bold,
                IsHitTestVisible = false, Margin = new Thickness(2, 0, 0, 0)
            };
            _editorTitleBox = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = UiTheme.B(UiTheme.TextPrimary), CaretBrush = UiTheme.B(UiTheme.AccentAmber),
                SelectionBrush = UiTheme.B("#55FF9F0A"), FontSize = 28, FontWeight = FontWeights.Bold,
                FontFamily = UiTheme.AppFont(), TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _editorTitleBox.PreviewMouseLeftButtonDown += delegate { ClosePopovers(); };
            _editorTitleBox.TextChanged += delegate
            {
                _editorTitlePlaceholder.Visibility = string.IsNullOrEmpty(_editorTitleBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                if (_suppressEditorEvents) return;
                MarkDirty();
            };
            _editorTitleBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; _editorBodyBox.Focus(); } };
            titleWrap.Children.Add(_editorTitlePlaceholder); titleWrap.Children.Add(_editorTitleBox);
            body.Children.Add(titleWrap);

            // Quiet single-line metadata with tabular numbers
            _editorMetaLbl = new TextBlock { Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12.2, Margin = new Thickness(2, 0, 0, 12) };
            Typography.SetNumeralAlignment(_editorMetaLbl, FontNumeralAlignment.Tabular);
            body.Children.Add(_editorMetaLbl);

            _tagsStrip = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            body.Children.Add(_tagsStrip);

            // Clean Full-Width Writing Area
            Grid bodyWrap = new Grid { MinHeight = 74, HorizontalAlignment = HorizontalAlignment.Stretch };
            _editorBodyPlaceholder = new TextBlock
            {
                Text = Loc.T("Начните ввод…", "Start typing…"),
                Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 16, IsHitTestVisible = false,
                Margin = new Thickness(3, 1, 0, 0), LineHeight = 26
            };
            _editorBodyBox = new RichTextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = UiTheme.B(UiTheme.TextPrimary), CaretBrush = UiTheme.B(UiTheme.AccentAmber),
                SelectionBrush = UiTheme.B("#55FF9F0A"), FontSize = 16, FontFamily = UiTheme.AppFont(),
                MinHeight = 74, AcceptsTab = true, HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _editorBodyBox.Document.PagePadding = new Thickness(0);
            _editorBodyBox.Document.LineHeight = 26;
            _editorBodyBox.PreviewMouseLeftButtonDown += delegate { ClosePopovers(); };
            _editorBodyBox.TextChanged += delegate
            {
                UpdateBodyPlaceholder();
                if (_suppressEditorEvents) return;
                MarkDirty();
                UpdateEditorMeta();
            };
            DataObject.AddPastingHandler(_editorBodyBox, OnEditorPaste);
            bodyWrap.Children.Add(_editorBodyPlaceholder); bodyWrap.Children.Add(_editorBodyBox);
            body.Children.Add(bodyWrap);

            // Checklist Section (clean, only framed cleanly when items exist!)
            _checklistSection = new Border
            {
                Visibility = Visibility.Collapsed, Margin = new Thickness(0, 18, 0, 0),
                Padding = new Thickness(0, 14, 0, 0), BorderBrush = UiTheme.B(UiTheme.Divider), BorderThickness = new Thickness(0, 1, 0, 0)
            };
            StackPanel clWrap = new StackPanel();
            DockPanel clHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            StackPanel clTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            clTitle.Children.Add(new TextBlock { Text = Loc.T("Список", "Checklist"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 14, FontWeight = FontWeights.SemiBold });
            _checklistBadge = new TextBlock { Foreground = UiTheme.B(UiTheme.AccentText), FontSize = 12.5, FontWeight = FontWeights.Bold, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Typography.SetNumeralAlignment(_checklistBadge, FontNumeralAlignment.Tabular);
            clTitle.Children.Add(_checklistBadge); clHead.Children.Add(clTitle);
            Button addCl = UiTheme.MakeGlassButton(Loc.T("+ Пункт", "+ Item"), 12); addCl.Padding = new Thickness(10, 4, 10, 4); addCl.HorizontalAlignment = HorizontalAlignment.Right;
            addCl.Click += delegate { AddChecklistItem(""); };
            clHead.Children.Add(addCl); clWrap.Children.Add(clHead);
            _checklistHost = new StackPanel(); clWrap.Children.Add(_checklistHost);
            _checklistSection.Child = clWrap; body.Children.Add(_checklistSection);

            // Mind Maps Section (Unlimited interactive visual tree diagrams!)
            _mindMapSection = new Border
            {
                Visibility = Visibility.Collapsed, Margin = new Thickness(0, 18, 0, 0),
                Padding = new Thickness(0, 14, 0, 0), BorderBrush = UiTheme.B(UiTheme.Divider), BorderThickness = new Thickness(0, 1, 0, 0)
            };
            StackPanel mmWrap = new StackPanel();
            DockPanel mmHead = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            mmHead.Children.Add(new TextBlock { Text = Loc.T("Схемы и древо мыслей", "Mind Maps"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            Button addNewMapBtn = UiTheme.MakeGlassButton(Loc.T("+ Новое древо", "+ New Mind Map"), 12);
            addNewMapBtn.Padding = new Thickness(11, 4, 11, 4);
            addNewMapBtn.HorizontalAlignment = HorizontalAlignment.Right;
            addNewMapBtn.Click += delegate { AddNewMindMapDiagram(); };
            mmHead.Children.Add(addNewMapBtn);
            mmWrap.Children.Add(mmHead);
            _mindMapHost = new StackPanel();
            mmWrap.Children.Add(_mindMapHost);
            _mindMapSection.Child = mmWrap;
            body.Children.Add(_mindMapSection);

            // Voice Memos Section
            _audioSection = new Border { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 18, 0, 0) };
            StackPanel auWrap = new StackPanel();
            auWrap.Children.Add(new TextBlock { Text = Loc.T("Голосовые заметки", "Voice Memos"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            _audioHost = new StackPanel(); auWrap.Children.Add(_audioHost);
            _audioSection.Child = auWrap; body.Children.Add(_audioSection);

            // Media Strip
            _mediaStrip = new WrapPanel { Margin = new Thickness(0, 18, 0, 0) };
            body.Children.Add(_mediaStrip);

            _editorScroll.Content = body;
            canvasHost.Children.Add(_editorScroll);

            // Popover 1: Formatting Sheet (opens when clicking 'Aa')
            _formatPopover = BuildFormatPopover();
            canvasHost.Children.Add(_formatPopover);

            // Popover 2: Paper Skin Picker
            _skinPopover = BuildSkinPopover();
            canvasHost.Children.Add(_skinPopover);

            // FLOATING BOTTOM EDITOR BAR (Crisp vector icons, uniform baseline!)
            Border bottomToolbar = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 16),
                CornerRadius = new CornerRadius(18),
                Background = UiTheme.B(UiTheme.IsLight ? "#F2FFFFFF" : "#EC242428"),
                BorderBrush = UiTheme.MakeSpecularBorder(),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Opacity = UiTheme.IsLight ? 0.14 : 0.42 }
            };
            StackPanel bt = new StackPanel { Orientation = Orientation.Horizontal };
            bt.Children.Add(MakeBottomVectorBtn("M 3,4.5 L 5.5,7 L 9,3.5 M 11,5 L 17,5 M 3,11.5 L 5.5,14 L 9,10.5 M 11,12 L 17,12", Loc.T("Список", "Checklist"), delegate { ClosePopovers(); AddChecklistItem(""); }));
            bt.Children.Add(MakeBottomVectorBtn("M 10,3 C 8.3,3 7,4.3 7,6 L 7,10 C 7,11.7 8.3,13 10,13 C 11.7,13 13,11.7 13,10 L 13,6 C 13,4.3 11.7,3 10,3 Z M 4.5,10 C 4.5,13 7,15.5 10,15.5 C 13,15.5 15.5,13 15.5,10 M 10,15.5 L 10,18", Loc.T("Запись", "Voice"), delegate { ClosePopovers(); OpenVoiceRecorderDialog(); }));
            bt.Children.Add(MakeBottomVectorBtn("M 3,4 L 17,4 L 17,16 L 3,16 Z M 3,13 L 7,9 L 11,13 L 14,10.5 L 17,13.5", Loc.T("Фото", "Photo"), delegate { ClosePopovers(); AttachPhotoToActiveNote(); }));
            bt.Children.Add(MakeBottomVectorBtn("M 3,17 L 7,16 L 16,7 L 13,4 L 4,13 Z", Loc.T("Рисунок", "Sketch"), delegate { ClosePopovers(); OpenSketchDialog(); }));
            _btnToolAa = MakeBottomToolBtn("Aa", Loc.T("Текст", "Format"), delegate
            {
                _showSkinSheet = false; _skinPopover.Visibility = Visibility.Collapsed;
                TogglePopover(_formatPopover, ref _showFormatSheet);
                RefreshPopoverToolHighlights();
            });
            bt.Children.Add(_btnToolAa);
            bt.Children.Add(MakeBottomVectorBtn("M 2.5,10 L 7,10 M 7,10 C 9.5,10 10,5 12.5,5 L 17,5 M 7,10 C 9.5,10 10,15 12.5,15 L 17,15", Loc.T("Древо", "Mind Map"), delegate { ClosePopovers(); AddNewMindMapDiagram(); }));
            _btnToolSkin = MakeBottomVectorBtn("M 10,3 C 6,3 3,6 3,10 C 3,14 6,17 10,17 C 11.2,17 12,16.2 12,15.2 C 12,14.6 11.7,14.2 11.7,13.8 C 11.7,13.2 12.2,12.8 12.9,12.8 L 14.2,12.8 C 15.8,12.8 17,11.5 17,9.8 C 17,6 13.9,3 10,3 Z", Loc.T("Фон", "Theme"), delegate
            {
                _showFormatSheet = false; _formatPopover.Visibility = Visibility.Collapsed;
                TogglePopover(_skinPopover, ref _showSkinSheet);
                RefreshPopoverToolHighlights();
            });
            bt.Children.Add(_btnToolSkin);
            bottomToolbar.Child = bt;
            canvasHost.Children.Add(bottomToolbar);

            Grid.SetRow(canvasHost, 1); _editorContentGrid.Children.Add(canvasHost);
        }

        private void ClosePopovers()
        {
            if (_showFormatSheet)
            {
                _showFormatSheet = false;
                if (_formatPopover != null) _formatPopover.Visibility = Visibility.Collapsed;
            }
            if (_showSkinSheet)
            {
                _showSkinSheet = false;
                if (_skinPopover != null) _skinPopover.Visibility = Visibility.Collapsed;
            }
            if (_btnToolAa != null && _btnToolSkin != null) RefreshPopoverToolHighlights();
        }

        private Button MakeBottomVectorBtn(string pathData, string label, Action onClick)
        {
            System.Windows.Shapes.Path vec = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = UiTheme.B(UiTheme.TextPrimary),
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 20, Height = 20,
                Stretch = Stretch.None,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(vec);
            sp.Children.Add(new TextBlock { Text = label, Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 10.5, Margin = new Thickness(0, 1, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
            return WrapBottomToolContent(sp, onClick);
        }

        private Button MakeBottomToolBtn(string glyph, string label, Action onClick)
        {
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = glyph, Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 15, FontWeight = FontWeights.SemiBold, Height = 20, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = label, Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 10.5, Margin = new Thickness(0, 1, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
            return WrapBottomToolContent(sp, onClick);
        }

        private Button WrapBottomToolContent(FrameworkElement content, Action onClick)
        {
            Button b = new Button
            {
                Content = content, MinWidth = 60, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand, FocusVisualStyle = null,
                Background = Brushes.Transparent,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1)
            };
            string hoverBg = UiTheme.IsLight ? "#12000000" : "#18FFFFFF";
            b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' CornerRadius='12' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='" + hoverBg + "'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            UiTheme.AttachSpringPress(b, 0.92);
            b.Click += delegate { onClick(); };
            return b;
        }

        private Border BuildFormatPopover()
        {
            Border pop = new Border
            {
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 82),
                CornerRadius = new CornerRadius(14),
                Background = UiTheme.B(UiTheme.IsLight ? "#F8FFFFFF" : "#F5242428"),
                BorderBrush = UiTheme.MakeSpecularBorder(),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 12, 8),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 6, Opacity = UiTheme.IsLight ? 0.16 : 0.48 }
            };
            WrapPanel fb = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            fb.Children.Add(MakeFmtBtn("B", Loc.T("Жирный", "Bold"), FontWeights.Bold, delegate { ApplyTextToggle(TextElement.FontWeightProperty, FontWeights.Bold, FontWeights.Normal); }));
            fb.Children.Add(MakeFmtBtn("I", Loc.T("Курсив", "Italic"), FontWeights.Normal, delegate { ApplyTextToggle(TextElement.FontStyleProperty, FontStyles.Italic, FontStyles.Normal); }));
            fb.Children.Add(MakeFmtBtn("U", Loc.T("Подчёркнутый", "Underline"), FontWeights.Normal, delegate { ApplyTextDecoration(TextDecorations.Underline); }));
            fb.Children.Add(MakeFmtBtn("S", Loc.T("Зачёркнутый", "Strikethrough"), FontWeights.Normal, delegate { ApplyTextDecoration(TextDecorations.Strikethrough); }));
            fb.Children.Add(MakeFmtSep());
            fb.Children.Add(MakeFmtBtn("H1", Loc.T("Заголовок", "Heading 1"), FontWeights.Bold, delegate { ApplyFontSize(24); }));
            fb.Children.Add(MakeFmtBtn("H2", Loc.T("Подзаголовок", "Heading 2"), FontWeights.SemiBold, delegate { ApplyFontSize(19); }));
            fb.Children.Add(MakeFmtBtn("T", Loc.T("Обычный", "Normal"), FontWeights.Normal, delegate { ApplyFontSize(16); }));
            fb.Children.Add(MakeFmtBtn("A−", Loc.T("Меньше", "Smaller"), FontWeights.SemiBold, delegate { StepFontSize(-2); }));
            fb.Children.Add(MakeFmtBtn("A+", Loc.T("Больше", "Larger"), FontWeights.SemiBold, delegate { StepFontSize(2); }));
            fb.Children.Add(MakeFmtSep());
            fb.Children.Add(MakeFmtBtn("•", Loc.T("Список", "Bullets"), FontWeights.Bold, delegate { EditingCommands.ToggleBullets.Execute(null, _editorBodyBox); MarkDirty(); }));
            fb.Children.Add(MakeFmtBtn("1.", Loc.T("Нумерация", "Numbers"), FontWeights.SemiBold, delegate { EditingCommands.ToggleNumbering.Execute(null, _editorBodyBox); MarkDirty(); }));
            fb.Children.Add(MakeFmtBtn("❝", Loc.T("Цитата", "Quote"), FontWeights.Bold, delegate { InsertBlockSnippet("❝ "); }));
            fb.Children.Add(MakeFmtBtn("</>", Loc.T("Код", "Code"), FontWeights.SemiBold, delegate { InsertBlockSnippet("\n// code\n"); }));
            fb.Children.Add(MakeFmtSep());
            string[] inkColors = UiTheme.IsLight
                ? new string[] { "#1A1A1C", "#D97706", "#2563EB", "#16A34A", "#DC2626", "#7C3AED" }
                : new string[] { "#F5F5F7", "#FFAD1F", "#60A5FA", "#4ADE80", "#F87171", "#C084FC" };
            foreach (string tc in inkColors)
            {
                string cap = tc;
                Border cd = new Border
                {
                    Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                    Background = UiTheme.B(cap), Margin = new Thickness(3, 0, 3, 0),
                    Cursor = Cursors.Hand, BorderBrush = UiTheme.B(UiTheme.BorderStrong), BorderThickness = new Thickness(1)
                };
                cd.MouseLeftButtonDown += delegate { ApplyTextColor(cap); };
                fb.Children.Add(cd);
            }
            pop.Child = fb;
            return pop;
        }

        private Border BuildSkinPopover()
        {
            Border pop = new Border
            {
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 82),
                CornerRadius = new CornerRadius(14),
                Background = UiTheme.B(UiTheme.IsLight ? "#F8FFFFFF" : "#F5242428"),
                BorderBrush = UiTheme.MakeSpecularBorder(),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 10, 14, 10),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 6, Opacity = UiTheme.IsLight ? 0.16 : 0.48 }
            };
            _skinDotsRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (ThemeInfo ti in NoteThemes.All)
            {
                ThemeInfo cap = ti;
                StackPanel cell = new StackPanel { Margin = new Thickness(6, 0, 6, 0), Cursor = Cursors.Hand, Tag = cap.Id };
                Border dot = new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                    Background = UiTheme.B(cap.SwatchHex), BorderBrush = UiTheme.B(UiTheme.BorderStrong),
                    BorderThickness = new Thickness(1.5), HorizontalAlignment = HorizontalAlignment.Center
                };
                cell.Children.Add(dot);
                cell.Children.Add(new TextBlock { Text = cap.DisplayName, Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 10.5, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
                cell.MouseLeftButtonDown += delegate { ApplyThemeToActiveNote(cap.Id); };
                _skinDotsRow.Children.Add(cell);
            }
            pop.Child = _skinDotsRow;
            return pop;
        }

        private void TogglePopover(Border pop, ref bool flag)
        {
            flag = !flag;
            if (flag)
            {
                pop.BeginAnimation(UIElement.OpacityProperty, null);
                pop.Visibility = Visibility.Visible;
                TranslateTransform tt = new TranslateTransform(0, 10);
                pop.RenderTransform = tt;
                pop.BeginAnimation(UIElement.OpacityProperty, UiTheme.MakeEase(0, 1, 200));
                tt.BeginAnimation(TranslateTransform.YProperty, UiTheme.MakeSpring(10, 0, 260, 0.32));
            }
            else
            {
                DoubleAnimation fade = UiTheme.MakeEaseIn(null, 0, 140);
                fade.Completed += delegate { if (pop.Opacity <= 0.02) pop.Visibility = Visibility.Collapsed; };
                pop.BeginAnimation(UIElement.OpacityProperty, fade);
            }
        }

        private void RefreshPopoverToolHighlights()
        {
            _btnToolAa.Background = UiTheme.B(_showFormatSheet ? UiTheme.AccentSoftBg : Colors.Transparent);
            _btnToolSkin.Background = UiTheme.B(_showSkinSheet ? UiTheme.AccentSoftBg : Colors.Transparent);
        }

        private void ShowEditorMoreMenu()
        {
            NoteItem n = GetActiveNote();
            if (n == null) return;
            ContextMenu cm = new ContextMenu();
            MenuItem miRem = new MenuItem { Header = Loc.T("⏰  Напоминание…", "⏰  Reminder…") }; miRem.Click += delegate { OpenReminderForActiveNote(); };
            MenuItem miTag = new MenuItem { Header = Loc.T("#   Добавить тег…", "#   Add tag…") }; miTag.Click += delegate { PromptAddTag(); };
            MenuItem miTpl = new MenuItem { Header = Loc.T("📑  Создать из шаблона…", "📑  New from template…") }; miTpl.Click += delegate { OpenTemplatesDialog(); };
            MenuItem miDup = new MenuItem { Header = Loc.T("⧉   Дублировать заметку", "⧉   Duplicate note") }; miDup.Click += delegate { DuplicateActiveNote(); };
            MenuItem miHide = new MenuItem { Header = n.IsHidden ? Loc.T("🔓  Вернуть из сейфа", "🔓  Restore from vault") : Loc.T("🔒  Скрыть в сейф AES-256", "🔒  Hide in AES-256 vault") };
            miHide.Click += delegate { ToggleHideActiveNote(); };
            MenuItem miDel = new MenuItem { Header = n.IsTrashed ? Loc.T("↺   Восстановить из корзины", "↺   Restore from Trash") : Loc.T("🗑  Переместить в корзину", "🗑  Move to Trash") };
            miDel.Click += delegate { TrashOrRestoreActiveNote(); };
            cm.Items.Add(miRem); cm.Items.Add(miTag); cm.Items.Add(miTpl); cm.Items.Add(miDup);
            cm.Items.Add(new Separator()); cm.Items.Add(miHide); cm.Items.Add(miDel);
            cm.PlacementTarget = _btnMoreMenu; cm.IsOpen = true;
        }

        private Button MakeFmtBtn(string label, string tip, FontWeight weight, Action onClick)
        {
            Button b = new Button
            {
                Content = label, ToolTip = tip, MinWidth = 32, Height = 30,
                Padding = new Thickness(7, 0, 7, 0), Margin = new Thickness(0, 0, 3, 0),
                Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13, FontWeight = weight,
                FontFamily = UiTheme.AppFont(), Cursor = Cursors.Hand, FocusVisualStyle = null
            };
            string hov = UiTheme.IsLight ? "#14000000" : "#1CFFFFFF";
            b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Border x:Name='bd' CornerRadius='7' Background='Transparent' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='" + hov + "'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            b.Click += delegate { onClick(); _editorBodyBox.Focus(); };
            return b;
        }

        private FrameworkElement MakeFmtSep()
        {
            return new Border { Width = 1, Height = 18, Background = UiTheme.B(UiTheme.Divider), Margin = new Thickness(6, 0, 6, 0) };
        }

        private void UpdateBodyPlaceholder()
        {
            _editorBodyPlaceholder.Visibility = string.IsNullOrEmpty(GetPlainTextFromEditor()) ? Visibility.Visible : Visibility.Collapsed;
        }

        // ====== Tasks View (with Priority Selector, Counters & Inline Editing) ======
        private void BuildTasksView()
        {
            _tasksView = new Grid { Visibility = _activeTab == "tasks" ? Visibility.Visible : Visibility.Collapsed, MaxWidth = 780, HorizontalAlignment = HorizontalAlignment.Stretch };
            _tasksView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _tasksView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border addBar = new Border
            {
                Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.MakeSpecularBorder(),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 6, 0, 14)
            };
            StackPanel addStack = new StackPanel();
            DockPanel addRow = new DockPanel();
            Button addBtn = UiTheme.MakeAmberButton(Loc.T("Добавить", "Add"), 13);
            addBtn.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(addBtn, Dock.Right); addRow.Children.Add(addBtn);

            _newTaskRemBtn = UiTheme.MakeFlatIconButton("⏰", Loc.T("Напоминание", "Reminder"), 36, 15.5);
            _newTaskRemBtn.Margin = new Thickness(6, 0, 0, 0);
            _newTaskRemBtn.Click += delegate
            {
                ReminderDialog rd = new ReminderDialog(this, _newTaskDueLocal, _newTaskRepeat);
                if (rd.ShowDialog() == true)
                {
                    if (rd.ClearRequested) { _newTaskDueLocal = null; _newTaskRepeat = "none"; }
                    else { _newTaskDueLocal = rd.SelectedLocalDateTime; _newTaskRepeat = rd.SelectedRepeat; }
                    _newTaskRemBtn.Foreground = UiTheme.B(_newTaskDueLocal.HasValue ? UiTheme.AccentText : UiTheme.TextSecondary);
                }
            };
            DockPanel.SetDock(_newTaskRemBtn, Dock.Right); addRow.Children.Add(_newTaskRemBtn);

            Grid tbWrap = new Grid();
            TextBlock tPh = new TextBlock { Text = Loc.T("Новая задача…", "Add a task…"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 14.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), IsHitTestVisible = false };
            _newTaskBox = UiTheme.MakeGlassTextBox("", 14.5, false);
            _newTaskBox.Height = 40;
            _newTaskBox.TextChanged += delegate { tPh.Visibility = string.IsNullOrEmpty(_newTaskBox.Text) ? Visibility.Visible : Visibility.Collapsed; };
            tbWrap.Children.Add(_newTaskBox); tbWrap.Children.Add(tPh);
            addRow.Children.Add(tbWrap);
            addStack.Children.Add(addRow);

            // Priority pills row
            StackPanel prioRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 10, 0, 0) };
            prioRow.Children.Add(new TextBlock { Text = Loc.T("Приоритет:", "Priority:"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            _prioButtons.Clear();
            string[] pLabels = new string[] { Loc.T("Обычный", "Normal"), Loc.T("Важный", "Medium"), Loc.T("Срочный", "High") };
            for (int pi = 0; pi < 3; pi++)
            {
                int capP = pi;
                Button pb = UiTheme.MakeInteractiveButton(pLabels[pi],
                    UiTheme.B(capP == _newTaskPriority ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput),
                    UiTheme.B(capP == _newTaskPriority ? UiTheme.AccentText : UiTheme.TextSecondary),
                    UiTheme.B(capP == _newTaskPriority ? UiTheme.AccentBorder : UiTheme.BorderSubtle),
                    new Thickness(10, 3.5, 10, 3.5), 11.6, 8.0, false, false, false);
                pb.Margin = new Thickness(0, 0, 6, 0);
                pb.Tag = capP;
                pb.Click += delegate
                {
                    _newTaskPriority = capP;
                    RefreshNewTaskPriorityUI();
                };
                _prioButtons.Add(pb);
                prioRow.Children.Add(pb);
            }
            addStack.Children.Add(prioRow);

            Action submitTask = delegate
            {
                string txt = (_newTaskBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(txt)) { UiTheme.ShakeElement(_newTaskBox); return; }
                _store.Tasks.Insert(0, new TaskItem
                {
                    Text = txt, Priority = _newTaskPriority,
                    DueUtcTicks = _newTaskDueLocal.HasValue ? (long?)_newTaskDueLocal.Value.ToUniversalTime().Ticks : null,
                    Repeat = _newTaskRepeat
                });
                SaveStoreAndMaybeSync();
                _newTaskBox.Text = ""; _newTaskDueLocal = null; _newTaskRepeat = "none"; _newTaskPriority = 0;
                RefreshNewTaskPriorityUI();
                _newTaskRemBtn.Foreground = UiTheme.B(UiTheme.TextSecondary);
                RefreshTasksView();
                ShowToast(Loc.T("Задача добавлена ✓", "Task added ✓"));
            };
            addBtn.Click += delegate { submitTask(); };
            _newTaskBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submitTask(); };
            addBar.Child = addStack;
            Grid.SetRow(addBar, 0); _tasksView.Children.Add(addBar);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 2, 74) };
            StackPanel lists = new StackPanel();
            _activeTasksTitle = new TextBlock { Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12.2, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 2, 0, 8) };
            Typography.SetNumeralAlignment(_activeTasksTitle, FontNumeralAlignment.Tabular);
            lists.Children.Add(_activeTasksTitle);
            _activeTasksHost = new StackPanel(); lists.Children.Add(_activeTasksHost);

            DockPanel compHeader = new DockPanel { Margin = new Thickness(4, 18, 4, 8) };
            _toggleCompBtn = UiTheme.MakeGlassButton(Loc.T("Выполненные ▾", "Completed ▾"), 12.2);
            _toggleCompBtn.Click += delegate { _showCompletedTasks = !_showCompletedTasks; _completedTasksHost.Visibility = _showCompletedTasks ? Visibility.Visible : Visibility.Collapsed; };
            compHeader.Children.Add(_toggleCompBtn);
            Button clrComp = UiTheme.MakeDangerButton(Loc.T("Очистить", "Clear"), 12); clrComp.HorizontalAlignment = HorizontalAlignment.Right;
            clrComp.Click += delegate { _store.Tasks.RemoveAll(x => x.IsCompleted); SaveStoreAndMaybeSync(); RefreshTasksView(); };
            compHeader.Children.Add(clrComp);
            lists.Children.Add(compHeader);
            _completedTasksHost = new StackPanel { Visibility = _showCompletedTasks ? Visibility.Visible : Visibility.Collapsed };
            lists.Children.Add(_completedTasksHost);
            sv.Content = lists; Grid.SetRow(sv, 1); _tasksView.Children.Add(sv);

            Button taskFab = MakeAmberFab(Loc.T("Новая задача", "New task"), delegate { _newTaskBox.Focus(); });
            taskFab.HorizontalAlignment = HorizontalAlignment.Right; taskFab.VerticalAlignment = VerticalAlignment.Bottom; taskFab.Margin = new Thickness(0, 0, 6, 10);
            Grid.SetRow(taskFab, 1); _tasksView.Children.Add(taskFab);
        }

        private void RefreshNewTaskPriorityUI()
        {
            foreach (Button b in _prioButtons)
            {
                int p = (int)b.Tag;
                bool sel = (p == _newTaskPriority);
                b.Background = UiTheme.B(sel ? (p == 2 ? UiTheme.ColorFrom(UiTheme.IsLight ? "#1AE53935" : "#28FF453A") : UiTheme.AccentSoftBg) : UiTheme.SurfaceInput);
                b.Foreground = UiTheme.B(sel ? (p == 2 ? UiTheme.StatusRed : UiTheme.AccentText) : UiTheme.TextSecondary);
                b.BorderBrush = UiTheme.B(sel ? (p == 2 ? UiTheme.StatusRed : UiTheme.AccentBorder) : UiTheme.BorderSubtle);
            }
        }

        // ====== Top-sliding HUD Toast ======
        private void BuildToastHud()
        {
            _toastBorder = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 68, 0, 0),
                CornerRadius = new CornerRadius(12),
                Background = UiTheme.B(UiTheme.IsLight ? "#F8FFFFFF" : "#F2242428"),
                BorderBrush = UiTheme.B(UiTheme.BorderStrong),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 9, 14, 9),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                RenderTransform = new TranslateTransform(0, -14),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 20, ShadowDepth = 6, Opacity = UiTheme.IsLight ? 0.16 : 0.45 }
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            _toastDot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = UiTheme.B(UiTheme.AccentAmber), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _toastText = new TextBlock { Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(_toastDot); sp.Children.Add(_toastText);
            _toastBorder.Child = sp;
        }

        public void ShowToast(string message)
        {
            _toastDot.Background = UiTheme.B(UiTheme.AccentAmber);
            _toastText.Text = message;
            _toastBorder.BeginAnimation(UIElement.OpacityProperty, null);
            _toastBorder.Visibility = Visibility.Visible;
            TranslateTransform tt = _toastBorder.RenderTransform as TranslateTransform;
            if (UiTheme.ReducedMotion) { _toastBorder.Opacity = 1; if (tt != null) tt.Y = 0; }
            else
            {
                _toastBorder.BeginAnimation(UIElement.OpacityProperty, UiTheme.MakeEase(0, 1, 220));
                if (tt != null) tt.BeginAnimation(TranslateTransform.YProperty, UiTheme.MakeSpring(-14, 0, 290, 0.35));
            }
            _toastTimer.Stop(); _toastTimer.Start();
        }

        // ====== Refresh Views ======
        private void RefreshAll() { RefreshNotesView(); RefreshTasksView(); }
        private void RefreshNotesView() { RefreshFolderStrip(); RefreshNotesList(); LoadActiveNoteIntoEditor(); }

        private void OnFolderStripMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_folderScroll == null || _folderScroll.ScrollableWidth <= 0.5) return;
            e.Handled = true;
            double deltaPx = (-e.Delta / 120.0) * 92.0;
            ScrollFolderStripBy(deltaPx);
        }

        private void ScrollFolderStripBy(double deltaPx)
        {
            if (_folderScroll == null) return;
            double maxOff = _folderScroll.ScrollableWidth;
            if (maxOff <= 0.5) return;

            double baseOff = _folderScrollAnimating ? _folderScrollTarget : _folderScroll.HorizontalOffset;
            _folderScrollTarget = Math.Max(0.0, Math.Min(maxOff, baseOff + deltaPx));

            if (FunnelWindowAnimator.ReduceMotion)
            {
                _folderScroll.ScrollToHorizontalOffset(_folderScrollTarget);
                UpdateFolderStripFades();
                return;
            }

            if (_folderScrollAnimating) return;
            _folderScrollAnimating = true;
            _folderScrollLastTicks = System.Diagnostics.Stopwatch.GetTimestamp();
            _folderScrollTick = delegate
            {
                if (_folderScroll == null || !_folderScrollAnimating)
                {
                    StopFolderScrollAnimation();
                    return;
                }
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                double dt = (double)(now - _folderScrollLastTicks) / System.Diagnostics.Stopwatch.Frequency;
                _folderScrollLastTicks = now;
                if (dt <= 0 || dt > 0.08) dt = 0.016;

                double cur = _folderScroll.HorizontalOffset;
                double diff = _folderScrollTarget - cur;
                if (Math.Abs(diff) < 0.45)
                {
                    _folderScroll.ScrollToHorizontalOffset(_folderScrollTarget);
                    UpdateFolderStripFades();
                    StopFolderScrollAnimation();
                    return;
                }
                double next = cur + diff * (1.0 - Math.Exp(-14.0 * dt));
                _folderScroll.ScrollToHorizontalOffset(next);
                UpdateFolderStripFades();
            };
            CompositionTarget.Rendering += _folderScrollTick;
        }

        private void StopFolderScrollAnimation()
        {
            _folderScrollAnimating = false;
            if (_folderScrollTick != null)
            {
                try { CompositionTarget.Rendering -= _folderScrollTick; } catch { }
                _folderScrollTick = null;
            }
        }

        private void UpdateFolderStripFades()
        {
            if (_folderScroll == null) return;
            if (_folderFadeLeft != null)
                _folderFadeLeft.Visibility = _folderScroll.HorizontalOffset > 2.0 ? Visibility.Visible : Visibility.Collapsed;
            if (_folderFadeRight != null)
                _folderFadeRight.Visibility = (_folderScroll.ScrollableWidth > 2.0 && _folderScroll.HorizontalOffset < _folderScroll.ScrollableWidth - 2.0) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void CreateNewFolderDialog()
        {
            FolderDialog fd = new FolderDialog(this, null);
            if (fd.ShowDialog() == true)
            {
                FolderItem nf = new FolderItem { Name = fd.FolderName, Icon = fd.SelectedIcon, ColorHex = "#FF9F0A", IsSystem = false };
                _store.Folders.Add(nf);
                SaveStoreAndMaybeSync();
                RefreshFolderStrip();
                TelemetryClient.RecordAction("group_add", true, 0, "total=" + _store.Folders.Count);
                ShowToast(Loc.T("Группа создана: ", "Group created: ") + nf.Name);
                Dispatcher.BeginInvoke((Action)delegate
                {
                    if (_folderScroll != null && _folderScroll.ScrollableWidth > 0)
                        ScrollFolderStripBy(180);
                }, DispatcherPriority.Loaded);
            }
        }

        private void OpenManageGroupsDialog()
        {
            ManageGroupsDialog dlg = new ManageGroupsDialog(
                this,
                _store,
                delegate { SaveStoreAndMaybeSync(); RefreshAll(); },
                delegate(Window ownerDlg, FolderItem f) { DeleteFolderWithConfirm(ownerDlg, f); });
            dlg.ShowDialog();
        }

        private void DeleteFolderWithConfirm(Window dialogOwner, FolderItem folder)
        {
            if (folder == null) return;
            if (folder.Id == "all" || folder.Id == "hidden" || folder.Id == "trash") return;

            string displayName = Loc.FolderDisplayName(folder.Id, folder.Name);
            int noteCount = _store.Notes.Count(n => !n.IsTrashed && !n.IsHidden && n.FolderId == folder.Id);
            string msg = noteCount > 0
                ? string.Format(
                    Loc.T("Группа «{0}» будет удалена. Все её заметки ({1}) останутся целы в разделе «Все».",
                          "Group \"{0}\" will be deleted. All {1} note(s) will remain safe under \"All\"."),
                    displayName, noteCount)
                : string.Format(Loc.T("Удалить группу «{0}»?", "Delete group \"{0}\"?"), displayName);

            if (!ConfirmDialog.Ask(dialogOwner ?? this, Loc.T("Удалить группу?", "Delete group?"), msg, Loc.T("Удалить", "Delete"), true))
                return;

            foreach (NoteItem n in _store.Notes)
            {
                if (n.FolderId == folder.Id) n.FolderId = "";
            }
            _store.Folders.Remove(folder);
            if (_selectedFolderId == folder.Id) _selectedFolderId = "all";
            SaveStoreAndMaybeSync();
            RefreshAll();
            TelemetryClient.RecordAction("group_delete", true, 0, "total=" + _store.Folders.Count);
            ShowToast(Loc.T("Группа удалена: ", "Group deleted: ") + displayName);
        }

        private void RefreshFolderStrip()
        {
            double prevOffset = _folderScroll != null ? _folderScroll.HorizontalOffset : 0;
            _folderStrip.Children.Clear();
            UpdateFolderHeading();
            _folderStrip.Children.Add(MakeFolderPill("all", Loc.T("Все", "All"), null));
            foreach (FolderItem f in _store.Folders)
                _folderStrip.Children.Add(MakeFolderPill(f.Id, Loc.FolderDisplayName(f.Id, f.Name), f));
            _folderStrip.Children.Add(MakeFolderPill("hidden", (_vaultUnlocked ? "🔓 " : "🔒 ") + Loc.T("Скрытые", "Hidden"), null));
            _folderStrip.Children.Add(MakeFolderPill("trash", Loc.T("Корзина", "Trash"), null));
            if (_folderScroll != null)
            {
                _folderScroll.ScrollToHorizontalOffset(prevOffset);
                Dispatcher.BeginInvoke((Action)delegate { UpdateFolderStripFades(); }, DispatcherPriority.Loaded);
            }
        }

        private void UpdateFolderHeading()
        {
            if (_selectedFolderId == "all") _folderHeadingText.Text = Loc.T("Все заметки ▾", "All notes ▾");
            else if (_selectedFolderId == "hidden") _folderHeadingText.Text = Loc.T("Скрытые ▾", "Hidden ▾");
            else if (_selectedFolderId == "trash") _folderHeadingText.Text = Loc.T("Корзина ▾", "Trash ▾");
            else
            {
                FolderItem f = _store.Folders.FirstOrDefault(x => x.Id == _selectedFolderId);
                _folderHeadingText.Text = (f != null ? Loc.FolderDisplayName(f.Id, f.Name) : Loc.T("Заметки", "Notes")) + " ▾";
            }
        }

        private Border MakeFolderPill(string id, string label, FolderItem customFolder)
        {
            bool active = _selectedFolderId == id;
            Border b = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 4.5, 9, 4.5), Margin = new Thickness(0, 0, 5, 0),
                Cursor = Cursors.Hand, BorderThickness = new Thickness(1),
                Background = UiTheme.B(active ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput),
                BorderBrush = UiTheme.B(active ? UiTheme.AccentBorder : UiTheme.BorderSubtle),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1.0, 1.0)
            };
            b.Child = new TextBlock
            {
                Text = label, Foreground = UiTheme.B(active ? UiTheme.AccentText : UiTheme.TextSecondary),
                FontSize = 11.8, FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium
            };
            b.MouseEnter += delegate { if (!active) b.BorderBrush = UiTheme.B(UiTheme.BorderStrong); };
            b.MouseLeave += delegate { if (!active) b.BorderBrush = UiTheme.B(UiTheme.BorderSubtle); };
            UiTheme.AttachSpringPress(b, 0.94);
            b.MouseLeftButtonDown += delegate { SelectFolder(id); };

            ContextMenu cm = new ContextMenu();
            if (customFolder != null)
            {
                b.ToolTip = label + " · " + Loc.T("ПКМ — изменить или удалить", "Right-click to edit or delete");
                MenuItem edit = new MenuItem { Header = Loc.T("✎  Изменить группу…", "✎  Edit group…") };
                edit.Click += delegate
                {
                    FolderDialog fd = new FolderDialog(this, customFolder);
                    if (fd.ShowDialog() == true)
                    {
                        customFolder.Name = fd.FolderName;
                        customFolder.Icon = fd.SelectedIcon;
                        SaveStoreAndMaybeSync();
                        RefreshAll();
                    }
                };
                MenuItem del = new MenuItem { Header = Loc.T("🗑  Удалить группу", "🗑  Delete group") };
                del.Click += delegate { DeleteFolderWithConfirm(this, customFolder); };
                cm.Items.Add(edit);
                cm.Items.Add(del);
                cm.Items.Add(new Separator());
            }
            MenuItem addNew = new MenuItem { Header = Loc.T("+  Добавить группу…", "+  Add group…") };
            addNew.Click += delegate { CreateNewFolderDialog(); };
            MenuItem manageAll = new MenuItem { Header = Loc.T("⚙  Управление группами…", "⚙  Manage groups…") };
            manageAll.Click += delegate { OpenManageGroupsDialog(); };
            cm.Items.Add(addNew);
            cm.Items.Add(manageAll);
            b.ContextMenu = cm;
            return b;
        }

        private void SelectFolder(string folderId)
        {
            FlushActiveNoteIfDirty();
            _selectedFolderId = folderId; _selectedNoteIds.Clear(); _selectMode = false;
            if (folderId == "hidden" && !_vaultUnlocked) { RefreshFolderStrip(); RefreshNotesList(); LoadActiveNoteIntoEditor(); return; }
            List<NoteItem> vis = GetFilteredNotes();
            if (vis.Count > 0 && !vis.Any(n => n.Id == _selectedNoteId)) _selectedNoteId = vis[0].Id;
            else if (vis.Count == 0) _selectedNoteId = null;
            RefreshNotesView();
        }

        private List<NoteItem> GetFilteredNotes()
        {
            IEnumerable<NoteItem> q;
            if (_selectedFolderId == "trash") q = _store.Notes.Where(n => n.IsTrashed);
            else if (_selectedFolderId == "hidden") { if (!_vaultUnlocked) return new List<NoteItem>(); q = _store.Notes.Where(n => !n.IsTrashed && n.IsHidden); }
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
                    return false;
                });
            }
            if (_settings.sortMode == "created") return q.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.CreatedUtcTicks).ToList();
            if (_settings.sortMode == "title") return q.OrderByDescending(n => n.IsPinned).ThenBy(n => (GetPreviewPayload(n).Title ?? "").ToLowerInvariant()).ToList();
            return q.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.UpdatedUtcTicks).ToList();
        }

        private NotePayload GetPreviewPayload(NoteItem n)
        {
            if (n.IsHidden)
            {
                if (_vaultUnlocked && _vaultKey != null && !string.IsNullOrEmpty(n.EncryptedPayload))
                {
                    try { return _storage.DecryptNotePayload(n, _vaultKey); }
                    catch (Exception ex) { Win32Helper.LogError("DecryptPreview", ex); return new NotePayload { Title = Loc.T("Ошибка расшифровки", "Decryption error") }; }
                }
                return new NotePayload { Title = Loc.T("Скрытая заметка", "Hidden note") };
            }
            return _storage.ExtractPayload(n);
        }

        private void RefreshNotesList()
        {
            double savedScroll = _notesScroll != null ? _notesScroll.VerticalOffset : 0;
            _notesListHost.Children.Clear();
            UpdateBatchBar();

            if (_selectedFolderId == "hidden" && !_vaultUnlocked)
            {
                _notesCountLbl.Text = "";
                Border lockCard = new Border
                {
                    Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.MakeSpecularBorder(), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14), Padding = new Thickness(24, 34, 24, 34), Margin = new Thickness(0, 8, 0, 0)
                };
                StackPanel lp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                lp.Children.Add(new TextBlock { Text = "🔒", FontSize = 40, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) });
                lp.Children.Add(new TextBlock { Text = Loc.T("Скрытые заметки", "Hidden Vault"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 16.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
                lp.Children.Add(new TextBlock { Text = Loc.T("Зашифровано AES-256-CBC + HMAC с вашим паролем.", "Encrypted with AES-256-CBC + HMAC using your password."), Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 18) });
                Button ub = UiTheme.MakeAmberButton(_store.Vault.IsConfigured ? Loc.T("Ввести пароль", "Enter password") : Loc.T("Создать пароль", "Create password"), 13);
                ub.HorizontalAlignment = HorizontalAlignment.Center; ub.Click += delegate { PromptUnlockOrSetupVault(); };
                lp.Children.Add(ub); lockCard.Child = lp; _notesListHost.Children.Add(lockCard);
                return;
            }

            if (_selectedFolderId == "hidden" && _vaultUnlocked)
            {
                Border bn = new Border { Background = UiTheme.B(UiTheme.AccentSoftBg), BorderBrush = UiTheme.B(UiTheme.AccentBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 10) };
                DockPanel bd = new DockPanel();
                bd.Children.Add(new TextBlock { Text = Loc.T("🔓 Сейф открыт", "🔓 Vault unlocked"), Foreground = UiTheme.B(UiTheme.AccentText), FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                Button lk = UiTheme.MakeGlassButton(Loc.T("Заблокировать", "Lock"), 11.8); lk.Padding = new Thickness(10, 4, 10, 4); lk.HorizontalAlignment = HorizontalAlignment.Right;
                lk.Click += delegate { LockVault(true); }; bd.Children.Add(lk); bn.Child = bd; _notesListHost.Children.Add(bn);
            }

            if (_selectedFolderId == "trash" && _store.Notes.Any(n => n.IsTrashed))
            {
                Border tb = new Border { Background = UiTheme.B(UiTheme.IsLight ? "#12E53935" : "#22FF453A"), BorderBrush = UiTheme.B("#40FF453A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 10) };
                DockPanel td = new DockPanel();
                td.Children.Add(new TextBlock { Text = Loc.T("Корзина", "Trash"), Foreground = UiTheme.B(UiTheme.StatusRed), FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                Button em = UiTheme.MakeDangerButton(Loc.T("Очистить", "Empty"), 11.8); em.Padding = new Thickness(10, 4, 10, 4); em.HorizontalAlignment = HorizontalAlignment.Right;
                em.Click += delegate
                {
                    if (ConfirmDialog.Ask(this, Loc.T("Очистить корзину?", "Empty Trash?"), Loc.T("Все заметки в корзине будут удалены безвозвратно.", "All notes in Trash will be permanently deleted."), Loc.T("Удалить", "Delete"), true))
                    { _store.Notes.RemoveAll(n => n.IsTrashed); _selectedNoteId = null; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Корзина очищена", "Trash emptied")); }
                };
                td.Children.Add(em); tb.Child = td; _notesListHost.Children.Add(tb);
            }

            List<NoteItem> items = GetFilteredNotes();
            _notesCountLbl.Text = items.Count.ToString();

            if (items.Count == 0)
            {
                _notesListHost.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(_searchQuery) ? Loc.T("Нет заметок — нажмите «+».", "No notes yet — click '+'.") : Loc.T("Ничего не найдено.", "No matches."),
                    Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 13.5, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 42, 0, 0)
                });
                return;
            }

            int idx = 0;
            List<NoteItem> pinned = items.Where(n => n.IsPinned).ToList();
            List<NoteItem> regular = items.Where(n => !n.IsPinned).ToList();
            if (pinned.Count > 0)
            {
                _notesListHost.Children.Add(new TextBlock { Text = Loc.T("Закреплённые", "Pinned"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.8, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 2, 0, 6) });
                RenderNotesGroup(pinned, ref idx);
            }
            if (regular.Count > 0)
            {
                if (pinned.Count > 0) _notesListHost.Children.Add(new TextBlock { Text = Loc.T("Остальные", "Others"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.8, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 4, 0, 6) });
                RenderNotesGroup(regular, ref idx);
            }
            _firstListRender = false;
            if (_notesScroll != null && savedScroll > 0) _notesScroll.ScrollToVerticalOffset(savedScroll);
        }

        private void RenderNotesGroup(List<NoteItem> group, ref int idx)
        {
            if (_settings.viewMode == "grid")
            {
                UniformGrid ug = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 8) };
                foreach (NoteItem n in group) { Border c = MakeNoteCard(n, true); if (_firstListRender) UiTheme.AnimateStaggerItem(c, idx++); ug.Children.Add(c); }
                _notesListHost.Children.Add(ug);
            }
            else
            {
                StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
                foreach (NoteItem n in group) { Border c = MakeNoteCard(n, false); if (_firstListRender) UiTheme.AnimateStaggerItem(c, idx++); sp.Children.Add(c); }
                _notesListHost.Children.Add(sp);
            }
        }

        // Calm minimalist note card
        private Border MakeNoteCard(NoteItem n, bool isGrid)
        {
            ThemeInfo th = NoteThemes.Get(n.ThemeId);
            NotePayload p = GetPreviewPayload(n);
            bool isSelected = n.Id == _selectedNoteId && !_selectMode;
            bool isChecked = _selectedNoteIds.Contains(n.Id);

            string bgHex = UiTheme.IsLight ? th.LightCardBg : th.DarkCardBg;
            string bdHex = UiTheme.IsLight ? th.LightBorder : th.DarkBorder;

            Border card = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = UiTheme.B(bgHex),
                BorderBrush = (isSelected || isChecked) ? UiTheme.B(UiTheme.AccentAmber) : UiTheme.B(bdHex),
                BorderThickness = new Thickness((isSelected || isChecked) ? 1.8 : 1),
                Padding = new Thickness(14, 13, 14, 12),
                Margin = isGrid ? new Thickness(2, 0, 6, 8) : new Thickness(0, 0, 2, 7),
                Cursor = Cursors.Hand,
                MinHeight = isGrid ? 124 : 68
            };
            if (UiTheme.IsLight)
                card.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 10, ShadowDepth = 2, Opacity = 0.05 };

            StackPanel sp = new StackPanel();
            DockPanel titleRow = new DockPanel();
            if (_selectMode)
            {
                Border cb = new Border
                {
                    Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                    Background = isChecked ? UiTheme.B(UiTheme.AccentAmber) : Brushes.Transparent,
                    BorderBrush = UiTheme.B(isChecked ? UiTheme.AccentAmber : UiTheme.TextMuted), BorderThickness = new Thickness(1.6),
                    Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
                    Child = isChecked ? new TextBlock { Text = "✓", Foreground = UiTheme.B(UiTheme.AccentOnBtn), FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null
                };
                DockPanel.SetDock(cb, Dock.Left); titleRow.Children.Add(cb);
            }
            if (n.IsPinned)
            {
                TextBlock pin = new TextBlock { Text = "📌", FontSize = 10.5, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8 };
                DockPanel.SetDock(pin, Dock.Right); titleRow.Children.Add(pin);
            }

            titleRow.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(p.Title) ? Loc.T("Без названия", "Untitled") : p.Title,
                Foreground = UiTheme.B(string.IsNullOrEmpty(p.Title) ? UiTheme.TextMuted : UiTheme.TextPrimary),
                FontSize = 14.8, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis
            });
            sp.Children.Add(titleRow);

            string snippet = (p.BodyText ?? "").Replace("\r\n", " ").Replace("\n", " ").Trim();
            if (string.IsNullOrEmpty(snippet) && p.Checklist != null && p.Checklist.Count > 0)
                snippet = (p.Checklist[0].IsChecked ? "✓ " : "○ ") + p.Checklist[0].Text;
            if (!string.IsNullOrEmpty(snippet))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = snippet, Foreground = UiTheme.B(UiTheme.TextSecondary),
                    FontSize = 12.8, Margin = new Thickness(0, 5, 0, 0),
                    MaxHeight = isGrid ? 52 : 20, TextWrapping = isGrid ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis, LineHeight = 17.5
                });
            }

            // Quiet monochrome bottom row
            DockPanel metaRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            TextBlock ts = new TextBlock { Text = Loc.FormatRelativeDate(n.UpdatedUtc), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.2, VerticalAlignment = VerticalAlignment.Center };
            Typography.SetNumeralAlignment(ts, FontNumeralAlignment.Tabular);
            metaRow.Children.Add(ts);

            StackPanel badges = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (p.Checklist != null && p.Checklist.Count > 0)
                badges.Children.Add(new TextBlock { Text = string.Format("✓{0}/{1}", p.Checklist.Count(c => c.IsChecked), p.Checklist.Count), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 10.8, Margin = new Thickness(6, 0, 0, 0) });
            if (p.MindMaps != null && p.MindMaps.Count > 0)
            {
                StackPanel mmBadge = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                mmBadge.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 1,5.5 L 4.5,5.5 M 4.5,5.5 C 6,5.5 6.5,2.5 8,2.5 L 10.5,2.5 M 4.5,5.5 C 6,5.5 6.5,8.5 8,8.5 L 10.5,8.5"),
                    Stroke = UiTheme.B(UiTheme.AccentText), StrokeThickness = 1.2,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    Width = 11, Height = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0)
                });
                mmBadge.Children.Add(new TextBlock { Text = p.MindMaps.Count.ToString(), Foreground = UiTheme.B(UiTheme.AccentText), FontSize = 10.6, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                badges.Children.Add(mmBadge);
            }
            if (p.Images != null && p.Images.Count > 0)
                badges.Children.Add(new TextBlock { Text = "🖼", FontSize = 10.8, Margin = new Thickness(5, 0, 0, 0), Opacity = 0.72 });
            if (p.Audios != null && p.Audios.Count > 0)
                badges.Children.Add(new TextBlock { Text = "🎙", FontSize = 10.8, Margin = new Thickness(5, 0, 0, 0), Opacity = 0.72 });
            if (n.ReminderLocal.HasValue)
                badges.Children.Add(new TextBlock { Text = "⏰", FontSize = 10.8, Margin = new Thickness(5, 0, 0, 0), Foreground = UiTheme.B(UiTheme.AccentText) });
            metaRow.Children.Add(badges);
            sp.Children.Add(metaRow);

            card.Child = sp;
            card.ContextMenu = BuildNoteCardContextMenu(n);
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.RenderTransform = new ScaleTransform(1.0, 1.0);
            UiTheme.AttachSpringPress(card, 0.985);
            card.MouseEnter += delegate { if (!isSelected && !isChecked) card.BorderBrush = UiTheme.B(UiTheme.BorderStrong); };
            card.MouseLeave += delegate { if (!isSelected && !isChecked) card.BorderBrush = UiTheme.B(bdHex); };
            card.MouseLeftButtonDown += delegate
            {
                if (_selectMode)
                {
                    if (_selectedNoteIds.Contains(n.Id)) _selectedNoteIds.Remove(n.Id); else _selectedNoteIds.Add(n.Id);
                    RefreshNotesList(); UpdateBatchBar(); return;
                }
                ClosePopovers();
                FlushActiveNoteIfDirty();
                _selectedNoteId = n.Id; RefreshNotesList(); LoadActiveNoteIntoEditor();
                UiTheme.AnimateFadeSlide(_editorContentGrid, 6, 170);
            };
            return card;
        }

        private ContextMenu BuildNoteCardContextMenu(NoteItem target)
        {
            ContextMenu cm = new ContextMenu();
            MenuItem miPin = new MenuItem { Header = target.IsPinned ? Loc.T("Открепить", "Unpin") : Loc.T("Закрепить", "Pin") };
            miPin.Click += delegate { target.IsPinned = !target.IsPinned; SaveStoreAndMaybeSync(); RefreshNotesList(); };
            cm.Items.Add(miPin);

            MenuItem miDup = new MenuItem { Header = Loc.T("Дублировать", "Duplicate") };
            miDup.Click += delegate { _selectedNoteId = target.Id; LoadActiveNoteIntoEditor(); DuplicateActiveNote(); };
            cm.Items.Add(miDup);

            if (!target.IsTrashed && !target.IsHidden)
            {
                MenuItem moveSub = new MenuItem { Header = Loc.T("Переместить в группу", "Move to group") };
                MenuItem noGrp = new MenuItem { Header = "○  " + Loc.T("Без группы", "No group") };
                noGrp.Click += delegate { target.FolderId = ""; target.UpdatedUtcTicks = DateTime.UtcNow.Ticks; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Убрано из группы", "Removed from group")); };
                moveSub.Items.Add(noGrp);
                foreach (FolderItem f in _store.Folders)
                {
                    FolderItem capF = f;
                    MenuItem fm = new MenuItem { Header = capF.Icon + "  " + Loc.FolderDisplayName(capF.Id, capF.Name) };
                    fm.Click += delegate { target.FolderId = capF.Id; target.UpdatedUtcTicks = DateTime.UtcNow.Ticks; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Перенесено: ", "Moved: ") + Loc.FolderDisplayName(capF.Id, capF.Name)); };
                    moveSub.Items.Add(fm);
                }
                cm.Items.Add(moveSub);
            }

            MenuItem miHide = new MenuItem { Header = target.IsHidden ? Loc.T("Вернуть из сейфа", "Restore from vault") : Loc.T("Скрыть в сейф AES-256", "Hide in AES-256 vault") };
            miHide.Click += delegate { _selectedNoteId = target.Id; LoadActiveNoteIntoEditor(); ToggleHideActiveNote(); };
            cm.Items.Add(miHide);

            cm.Items.Add(new Separator());
            if (target.IsTrashed)
            {
                MenuItem miRes = new MenuItem { Header = Loc.T("↺ Восстановить", "↺ Restore") };
                miRes.Click += delegate { target.IsTrashed = false; target.TrashedUtcTicks = null; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Восстановлено", "Restored")); };
                MenuItem miPerm = new MenuItem { Header = Loc.T("Удалить навсегда", "Delete permanently") };
                miPerm.Click += delegate
                {
                    if (ConfirmDialog.Ask(this, Loc.T("Удалить навсегда?", "Delete permanently?"), Loc.T("Заметка будет удалена без возможности восстановления.", "This note will be permanently deleted."), Loc.T("Удалить", "Delete"), true))
                    {
                        _store.Notes.Remove(target);
                        if (_selectedNoteId == target.Id) _selectedNoteId = null;
                        SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Удалено навсегда", "Permanently deleted"));
                    }
                };
                cm.Items.Add(miRes); cm.Items.Add(miPerm);
            }
            else
            {
                MenuItem miTrash = new MenuItem { Header = Loc.T("Переместить в корзину", "Move to Trash") };
                miTrash.Click += delegate { target.IsTrashed = true; target.TrashedUtcTicks = DateTime.UtcNow.Ticks; if (_selectedNoteId == target.Id) _selectedNoteId = null; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Перемещено в корзину", "Moved to Trash")); };
                cm.Items.Add(miTrash);
            }
            return cm;
        }

        private void SetViewMode(string mode)
        {
            _settings.viewMode = mode; _storage.SaveSettings(_settings);
            _btnGridView.Foreground = UiTheme.B(mode == "grid" ? UiTheme.AccentText : UiTheme.TextMuted);
            _btnListView.Foreground = UiTheme.B(mode == "list" ? UiTheme.AccentText : UiTheme.TextMuted);
            RefreshNotesList();
        }

        // ====== Active Editor Load / Save ======
        private NoteItem GetActiveNote() { return string.IsNullOrEmpty(_selectedNoteId) ? null : _store.Notes.FirstOrDefault(n => n.Id == _selectedNoteId); }

        private void LoadActiveNoteIntoEditor()
        {
            NoteItem n = GetActiveNote();
            if (n == null || (n.IsHidden && !_vaultUnlocked))
            {
                _activePayload = null;
                _editorEmptyState.Visibility = Visibility.Visible;
                _editorContentGrid.Visibility = Visibility.Collapsed;
                _editorCard.Background = UiTheme.B(UiTheme.Surface);
                _editorCard.BorderBrush = UiTheme.MakeSpecularBorder();
                return;
            }
            _suppressEditorEvents = true;
            ClosePopovers();
            _editorEmptyState.Visibility = Visibility.Collapsed;
            _editorContentGrid.Visibility = Visibility.Visible;
            if (_trashBanner != null) _trashBanner.Visibility = n.IsTrashed ? Visibility.Visible : Visibility.Collapsed;

            if (n.IsHidden) { try { _activePayload = _storage.DecryptNotePayload(n, _vaultKey); } catch { _activePayload = new NotePayload(); } }
            else _activePayload = _storage.ExtractPayload(n);

            ThemeInfo th = NoteThemes.Get(n.ThemeId);
            _editorCard.Background = UiTheme.B(UiTheme.IsLight ? th.LightEditorBg : th.DarkEditorBg);
            _editorCard.BorderBrush = UiTheme.B(UiTheme.IsLight ? th.LightBorder : th.DarkBorder);

            foreach (UIElement el in _skinDotsRow.Children)
            {
                StackPanel cell = el as StackPanel; if (cell == null) continue;
                Border dot = cell.Children[0] as Border; if (dot == null) continue;
                bool active = (string)cell.Tag == th.Id;
                dot.BorderThickness = new Thickness(active ? 2.6 : 1.2);
                dot.BorderBrush = UiTheme.B(active ? UiTheme.AccentAmber : UiTheme.BorderStrong);
            }

            FolderItem f = _store.Folders.FirstOrDefault(x => x.Id == n.FolderId);
            _btnFolderMove.Content = (f != null ? Loc.FolderDisplayName(f.Id, f.Name) : Loc.T("Без группы", "No group")) + " ▾";
            _btnPinNote.Foreground = UiTheme.B(n.IsPinned ? UiTheme.AccentText : UiTheme.TextSecondary);

            _editorTitleBox.Text = _activePayload.Title ?? "";
            _editorTitlePlaceholder.Visibility = string.IsNullOrEmpty(_editorTitleBox.Text) ? Visibility.Visible : Visibility.Collapsed;

            FlowDocument doc = new FlowDocument { PagePadding = new Thickness(0), LineHeight = 26, Foreground = UiTheme.B(UiTheme.TextPrimary) };
            bool loadedRtf = false;
            if (!string.IsNullOrEmpty(_activePayload.BodyRtfBase64))
            {
                try
                {
                    using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(_activePayload.BodyRtfBase64)))
                    {
                        new TextRange(doc.ContentStart, doc.ContentEnd).Load(ms, DataFormats.Rtf);
                        NormalizeFlowDocumentColorsForTheme(doc);
                        loadedRtf = true;
                    }
                }
                catch { loadedRtf = false; }
            }
            if (!loadedRtf)
            {
                Paragraph para = new Paragraph(new Run(_activePayload.BodyText ?? "")) { Foreground = UiTheme.B(UiTheme.TextPrimary) };
                doc.Blocks.Add(para);
            }
            _editorBodyBox.Document = doc;
            UpdateBodyPlaceholder();

            RefreshTagsUI(); RefreshChecklistUI(); RefreshMindMapUI(); RefreshAudioUI(); RefreshMediaUI(); UpdateEditorMeta();
            _isDirty = false; _suppressEditorEvents = false;
        }

        // Adapts neutral default RTF ink colors (black/white) when switching Light <-> Dark themes, keeping colored highlights intact!
        private static void NormalizeFlowDocumentColorsForTheme(FlowDocument doc)
        {
            SolidColorBrush targetInk = UiTheme.B(UiTheme.TextPrimary);
            doc.Foreground = targetInk;
            foreach (Block b in doc.Blocks)
                NormalizeTextElementColors(b, targetInk);
        }

        private static void NormalizeTextElementColors(TextElement el, SolidColorBrush targetInk)
        {
            SolidColorBrush sb = el.Foreground as SolidColorBrush;
            if (sb != null && IsNeutralThemeInk(sb.Color))
                el.Foreground = targetInk;

            Paragraph p = el as Paragraph;
            if (p != null) { foreach (Inline inl in p.Inlines) NormalizeTextElementColors(inl, targetInk); return; }
            Span sp = el as Span;
            if (sp != null) { foreach (Inline inl in sp.Inlines) NormalizeTextElementColors(inl, targetInk); return; }
            System.Windows.Documents.List lst = el as System.Windows.Documents.List;
            if (lst != null) { foreach (ListItem li in lst.ListItems) foreach (Block b in li.Blocks) NormalizeTextElementColors(b, targetInk); return; }
            Section sec = el as Section;
            if (sec != null) { foreach (Block b in sec.Blocks) NormalizeTextElementColors(b, targetInk); }
        }

        private static bool IsNeutralThemeInk(Color c)
        {
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            int min = Math.Min(c.R, Math.Min(c.G, c.B));
            if (max - min > 24) return false; // colorful highlight -> preserve!
            return (max >= 210) || (max <= 55); // near-white or near-black default text
        }

        private void UpdateEditorMeta()
        {
            NoteItem n = GetActiveNote();
            if (n == null) { _editorMetaLbl.Text = ""; return; }
            string plain = GetPlainTextFromEditor();
            StringBuilder sb = new StringBuilder();
            sb.Append(Loc.FormatRelativeDate(n.UpdatedUtc));
            sb.Append("  |  ");
            sb.Append(plain.Length);
            sb.Append(" ");
            sb.Append(Loc.T("симв.", "chars"));
            if (n.IsHidden) sb.Append("  |  AES-256");
            if (n.ReminderLocal.HasValue)
            {
                sb.Append("  |  ⏰ "); sb.Append(Loc.FormatReminder(n.ReminderLocal.Value));
                if (n.ReminderRepeat != "none") sb.Append(" (" + Loc.RepeatLabel(n.ReminderRepeat) + ")");
            }
            _editorMetaLbl.Text = sb.ToString();
        }

        private string GetPlainTextFromEditor()
        {
            return (new TextRange(_editorBodyBox.Document.ContentStart, _editorBodyBox.Document.ContentEnd).Text ?? "").TrimEnd('\r', '\n');
        }

        private string GetRtfBase64FromEditor()
        {
            try
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    new TextRange(_editorBodyBox.Document.ContentStart, _editorBodyBox.Document.ContentEnd).Save(ms, DataFormats.Rtf);
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
            catch { return ""; }
        }

        private void MarkDirty() { _isDirty = true; _autosaveTimer.Stop(); _autosaveTimer.Start(); }

        private void FlushActiveNoteIfDirty()
        {
            _autosaveTimer.Stop();
            if (!_isDirty || _suppressEditorEvents) return;
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null) { _isDirty = false; return; }
            _activePayload.Title = _editorTitleBox.Text ?? "";
            _activePayload.BodyText = GetPlainTextFromEditor();
            _activePayload.BodyRtfBase64 = GetRtfBase64FromEditor();
            if (n.IsHidden && _vaultUnlocked && _vaultKey != null) _storage.SaveNoteEncrypted(n, _activePayload, _vaultKey);
            else if (!n.IsHidden)
            {
                n.Title = _activePayload.Title; n.BodyText = _activePayload.BodyText; n.BodyRtfBase64 = _activePayload.BodyRtfBase64;
                n.Checklist = _activePayload.Checklist; n.Images = _activePayload.Images; n.Audios = _activePayload.Audios;
                n.MindMap = new List<MindMapNode>();
                n.MindMaps = _activePayload.MindMaps ?? new List<MindMapDiagram>();
                n.Tags = _activePayload.Tags; n.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
            }
            _isDirty = false; SaveStoreAndMaybeSync(); RefreshNotesList(); UpdateEditorMeta();
        }

        private void SaveStoreAndMaybeSync()
        {
            if (_demoMode) return;
            _storage.SaveStore(_store);
            if (_settings.autoCloudBackup && !string.IsNullOrEmpty(_settings.cloudBackupFolder))
            {
                try { _storage.SyncToCloudFolder(_store, _settings); } catch (Exception ex) { Win32Helper.LogError("AutoCloudSync", ex); }
            }
        }

        // ====== Tags / Checklist / MindMap / Voice / Media ======
        private void RefreshTagsUI()
        {
            _tagsStrip.Children.Clear();
            if (_activePayload == null || _activePayload.Tags == null || _activePayload.Tags.Count == 0) { _tagsStrip.Visibility = Visibility.Collapsed; return; }
            _tagsStrip.Visibility = Visibility.Visible;
            foreach (string tg in _activePayload.Tags)
            {
                string cap = tg;
                Border chip = new Border { CornerRadius = new CornerRadius(7), Background = UiTheme.B(UiTheme.AccentSoftBg), Padding = new Thickness(8, 2.5, 6, 2.5), Margin = new Thickness(0, 0, 6, 4) };
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = "#" + cap, Foreground = UiTheme.B(UiTheme.AccentText), FontSize = 11.8, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                Button rm = new Button { Content = "×", Foreground = UiTheme.B(UiTheme.TextSecondary), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(5, 0, 0, 0), FontSize = 12, Cursor = Cursors.Hand };
                rm.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><ContentPresenter/></ControlTemplate>");
                rm.Click += delegate { _activePayload.Tags.Remove(cap); MarkDirty(); RefreshTagsUI(); FlushActiveNoteIfDirty(); };
                sp.Children.Add(rm); chip.Child = sp; _tagsStrip.Children.Add(chip);
            }
        }

        private void PromptAddTag()
        {
            if (_activePayload == null) return;
            GlassDialogBase dlg = new GlassDialogBase(this, Loc.T("Добавить тег", "Add Tag"), 380, 210);
            StackPanel sp = new StackPanel();
            TextBox tb = UiTheme.MakeGlassTextBox("", 14, false); tb.Height = 40;
            sp.Children.Add(new TextBlock { Text = Loc.T("Название тега (без #):", "Tag name (without #):"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12.2, Margin = new Thickness(0, 0, 0, 6) });
            sp.Children.Add(tb);
            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Button ok = UiTheme.MakeAmberButton(Loc.T("Добавить", "Add"), 13);
            Action submit = delegate { string tag = (tb.Text ?? "").Trim().TrimStart('#'); if (string.IsNullOrEmpty(tag)) return; if (!_activePayload.Tags.Contains(tag)) _activePayload.Tags.Add(tag); MarkDirty(); RefreshTagsUI(); FlushActiveNoteIfDirty(); dlg.Close(); };
            ok.Click += delegate { submit(); }; tb.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submit(); };
            btns.Children.Add(ok); sp.Children.Add(btns); dlg.ContentHost.Children.Add(sp); dlg.Loaded += delegate { tb.Focus(); }; dlg.ShowDialog();
        }

        private void RefreshChecklistUI()
        {
            _checklistHost.Children.Clear();
            if (_activePayload == null || _activePayload.Checklist == null || _activePayload.Checklist.Count == 0) { _checklistSection.Visibility = Visibility.Collapsed; return; }
            _checklistSection.Visibility = Visibility.Visible;
            int total = _activePayload.Checklist.Count;
            _checklistBadge.Text = string.Format("{0}/{1}", _activePayload.Checklist.Count(c => c.IsChecked), total);

            for (int i = 0; i < total; i++)
            {
                ChecklistItem item = _activePayload.Checklist[i];
                DockPanel row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                Border cb = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand,
                    Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
                    Background = item.IsChecked ? UiTheme.B(UiTheme.AccentAmber) : Brushes.Transparent,
                    BorderBrush = UiTheme.B(item.IsChecked ? UiTheme.AccentAmber : UiTheme.TextMuted), BorderThickness = new Thickness(1.8),
                    RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1),
                    Child = item.IsChecked ? new TextBlock { Text = "✓", Foreground = UiTheme.B(UiTheme.AccentOnBtn), FontSize = 12.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) } : null
                };
                DockPanel.SetDock(cb, Dock.Left); row.Children.Add(cb);
                Button del = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить", "Remove"), 26, 15);
                DockPanel.SetDock(del, Dock.Right); row.Children.Add(del);

                Grid tbWrap = new Grid { VerticalAlignment = VerticalAlignment.Center };
                TextBlock ph = new TextBlock { Text = Loc.T("Новый пункт…", "New item…"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 15, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Visibility = string.IsNullOrEmpty(item.Text) ? Visibility.Visible : Visibility.Collapsed };
                TextBox tb = new TextBox
                {
                    Text = item.Text ?? "", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Foreground = UiTheme.B(item.IsChecked ? UiTheme.TextMuted : UiTheme.TextPrimary),
                    CaretBrush = UiTheme.B(UiTheme.AccentAmber), FontSize = 15, FontFamily = UiTheme.AppFont(),
                    TextDecorations = item.IsChecked ? TextDecorations.Strikethrough : null, VerticalAlignment = VerticalAlignment.Center
                };
                tb.TextChanged += delegate { ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed; if (_suppressEditorEvents) return; item.Text = tb.Text; MarkDirty(); };
                tb.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; AddChecklistItem(""); } };
                tbWrap.Children.Add(ph); tbWrap.Children.Add(tb); row.Children.Add(tbWrap);

                cb.MouseLeftButtonDown += delegate { item.IsChecked = !item.IsChecked; MarkDirty(); RefreshChecklistUI(); FlushActiveNoteIfDirty(); };
                del.Click += delegate { _activePayload.Checklist.Remove(item); MarkDirty(); RefreshChecklistUI(); };
                _checklistHost.Children.Add(row);
            }
        }

        private void AddChecklistItem(string initialText)
        {
            if (GetActiveNote() == null || _activePayload == null) return;
            _activePayload.Checklist.Add(new ChecklistItem { Text = initialText, IsChecked = false });
            MarkDirty(); RefreshChecklistUI();
            if (_checklistHost.Children.Count > 0)
            {
                DockPanel last = _checklistHost.Children[_checklistHost.Children.Count - 1] as DockPanel;
                if (last != null)
                {
                    foreach (UIElement el in last.Children)
                    {
                        Grid g = el as Grid;
                        if (g != null) { foreach (UIElement c in g.Children) { TextBox tb = c as TextBox; if (tb != null) { tb.Focus(); break; } } }
                    }
                }
            }
        }

        private void AddNewMindMapDiagram()
        {
            if (GetActiveNote() == null || _activePayload == null) return;
            if (_activePayload.MindMaps == null) _activePayload.MindMaps = new List<MindMapDiagram>();
            int num = _activePayload.MindMaps.Count + 1;
            string rootTitle = num == 1 && !string.IsNullOrEmpty(_editorTitleBox.Text.Trim())
                ? _editorTitleBox.Text.Trim()
                : string.Format(Loc.T("Древо мыслей #{0}", "Mind Map #{0}"), num);
            MindMapDiagram diagram = MindMapDiagram.CreateStarter(rootTitle, Loc.IsEnglish);
            _activePayload.MindMaps.Add(diagram);
            MarkDirty();
            RefreshMindMapUI();
            FlushActiveNoteIfDirty();
            if (_editorScroll != null) _editorScroll.ScrollToEnd();
            ShowToast(string.Format(Loc.T("Древо мыслей #{0} добавлено", "Mind map #{0} added"), num));
        }

        private void RefreshMindMapUI()
        {
            _mindMapHost.Children.Clear();
            if (_activePayload == null || _activePayload.MindMaps == null || _activePayload.MindMaps.Count == 0)
            {
                _mindMapSection.Visibility = Visibility.Collapsed;
                return;
            }
            _mindMapSection.Visibility = Visibility.Visible;
            for (int i = 0; i < _activePayload.MindMaps.Count; i++)
            {
                MindMapDiagram cap = _activePayload.MindMaps[i];
                MindMapWidget widget = null;
                widget = new MindMapWidget(
                    cap,
                    false,
                    delegate { MarkDirty(); },
                    delegate
                    {
                        if (ConfirmDialog.Ask(this, Loc.T("Удалить древо мыслей?", "Delete Mind Map?"), Loc.T("Схема и все её ветки будут удалены из этой заметки.", "This diagram and all its branches will be removed from the note."), Loc.T("Удалить", "Delete"), true))
                        {
                            _activePayload.MindMaps.Remove(cap);
                            MarkDirty();
                            RefreshMindMapUI();
                            FlushActiveNoteIfDirty();
                            ShowToast(Loc.T("Схема удалена", "Mind map removed"));
                        }
                    },
                    delegate
                    {
                        MindMapFullscreenDialog fs = new MindMapFullscreenDialog(this, cap, delegate { MarkDirty(); }, delegate(string m) { ShowToast(m); });
                        fs.ShowDialog();
                        if (widget != null) { widget.RenderDiagram(); widget.FitToView(); }
                        FlushActiveNoteIfDirty();
                    },
                    delegate(string m) { ShowToast(m); });
                _mindMapHost.Children.Add(widget);
            }
        }

        private void OpenVoiceRecorderDialog()
        {
            NoteItem n = GetActiveNote();
            if (n == null || _activePayload == null || _demoMode) return;
            VoiceRecorderDialog dlg = new VoiceRecorderDialog(this);
            if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.SavedWavPath))
            {
                NoteAudio na = _storage.SaveAudioFileToMedia(dlg.SavedWavPath, dlg.MemoTitle, dlg.DurationSeconds, n.IsHidden && _vaultUnlocked, _vaultKey);
                try { File.Delete(dlg.SavedWavPath); } catch { }
                if (na != null) { _activePayload.Audios.Add(na); MarkDirty(); RefreshAudioUI(); FlushActiveNoteIfDirty(); ShowToast(Loc.T("Запись сохранена", "Voice memo saved")); }
            }
        }

        private void RefreshAudioUI()
        {
            _audioHost.Children.Clear();
            if (_activePayload == null || _activePayload.Audios == null || _activePayload.Audios.Count == 0) { _audioSection.Visibility = Visibility.Collapsed; return; }
            _audioSection.Visibility = Visibility.Visible;
            foreach (NoteAudio aud in _activePayload.Audios)
            {
                NoteAudio cap = aud;
                Border card = new Border { CornerRadius = new CornerRadius(12), Background = UiTheme.B(UiTheme.SurfaceInput), BorderBrush = UiTheme.B(UiTheme.BorderSubtle), BorderThickness = new Thickness(1), Padding = new Thickness(12, 9, 10, 9), Margin = new Thickness(0, 0, 0, 7) };
                DockPanel dp = new DockPanel();
                bool isPlaying = _playingAudioId == cap.Id;
                Button play = UiTheme.MakeAmberButton(isPlaying ? "■" : "▶", 12); play.Padding = new Thickness(12, 5, 12, 5); play.Margin = new Thickness(0, 0, 12, 0);
                DockPanel.SetDock(play, Dock.Left); dp.Children.Add(play);
                Button rm = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить", "Remove"), 26, 15);
                DockPanel.SetDock(rm, Dock.Right); dp.Children.Add(rm);
                StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                mid.Children.Add(new TextBlock { Text = cap.Title, Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.5, FontWeight = FontWeights.SemiBold });
                TextBlock dur = new TextBlock { Text = string.Format("{0:00}:{1:00}", cap.DurationSeconds / 60, cap.DurationSeconds % 60) + (cap.IsEncrypted ? " · AES-256" : ""), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.5 };
                Typography.SetNumeralAlignment(dur, FontNumeralAlignment.Tabular); mid.Children.Add(dur); dp.Children.Add(mid);
                play.Click += delegate
                {
                    try
                    {
                        if (_soundPlayer != null) { _soundPlayer.Stop(); _soundPlayer.Dispose(); _soundPlayer = null; }
                        if (_playingAudioId == cap.Id) { _playingAudioId = null; RefreshAudioUI(); return; }
                        byte[] wav = _storage.LoadAudioBytes(cap, _vaultKey);
                        if (wav != null) { _soundPlayer = new SoundPlayer(new MemoryStream(wav)); _soundPlayer.Play(); _playingAudioId = cap.Id; RefreshAudioUI(); }
                    }
                    catch (Exception ex) { Win32Helper.LogError("AudioPlay", ex); ShowToast(Loc.T("Ошибка воспроизведения", "Playback failed")); }
                };
                rm.Click += delegate { _activePayload.Audios.Remove(cap); MarkDirty(); RefreshAudioUI(); FlushActiveNoteIfDirty(); };
                card.Child = dp; _audioHost.Children.Add(card);
            }
        }

        private void OpenSketchDialog()
        {
            if (GetActiveNote() == null || _activePayload == null || _demoMode) return;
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
                string tplFolder = _store.Folders.Any(x => x.Id == t.FolderId) ? t.FolderId : "";
                NoteItem ni = new NoteItem { FolderId = tplFolder, ThemeId = t.ThemeId == "emerald" ? "mint" : t.ThemeId == "sapphire" ? "sky" : t.ThemeId == "rose" ? "rose" : t.ThemeId == "sage" ? "mint" : t.ThemeId, Title = Loc.T(t.NameRu, t.NameEn), BodyText = Loc.T(t.BodyRu, t.BodyEn) };
                string[] checks = Loc.IsEnglish ? t.CheckEn : t.CheckRu;
                if (checks != null) foreach (string c in checks) ni.Checklist.Add(new ChecklistItem { Text = c });
                if (t.AddMindMap)
                {
                    ni.MindMaps.Add(MindMapDiagram.CreateStarter(ni.Title, Loc.IsEnglish));
                }
                _store.Notes.Insert(0, ni); _selectedNoteId = ni.Id; _selectedFolderId = "all";
                if (_activeTab != "notes") { _activeTab = "notes"; RebuildUiPreservingState(); }
                SaveStoreAndMaybeSync(); RefreshNotesView();
                ShowToast(Loc.T("Создано по шаблону: ", "Created: ") + ni.Title);
            }
        }

        private void DuplicateActiveNote()
        {
            NoteItem src = GetActiveNote(); if (src == null || _activePayload == null) return;
            FlushActiveNoteIfDirty();
            NoteItem copy = new NoteItem { FolderId = src.FolderId, ThemeId = src.ThemeId, Title = (string.IsNullOrEmpty(_activePayload.Title) ? Loc.T("Без названия", "Untitled") : _activePayload.Title) + Loc.T(" (копия)", " (copy)"), BodyText = _activePayload.BodyText, BodyRtfBase64 = _activePayload.BodyRtfBase64 };
            foreach (ChecklistItem c in _activePayload.Checklist) copy.Checklist.Add(new ChecklistItem { Text = c.Text, IsChecked = c.IsChecked });
            foreach (MindMapDiagram d in _activePayload.MindMaps) copy.MindMaps.Add(d.Clone());
            foreach (string tg in _activePayload.Tags) copy.Tags.Add(tg);
            _store.Notes.Insert(0, copy); _selectedNoteId = copy.Id; SaveStoreAndMaybeSync(); RefreshNotesView();
            ShowToast(Loc.T("Дубликат создан", "Note duplicated"));
        }

        private void RefreshMediaUI()
        {
            _mediaStrip.Children.Clear();
            if (_activePayload == null || _activePayload.Images == null || _activePayload.Images.Count == 0) return;
            foreach (NoteImage img in _activePayload.Images)
            {
                NoteImage cap = img;
                BitmapImage bmp = _storage.LoadNoteBitmap(cap, _vaultKey, 320);
                Border card = new Border { Width = 168, Height = 116, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 10, 10), Background = UiTheme.B(UiTheme.SurfaceInput), BorderBrush = UiTheme.B(UiTheme.BorderSubtle), BorderThickness = new Thickness(1), ClipToBounds = true, Cursor = Cursors.Hand };
                Grid g = new Grid();
                if (bmp != null) { Image view = new Image { Source = bmp, Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.HighQuality); g.Children.Add(view); }
                else g.Children.Add(new TextBlock { Text = "🖼 " + cap.OriginalName, Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 11, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8) });
                Button rm = new Button { Content = "×", Width = 24, Height = 24, FontSize = 14, Foreground = Brushes.White, Background = UiTheme.B("#CC000000"), BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 5, 0), Cursor = Cursors.Hand };
                rm.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border CornerRadius='12' Background='{TemplateBinding Background}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>");
                rm.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; _activePayload.Images.Remove(cap); MarkDirty(); RefreshMediaUI(); FlushActiveNoteIfDirty(); };
                g.Children.Add(rm); card.Child = g;
                card.MouseLeftButtonDown += delegate { BitmapImage full = _storage.LoadNoteBitmap(cap, _vaultKey, 0); if (full != null) new ImageLightboxDialog(this, full, cap.OriginalName).ShowDialog(); };
                _mediaStrip.Children.Add(card);
            }
        }

        private void AttachPhotoToActiveNote()
        {
            if (GetActiveNote() == null || _activePayload == null) return;
            Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif", Multiselect = true };
            if (ofd.ShowDialog(this) == true) AddImageFilesToActiveNote(ofd.FileNames);
        }

        private void AddImageFilesToActiveNote(string[] files)
        {
            NoteItem n = GetActiveNote(); if (n == null || _activePayload == null || _demoMode) return;
            int added = 0;
            foreach (string path in files) { NoteImage img = _storage.CopyImageToMedia(path, n.IsHidden && _vaultUnlocked, _vaultKey); if (img != null) { _activePayload.Images.Add(img); added++; } }
            if (added > 0) { MarkDirty(); RefreshMediaUI(); FlushActiveNoteIfDirty(); ShowToast(string.Format(Loc.T("Добавлено фото: {0}", "Added images: {0}"), added)); }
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
                    if (ni != null) { _activePayload.Images.Add(ni); MarkDirty(); RefreshMediaUI(); FlushActiveNoteIfDirty(); ShowToast(Loc.T("Снимок вставлен ✓", "Image pasted ✓")); e.CancelCommand(); }
                }
            }
        }

        // ====== Formatting helpers ======
        private void ApplyTextToggle(DependencyProperty prop, object onVal, object offVal)
        {
            object cur = _editorBodyBox.Selection.GetPropertyValue(prop);
            _editorBodyBox.Selection.ApplyPropertyValue(prop, (cur != DependencyProperty.UnsetValue && cur.Equals(onVal)) ? offVal : onVal);
            MarkDirty();
        }
        private void ApplyTextDecoration(TextDecorationCollection dec)
        {
            TextDecorationCollection col = _editorBodyBox.Selection.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection;
            _editorBodyBox.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, (col != null && col.Count > 0 && col == dec) ? null : dec);
            MarkDirty();
        }
        private void ApplyFontSize(double size) { _editorBodyBox.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, size); MarkDirty(); }
        private void StepFontSize(double delta)
        {
            object cur = _editorBodyBox.Selection.GetPropertyValue(TextElement.FontSizeProperty);
            _editorBodyBox.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, Math.Max(11, Math.Min(36, (cur is double ? (double)cur : 16.0) + delta)));
            MarkDirty();
        }
        private void ApplyTextColor(string hex) { _editorBodyBox.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, UiTheme.B(hex)); MarkDirty(); }
        private void InsertBlockSnippet(string text) { _editorBodyBox.CaretPosition.InsertTextInRun(text); UpdateBodyPlaceholder(); MarkDirty(); }

        // ====== Note Actions ======
        private void CreateNewNote()
        {
            FlushActiveNoteIfDirty();
            if (_selectedFolderId == "hidden" && !_vaultUnlocked) { PromptUnlockOrSetupVault(); return; }
            string target = (_selectedFolderId == "all" || _selectedFolderId == "hidden" || _selectedFolderId == "trash") ? "" : _selectedFolderId;
            NoteItem n = new NoteItem { FolderId = target, ThemeId = "default", Title = "", BodyText = "" };
            if (_selectedFolderId == "hidden" && _vaultUnlocked && _vaultKey != null) _storage.SaveNoteEncrypted(n, new NotePayload(), _vaultKey);
            _store.Notes.Insert(0, n); _selectedNoteId = n.Id;
            if (_selectedFolderId == "trash") _selectedFolderId = "all";
            SaveStoreAndMaybeSync(); RefreshNotesView(); _editorTitleBox.Focus();
            TelemetryClient.RecordAction("note_create", true, 0, "total=" + _store.Notes.Count(x => !x.IsTrashed));
            UiTheme.AnimateFadeSlide(_editorContentGrid, 8, 200);
        }

        private void ApplyThemeToActiveNote(string themeId)
        {
            NoteItem n = GetActiveNote(); if (n == null) return;
            n.ThemeId = themeId; n.UpdatedUtcTicks = DateTime.UtcNow.Ticks;
            SaveStoreAndMaybeSync(); LoadActiveNoteIntoEditor(); RefreshNotesList();
        }

        private void ShowMoveFolderMenu()
        {
            NoteItem n = GetActiveNote(); if (n == null) return;
            ContextMenu cm = new ContextMenu();
            MenuItem noneMi = new MenuItem { Header = "○  " + Loc.T("Без группы", "No group") };
            noneMi.Click += delegate { n.FolderId = ""; n.UpdatedUtcTicks = DateTime.UtcNow.Ticks; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Убрано из группы", "Removed from group")); };
            cm.Items.Add(noneMi);
            foreach (FolderItem f in _store.Folders)
            {
                FolderItem cap = f;
                MenuItem mi = new MenuItem { Header = cap.Icon + "  " + Loc.FolderDisplayName(cap.Id, cap.Name) };
                mi.Click += delegate { n.FolderId = cap.Id; n.UpdatedUtcTicks = DateTime.UtcNow.Ticks; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Перенесено: ", "Moved: ") + Loc.FolderDisplayName(cap.Id, cap.Name)); };
                cm.Items.Add(mi);
            }
            cm.Items.Add(new Separator());
            MenuItem addMi = new MenuItem { Header = Loc.T("+  Новая группа…", "+  New group…") };
            addMi.Click += delegate { CreateNewFolderDialog(); };
            cm.Items.Add(addMi);
            cm.PlacementTarget = _btnFolderMove; cm.IsOpen = true;
        }

        private void TogglePinActiveNote()
        {
            NoteItem n = GetActiveNote(); if (n == null) return;
            n.IsPinned = !n.IsPinned; SaveStoreAndMaybeSync();
            _btnPinNote.Foreground = UiTheme.B(n.IsPinned ? UiTheme.AccentText : UiTheme.TextSecondary);
            RefreshNotesList(); ShowToast(n.IsPinned ? Loc.T("Закреплено", "Pinned") : Loc.T("Откреплено", "Unpinned"));
        }

        private void OpenReminderForActiveNote()
        {
            NoteItem n = GetActiveNote(); if (n == null) return;
            ReminderDialog rd = new ReminderDialog(this, n.ReminderLocal, n.ReminderRepeat);
            if (rd.ShowDialog() == true)
            {
                if (rd.ClearRequested) { n.ReminderUtcTicks = null; n.ReminderRepeat = "none"; n.ReminderNotified = false; ShowToast(Loc.T("Напоминание убрано", "Reminder removed")); }
                else { n.ReminderUtcTicks = rd.SelectedLocalDateTime.Value.ToUniversalTime().Ticks; n.ReminderRepeat = rd.SelectedRepeat; n.ReminderNotified = false; ShowToast(Loc.T("Напоминание: ", "Reminder: ") + Loc.FormatReminder(rd.SelectedLocalDateTime.Value)); }
                SaveStoreAndMaybeSync(); RefreshNotesList(); UpdateEditorMeta();
            }
        }

        private void PromptUnlockOrSetupVault()
        {
            if (!_store.Vault.IsConfigured)
            {
                VaultPasswordDialog dlg = new VaultPasswordDialog(this, VaultPasswordDialog.Mode.Setup, _store.Vault);
                if (dlg.ShowDialog() == true) { _store.Vault = CryptoVault.CreateConfig(dlg.ResultPassword); _vaultKey = CryptoVault.DeriveSessionKey(_store.Vault, dlg.ResultPassword); _vaultUnlocked = true; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Сейф AES-256 создан ✓", "AES-256 Vault ready ✓")); }
            }
            else
            {
                VaultPasswordDialog dlg = new VaultPasswordDialog(this, VaultPasswordDialog.Mode.Unlock, _store.Vault);
                if (dlg.ShowDialog() == true) { _vaultKey = CryptoVault.DeriveSessionKey(_store.Vault, dlg.ResultPassword); _vaultUnlocked = true; List<NoteItem> h = _store.Notes.Where(x => x.IsHidden && !x.IsTrashed).ToList(); if (h.Count > 0) _selectedNoteId = h[0].Id; RefreshNotesView(); ShowToast(Loc.T("Сейф открыт", "Vault unlocked")); }
            }
        }

        private void LockVault(bool showToast)
        {
            if (_vaultUnlocked && _selectedFolderId == "hidden") FlushActiveNoteIfDirty();
            _vaultUnlocked = false; if (_vaultKey != null) { Array.Clear(_vaultKey, 0, _vaultKey.Length); _vaultKey = null; }
            _activePayload = null; if (_selectedFolderId == "hidden") _selectedNoteId = null; RefreshNotesView();
            if (showToast) ShowToast(Loc.T("Сейф заблокирован 🔒", "Vault locked 🔒"));
        }

        private void ToggleHideActiveNote()
        {
            NoteItem n = GetActiveNote(); if (n == null) return; FlushActiveNoteIfDirty();
            if (!n.IsHidden)
            {
                if (!_store.Vault.IsConfigured || !_vaultUnlocked) { PromptUnlockOrSetupVault(); if (!_vaultUnlocked) return; }
                _storage.SaveNoteEncrypted(n, _storage.ExtractPayload(n), _vaultKey); SaveStoreAndMaybeSync();
                ShowToast(Loc.T("Скрыто и зашифровано 🔒", "Hidden & encrypted 🔒"));
                if (_selectedFolderId != "hidden") _selectedNoteId = null; RefreshNotesView();
            }
            else { if (!_vaultUnlocked) return; _storage.UnhideNote(n, _vaultKey); SaveStoreAndMaybeSync(); ShowToast(Loc.T("Возвращено из сейфа", "Restored from vault")); RefreshNotesView(); }
        }

        private void TrashOrRestoreActiveNote()
        {
            NoteItem n = GetActiveNote(); if (n == null) return;
            if (n.IsTrashed) { n.IsTrashed = false; n.TrashedUtcTicks = null; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Восстановлено", "Restored")); }
            else { n.IsTrashed = true; n.TrashedUtcTicks = DateTime.UtcNow.Ticks; _selectedNoteId = null; SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(Loc.T("Перемещено в корзину", "Moved to Trash")); }
        }

        private void DeleteActiveNotePermanently()
        {
            NoteItem n = GetActiveNote(); if (n == null) return;
            if (ConfirmDialog.Ask(this, Loc.T("Удалить навсегда?", "Delete permanently?"), Loc.T("Заметка будет удалена без возможности восстановления.", "This note will be permanently deleted."), Loc.T("Удалить", "Delete"), true))
            {
                _store.Notes.Remove(n);
                _selectedNoteId = null;
                SaveStoreAndMaybeSync();
                RefreshNotesView();
                ShowToast(Loc.T("Удалено навсегда", "Permanently deleted"));
            }
        }

        private void UpdateBatchBar() { _batchBar.Visibility = _selectMode ? Visibility.Visible : Visibility.Collapsed; _batchCountLbl.Text = string.Format(Loc.T("Выбрано: {0}", "Selected: {0}"), _selectedNoteIds.Count); }
        private void BatchPin() { foreach (NoteItem n in _store.Notes.Where(x => _selectedNoteIds.Contains(x.Id))) n.IsPinned = !n.IsPinned; SaveStoreAndMaybeSync(); _selectMode = false; _selectedNoteIds.Clear(); RefreshNotesView(); }
        private void BatchHideOrUnhide() { if (!_vaultUnlocked) { PromptUnlockOrSetupVault(); if (!_vaultUnlocked) return; } foreach (NoteItem n in _store.Notes.Where(x => _selectedNoteIds.Contains(x.Id)).ToList()) { if (!n.IsHidden) _storage.SaveNoteEncrypted(n, _storage.ExtractPayload(n), _vaultKey); else _storage.UnhideNote(n, _vaultKey); } SaveStoreAndMaybeSync(); _selectMode = false; _selectedNoteIds.Clear(); _selectedNoteId = null; RefreshNotesView(); }
        private void BatchTrash() { foreach (NoteItem n in _store.Notes.Where(x => _selectedNoteIds.Contains(x.Id))) n.IsTrashed = true; SaveStoreAndMaybeSync(); _selectMode = false; _selectedNoteIds.Clear(); _selectedNoteId = null; RefreshNotesView(); ShowToast(Loc.T("В корзине", "Moved to Trash")); }

        // ====== Tasks Refresh ======
        private void RefreshTasksView()
        {
            _activeTasksHost.Children.Clear(); _completedTasksHost.Children.Clear();
            List<TaskItem> active = _store.Tasks.Where(t => !t.IsCompleted).OrderByDescending(t => t.Priority).ThenByDescending(t => t.CreatedUtcTicks).ToList();
            List<TaskItem> done = _store.Tasks.Where(t => t.IsCompleted).OrderByDescending(t => t.CreatedUtcTicks).ToList();
            if (_activeTasksTitle != null)
                _activeTasksTitle.Text = string.Format("{0} · {1}", Loc.T("Активные", "Active"), active.Count);
            if (_toggleCompBtn != null)
                _toggleCompBtn.Content = string.Format("{0} ({1}) {2}", Loc.T("Выполненные", "Completed"), done.Count, _showCompletedTasks ? "▾" : "▸");
            if (active.Count == 0)
                _activeTasksHost.Children.Add(new TextBlock { Text = Loc.T("Все задачи выполнены ✨", "All caught up ✨"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 28, 0, 12) });
            foreach (TaskItem t in active) _activeTasksHost.Children.Add(MakeTaskRow(t));
            foreach (TaskItem t in done) _completedTasksHost.Children.Add(MakeTaskRow(t));
        }

        private Border MakeTaskRow(TaskItem t)
        {
            Border card = new Border
            {
                Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 12, 14, 12), Margin = new Thickness(0, 0, 0, 8)
            };
            DockPanel row = new DockPanel();
            Border cb = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = t.IsCompleted ? UiTheme.B(UiTheme.AccentAmber) : Brushes.Transparent,
                BorderBrush = UiTheme.B(t.IsCompleted ? UiTheme.AccentAmber : (t.Priority == 2 ? UiTheme.StatusRed : (t.Priority == 1 ? UiTheme.AccentAmber : UiTheme.TextMuted))), BorderThickness = new Thickness(1.8),
                Child = t.IsCompleted ? new TextBlock { Text = "✓", Foreground = UiTheme.B(UiTheme.AccentOnBtn), FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) } : null
            };
            cb.MouseLeftButtonDown += delegate { t.IsCompleted = !t.IsCompleted; SaveStoreAndMaybeSync(); RefreshTasksView(); };
            DockPanel.SetDock(cb, Dock.Left); row.Children.Add(cb);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string prioLbl = t.Priority == 2 ? Loc.T("Срочно", "High") : (t.Priority == 1 ? Loc.T("Важно", "Med") : "·");
            Button prioBtn = UiTheme.MakeInteractiveButton(prioLbl,
                UiTheme.B(t.Priority == 2 ? UiTheme.ColorFrom(UiTheme.IsLight ? "#1AE53935" : "#26FF453A") : (t.Priority == 1 ? UiTheme.AccentSoftBg : Colors.Transparent)),
                UiTheme.B(t.Priority == 2 ? UiTheme.StatusRed : (t.Priority == 1 ? UiTheme.AccentText : UiTheme.TextMuted)),
                UiTheme.B(t.Priority > 0 ? UiTheme.BorderSubtle : Colors.Transparent),
                new Thickness(8, 3, 8, 3), 11.2, 7.0, false, false, false);
            prioBtn.ToolTip = Loc.T("Сменить приоритет", "Cycle priority");
            prioBtn.Margin = new Thickness(0, 0, 4, 0);
            prioBtn.Click += delegate { t.Priority = (t.Priority + 1) % 3; SaveStoreAndMaybeSync(); RefreshTasksView(); };
            right.Children.Add(prioBtn);

            Button remBtn = UiTheme.MakeFlatIconButton("⏰", Loc.T("Напоминание", "Reminder"), 30, 14);
            remBtn.Foreground = UiTheme.B(t.DueLocal.HasValue ? UiTheme.AccentText : UiTheme.TextMuted);
            remBtn.Click += delegate
            {
                ReminderDialog rd = new ReminderDialog(this, t.DueLocal, t.Repeat);
                if (rd.ShowDialog() == true) { if (rd.ClearRequested) { t.DueUtcTicks = null; t.Repeat = "none"; t.ReminderNotified = false; } else { t.DueUtcTicks = rd.SelectedLocalDateTime.Value.ToUniversalTime().Ticks; t.Repeat = rd.SelectedRepeat; t.ReminderNotified = false; } SaveStoreAndMaybeSync(); RefreshTasksView(); }
            };
            Button delBtn = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить", "Delete"), 30, 16);
            delBtn.Click += delegate { _store.Tasks.Remove(t); SaveStoreAndMaybeSync(); RefreshTasksView(); };
            right.Children.Add(remBtn); right.Children.Add(delBtn); DockPanel.SetDock(right, Dock.Right); row.Children.Add(right);

            StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBox editBox = new TextBox
            {
                Text = t.Text ?? "", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = UiTheme.B(t.IsCompleted ? UiTheme.TextMuted : UiTheme.TextPrimary),
                CaretBrush = UiTheme.B(UiTheme.AccentAmber), FontSize = 15, FontWeight = FontWeights.Medium,
                FontFamily = UiTheme.AppFont(), TextDecorations = t.IsCompleted ? TextDecorations.Strikethrough : null,
                TextWrapping = TextWrapping.Wrap, Padding = new Thickness(0)
            };
            editBox.LostFocus += delegate
            {
                string nv = (editBox.Text ?? "").Trim();
                if (!string.IsNullOrEmpty(nv) && nv != t.Text) { t.Text = nv; SaveStoreAndMaybeSync(); }
                else editBox.Text = t.Text;
            };
            editBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; Keyboard.ClearFocus(); }
                else if (e.Key == Key.Escape) { e.Handled = true; editBox.Text = t.Text; Keyboard.ClearFocus(); }
            };
            mid.Children.Add(editBox);
            if (t.DueLocal.HasValue)
            {
                bool overdue = !t.IsCompleted && t.DueLocal.Value < DateTime.Now;
                mid.Children.Add(new TextBlock { Text = "⏰ " + Loc.FormatReminder(t.DueLocal.Value) + (t.Repeat != "none" ? " · " + Loc.RepeatLabel(t.Repeat) : ""), Foreground = UiTheme.B(overdue ? UiTheme.StatusRed : UiTheme.AccentText), FontSize = 12, Margin = new Thickness(0, 3, 0, 0) });
            }
            row.Children.Add(mid); card.Child = row; return card;
        }

        private void OpenTransferDialog()
        {
            FlushActiveNoteIfDirty();
            NoteItem active = GetActiveNote();
            FolderItem f = active != null ? _store.Folders.FirstOrDefault(x => x.Id == active.FolderId) : null;
            new TransferBackupDialog(this, _storage, _store, _settings, active, _activePayload, f != null ? Loc.FolderDisplayName(f.Id, f.Name) : Loc.T("Без группы", "No group"), delegate(string msg) { ShowToast(msg); }, delegate { RefreshAll(); }).ShowDialog();
        }

        private void OpenSettingsDialog()
        {
            FlushActiveNoteIfDirty();
            new SettingsAboutDialog(this, _storage, _settings, delegate { Topmost = _settings.topMost; SyncTrayIcon(); RebuildUiPreservingState(); }, delegate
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
                        _store.Vault = newCfg; _vaultKey = realNewKey; _vaultUnlocked = true;
                        SaveStoreAndMaybeSync(); ShowToast(Loc.T("Пароль обновлён ✓", "Password updated ✓"));
                    }
                }
            }, delegate(string msg) { ShowToast(msg); }, delegate { ForceExitImmediately(); }).ShowDialog();
        }

        private void OnWindowDragOver(object sender, DragEventArgs e) { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }
        private void OnWindowDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files == null || files.Length == 0) return;
            List<string> imgs = new List<string>(); int imp = 0;
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".webp" || ext == ".bmp" || ext == ".gif") imgs.Add(f);
                else if (ext == ".txt" || ext == ".md") { NoteItem ni = _storage.ImportTextFile(f, _selectedFolderId); _store.Notes.Insert(0, ni); _selectedNoteId = ni.Id; imp++; }
            }
            if (imgs.Count > 0) AddImageFilesToActiveNote(imgs.ToArray());
            if (imp > 0) { SaveStoreAndMaybeSync(); RefreshNotesView(); ShowToast(string.Format(Loc.T("Импортировано: {0}", "Imported: {0}"), imp)); }
        }

        private void BindGlobalShortcuts()
        {
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && (_showFormatSheet || _showSkinSheet))
                {
                    e.Handled = true;
                    ClosePopovers();
                    return;
                }
                if (Keyboard.Modifiers == ModifierKeys.Control)
                {
                    if (e.Key == Key.N) { e.Handled = true; CreateNewNote(); }
                    else if (e.Key == Key.K || e.Key == Key.F) { e.Handled = true; if (_activeTab != "notes") { _activeTab = "notes"; RebuildUiPreservingState(); } _searchBox.Focus(); _searchBox.SelectAll(); }
                    else if (e.Key == Key.S) { e.Handled = true; FlushActiveNoteIfDirty(); ShowToast(Loc.T("Сохранено ✓", "Saved ✓")); }
                    else if (e.Key == Key.D1) { e.Handled = true; if (_activeTab != "notes") { _activeTab = "notes"; RebuildUiPreservingState(); } }
                    else if (e.Key == Key.D2) { e.Handled = true; if (_activeTab != "tasks") { _activeTab = "tasks"; RebuildUiPreservingState(); } }
                }
                else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.H)
                {
                    e.Handled = true; if (_vaultUnlocked) LockVault(true); else SelectFolder("hidden");
                }
            };
        }

        private void SetupTimers()
        {
            _autosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _autosaveTimer.Tick += delegate { FlushActiveNoteIfDirty(); };
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                DoubleAnimation fade = UiTheme.MakeEaseIn(null, 0, 180);
                fade.Completed += delegate { if (_toastBorder.Opacity <= 0.02) _toastBorder.Visibility = Visibility.Collapsed; };
                _toastBorder.BeginAnimation(UIElement.OpacityProperty, fade);
                TranslateTransform tt = _toastBorder.RenderTransform as TranslateTransform;
                if (tt != null) tt.BeginAnimation(TranslateTransform.YProperty, UiTheme.MakeEaseIn(null, -12, 180));
            };
            _reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _reminderTimer.Tick += delegate { CheckDueReminders(); };
            if (!_demoMode) _reminderTimer.Start();
        }

        private void CheckDueReminders()
        {
            DateTime nowUtc = DateTime.UtcNow; bool changed = false;
            foreach (NoteItem n in _store.Notes)
            {
                if (n.IsTrashed || !n.ReminderUtcTicks.HasValue || n.ReminderNotified) continue;
                DateTime due = new DateTime(n.ReminderUtcTicks.Value, DateTimeKind.Utc);
                if (due <= nowUtc)
                {
                    NotifyReminder(n.IsHidden ? Loc.T("Скрытое напоминание", "Hidden Reminder") : (string.IsNullOrEmpty(n.Title) ? "LumiNote" : n.Title), Loc.T("Откройте LumiNote", "Open LumiNote"));
                    DateTime? next = ComputeNextRepeat(due.ToLocalTime(), n.ReminderRepeat);
                    if (next.HasValue) { n.ReminderUtcTicks = next.Value.ToUniversalTime().Ticks; n.ReminderNotified = false; } else n.ReminderNotified = true;
                    changed = true;
                }
            }
            foreach (TaskItem t in _store.Tasks)
            {
                if (t.IsCompleted || !t.DueUtcTicks.HasValue || t.ReminderNotified) continue;
                DateTime due = new DateTime(t.DueUtcTicks.Value, DateTimeKind.Utc);
                if (due <= nowUtc)
                {
                    NotifyReminder(t.Text, Loc.T("Задача на сейчас", "Task due now"));
                    DateTime? next = ComputeNextRepeat(due.ToLocalTime(), t.Repeat);
                    if (next.HasValue) { t.DueUtcTicks = next.Value.ToUniversalTime().Ticks; t.ReminderNotified = false; } else t.ReminderNotified = true;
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
            if (repeat == "weekdays") { DateTime d = fromLocal.AddDays(1); while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1); return d; }
            return null;
        }

        private void NotifyReminder(string title, string body)
        {
            ShowToast("⏰ " + title);
            if (_trayIcon != null) { try { _trayIcon.ShowBalloonTip(5000, title, body, System.Windows.Forms.ToolTipIcon.Info); } catch { } }
        }

        private void SyncTrayIcon()
        {
            if (_demoMode) return;
            if (!_settings.minimizeToTray)
            {
                DisposeTrayIcon();
                return;
            }
            if (_trayIcon != null)
            {
                UpdateTrayMenuTexts();
                return;
            }
            try
            {
                _trayIcon = new System.Windows.Forms.NotifyIcon();
                using (Stream s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
                { if (s != null) _trayIcon.Icon = new System.Drawing.Icon(s); }
                if (_trayIcon.Icon == null) _trayIcon.Icon = System.Drawing.SystemIcons.Application;
                _trayIcon.Text = "LumiNote";
                _trayIcon.Visible = true;
                _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
                UpdateTrayMenuTexts();
            }
            catch (Exception ex) { Win32Helper.LogError("SetupTray", ex); }
        }

        private void UpdateTrayMenuTexts()
        {
            if (_trayIcon == null) return;
            System.Windows.Forms.ContextMenuStrip cm = new System.Windows.Forms.ContextMenuStrip();
            cm.Items.Add(Loc.T("Открыть LumiNote", "Open LumiNote"), null, delegate { RestoreFromTray(); });
            cm.Items.Add(Loc.T("Новая заметка", "New Note"), null, delegate { RestoreFromTray(); CreateNewNote(); });
            cm.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            cm.Items.Add(Loc.T("Выход", "Exit"), null, delegate { ForceExitImmediately(); });
            _trayIcon.ContextMenuStrip = cm;
        }

        private void DisposeTrayIcon()
        {
            if (_trayIcon != null)
            {
                try { _trayIcon.Visible = false; } catch { }
                try { _trayIcon.Dispose(); } catch { }
                _trayIcon = null;
            }
        }

        private void CleanupTimersAndHandles()
        {
            StopFolderScrollAnimation();
            if (_autosaveTimer != null) { try { _autosaveTimer.Stop(); } catch { } }
            if (_reminderTimer != null) { try { _reminderTimer.Stop(); } catch { } }
            if (_toastTimer != null) { try { _toastTimer.Stop(); } catch { } }
            if (_funnel != null) { try { _funnel.CancelActiveAnimation(); } catch { } }
            if (_soundPlayer != null) { try { _soundPlayer.Stop(); _soundPlayer.Dispose(); } catch { } _soundPlayer = null; }
            Win32Helper.CancelVoiceRecording();
            DisposeTrayIcon();
        }

        public void WakeAndBringToFront()
        {
            if (_isExiting) return;
            bool wasHidden = !IsVisible || WindowState == WindowState.Minimized;
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            if (_funnel != null) _funnel.CancelActiveAnimation();
            Opacity = 1;
            bool prevTop = Topmost;
            Topmost = true;
            Activate();
            Topmost = prevTop;
            Win32Helper.BringWindowToFront(this);
            Focus();
            if (wasHidden && _funnel != null) _funnel.PlayOpen(340);
        }

        public void ForceExitImmediately()
        {
            if (_isExiting) return;
            _isExiting = true;
            try { FlushActiveNoteIfDirty(); } catch { }
            if (!_demoMode) { try { _storage.SaveSettings(_settings); } catch { } }
            CleanupTimersAndHandles();
            try { Close(); } catch { }
            if (Application.Current != null)
            {
                try { Application.Current.Shutdown(0); } catch { }
            }
        }

        private void RestoreFromTray()
        {
            WakeAndBringToFront();
        }

        public void ScrollEditorForShowcase(double offset)
        {
            if (_editorScroll != null) _editorScroll.ScrollToVerticalOffset(offset);
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            FlushActiveNoteIfDirty();
            if (_soundPlayer != null) { try { _soundPlayer.Stop(); _soundPlayer.Dispose(); } catch { } _soundPlayer = null; }
            if (!_demoMode && !_isExiting && _settings.minimizeToTray && _trayIcon != null)
            { e.Cancel = true; Hide(); if (_settings.autoLockVault && _vaultUnlocked) LockVault(false); return; }
            _isExiting = true;
            if (!_demoMode)
            {
                _storage.SaveSettings(_settings);
                TelemetryClient.SaveSessionSummaryOnExit();
            }
            CleanupTimersAndHandles();
        }
    }
}
