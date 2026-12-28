using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace LumiNote
{
    public class MindMapWidget : Border
    {
        private const double LEVEL_GAP_X = 60.0;
        private const double SIBLING_GAP_Y = 16.0;
        private const double PAD_X = 24.0;
        private const double PAD_Y = 18.0;

        private readonly MindMapDiagram _diagram;
        private readonly bool _isFullscreen;
        private readonly Action _onChanged;
        private readonly Action _onDeleteDiagram;
        private readonly Action _onOpenFullscreen;
        private readonly Action<string> _onToast;

        private readonly Canvas _viewport;
        private readonly Canvas _world;
        private readonly ScaleTransform _zoomTf;
        private readonly TranslateTransform _panTf;
        private readonly TextBlock _countLbl;
        private readonly TextBlock _zoomLbl;
        private readonly Button _btnAddSibling;
        private readonly Button _btnDelNode;

        private string _selectedNodeId;
        private string _editingNodeId;
        private double _zoom = 1.0;
        private bool _panning = false;
        private Point _panStartMouse;
        private double _panStartX;
        private double _panStartY;
        private double _contentW = 400;
        private double _contentH = 220;
        private bool _hasFittedOnce = false;

        private class NodeBox
        {
            public MindMapNode Node;
            public double X;
            public double Y;
            public double W;
            public double H;
            public double SubtreeH;
            public List<NodeBox> Children = new List<NodeBox>();
        }

        public MindMapWidget(MindMapDiagram diagram, bool isFullscreen, Action onChanged, Action onDeleteDiagram, Action onOpenFullscreen, Action<string> onToast)
        {
            _diagram = diagram;
            _isFullscreen = isFullscreen;
            _onChanged = onChanged;
            _onDeleteDiagram = onDeleteDiagram;
            _onOpenFullscreen = onOpenFullscreen;
            _onToast = onToast;

            EnsureValidRoot();
            if (_diagram.Nodes.Count > 0)
            {
                // Pre-select a child/leaf node cleanly so both "+ child" and "+ sibling" affordances are immediately discoverable
                MindMapNode root = FindRoot();
                MindMapNode deepLeaf = _diagram.Nodes.LastOrDefault(n => !string.IsNullOrEmpty(n.ParentId) && n.ParentId != root.Id && GetChildren(n.Id).Count == 0);
                if (deepLeaf != null) _selectedNodeId = deepLeaf.Id;
                else
                {
                    List<MindMapNode> rootKids = GetChildren(root.Id);
                    _selectedNodeId = rootKids.Count > 0 ? rootKids[rootKids.Count - 1].Id : root.Id;
                }
            }

            CornerRadius = new CornerRadius(14);
            Background = UiTheme.B(UiTheme.IsLight ? "#FAF8F4" : "#15161A");
            BorderBrush = UiTheme.B(UiTheme.BorderSubtle);
            BorderThickness = new Thickness(1);
            ClipToBounds = true;
            Margin = isFullscreen ? new Thickness(0) : new Thickness(0, 0, 0, 14);
            Focusable = true;

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = isFullscreen ? new GridLength(1, GridUnitType.Star) : new GridLength(286) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 1. Header Toolbar
            Border bar = new Border
            {
                Padding = new Thickness(12, 8, 10, 8),
                Background = UiTheme.B(UiTheme.IsLight ? "#F3F0EA" : "#1C1D22"),
                BorderBrush = UiTheme.B(UiTheme.Divider),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            DockPanel barRow = new DockPanel();

            StackPanel leftTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock titleTxt = new TextBlock
            {
                Text = Loc.T("Древо мыслей", "Mind Map"),
                Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 13.2, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
            };
            _countLbl = new TextBlock
            {
                Foreground = UiTheme.B(UiTheme.TextMuted),
                FontSize = 11.8, Margin = new Thickness(8, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
            };
            System.Windows.Documents.Typography.SetNumeralAlignment(_countLbl, FontNumeralAlignment.Tabular);
            leftTools.Children.Add(titleTxt);
            leftTools.Children.Add(_countLbl);

            Button btnChild = MakeMiniToolBtn(Loc.T("+ Потомок", "+ Child"), Loc.T("Добавить дочерний узел (Tab)", "Add child node (Tab)"), true);
            btnChild.Click += delegate { AddChildToSelected(); };
            leftTools.Children.Add(btnChild);

            _btnAddSibling = MakeMiniToolBtn(Loc.T("+ Сосед", "+ Sibling"), Loc.T("Добавить соседний узел (Enter)", "Add sibling node (Enter)"), false);
            _btnAddSibling.Margin = new Thickness(5, 0, 0, 0);
            _btnAddSibling.Click += delegate { AddSiblingToSelected(); };
            leftTools.Children.Add(_btnAddSibling);

            _btnDelNode = MakeMiniToolBtn(Loc.T("Удалить узел", "Delete node"), Loc.T("Удалить выбранный узел и его ветку (Delete)", "Delete selected node & branch (Delete)"), false);
            _btnDelNode.Margin = new Thickness(5, 0, 0, 0);
            _btnDelNode.Click += delegate { DeleteSelectedNode(); };
            leftTools.Children.Add(_btnDelNode);

            // Color dots for selected node
            leftTools.Children.Add(new Border { Width = 1, Height = 16, Background = UiTheme.B(UiTheme.Divider), Margin = new Thickness(8, 0, 8, 0) });
            string[] palette = new string[] { "#FF9F0A", "#3B82F6", "#30B87A", "#A870E8", "#E86C82" };
            foreach (string hex in palette)
            {
                string cap = hex;
                Border dot = new Border
                {
                    Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
                    Background = UiTheme.B(cap), Margin = new Thickness(0, 0, 5, 0),
                    BorderBrush = UiTheme.B(UiTheme.IsLight ? "#35000000" : "#40FFFFFF"),
                    BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                    ToolTip = Loc.T("Цвет ветки", "Branch color")
                };
                dot.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SetSelectedBranchColor(cap);
                };
                leftTools.Children.Add(dot);
            }
            barRow.Children.Add(leftTools);

            StackPanel rightTools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Button zOut = UiTheme.MakeFlatIconButton("−", Loc.T("Уменьшить масштаб", "Zoom out"), 26, 14);
            zOut.Click += delegate { SetZoom(_zoom - 0.15); };
            _zoomLbl = new TextBlock { Text = "100%", Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            System.Windows.Documents.Typography.SetNumeralAlignment(_zoomLbl, FontNumeralAlignment.Tabular);
            Button zIn = UiTheme.MakeFlatIconButton("+", Loc.T("Увеличить масштаб", "Zoom in"), 26, 14);
            zIn.Click += delegate { SetZoom(_zoom + 0.15); };
            Button zFit = UiTheme.MakeFlatIconButton("⊞", Loc.T("Вместить схему", "Fit diagram"), 26, 13);
            zFit.Click += delegate { FitToView(); };
            Button pngBtn = MakeMiniToolBtn("PNG", Loc.T("Сохранить схему в PNG", "Export diagram as PNG"), false);
            pngBtn.Margin = new Thickness(4, 0, 2, 0);
            pngBtn.Click += delegate { ExportDiagramPng(); };

            rightTools.Children.Add(zOut);
            rightTools.Children.Add(_zoomLbl);
            rightTools.Children.Add(zIn);
            rightTools.Children.Add(zFit);
            rightTools.Children.Add(pngBtn);

            if (!isFullscreen && _onOpenFullscreen != null)
            {
                Button fullBtn = UiTheme.MakeFlatIconButton("⛶", Loc.T("Открыть во весь экран", "Open fullscreen editor"), 26, 13.5);
                fullBtn.Click += delegate { _onOpenFullscreen(); };
                rightTools.Children.Add(fullBtn);
            }
            if (!isFullscreen && _onDeleteDiagram != null)
            {
                Button rmDiag = UiTheme.MakeFlatIconButton("×", Loc.T("Удалить схему", "Delete mind map"), 26, 15);
                rmDiag.Click += delegate { _onDeleteDiagram(); };
                rightTools.Children.Add(rmDiag);
            }

            DockPanel.SetDock(rightTools, Dock.Right);
            barRow.Children.Insert(0, rightTools);
            bar.Child = barRow;
            Grid.SetRow(bar, 0);
            rootGrid.Children.Add(bar);

            // 2. Interactive Dot-Grid Canvas Viewport
            _viewport = new Canvas
            {
                ClipToBounds = true,
                Background = MakeDotGridBrush(),
                Cursor = Cursors.ScrollAll
            };
            _world = new Canvas();
            TransformGroup tg = new TransformGroup();
            _zoomTf = new ScaleTransform(1.0, 1.0);
            _panTf = new TranslateTransform(0.0, 0.0);
            tg.Children.Add(_zoomTf);
            tg.Children.Add(_panTf);
            _world.RenderTransform = tg;
            _viewport.Children.Add(_world);

            _viewport.MouseLeftButtonDown += OnViewportDown;
            _viewport.MouseMove += OnViewportMove;
            _viewport.MouseLeftButtonUp += OnViewportUp;
            _viewport.PreviewMouseWheel += OnViewportWheel;
            _viewport.SizeChanged += delegate
            {
                if (!_hasFittedOnce && _viewport.ActualWidth > 80 && _viewport.ActualHeight > 80)
                {
                    _hasFittedOnce = true;
                    FitToView();
                }
            };

            Grid.SetRow(_viewport, 1);
            rootGrid.Children.Add(_viewport);

            // 3. Quiet Hint Footer
            Border hintBar = new Border
            {
                Padding = new Thickness(12, 5, 12, 5),
                Background = UiTheme.B(UiTheme.IsLight ? "#F3F0EA" : "#191A1F"),
                BorderBrush = UiTheme.B(UiTheme.Divider),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            hintBar.Child = new TextBlock
            {
                Text = Loc.T("Двойной клик или F2 — изменить текст  ·  Tab — потомок  ·  Enter — сосед  ·  Delete — удалить  ·  Перетаскивание фона — сдвиг",
                             "Double-click or F2 — edit text  ·  Tab — child  ·  Enter — sibling  ·  Delete — remove  ·  Drag background — pan"),
                Foreground = UiTheme.B(UiTheme.TextMuted),
                FontSize = 11.0,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetRow(hintBar, 2);
            rootGrid.Children.Add(hintBar);

            Child = rootGrid;

            PreviewKeyDown += OnCanvasKeyDown;
            RenderDiagram();
        }

        private static DrawingBrush MakeDotGridBrush()
        {
            Color bg = UiTheme.IsLight ? UiTheme.ColorFrom("#FAF8F4") : UiTheme.ColorFrom("#15161A");
            Color dot = UiTheme.IsLight ? UiTheme.ColorFrom("#36A69B88") : UiTheme.ColorFrom("#24FFFFFF");

            DrawingGroup dg = new DrawingGroup();
            dg.Children.Add(new GeometryDrawing(UiTheme.B(bg), null, new RectangleGeometry(new Rect(0, 0, 18, 18))));
            dg.Children.Add(new GeometryDrawing(UiTheme.B(dot), null, new EllipseGeometry(new Point(9, 9), 1.0, 1.0)));

            DrawingBrush db = new DrawingBrush(dg)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 18, 18),
                ViewportUnits = BrushMappingMode.Absolute
            };
            db.Freeze();
            return db;
        }

        private static Button MakeMiniToolBtn(string label, string tip, bool accent)
        {
            Button b = UiTheme.MakeInteractiveButton(
                label,
                UiTheme.B(accent ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput),
                UiTheme.B(accent ? UiTheme.AccentText : UiTheme.TextPrimary),
                UiTheme.B(accent ? UiTheme.AccentBorder : UiTheme.BorderSubtle),
                new Thickness(9, 4, 9, 4), 11.6, 8.0, false, false, false);
            b.ToolTip = tip;
            return b;
        }

        private void EnsureValidRoot()
        {
            if (_diagram.Nodes == null) _diagram.Nodes = new List<MindMapNode>();
            if (_diagram.Nodes.Count == 0)
            {
                _diagram.Nodes.Add(new MindMapNode
                {
                    ParentId = "",
                    Text = string.IsNullOrEmpty(_diagram.Title) ? Loc.T("Главная идея", "Main Idea") : _diagram.Title,
                    ColorHex = "#FF9F0A"
                });
            }
        }

        private MindMapNode FindRoot()
        {
            EnsureValidRoot();
            MindMapNode root = _diagram.Nodes.FirstOrDefault(n => string.IsNullOrEmpty(n.ParentId));
            return root ?? _diagram.Nodes[0];
        }

        private MindMapNode FindNode(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _diagram.Nodes.FirstOrDefault(n => n.Id == id);
        }

        private List<MindMapNode> GetChildren(string parentId)
        {
            List<MindMapNode> list = new List<MindMapNode>();
            foreach (MindMapNode n in _diagram.Nodes)
            {
                if ((n.ParentId ?? "") == parentId && n.Id != parentId)
                    list.Add(n);
            }
            return list;
        }

        private int CountDescendants(string id)
        {
            int c = 0;
            foreach (MindMapNode k in GetChildren(id))
                c += 1 + CountDescendants(k.Id);
            return c;
        }

        // ====== Tree Layout Engine (No overlaps, balanced vertical centering) ======
        private NodeBox BuildLayoutTree(MindMapNode node, HashSet<string> visited)
        {
            visited.Add(node.Id);
            Size sz = MeasureNodeSize(node.Text, string.IsNullOrEmpty(node.ParentId));
            NodeBox box = new NodeBox { Node = node, W = sz.Width, H = sz.Height };

            if (!node.IsCollapsed)
            {
                foreach (MindMapNode ch in GetChildren(node.Id))
                {
                    if (visited.Contains(ch.Id)) continue;
                    box.Children.Add(BuildLayoutTree(ch, visited));
                }
            }

            if (box.Children.Count == 0)
            {
                box.SubtreeH = box.H;
            }
            else
            {
                double sum = 0;
                for (int i = 0; i < box.Children.Count; i++)
                {
                    if (i > 0) sum += SIBLING_GAP_Y;
                    sum += box.Children[i].SubtreeH;
                }
                box.SubtreeH = Math.Max(box.H, sum);
            }
            return box;
        }

        private void AssignPositions(NodeBox box, double x, double topY)
        {
            box.X = x;
            if (box.Children.Count == 0)
            {
                box.Y = topY + (box.SubtreeH - box.H) * 0.5;
                return;
            }

            double childX = x + box.W + LEVEL_GAP_X;
            double totalChildrenH = 0;
            for (int i = 0; i < box.Children.Count; i++)
            {
                if (i > 0) totalChildrenH += SIBLING_GAP_Y;
                totalChildrenH += box.Children[i].SubtreeH;
            }
            double curY = topY + Math.Max(0, (box.SubtreeH - totalChildrenH) * 0.5);
            for (int i = 0; i < box.Children.Count; i++)
            {
                AssignPositions(box.Children[i], childX, curY);
                curY += box.Children[i].SubtreeH + SIBLING_GAP_Y;
            }

            double firstMid = box.Children[0].Y + box.Children[0].H * 0.5;
            double lastMid = box.Children[box.Children.Count - 1].Y + box.Children[box.Children.Count - 1].H * 0.5;
            box.Y = (firstMid + lastMid) * 0.5 - box.H * 0.5;
        }

        private void MeasureBounds(NodeBox box, ref double maxX, ref double maxY)
        {
            maxX = Math.Max(maxX, box.X + box.W + 84);
            maxY = Math.Max(maxY, box.Y + box.H + 38);
            foreach (NodeBox ch in box.Children)
                MeasureBounds(ch, ref maxX, ref maxY);
        }

        private static Size MeasureNodeSize(string text, bool isRoot)
        {
            string display = string.IsNullOrEmpty(text) ? "…" : text;
            FormattedText ft = new FormattedText(
                display,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(UiTheme.AppFont(), FontStyles.Normal, isRoot ? FontWeights.SemiBold : FontWeights.Medium, FontStretches.Normal),
                isRoot ? 13.8 : 13.0,
                Brushes.Black,
                1.0);
            ft.MaxTextWidth = 200;
            double w = Math.Max(110, Math.Min(236, Math.Ceiling(ft.WidthIncludingTrailingWhitespace) + 42));
            double h = Math.Max(40, Math.Ceiling(ft.Height) + 20);
            return new Size(w, h);
        }

        // ====== Rendering ======
        public void RenderDiagram()
        {
            _world.Children.Clear();
            MindMapNode root = FindRoot();
            if (FindNode(_selectedNodeId) == null) _selectedNodeId = root.Id;

            bool isRootSelected = (_selectedNodeId == root.Id);
            _btnAddSibling.IsEnabled = !isRootSelected;
            _btnDelNode.IsEnabled = !isRootSelected;
            _countLbl.Text = string.Format("({0})", _diagram.Nodes.Count);

            HashSet<string> visited = new HashSet<string>();
            NodeBox rootBox = BuildLayoutTree(root, visited);
            AssignPositions(rootBox, PAD_X, PAD_Y);

            double maxX = 240, maxY = 160;
            MeasureBounds(rootBox, ref maxX, ref maxY);
            _contentW = maxX;
            _contentH = maxY;
            _world.Width = _contentW;
            _world.Height = _contentH;

            // Pass 1: Curved Bezier connectors with arrowheads
            DrawEdgesRecursive(rootBox);

            // Pass 2: Node cards + floating +child / +sibling controls on selected node
            DrawNodesRecursive(rootBox, true);
        }

        private void DrawEdgesRecursive(NodeBox parent)
        {
            double px = parent.X + parent.W;
            double py = parent.Y + parent.H * 0.5;

            foreach (NodeBox child in parent.Children)
            {
                double cx = child.X;
                double cy = child.Y + child.H * 0.5;
                bool activePath = (parent.Node.Id == _selectedNodeId || child.Node.Id == _selectedNodeId);

                Color edgeColor = activePath
                    ? SafeColor(child.Node.ColorHex, "#FF9F0A")
                    : UiTheme.ColorFrom(UiTheme.IsLight ? "#B5AA9B" : "#5B5D68");
                SolidColorBrush strokeBrush = UiTheme.B(edgeColor);

                double dx = Math.Max(28.0, cx - px);
                double tipX = cx - 7.0;

                PathFigure fig = new PathFigure { StartPoint = new Point(px, py) };
                fig.Segments.Add(new BezierSegment(
                    new Point(px + dx * 0.52, py),
                    new Point(tipX - dx * 0.44, cy),
                    new Point(tipX, cy),
                    true));
                PathGeometry pg = new PathGeometry();
                pg.Figures.Add(fig);
                pg.Freeze();

                System.Windows.Shapes.Path curve = new System.Windows.Shapes.Path
                {
                    Data = pg,
                    Stroke = strokeBrush,
                    StrokeThickness = activePath ? 2.0 : 1.5,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    IsHitTestVisible = false
                };
                _world.Children.Add(curve);

                // Crisp vector arrowhead pointing horizontally into child left edge
                Polygon arrow = new Polygon
                {
                    Fill = strokeBrush,
                    Points = new PointCollection
                    {
                        new Point(cx - 1.0, cy),
                        new Point(cx - 8.5, cy - 4.0),
                        new Point(cx - 8.5, cy + 4.0)
                    },
                    IsHitTestVisible = false
                };
                _world.Children.Add(arrow);

                DrawEdgesRecursive(child);
            }
        }

        private void DrawNodesRecursive(NodeBox box, bool isRoot)
        {
            MindMapNode node = box.Node;
            bool isSel = (node.Id == _selectedNodeId);
            bool isEdit = (node.Id == _editingNodeId);
            Color branchAccent = SafeColor(node.ColorHex, "#FF9F0A");

            // Selection outer halo ring (warm amber glow just like reference!)
            if (isSel)
            {
                Border halo = new Border
                {
                    Width = box.W + 8,
                    Height = box.H + 8,
                    CornerRadius = new CornerRadius(13),
                    Background = Brushes.Transparent,
                    BorderBrush = UiTheme.B(Color.FromArgb(145, 255, 195, 58)),
                    BorderThickness = new Thickness(3.0),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(halo, box.X - 4);
                Canvas.SetTop(halo, box.Y - 4);
                _world.Children.Add(halo);
            }

            Color cardBg = UiTheme.IsLight
                ? (isRoot ? UiTheme.ColorFrom("#F2EEE6") : UiTheme.ColorFrom("#F4F1EA"))
                : (isRoot ? UiTheme.ColorFrom("#26272E") : UiTheme.ColorFrom("#202127"));
            Color cardBorder = isSel
                ? UiTheme.ColorFrom(UiTheme.IsLight ? "#8C7654" : "#FFAD1F")
                : UiTheme.ColorFrom(UiTheme.IsLight ? "#D8D0C2" : "#34FFFFFF");

            Border card = new Border
            {
                Width = box.W,
                Height = box.H,
                CornerRadius = new CornerRadius(10),
                Background = UiTheme.B(cardBg),
                BorderBrush = UiTheme.B(cardBorder),
                BorderThickness = new Thickness(isSel ? 1.5 : 1.1),
                Cursor = Cursors.Hand,
                Padding = new Thickness(15, 6, 13, 6),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = isSel ? 12 : 6,
                    ShadowDepth = 2,
                    Opacity = UiTheme.IsLight ? (isSel ? 0.11 : 0.05) : (isSel ? 0.42 : 0.24)
                }
            };

            Grid inner = new Grid();
            if (!isRoot && !string.IsNullOrEmpty(node.ColorHex))
            {
                Border accentBar = new Border
                {
                    Width = 3,
                    Height = Math.Max(14, box.H - 18),
                    CornerRadius = new CornerRadius(1.5),
                    Background = UiTheme.B(branchAccent),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(-6, 0, 0, 0),
                    IsHitTestVisible = false
                };
                inner.Children.Add(accentBar);
            }

            if (isEdit)
            {
                TextBox tb = new TextBox
                {
                    Text = node.Text ?? "",
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = UiTheme.B(UiTheme.TextPrimary),
                    CaretBrush = UiTheme.B(UiTheme.AccentAmber),
                    SelectionBrush = UiTheme.B("#55FF9F0A"),
                    FontFamily = UiTheme.AppFont(),
                    FontSize = isRoot ? 13.8 : 13.0,
                    FontWeight = isRoot ? FontWeights.SemiBold : FontWeights.Medium,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
                bool committed = false;
                Action<bool> finishEdit = delegate(bool save)
                {
                    if (committed) return;
                    committed = true;
                    if (save)
                    {
                        string val = (tb.Text ?? "").Trim();
                        if (!string.IsNullOrEmpty(val))
                        {
                            node.Text = val;
                            if (isRoot) _diagram.Title = val;
                            NotifyChanged();
                        }
                    }
                    _editingNodeId = null;
                    RenderDiagram();
                    Focus();
                };
                tb.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.Key == Key.Enter) { e.Handled = true; finishEdit(true); }
                    else if (e.Key == Key.Escape) { e.Handled = true; finishEdit(false); }
                    else if (e.Key == Key.Tab) { e.Handled = true; finishEdit(true); AddChildToSelected(); }
                };
                tb.LostFocus += delegate { finishEdit(true); };
                tb.Loaded += delegate { tb.Focus(); tb.SelectAll(); };
                inner.Children.Add(tb);
            }
            else
            {
                inner.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(node.Text) ? Loc.T("Без названия", "Untitled") : node.Text,
                    Foreground = UiTheme.B(UiTheme.TextPrimary),
                    FontFamily = UiTheme.AppFont(),
                    FontSize = isRoot ? 13.8 : 13.0,
                    FontWeight = isRoot ? FontWeights.SemiBold : FontWeights.Medium,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            card.Child = inner;
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Focus();
                if (e.ClickCount == 2)
                {
                    _selectedNodeId = node.Id;
                    _editingNodeId = node.Id;
                    RenderDiagram();
                    return;
                }
                if (_selectedNodeId != node.Id || _editingNodeId != null)
                {
                    _selectedNodeId = node.Id;
                    _editingNodeId = null;
                    RenderDiagram();
                }
            };

            Canvas.SetLeft(card, box.X);
            Canvas.SetTop(card, box.Y);
            _world.Children.Add(card);

            // Collapse/Expand badge if node has children
            int descCount = CountDescendants(node.Id);
            if (descCount > 0 && !isEdit)
            {
                Border colBadge = new Border
                {
                    MinWidth = 20, Height = 18, CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(5, 0, 5, 0),
                    Background = UiTheme.B(node.IsCollapsed ? UiTheme.AccentAmber : UiTheme.ColorFrom(UiTheme.IsLight ? "#E6E0D5" : "#2D2F38")),
                    BorderBrush = UiTheme.B(UiTheme.IsLight ? "#C8BEB0" : "#44FFFFFF"),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ToolTip = node.IsCollapsed ? Loc.T("Развернуть ветку", "Expand branch") : Loc.T("Свернуть ветку", "Collapse branch"),
                    Child = new TextBlock
                    {
                        Text = node.IsCollapsed ? ("+" + descCount) : "−",
                        Foreground = UiTheme.B(node.IsCollapsed ? UiTheme.AccentOnBtn : UiTheme.TextSecondary),
                        FontSize = 10.2, FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                };
                colBadge.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    node.IsCollapsed = !node.IsCollapsed;
                    NotifyChanged();
                    RenderDiagram();
                };
                Canvas.SetLeft(colBadge, box.X + box.W - 8);
                Canvas.SetTop(colBadge, box.Y - 8);
                _world.Children.Add(colBadge);
            }

            // Floating "+ child" (right) & "+ sibling" (below) pills around selected node — matching reference!
            if (isSel && !isEdit)
            {
                FrameworkElement childPill = MakeInlineActionPill(Loc.T("ветка", "child"), delegate { AddChildToSelected(); });
                Canvas.SetLeft(childPill, box.X + box.W + 12);
                Canvas.SetTop(childPill, box.Y + box.H * 0.5 - 12);
                _world.Children.Add(childPill);

                if (!isRoot)
                {
                    FrameworkElement sibPill = MakeInlineActionPill(Loc.T("сосед", "sibling"), delegate { AddSiblingToSelected(); });
                    Canvas.SetLeft(sibPill, box.X + box.W * 0.5 - 38);
                    Canvas.SetTop(sibPill, box.Y + box.H + 10);
                    _world.Children.Add(sibPill);
                }
            }

            foreach (NodeBox ch in box.Children)
                DrawNodesRecursive(ch, false);
        }

        private FrameworkElement MakeInlineActionPill(string text, Action onClick)
        {
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(4, 2, 8, 2),
                Background = UiTheme.B(UiTheme.IsLight ? "#F2FAF8F4" : "#EA1B1C22"),
                BorderBrush = UiTheme.B(UiTheme.IsLight ? "#D8CFC0" : "#34FFFFFF"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Opacity = 0.94
            };
            Panel.SetZIndex(pill, 50);

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            Border plusCircle = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                Background = UiTheme.B(UiTheme.IsLight ? "#EFEAE0" : "#2A2C35"),
                BorderBrush = UiTheme.B(UiTheme.IsLight ? "#C2B9AA" : "#4AFFFFFF"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 5, 0),
                Child = new TextBlock
                {
                    Text = "+",
                    Foreground = UiTheme.B(UiTheme.TextSecondary),
                    FontSize = 12.5, FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -1.5, 0, 0)
                }
            };
            TextBlock lbl = new TextBlock
            {
                Text = text,
                Foreground = UiTheme.B(UiTheme.TextMuted),
                FontSize = 11.4, FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(plusCircle);
            sp.Children.Add(lbl);
            pill.Child = sp;

            pill.MouseEnter += delegate
            {
                pill.Opacity = 1.0;
                pill.BorderBrush = UiTheme.B(UiTheme.AccentBorder);
                plusCircle.Background = UiTheme.B(UiTheme.AccentAmber);
                plusCircle.BorderBrush = UiTheme.B(UiTheme.AccentAmber);
                ((TextBlock)plusCircle.Child).Foreground = UiTheme.B(UiTheme.AccentOnBtn);
                lbl.Foreground = UiTheme.B(UiTheme.TextPrimary);
            };
            pill.MouseLeave += delegate
            {
                pill.Opacity = 0.94;
                pill.BorderBrush = UiTheme.B(UiTheme.IsLight ? "#D8CFC0" : "#34FFFFFF");
                plusCircle.Background = UiTheme.B(UiTheme.IsLight ? "#EFEAE0" : "#2A2C35");
                plusCircle.BorderBrush = UiTheme.B(UiTheme.IsLight ? "#C2B9AA" : "#4AFFFFFF");
                ((TextBlock)plusCircle.Child).Foreground = UiTheme.B(UiTheme.TextSecondary);
                lbl.Foreground = UiTheme.B(UiTheme.TextMuted);
            };
            pill.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                onClick();
            };
            return pill;
        }

        // ====== Node Mutations ======
        public void AddChildToSelected()
        {
            MindMapNode parent = FindNode(_selectedNodeId) ?? FindRoot();
            parent.IsCollapsed = false;
            MindMapNode child = new MindMapNode
            {
                ParentId = parent.Id,
                Text = Loc.T("Новая ветка", "New idea"),
                ColorHex = string.IsNullOrEmpty(parent.ParentId) ? PickNextColor() : parent.ColorHex
            };
            _diagram.Nodes.Add(child);
            _selectedNodeId = child.Id;
            _editingNodeId = child.Id;
            NotifyChanged();
            RenderDiagram();
        }

        public void AddSiblingToSelected()
        {
            MindMapNode sel = FindNode(_selectedNodeId);
            if (sel == null || string.IsNullOrEmpty(sel.ParentId))
            {
                AddChildToSelected();
                return;
            }
            MindMapNode sib = new MindMapNode
            {
                ParentId = sel.ParentId,
                Text = Loc.T("Новый пункт", "New sibling"),
                ColorHex = sel.ColorHex
            };
            int idx = _diagram.Nodes.IndexOf(sel);
            if (idx >= 0 && idx + 1 <= _diagram.Nodes.Count) _diagram.Nodes.Insert(idx + 1, sib);
            else _diagram.Nodes.Add(sib);

            _selectedNodeId = sib.Id;
            _editingNodeId = sib.Id;
            NotifyChanged();
            RenderDiagram();
        }

        public void DeleteSelectedNode()
        {
            MindMapNode sel = FindNode(_selectedNodeId);
            if (sel == null || string.IsNullOrEmpty(sel.ParentId)) return;
            string parentId = sel.ParentId;

            HashSet<string> toRemove = new HashSet<string>();
            CollectSubtreeIds(sel.Id, toRemove);
            _diagram.Nodes.RemoveAll(n => toRemove.Contains(n.Id));
            _selectedNodeId = parentId;
            _editingNodeId = null;
            NotifyChanged();
            RenderDiagram();
        }

        private void CollectSubtreeIds(string id, HashSet<string> acc)
        {
            if (!acc.Add(id)) return;
            foreach (MindMapNode ch in GetChildren(id))
                CollectSubtreeIds(ch.Id, acc);
        }

        private void SetSelectedBranchColor(string hex)
        {
            MindMapNode sel = FindNode(_selectedNodeId);
            if (sel == null) return;
            HashSet<string> ids = new HashSet<string>();
            CollectSubtreeIds(sel.Id, ids);
            foreach (MindMapNode n in _diagram.Nodes)
            {
                if (ids.Contains(n.Id)) n.ColorHex = hex;
            }
            NotifyChanged();
            RenderDiagram();
        }

        private string PickNextColor()
        {
            string[] colors = new string[] { "#FF9F0A", "#3B82F6", "#30B87A", "#A870E8", "#E86C82" };
            return colors[_diagram.Nodes.Count % colors.Length];
        }

        private void NotifyChanged()
        {
            if (_onChanged != null) _onChanged();
        }

        // ====== Pan, Zoom, Keyboard & PNG Export ======
        private void OnViewportDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            if (_editingNodeId != null)
            {
                _editingNodeId = null;
                RenderDiagram();
            }
            _panning = true;
            _panStartMouse = e.GetPosition(_viewport);
            _panStartX = _panTf.X;
            _panStartY = _panTf.Y;
            _viewport.CaptureMouse();
        }

        private void OnViewportMove(object sender, MouseEventArgs e)
        {
            if (!_panning) return;
            Point cur = e.GetPosition(_viewport);
            _panTf.X = _panStartX + (cur.X - _panStartMouse.X);
            _panTf.Y = _panStartY + (cur.Y - _panStartMouse.Y);
        }

        private void OnViewportUp(object sender, MouseButtonEventArgs e)
        {
            if (!_panning) return;
            _panning = false;
            if (_viewport.IsMouseCaptured) _viewport.ReleaseMouseCapture();
        }

        private void OnViewportWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control || _isFullscreen)
            {
                e.Handled = true;
                SetZoom(_zoom + (e.Delta > 0 ? 0.12 : -0.12));
            }
        }

        private void SetZoom(double next)
        {
            _zoom = Math.Max(0.45, Math.Min(2.0, next));
            _zoomTf.ScaleX = _zoom;
            _zoomTf.ScaleY = _zoom;
            _zoomLbl.Text = ((int)Math.Round(_zoom * 100)) + "%";
        }

        public void FitToView()
        {
            if (_viewport.ActualWidth < 40 || _viewport.ActualHeight < 40) return;
            double sx = (_viewport.ActualWidth - 24) / Math.Max(120, _contentW);
            double sy = (_viewport.ActualHeight - 24) / Math.Max(100, _contentH);
            double target = Math.Min(1.0, Math.Max(0.50, Math.Min(sx, sy)));
            SetZoom(target);
            _panTf.X = Math.Max(10, (_viewport.ActualWidth - _contentW * _zoom) * 0.5);
            _panTf.Y = Math.Max(10, (_viewport.ActualHeight - _contentH * _zoom) * 0.5);
        }

        private void OnCanvasKeyDown(object sender, KeyEventArgs e)
        {
            if (_editingNodeId != null) return;
            if (e.Key == Key.Tab) { e.Handled = true; AddChildToSelected(); }
            else if (e.Key == Key.Enter) { e.Handled = true; AddSiblingToSelected(); }
            else if (e.Key == Key.F2) { e.Handled = true; _editingNodeId = _selectedNodeId; RenderDiagram(); }
            else if (e.Key == Key.Delete) { e.Handled = true; DeleteSelectedNode(); }
            else if (e.Key == Key.Space)
            {
                MindMapNode sel = FindNode(_selectedNodeId);
                if (sel != null && CountDescendants(sel.Id) > 0)
                {
                    e.Handled = true;
                    sel.IsCollapsed = !sel.IsCollapsed;
                    NotifyChanged();
                    RenderDiagram();
                }
            }
        }

        private void ExportDiagramPng()
        {
            Microsoft.Win32.SaveFileDialog sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Image (*.png)|*.png",
                FileName = "LumiNote-MindMap-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".png"
            };
            if (sfd.ShowDialog() != true) return;
            try
            {
                string prevSel = _selectedNodeId;
                _selectedNodeId = null;
                _editingNodeId = null;
                RenderDiagram();

                Border wrap = new Border
                {
                    Width = Math.Ceiling(_contentW),
                    Height = Math.Ceiling(_contentH),
                    Background = MakeDotGridBrush()
                };
                VisualBrush vb = new VisualBrush(_world) { Stretch = Stretch.None };
                wrap.Child = new Rectangle { Width = _contentW, Height = _contentH, Fill = vb };
                wrap.Measure(new Size(_contentW, _contentH));
                wrap.Arrange(new Rect(0, 0, _contentW, _contentH));
                wrap.UpdateLayout();

                RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(_contentW), (int)Math.Ceiling(_contentH), 96, 96, PixelFormats.Pbgra32);
                rtb.Render(wrap);
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (FileStream fs = File.Create(sfd.FileName)) enc.Save(fs);

                _selectedNodeId = prevSel;
                RenderDiagram();
                if (_onToast != null) _onToast(Loc.T("Схема сохранена: ", "Mind map saved: ") + System.IO.Path.GetFileName(sfd.FileName));
            }
            catch (Exception ex)
            {
                Win32Helper.LogError("ExportMindMapPng", ex);
                if (_onToast != null) _onToast(Loc.T("Ошибка сохранения PNG", "Failed to save PNG"));
            }
        }

        private static Color SafeColor(string hex, string fallback)
        {
            try
            {
                if (!string.IsNullOrEmpty(hex)) return UiTheme.ColorFrom(hex);
            }
            catch { }
            return UiTheme.ColorFrom(fallback);
        }
    }

    public class MindMapFullscreenDialog : GlassDialogBase
    {
        public MindMapFullscreenDialog(Window owner, MindMapDiagram diagram, Action onChanged, Action<string> onToast)
            : base(owner, Loc.T("Древо мыслей — ", "Mind Map — ") + (string.IsNullOrEmpty(diagram.Title) ? Loc.T("Схема", "Diagram") : diagram.Title), 1120, 740)
        {
            MindMapWidget widget = new MindMapWidget(diagram, true, onChanged, null, null, onToast);
            ContentHost.Children.Add(widget);
        }
    }
}
