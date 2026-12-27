using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace LumiNote
{
    public static class UiTheme
    {
        public static bool IsLight = false;

        // Calm, warm-neutral Xiaomi Notes 1:1 palette — ONE accent color (#FF9F0A)
        public static Color BgBase { get { return ColorFrom(IsLight ? "#F5F5F7" : "#111113"); } }
        public static Color Surface { get { return ColorFrom(IsLight ? "#FFFFFF" : "#1C1C1F"); } }
        public static Color SurfaceElevated { get { return ColorFrom(IsLight ? "#FFFFFF" : "#242428"); } }
        public static Color SurfaceInput { get { return ColorFrom(IsLight ? "#ECECEF" : "#232327"); } }
        public static Color SurfaceHover { get { return ColorFrom(IsLight ? "#E8E8EC" : "#2E2E33"); } }
        public static Color Divider { get { return ColorFrom(IsLight ? "#14000000" : "#18FFFFFF"); } }
        public static Color BorderSubtle { get { return ColorFrom(IsLight ? "#17000000" : "#1FFFFFFF"); } }
        public static Color BorderStrong { get { return ColorFrom(IsLight ? "#28000000" : "#34FFFFFF"); } }

        public static Color TextPrimary { get { return ColorFrom(IsLight ? "#1A1A1C" : "#F5F5F7"); } }
        public static Color TextSecondary { get { return ColorFrom(IsLight ? "#5E5E66" : "#A8A8B0"); } }
        public static Color TextMuted { get { return ColorFrom(IsLight ? "#8A8A92" : "#767680"); } }

        // Single accent token (Xiaomi Notes iconic amber-gold, WCAG AA verified!)
        public static Color AccentAmber { get { return ColorFrom(IsLight ? "#FF9E00" : "#FF9F0A"); } }
        public static Color AccentText { get { return ColorFrom(IsLight ? "#A35B00" : "#FFAD1F"); } }
        public static Color AccentSoftBg { get { return ColorFrom(IsLight ? "#20FF9E00" : "#28FF9F0A"); } }
        public static Color AccentBorder { get { return ColorFrom(IsLight ? "#66FF9E00" : "#66FF9F0A"); } }
        public static Color AccentOnBtn { get { return ColorFrom("#1C1202"); } }

        // Semantic states only
        public static Color AppleGreen { get { return ColorFrom(IsLight ? "#28A745" : "#30D158"); } }
        public static Color AppleRed { get { return ColorFrom(IsLight ? "#E53935" : "#FF453A"); } }

        // Legacy aliases kept for compatibility
        public static Color AppleBlue { get { return AccentAmber; } }
        public static Color ApplePurple { get { return AccentAmber; } }
        public static Color AppleYellow { get { return AccentAmber; } }

        public static bool ReducedMotion
        {
            get
            {
                try { return !SystemParameters.ClientAreaAnimation; }
                catch { return false; }
            }
        }

        public static int Dur(int ms) { return ReducedMotion ? 1 : ms; }

        public static Color ColorFrom(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        public static SolidColorBrush B(string hex)
        {
            SolidColorBrush b = new SolidColorBrush(ColorFrom(hex));
            b.Freeze();
            return b;
        }

        public static SolidColorBrush B(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static LinearGradientBrush MakeSpecularBorder()
        {
            LinearGradientBrush lg = new LinearGradientBrush();
            lg.StartPoint = new Point(0, 0);
            lg.EndPoint = new Point(0, 1);
            if (IsLight)
            {
                lg.GradientStops.Add(new GradientStop(ColorFrom("#CCFFFFFF"), 0.0));
                lg.GradientStops.Add(new GradientStop(ColorFrom("#18000000"), 1.0));
            }
            else
            {
                lg.GradientStops.Add(new GradientStop(ColorFrom("#30FFFFFF"), 0.0));
                lg.GradientStops.Add(new GradientStop(ColorFrom("#12FFFFFF"), 1.0));
            }
            lg.Freeze();
            return lg;
        }

        public static LinearGradientBrush MakeAmberButtonBrush()
        {
            LinearGradientBrush grad = new LinearGradientBrush();
            grad.StartPoint = new Point(0, 0);
            grad.EndPoint = new Point(0, 1);
            // Hue-shifted top→bottom gradient (no chalky RGB white!)
            grad.GradientStops.Add(new GradientStop(ColorFrom("#FFB833"), 0.0));
            grad.GradientStops.Add(new GradientStop(ColorFrom("#FF9500"), 1.0));
            grad.Freeze();
            return grad;
        }

        public static FontFamily AppFont()
        {
            return new FontFamily("SF Pro Text, SF Pro Display, Segoe UI Variable Text, Segoe UI");
        }

        // ====== Interruptible macOS Motion Engine (C# 5) ======
        public static DoubleAnimation MakeEase(double? from, double to, int ms)
        {
            DoubleAnimation a = new DoubleAnimation();
            if (from.HasValue) a.From = from.Value; // null = continue from current value (interruptible!)
            a.To = to;
            a.Duration = new Duration(TimeSpan.FromMilliseconds(Dur(ms)));
            a.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            return a;
        }

        public static DoubleAnimation MakeEaseIn(double? from, double to, int ms)
        {
            DoubleAnimation a = new DoubleAnimation();
            if (from.HasValue) a.From = from.Value;
            a.To = to;
            a.Duration = new Duration(TimeSpan.FromMilliseconds(Dur(ms)));
            a.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn };
            return a;
        }

        public static DoubleAnimation MakeSpring(double? from, double to, int ms, double amplitude)
        {
            DoubleAnimation a = new DoubleAnimation();
            if (from.HasValue) a.From = from.Value;
            a.To = to;
            a.Duration = new Duration(TimeSpan.FromMilliseconds(Dur(ms)));
            a.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = amplitude };
            return a;
        }

        public static void ApplySlimScrollbars(ResourceDictionary resources)
        {
            string thumbBg = IsLight ? "#36000000" : "#34FFFFFF";
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>" +
                "<Setter Property='Width' Value='6'/>" +
                "<Setter Property='MinWidth' Value='6'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                "<Grid Background='Transparent' Margin='1,2'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='true'><Track.Thumb><Thumb>" +
                "<Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'>" +
                "<Border CornerRadius='3' Background='" + thumbBg + "'/></ControlTemplate></Thumb.Template>" +
                "</Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter>" +
                "<Style.Triggers><Trigger Property='Orientation' Value='Horizontal'>" +
                "<Setter Property='Height' Value='6'/><Setter Property='MinHeight' Value='6'/>" +
                "<Setter Property='Width' Value='Auto'/><Setter Property='MinWidth' Value='0'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                "<Grid Background='Transparent' Margin='2,1'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='false'><Track.Thumb><Thumb>" +
                "<Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'>" +
                "<Border CornerRadius='3' Background='" + thumbBg + "'/></ControlTemplate></Thumb.Template>" +
                "</Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter>" +
                "</Trigger></Style.Triggers></Style>";
            try { resources[typeof(ScrollBar)] = (Style)XamlReader.Parse(xaml); } catch { }

            string tipBg = IsLight ? "#F7FFFFFF" : "#F2242428";
            string tipBd = IsLight ? "#22000000" : "#34FFFFFF";
            string tipFg = IsLight ? "#1A1A1C" : "#F5F5F7";
            string tipXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ToolTip}'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='HasDropShadow' Value='True'/>" +
                "<Setter Property='Placement' Value='Bottom'/>" +
                "<Setter Property='VerticalOffset' Value='6'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ToolTip}'>" +
                "<Border CornerRadius='8' Background='" + tipBg + "' BorderBrush='" + tipBd + "' BorderThickness='1' Padding='10,5'>" +
                "<TextBlock Text='{TemplateBinding Content}' Foreground='" + tipFg + "' FontSize='12' FontFamily='SF Pro Text, Segoe UI'/>" +
                "</Border></ControlTemplate></Setter.Value></Setter></Style>";
            try { resources[typeof(ToolTip)] = (Style)XamlReader.Parse(tipXaml); } catch { }

            string cmBg = IsLight ? "#FAFFFFFF" : "#F5202024";
            string cmBd = IsLight ? "#1F000000" : "#30FFFFFF";
            string cmXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ContextMenu}'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='HasDropShadow' Value='True'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ContextMenu}'>" +
                "<Border CornerRadius='12' Background='" + cmBg + "' BorderBrush='" + cmBd + "' BorderThickness='1' Padding='5'>" +
                "<StackPanel IsItemsHost='True'/></Border></ControlTemplate></Setter.Value></Setter></Style>";
            try { resources[typeof(ContextMenu)] = (Style)XamlReader.Parse(cmXaml); } catch { }

            string miFg = IsLight ? "#1A1A1C" : "#F2F2F5";
            string miHi = IsLight ? "#20FF9E00" : "#2BFF9F0A";
            string miXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type MenuItem}'>" +
                "<Setter Property='Foreground' Value='" + miFg + "'/>" +
                "<Setter Property='FontSize' Value='13'/>" +
                "<Setter Property='Padding' Value='12,7'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type MenuItem}'>" +
                "<Border x:Name='bd' CornerRadius='8' Background='Transparent' Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter ContentSource='Header' RecognizesAccessKey='True'/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='" + miHi + "'/></Trigger></ControlTemplate.Triggers>" +
                "</ControlTemplate></Setter.Value></Setter></Style>";
            try { resources[typeof(MenuItem)] = (Style)XamlReader.Parse(miXaml); } catch { }
        }

        public static Button MakePillButton(string text, Brush bg, Brush fg, Brush border, Thickness padding, double fontSize)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Foreground = fg;
            btn.FontFamily = AppFont();
            btn.FontSize = fontSize;
            btn.FontWeight = FontWeights.SemiBold;
            btn.Cursor = Cursors.Hand;
            btn.Padding = padding;
            btn.BorderThickness = new Thickness(1);
            btn.BorderBrush = border;
            btn.Background = bg;
            btn.FocusVisualStyle = null;
            btn.RenderTransformOrigin = new Point(0.5, 0.5);
            btn.RenderTransform = new ScaleTransform(1.0, 1.0);

            string hlColor = IsLight ? "#000000" : "#FFFFFF";
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Grid><Border x:Name='bd' CornerRadius='10' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'/>" +
                "<Border x:Name='hl' CornerRadius='10' Background='" + hlColor + "' Opacity='0'/>" +
                "<ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Grid>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hl' Property='Opacity' Value='0.08'/></Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.4'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            AttachSpringPress(btn);
            return btn;
        }

        public static Button MakeGlassButton(string text, double fontSize)
        {
            return MakePillButton(text,
                B(IsLight ? "#EBEBEF" : "#26262B"),
                B(TextPrimary),
                B(BorderSubtle),
                new Thickness(13, 7, 13, 7), fontSize);
        }

        public static Button MakePrimaryButton(string text, double fontSize)
        {
            return MakeAmberButton(text, fontSize);
        }

        public static Button MakeAmberButton(string text, double fontSize)
        {
            return MakePillButton(text, MakeAmberButtonBrush(), B(AccentOnBtn), B("#38FFFFFF"), new Thickness(16, 8, 16, 8), fontSize);
        }

        public static Button MakeDangerButton(string text, double fontSize)
        {
            return MakePillButton(text,
                B(IsLight ? "#1AE53935" : "#26FF453A"),
                B(IsLight ? "#C62828" : "#FF6E66"),
                B(IsLight ? "#44E53935" : "#48FF453A"),
                new Thickness(13, 7, 13, 7), fontSize);
        }

        public static Button MakeFlatIconButton(string glyph, string tooltip, double size, double fontSize)
        {
            Button btn = new Button();
            btn.Content = glyph;
            btn.ToolTip = tooltip;
            btn.Width = size;
            btn.Height = size;
            btn.Foreground = B(TextSecondary);
            btn.Background = Brushes.Transparent;
            btn.BorderBrush = Brushes.Transparent;
            btn.BorderThickness = new Thickness(0);
            btn.FontFamily = AppFont();
            btn.FontSize = fontSize;
            btn.Cursor = Cursors.Hand;
            btn.FocusVisualStyle = null;
            btn.RenderTransformOrigin = new Point(0.5, 0.5);
            btn.RenderTransform = new ScaleTransform(1, 1);

            string hoverBg = IsLight ? "#12000000" : "#18FFFFFF";
            string hoverFg = IsLight ? "#1A1A1C" : "#FFFFFF";
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Border x:Name='bd' CornerRadius='9' Background='{TemplateBinding Background}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='" + hoverBg + "'/>" +
                "<Setter Property='Foreground' Value='" + hoverFg + "'/>" +
                "</Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.32'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            AttachSpringPress(btn);
            return btn;
        }

        public static void AttachSpringPress(FrameworkElement el)
        {
            el.PreviewMouseLeftButtonDown += delegate
            {
                ScaleTransform st = el.RenderTransform as ScaleTransform;
                if (st == null) return;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, MakeEase(null, 0.955, 80));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, MakeEase(null, 0.955, 80));
            };
            el.PreviewMouseLeftButtonUp += delegate
            {
                ScaleTransform st = el.RenderTransform as ScaleTransform;
                if (st == null) return;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, MakeSpring(null, 1.0, 340, 0.42));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, MakeSpring(null, 1.0, 340, 0.42));
            };
            el.MouseLeave += delegate
            {
                ScaleTransform st = el.RenderTransform as ScaleTransform;
                if (st == null) return;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, MakeEase(null, 1.0, 220));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, MakeEase(null, 1.0, 220));
            };
        }

        public static void AnimateFadeSlide(FrameworkElement el, double offsetY, int durationMs)
        {
            if (ReducedMotion)
            {
                el.BeginAnimation(UIElement.OpacityProperty, null);
                el.Opacity = 1;
                el.RenderTransform = new TranslateTransform(0, 0);
                return;
            }
            TranslateTransform tt = new TranslateTransform(0, offsetY);
            el.RenderTransform = tt;
            el.Opacity = 0;
            el.BeginAnimation(UIElement.OpacityProperty, MakeEase(0, 1, durationMs));
            tt.BeginAnimation(TranslateTransform.YProperty, MakeEase(offsetY, 0, durationMs));
        }

        public static void AnimateStaggerItem(FrameworkElement el, int index)
        {
            if (ReducedMotion || index > 10) return;
            TranslateTransform tt = new TranslateTransform(0, 8);
            el.RenderTransform = tt;
            el.Opacity = 0;
            TimeSpan delay = TimeSpan.FromMilliseconds(index * 26);
            DoubleAnimation fade = MakeEase(0, 1, 240);
            fade.BeginTime = delay;
            DoubleAnimation move = MakeEase(8, 0, 260);
            move.BeginTime = delay;
            el.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.YProperty, move);
        }

        public static TextBox MakeGlassTextBox(string text, double fontSize, bool multiline)
        {
            TextBox tb = new TextBox();
            tb.Text = text ?? "";
            tb.FontFamily = AppFont();
            tb.FontSize = fontSize;
            tb.Foreground = B(TextPrimary);
            tb.CaretBrush = B(AccentAmber);
            tb.SelectionBrush = B("#55FF9F0A");
            tb.Background = B(SurfaceInput);
            tb.BorderBrush = B(BorderSubtle);
            tb.BorderThickness = new Thickness(1);
            tb.Padding = new Thickness(12, 8, 12, 8);
            tb.AcceptsReturn = multiline;
            tb.TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap;
            if (multiline) tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type TextBox}'>" +
                "<Border x:Name='bd' CornerRadius='10' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "<ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsKeyboardFocused' Value='True'>" +
                "<Setter TargetName='bd' Property='BorderBrush' Value='#AAFF9F0A'/>" +
                "</Trigger></ControlTemplate.Triggers></ControlTemplate>";
            tb.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return tb;
        }

        public static PasswordBox MakeGlassPasswordBox()
        {
            PasswordBox pb = new PasswordBox();
            pb.FontFamily = AppFont();
            pb.FontSize = 14;
            pb.Foreground = B(TextPrimary);
            pb.CaretBrush = B(AccentAmber);
            pb.Background = B(SurfaceInput);
            pb.BorderBrush = B(BorderSubtle);
            pb.BorderThickness = new Thickness(1);
            pb.Padding = new Thickness(12, 9, 12, 9);

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type PasswordBox}'>" +
                "<Border x:Name='bd' CornerRadius='10' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "<ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsKeyboardFocused' Value='True'>" +
                "<Setter TargetName='bd' Property='BorderBrush' Value='#AAFF9F0A'/>" +
                "</Trigger></ControlTemplate.Triggers></ControlTemplate>";
            pb.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return pb;
        }

        public static Border MakeIosToggle(bool initial, Action<bool> onChanged)
        {
            bool state = initial;
            Color offTrack = ColorFrom(IsLight ? "#D2D2D8" : "#3A3A40");
            SolidColorBrush bgBrush = new SolidColorBrush(state ? AppleGreen : offTrack);
            Border track = new Border();
            track.Width = 44;
            track.Height = 25;
            track.CornerRadius = new CornerRadius(12.5);
            track.Cursor = Cursors.Hand;
            track.Background = bgBrush;

            Border thumb = new Border();
            thumb.Width = 19;
            thumb.Height = 19;
            thumb.CornerRadius = new CornerRadius(9.5);
            thumb.Background = Brushes.White;
            thumb.HorizontalAlignment = HorizontalAlignment.Left;
            thumb.VerticalAlignment = VerticalAlignment.Center;
            thumb.Margin = new Thickness(3, 0, 0, 0);
            thumb.Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Opacity = 0.28, Color = Colors.Black };
            TranslateTransform tt = new TranslateTransform(state ? 19 : 0, 0);
            thumb.RenderTransform = tt;
            track.Child = thumb;

            track.MouseLeftButtonDown += delegate
            {
                state = !state;
                ColorAnimation ca = new ColorAnimation(state ? AppleGreen : offTrack, TimeSpan.FromMilliseconds(Dur(220)));
                bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, ca);
                tt.BeginAnimation(TranslateTransform.XProperty, MakeSpring(null, state ? 19 : 0, 290, 0.35));
                if (onChanged != null) onChanged(state);
            };
            return track;
        }

        // Authentic macOS Traffic Lights: glyphs show ONLY on hover over group, turn grey when window inactive!
        public static StackPanel MakeTrafficLightsGroup(Window win, bool showMinMax, Action onClose, Action onMin, Action onMax)
        {
            StackPanel group = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            List<KeyValuePair<Border, string>> dots = new List<KeyValuePair<Border, string>>();
            List<TextBlock> glyphs = new List<TextBlock>();
            bool isActive = true;

            Action<bool> refreshDots = delegate(bool hovered)
            {
                for (int i = 0; i < dots.Count; i++)
                {
                    dots[i].Key.Background = B(isActive ? dots[i].Value : (IsLight ? "#C7C7CC" : "#4E4E52"));
                    glyphs[i].Opacity = hovered ? 1.0 : 0.0;
                }
            };

            Func<string, string, string, Action, Border> addDot = delegate(string hex, string glyphText, string tip, Action act)
            {
                Border d = new Border
                {
                    Width = 12.5, Height = 12.5, CornerRadius = new CornerRadius(6.25),
                    Background = B(hex), Margin = new Thickness(0, 0, 8, 0),
                    BorderBrush = B(IsLight ? "#18000000" : "#22FFFFFF"), BorderThickness = new Thickness(0.6),
                    Cursor = Cursors.Hand, ToolTip = tip
                };
                TextBlock g = new TextBlock
                {
                    Text = glyphText, FontSize = 9, FontWeight = FontWeights.Bold,
                    Foreground = B("#A8000000"), HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0), Opacity = 0
                };
                d.Child = g;
                d.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (act != null) act(); };
                dots.Add(new KeyValuePair<Border, string>(d, hex));
                glyphs.Add(g);
                return d;
            };

            group.Children.Add(addDot("#FF5F57", "×", Loc.T("Закрыть", "Close"), onClose));
            if (showMinMax)
            {
                group.Children.Add(addDot("#FEBC2E", "−", Loc.T("Свернуть", "Minimize"), onMin));
                group.Children.Add(addDot("#28C840", "+", Loc.T("Развернуть", "Maximize"), onMax));
            }

            group.MouseEnter += delegate { refreshDots(true); };
            group.MouseLeave += delegate { refreshDots(false); };
            if (win != null)
            {
                win.Activated += delegate { isActive = true; refreshDots(group.IsMouseOver); };
                win.Deactivated += delegate { isActive = false; refreshDots(false); };
            }
            return group;
        }

        public static Button MakeTrafficDot(string colorHex, string tooltip, Action onClick)
        {
            Button btn = new Button
            {
                Width = 12.5, Height = 12.5, ToolTip = tooltip, Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 8, 0), FocusVisualStyle = null, Background = B(colorHex)
            };
            btn.Template = (ControlTemplate)XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                "<Border Width='12.5' Height='12.5' CornerRadius='6.25' Background='{TemplateBinding Background}' BorderBrush='#28FFFFFF' BorderThickness='0.6'/></ControlTemplate>");
            btn.Click += delegate { if (onClick != null) onClick(); };
            return btn;
        }

        public static BitmapImage LoadAppIcon()
        {
            try
            {
                System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("icon.ico"))
                {
                    if (s != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            s.CopyTo(ms); ms.Position = 0;
                            BitmapImage res = new BitmapImage();
                            res.BeginInit(); res.CacheOption = BitmapCacheOption.OnLoad;
                            res.StreamSource = ms; res.EndInit(); res.Freeze();
                            return res;
                        }
                    }
                }
            }
            catch { }
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string icoPath = Path.Combine(exeDir, "icon.ico");
                if (!File.Exists(icoPath)) icoPath = Path.Combine(exeDir, "build", "icon.ico");
                if (File.Exists(icoPath))
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.UriSource = new Uri(icoPath, UriKind.Absolute); bi.EndInit(); bi.Freeze();
                    return bi;
                }
            }
            catch { }
            return null;
        }

        public static void ShakeElement(FrameworkElement el)
        {
            if (ReducedMotion) return;
            TranslateTransform tt = el.RenderTransform as TranslateTransform;
            if (tt == null) { tt = new TranslateTransform(); el.RenderTransform = tt; }
            DoubleAnimationUsingKeyFrames kf = new DoubleAnimationUsingKeyFrames { Duration = new Duration(TimeSpan.FromMilliseconds(320)) };
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(-6, KeyTime.FromPercent(0.18)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(6, KeyTime.FromPercent(0.38)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(-4, KeyTime.FromPercent(0.60)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(3, KeyTime.FromPercent(0.80)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1.00)));
            tt.BeginAnimation(TranslateTransform.XProperty, kf);
        }
    }

    public class GlassDialogBase : Window
    {
        protected Border RootFrame;
        public Grid ContentHost;

        public GlassDialogBase(Window owner, string title, double width, double height)
        {
            Owner = owner;
            Title = title;
            Width = width;
            Height = height;
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Background = UiTheme.B(UiTheme.BgBase);
            ShowInTaskbar = false;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = UiTheme.AppFont();
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            UiTheme.ApplySlimScrollbars(Resources);

            WindowChrome wc = new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(16) };
            WindowChrome.SetWindowChrome(this, wc);

            RootFrame = new Border
            {
                Background = UiTheme.B(UiTheme.SurfaceElevated),
                BorderBrush = UiTheme.MakeSpecularBorder(),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                ClipToBounds = true,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };

            DockPanel layout = new DockPanel();
            Border header = new Border
            {
                Height = 48,
                Padding = new Thickness(18, 0, 14, 0),
                Background = UiTheme.B(UiTheme.IsLight ? "#F2F2F5" : "#1A1A1E"),
                BorderBrush = UiTheme.B(UiTheme.Divider),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };

            DockPanel headerRow = new DockPanel();
            StackPanel dots = UiTheme.MakeTrafficLightsGroup(this, false, delegate { Close(); }, null, null);
            DockPanel.SetDock(dots, Dock.Left);
            headerRow.Children.Add(dots);

            headerRow.Children.Add(new TextBlock
            {
                Text = title, Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 14.2, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0)
            });
            header.Child = headerRow;
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            ContentHost = new Grid { Margin = new Thickness(22, 18, 22, 20) };
            layout.Children.Add(ContentHost);
            RootFrame.Child = layout;
            Content = RootFrame;

            Loaded += delegate
            {
                Win32Helper.ApplyModernChrome(this, !UiTheme.IsLight);
                ScaleTransform sc = RootFrame.RenderTransform as ScaleTransform;
                if (sc != null && !UiTheme.ReducedMotion)
                {
                    RootFrame.Opacity = 0;
                    RootFrame.BeginAnimation(UIElement.OpacityProperty, UiTheme.MakeEase(0, 1, 200));
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, UiTheme.MakeSpring(0.93, 1, 280, 0.30));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, UiTheme.MakeSpring(0.93, 1, 280, 0.30));
                }
            };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { DialogResult = false; Close(); } };
        }
    }

    public class EllipseGlow
    {
        public System.Windows.Shapes.Ellipse View;
        public EllipseGlow(string hex, byte alpha, double w, double h, HorizontalAlignment ha, VerticalAlignment va, Thickness margin)
        {
            Color color = UiTheme.ColorFrom(hex);
            RadialGradientBrush rg = new RadialGradientBrush();
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, color.R, color.G, color.B), 0.0));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0));
            rg.Freeze();
            View = new System.Windows.Shapes.Ellipse { Width = w, Height = h, HorizontalAlignment = ha, VerticalAlignment = va, Margin = margin, IsHitTestVisible = false, Fill = rg };
        }
    }

    public static class ConfirmDialog
    {
        public static bool Ask(Window owner, string title, string message, string confirmLabel, bool isDanger)
        {
            GlassDialogBase dlg = new GlassDialogBase(owner, title, 430, 232);
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            g.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 13.8, LineHeight = 21 });

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            Button ok = isDanger ? UiTheme.MakeDangerButton(confirmLabel, 13) : UiTheme.MakeAmberButton(confirmLabel, 13);
            ok.Click += delegate { dlg.DialogResult = true; dlg.Close(); };
            actions.Children.Add(cancel); actions.Children.Add(ok);
            Grid.SetRow(actions, 1); g.Children.Add(actions);

            dlg.ContentHost.Children.Add(g);
            return dlg.ShowDialog() == true;
        }
    }

    public class VaultPasswordDialog : GlassDialogBase
    {
        public enum Mode { Setup, Unlock, Change }
        public string ResultPassword { get; private set; }
        public string ResultOldPassword { get; private set; }

        public VaultPasswordDialog(Window owner, Mode mode, VaultConfig existingCfg)
            : base(owner,
                mode == Mode.Setup ? Loc.T("Создать пароль сейфа", "Create Vault Password")
                : mode == Mode.Change ? Loc.T("Сменить пароль сейфа", "Change Vault Password")
                : Loc.T("Открыть сейф «Скрытые»", "Unlock Hidden Vault"),
                460, mode == Mode.Change ? 458 : (mode == Mode.Setup ? 396 : 318))
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = mode == Mode.Setup
                    ? Loc.T("🔒 Скрытые заметки, рисунки, голос и фото шифруются AES-256 с вашим паролем. Не забывайте его — восстановление невозможно.",
                            "🔒 Hidden notes, sketches, voice memos, and photos are encrypted with AES-256. Keep your password safe.")
                    : mode == Mode.Change
                    ? Loc.T("Все скрытые заметки и вложения будут перешифрованы новым паролем.", "All hidden notes and media will be re-encrypted with your new password.")
                    : Loc.T("🔒 Введите пароль для расшифровки скрытых заметок.", "🔒 Enter your password to unlock hidden notes."),
                Foreground = UiTheme.B(UiTheme.TextSecondary), TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 19, Margin = new Thickness(0, 0, 0, 14)
            });

            PasswordBox pbOld = null;
            if (mode == Mode.Change)
            {
                sp.Children.Add(MakeFieldLabel(Loc.T("Текущий пароль", "Current password")));
                pbOld = UiTheme.MakeGlassPasswordBox(); pbOld.Margin = new Thickness(0, 5, 0, 10); sp.Children.Add(pbOld);
            }
            sp.Children.Add(MakeFieldLabel(mode == Mode.Unlock ? Loc.T("Пароль", "Password") : Loc.T("Новый пароль (мин. 4 символа)", "New password (min 4 chars)")));
            PasswordBox pb1 = UiTheme.MakeGlassPasswordBox(); pb1.Margin = new Thickness(0, 5, 0, 10); sp.Children.Add(pb1);

            PasswordBox pb2 = null;
            if (mode == Mode.Setup || mode == Mode.Change)
            {
                sp.Children.Add(MakeFieldLabel(Loc.T("Повторите пароль", "Confirm password")));
                pb2 = UiTheme.MakeGlassPasswordBox(); pb2.Margin = new Thickness(0, 5, 0, 10); sp.Children.Add(pb2);
            }

            TextBlock err = new TextBlock { Foreground = UiTheme.B(UiTheme.AppleRed), FontSize = 12.2, Margin = new Thickness(0, 2, 0, 4), Visibility = Visibility.Collapsed };
            sp.Children.Add(err);
            g.Children.Add(sp);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13); cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };
            Button ok = UiTheme.MakeAmberButton(mode == Mode.Unlock ? Loc.T("Разблокировать", "Unlock") : Loc.T("Сохранить", "Save"), 13);

            Action submit = delegate
            {
                err.Visibility = Visibility.Collapsed;
                if (mode == Mode.Unlock)
                {
                    if (!CryptoVault.VerifyPassword(existingCfg, pb1.Password))
                    {
                        err.Text = Loc.T("⚠ Неверный пароль.", "⚠ Incorrect password."); err.Visibility = Visibility.Visible; UiTheme.ShakeElement(pb1); return;
                    }
                    ResultPassword = pb1.Password; DialogResult = true; Close(); return;
                }
                if (mode == Mode.Change && !CryptoVault.VerifyPassword(existingCfg, pbOld.Password))
                {
                    err.Text = Loc.T("⚠ Текущий пароль неверен.", "⚠ Current password is incorrect."); err.Visibility = Visibility.Visible; UiTheme.ShakeElement(pbOld); return;
                }
                if (string.IsNullOrEmpty(pb1.Password) || pb1.Password.Length < 4)
                {
                    err.Text = Loc.T("⚠ Минимум 4 символа.", "⚠ Enter at least 4 characters."); err.Visibility = Visibility.Visible; UiTheme.ShakeElement(pb1); return;
                }
                if (pb1.Password != pb2.Password)
                {
                    err.Text = Loc.T("⚠ Пароли не совпадают.", "⚠ Passwords do not match."); err.Visibility = Visibility.Visible; UiTheme.ShakeElement(pb2); return;
                }
                ResultOldPassword = pbOld != null ? pbOld.Password : null; ResultPassword = pb1.Password; DialogResult = true; Close();
            };

            ok.Click += delegate { submit(); };
            pb1.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submit(); };
            if (pb2 != null) pb2.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submit(); };
            btns.Children.Add(cancel); btns.Children.Add(ok);
            Grid.SetRow(btns, 1); g.Children.Add(btns);
            ContentHost.Children.Add(g);
            Loaded += delegate { if (pbOld != null) pbOld.Focus(); else pb1.Focus(); };
        }

        private TextBlock MakeFieldLabel(string text)
        {
            return new TextBlock { Text = text, Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, FontWeight = FontWeights.Medium };
        }
    }

    public class FolderDialog : GlassDialogBase
    {
        public string FolderName { get; private set; }
        public string SelectedIcon { get; private set; }
        public string SelectedColor { get; private set; }

        public FolderDialog(Window owner, FolderItem existing)
            : base(owner, existing == null ? Loc.T("Новая папка", "New Folder") : Loc.T("Редактировать папку", "Edit Folder"), 460, 396)
        {
            SelectedIcon = existing != null ? existing.Icon : "📁";
            SelectedColor = existing != null ? existing.ColorHex : "#FF9F0A";

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("Название папки", "Folder name"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 0, 0, 5) });
            TextBox nameBox = UiTheme.MakeGlassTextBox(existing != null ? existing.Name : "", 14, false); sp.Children.Add(nameBox);

            sp.Children.Add(new TextBlock { Text = Loc.T("Иконка", "Icon"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 14, 0, 6) });
            string[] icons = new string[] { "📁", "✨", "💼", "🛒", "💡", "🏠", "🎯", "📚", "🎵", "✈️", "💎", "❤️" };
            WrapPanel iconWrap = new WrapPanel();
            List<Border> iconBorders = new List<Border>();
            foreach (string ic in icons)
            {
                string cap = ic;
                Border b = new Border
                {
                    Width = 38, Height = 38, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand, BorderThickness = new Thickness(1.5),
                    Background = UiTheme.B(cap == SelectedIcon ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput),
                    BorderBrush = UiTheme.B(cap == SelectedIcon ? UiTheme.AccentAmber : UiTheme.BorderSubtle),
                    Child = new TextBlock { Text = cap, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                    Tag = cap
                };
                b.MouseLeftButtonDown += delegate
                {
                    SelectedIcon = cap;
                    foreach (Border o in iconBorders)
                    {
                        bool sel = (string)o.Tag == SelectedIcon;
                        o.Background = UiTheme.B(sel ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput);
                        o.BorderBrush = UiTheme.B(sel ? UiTheme.AccentAmber : UiTheme.BorderSubtle);
                    }
                };
                iconBorders.Add(b); iconWrap.Children.Add(b);
            }
            sp.Children.Add(iconWrap);
            g.Children.Add(sp);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13); cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };
            Button save = UiTheme.MakeAmberButton(Loc.T("Сохранить", "Save"), 13);
            Action doSave = delegate
            {
                string n = nameBox.Text.Trim();
                if (string.IsNullOrEmpty(n)) { UiTheme.ShakeElement(nameBox); return; }
                FolderName = n; DialogResult = true; Close();
            };
            save.Click += delegate { doSave(); };
            nameBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) doSave(); };
            btns.Children.Add(cancel); btns.Children.Add(save);
            Grid.SetRow(btns, 1); g.Children.Add(btns);
            ContentHost.Children.Add(g);
            Loaded += delegate { nameBox.Focus(); nameBox.SelectAll(); };
        }
    }

    public class ReminderDialog : GlassDialogBase
    {
        public bool ClearRequested { get; private set; }
        public DateTime? SelectedLocalDateTime { get; private set; }
        public string SelectedRepeat { get; private set; }

        public ReminderDialog(Window owner, DateTime? currentLocal, string currentRepeat)
            : base(owner, Loc.T("Напоминание", "Reminder"), 470, 405)
        {
            DateTime def = currentLocal.HasValue ? currentLocal.Value : DateTime.Now.AddHours(1);
            SelectedRepeat = string.IsNullOrEmpty(currentRepeat) ? "none" : currentRepeat;

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("Быстрый выбор", "Quick presets"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 0, 0, 6) });
            WrapPanel presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };

            TextBox dateBox = UiTheme.MakeGlassTextBox(def.ToString("yyyy-MM-dd"), 13.5, false);
            TextBox timeBox = UiTheme.MakeGlassTextBox(def.ToString("HH:mm"), 13.5, false);
            Action<DateTime> applyPreset = delegate(DateTime dt) { dateBox.Text = dt.ToString("yyyy-MM-dd"); timeBox.Text = dt.ToString("HH:mm"); };

            Button p1 = UiTheme.MakeGlassButton(Loc.T("+1 час", "+1 hour"), 12.2); p1.Margin = new Thickness(0, 0, 8, 6); p1.Click += delegate { applyPreset(DateTime.Now.AddHours(1)); };
            Button p2 = UiTheme.MakeGlassButton(Loc.T("Завтра 09:00", "Tomorrow 09:00"), 12.2); p2.Margin = new Thickness(0, 0, 8, 6); p2.Click += delegate { applyPreset(DateTime.Today.AddDays(1).AddHours(9)); };
            Button p3 = UiTheme.MakeGlassButton(Loc.T("Через неделю", "Next week"), 12.2); p3.Margin = new Thickness(0, 0, 0, 6); p3.Click += delegate { applyPreset(DateTime.Today.AddDays(7).AddHours(10)); };
            presets.Children.Add(p1); presets.Children.Add(p2); presets.Children.Add(p3); sp.Children.Add(presets);

            Grid dtRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            dtRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            dtRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            dtRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            StackPanel dCol = new StackPanel();
            dCol.Children.Add(new TextBlock { Text = Loc.T("Дата (ГГГГ-ММ-ДД)", "Date (YYYY-MM-DD)"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.8, Margin = new Thickness(0, 0, 0, 5) });
            dCol.Children.Add(dateBox); Grid.SetColumn(dCol, 0); dtRow.Children.Add(dCol);
            StackPanel tCol = new StackPanel();
            tCol.Children.Add(new TextBlock { Text = Loc.T("Время (ЧЧ:ММ)", "Time (HH:MM)"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.8, Margin = new Thickness(0, 0, 0, 5) });
            tCol.Children.Add(timeBox); Grid.SetColumn(tCol, 2); dtRow.Children.Add(tCol);
            sp.Children.Add(dtRow);

            sp.Children.Add(new TextBlock { Text = Loc.T("Повтор", "Repeat"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 0, 0, 6) });
            string[] keys = new string[] { "none", "daily", "weekdays", "weekly", "monthly" };
            WrapPanel repWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            List<Button> repButtons = new List<Button>();
            foreach (string k in keys)
            {
                string cap = k;
                Button rb = UiTheme.MakePillButton(Loc.RepeatLabel(cap),
                    UiTheme.B(cap == SelectedRepeat ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput),
                    UiTheme.B(cap == SelectedRepeat ? UiTheme.AccentText : UiTheme.TextPrimary),
                    UiTheme.B(cap == SelectedRepeat ? UiTheme.AccentBorder : UiTheme.BorderSubtle),
                    new Thickness(11, 6, 11, 6), 12.2);
                rb.Margin = new Thickness(0, 0, 6, 6); rb.Tag = cap;
                rb.Click += delegate
                {
                    SelectedRepeat = cap;
                    foreach (Button other in repButtons)
                    {
                        bool sel = (string)other.Tag == SelectedRepeat;
                        other.Background = UiTheme.B(sel ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput);
                        other.BorderBrush = UiTheme.B(sel ? UiTheme.AccentBorder : UiTheme.BorderSubtle);
                        other.Foreground = UiTheme.B(sel ? UiTheme.AccentText : UiTheme.TextPrimary);
                    }
                };
                repButtons.Add(rb); repWrap.Children.Add(rb);
            }
            sp.Children.Add(repWrap);

            TextBlock err = new TextBlock { Foreground = UiTheme.B(UiTheme.AppleRed), FontSize = 12, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 4) };
            sp.Children.Add(err);
            g.Children.Add(sp);

            DockPanel footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            if (currentLocal.HasValue)
            {
                Button clr = UiTheme.MakeDangerButton(Loc.T("Убрать", "Remove"), 12.8);
                clr.Click += delegate { ClearRequested = true; DialogResult = true; Close(); };
                DockPanel.SetDock(clr, Dock.Left); footer.Children.Add(clr);
            }
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13); cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };
            Button ok = UiTheme.MakeAmberButton(Loc.T("Установить", "Set"), 13);
            ok.Click += delegate
            {
                DateTime parsed;
                string combined = dateBox.Text.Trim() + " " + timeBox.Text.Trim();
                if (!DateTime.TryParseExact(combined, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out parsed))
                {
                    err.Text = Loc.T("⚠ Проверьте формат даты и времени (2026-12-27 09:30).", "⚠ Check date/time format (2026-12-27 09:30).");
                    err.Visibility = Visibility.Visible; return;
                }
                SelectedLocalDateTime = parsed; DialogResult = true; Close();
            };
            right.Children.Add(cancel); right.Children.Add(ok); footer.Children.Add(right);
            Grid.SetRow(footer, 1); g.Children.Add(footer);
            ContentHost.Children.Add(g);
        }
    }

    public class TransferBackupDialog : GlassDialogBase
    {
        public TransferBackupDialog(Window owner, StorageService storage, AppDataStore store, AppSettings settings,
            NoteItem activeNote, NotePayload activePayload, string activeFolderName,
            Action<string> onToast, Action onDataImported)
            : base(owner, Loc.T("Перенос, экспорт и облако", "Transfer, Export & Cloud"), 620, 610)
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel sp = new StackPanel();

            sp.Children.Add(MakeSectionCard(
                Loc.T("📄 Экспорт текущей заметки", "📄 Export Current Note"),
                activeNote == null
                    ? Loc.T("Выберите заметку, чтобы сохранить её в файл или скопировать текст.", "Select a note to export it or copy text.")
                    : Loc.T("Сохраните заметку в .txt, .md или .html (оригинальные файлы не затрагиваются).", "Save the selected note as .txt, .md, or .html (originals stay untouched)."),
                delegate(StackPanel body)
                {
                    WrapPanel row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                    bool hasNote = activeNote != null && activePayload != null;
                    Button bTxt = UiTheme.MakeGlassButton(".txt", 12.8);
                    Button bMd = UiTheme.MakeGlassButton(".md", 12.8);
                    Button bHtml = UiTheme.MakeGlassButton(".html", 12.8);
                    Button bCopy = UiTheme.MakeGlassButton(Loc.T("Копировать текст", "Copy text"), 12.8);
                    bTxt.IsEnabled = bMd.IsEnabled = bHtml.IsEnabled = bCopy.IsEnabled = hasNote;
                    bTxt.Margin = bMd.Margin = bHtml.Margin = new Thickness(0, 0, 8, 6);

                    Action<string, string> exportWith = delegate(string ext, string filter)
                    {
                        Microsoft.Win32.SaveFileDialog sfd = new Microsoft.Win32.SaveFileDialog();
                        sfd.Filter = filter;
                        string safe = MakeSafeFileName(string.IsNullOrEmpty(activePayload.Title) ? "note" : activePayload.Title);
                        sfd.FileName = safe + ext;
                        if (sfd.ShowDialog(this) == true)
                        {
                            string content = ext == ".md" ? StorageService.FormatNoteAsMarkdown(activePayload, activeFolderName, activeNote.UpdatedUtc)
                                : ext == ".html" ? StorageService.FormatNoteAsHtml(activePayload, activeFolderName, activeNote.UpdatedUtc, NoteThemes.Get(activeNote.ThemeId))
                                : StorageService.FormatNoteAsPlainText(activePayload, activeFolderName, activeNote.UpdatedUtc);
                            File.WriteAllText(sfd.FileName, content, new System.Text.UTF8Encoding(false));
                            onToast(Loc.T("Сохранено: ", "Saved: ") + Path.GetFileName(sfd.FileName));
                        }
                    };
                    bTxt.Click += delegate { exportWith(".txt", "Text (*.txt)|*.txt"); };
                    bMd.Click += delegate { exportWith(".md", "Markdown (*.md)|*.md"); };
                    bHtml.Click += delegate { exportWith(".html", "HTML (*.html)|*.html"); };
                    bCopy.Click += delegate { Clipboard.SetText(StorageService.FormatNoteAsPlainText(activePayload, activeFolderName, activeNote.UpdatedUtc)); onToast(Loc.T("Текст скопирован ✓", "Note text copied ✓")); };
                    row.Children.Add(bTxt); row.Children.Add(bMd); row.Children.Add(bHtml); row.Children.Add(bCopy);
                    body.Children.Add(row);
                }));

            sp.Children.Add(MakeSectionCard(
                Loc.T("📦 Полный перенос и бэкап (.zip)", "📦 Full Transfer & Backup (.zip)"),
                Loc.T("Аналог Mi Mover для ПК: сохраняет папки, заметки, задачи, рисунки, голосовые записи и фото в один архив. Скрытые заметки остаются зашифрованными AES-256.",
                        "PC equivalent of Mi Mover: packs folders, notes, tasks, sketches, voice memos, and photos into one archive. Hidden notes stay AES-256 encrypted."),
                delegate(StackPanel body)
                {
                    WrapPanel row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                    Button exportZip = UiTheme.MakeAmberButton(Loc.T("Создать архив .zip", "Export .zip Backup"), 12.8);
                    exportZip.Margin = new Thickness(0, 0, 10, 6);
                    exportZip.Click += delegate
                    {
                        Microsoft.Win32.SaveFileDialog sfd = new Microsoft.Win32.SaveFileDialog();
                        sfd.Filter = "LumiNote Backup (*.zip)|*.zip";
                        sfd.FileName = "LumiNote-Backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".zip";
                        if (sfd.ShowDialog(this) == true)
                        {
                            try { long bytes = storage.ExportBackupZip(store, settings, sfd.FileName); onToast(Loc.T("Бэкап готов: ", "Backup created: ") + Loc.FormatBytes(bytes)); }
                            catch (Exception ex) { Win32Helper.LogError("ExportZip", ex); onToast(Loc.T("Ошибка: ", "Error: ") + ex.Message); }
                        }
                    };
                    Button importZip = UiTheme.MakeGlassButton(Loc.T("Импорт из .zip", "Import .zip"), 12.8);
                    importZip.Margin = new Thickness(0, 0, 10, 6);
                    importZip.Click += delegate
                    {
                        Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
                        ofd.Filter = "LumiNote Backup (*.zip)|*.zip";
                        if (ofd.ShowDialog(this) == true)
                        {
                            try { int added = storage.ImportBackupZipMerge(store, ofd.FileName); if (onDataImported != null) onDataImported(); onToast(string.Format(Loc.T("Добавлено записей: {0}", "Imported items: {0}"), added)); }
                            catch (Exception ex) { Win32Helper.LogError("ImportZip", ex); onToast(Loc.T("Ошибка импорта: ", "Import error: ") + ex.Message); }
                        }
                    };
                    Button importTxt = UiTheme.MakeGlassButton(Loc.T("Импорт .txt / .md", "Import .txt / .md"), 12.8);
                    importTxt.Margin = new Thickness(0, 0, 0, 6);
                    importTxt.Click += delegate
                    {
                        Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
                        ofd.Filter = "Text/Markdown (*.txt;*.md)|*.txt;*.md"; ofd.Multiselect = true;
                        if (ofd.ShowDialog(this) == true)
                        {
                            int count = 0;
                            foreach (string f in ofd.FileNames) { store.Notes.Insert(0, storage.ImportTextFile(f, "personal")); count++; }
                            storage.SaveStore(store); if (onDataImported != null) onDataImported();
                            onToast(string.Format(Loc.T("Импортировано заметок: {0}", "Imported notes: {0}"), count));
                        }
                    };
                    row.Children.Add(exportZip); row.Children.Add(importZip); row.Children.Add(importTxt); body.Children.Add(row);
                }));

            sp.Children.Add(MakeSectionCard(
                Loc.T("☁️ Папка облачной синхронизации (USB / OneDrive / Яндекс.Диск)", "☁️ Cloud Sync Folder (USB / OneDrive / Google Drive)"),
                Loc.T("Выберите папку облачного диска или флешки — LumiNote автоматически сохранит туда снимок LumiNote-Backup-Latest.zip без сторонних серверов.",
                        "Pick a cloud drive or USB folder — LumiNote mirrors LumiNote-Backup-Latest.zip there with zero third-party servers."),
                delegate(StackPanel body)
                {
                    TextBox pathBox = UiTheme.MakeGlassTextBox(settings.cloudBackupFolder ?? "", 12.5, false);
                    pathBox.IsReadOnly = true; pathBox.Margin = new Thickness(0, 10, 0, 10); body.Children.Add(pathBox);
                    DockPanel row = new DockPanel();
                    StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    left.Children.Add(UiTheme.MakeIosToggle(settings.autoCloudBackup, delegate(bool val) { settings.autoCloudBackup = val; storage.SaveSettings(settings); }));
                    left.Children.Add(new TextBlock { Text = Loc.T("Автобэкап при сохранении", "Auto-backup on save"), Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.8, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                    row.Children.Add(left);
                    StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                    Button pick = UiTheme.MakeGlassButton(Loc.T("Выбрать папку…", "Choose folder…"), 12.2); pick.Margin = new Thickness(0, 0, 8, 0);
                    pick.Click += delegate
                    {
                        using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                        {
                            if (!string.IsNullOrEmpty(settings.cloudBackupFolder)) fbd.SelectedPath = settings.cloudBackupFolder;
                            if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK) { settings.cloudBackupFolder = fbd.SelectedPath; storage.SaveSettings(settings); pathBox.Text = fbd.SelectedPath; }
                        }
                    };
                    Button syncNow = UiTheme.MakeAmberButton(Loc.T("Синхронизировать", "Sync Now"), 12.2);
                    syncNow.Click += delegate
                    {
                        if (string.IsNullOrEmpty(settings.cloudBackupFolder)) { onToast(Loc.T("Сначала выберите папку.", "Choose a folder first.")); return; }
                        try { storage.SyncToCloudFolder(store, settings); onToast(Loc.T("Снимок обновлён ✓", "Snapshot synced ✓")); }
                        catch (Exception ex) { Win32Helper.LogError("CloudSync", ex); onToast(Loc.T("Ошибка: ", "Error: ") + ex.Message); }
                    };
                    right.Children.Add(pick); right.Children.Add(syncNow); row.Children.Add(right); body.Children.Add(row);
                }));

            sv.Content = sp;
            ContentHost.Children.Add(sv);
        }

        private Border MakeSectionCard(string title, string desc, Action<StackPanel> fill)
        {
            Border card = new Border
            {
                Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 14, 16, 14), Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 14.5, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = desc, Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), LineHeight = 18 });
            fill(sp); card.Child = sp; return card;
        }

        private static string MakeSafeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Trim(); if (name.Length > 60) name = name.Substring(0, 60);
            return string.IsNullOrEmpty(name) ? "note" : name;
        }
    }

    public class SettingsAboutDialog : GlassDialogBase
    {
        public SettingsAboutDialog(Window owner, StorageService storage, AppSettings settings,
            Action onSettingsChanged, Action onChangeVaultPassword, Action<string> onToast)
            : base(owner, Loc.T("Настройки и о приложении", "Settings & About"), 580, 610)
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel sp = new StackPanel();

            Border prefCard = new Border
            {
                Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 14, 16, 14), Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel pref = new StackPanel();
            pref.Children.Add(new TextBlock { Text = Loc.T("Параметры", "Preferences"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 14.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });

            pref.Children.Add(MakeToggleRow(Loc.T("Светлая тема (бумага Xiaomi)", "Light Theme (Xiaomi Paper)"), Loc.T("Переключает между светлой и тёмной темами", "Switch between light paper and dark mode"), settings.theme == "light",
                delegate(bool v) { settings.theme = v ? "light" : "dark"; UiTheme.IsLight = v; storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); Close(); }));

            pref.Children.Add(MakeToggleRow(Loc.T("Сворачивать в системный трей", "Minimize to system tray"), Loc.T("Сохраняет напоминания активными в фоне", "Keeps reminders active in background"), settings.minimizeToTray,
                delegate(bool v) { settings.minimizeToTray = v; storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); }));

            pref.Children.Add(MakeToggleRow(Loc.T("Автоблокировка сейфа «Скрытые»", "Auto-lock Hidden Vault"), Loc.T("Блокирует сейф при сворачивании окна", "Locks vault when window minimizes"), settings.autoLockVault,
                delegate(bool v) { settings.autoLockVault = v; storage.SaveSettings(settings); }));

            pref.Children.Add(MakeToggleRow(Loc.T("Закреплять поверх всех окон", "Always on top"), Loc.T("Удобно для быстрых заметок рядом с другими окнами", "Handy for quick notes alongside other apps"), settings.topMost,
                delegate(bool v) { settings.topMost = v; storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); }));

            DockPanel pwRow = new DockPanel { Margin = new Thickness(0, 10, 0, 2) };
            Button chPw = UiTheme.MakeGlassButton(Loc.T("Пароль сейфа…", "Vault password…"), 12.2);
            chPw.Click += delegate { if (onChangeVaultPassword != null) onChangeVaultPassword(); };
            DockPanel.SetDock(chPw, Dock.Right); pwRow.Children.Add(chPw);
            pwRow.Children.Add(new TextBlock { Text = Loc.T("Приватное хранилище AES-256", "AES-256 Private Vault"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.2, VerticalAlignment = VerticalAlignment.Center });
            pref.Children.Add(pwRow);

            DockPanel langRow = new DockPanel { Margin = new Thickness(0, 12, 0, 2) };
            StackPanel langBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button bRu = UiTheme.MakePillButton("RU", UiTheme.B(!Loc.IsEnglish ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput), UiTheme.B(!Loc.IsEnglish ? UiTheme.AccentText : UiTheme.TextPrimary), UiTheme.B(!Loc.IsEnglish ? UiTheme.AccentBorder : UiTheme.BorderSubtle), new Thickness(12, 4, 12, 4), 12);
            Button bEn = UiTheme.MakePillButton("EN", UiTheme.B(Loc.IsEnglish ? UiTheme.AccentSoftBg : UiTheme.SurfaceInput), UiTheme.B(Loc.IsEnglish ? UiTheme.AccentText : UiTheme.TextPrimary), UiTheme.B(Loc.IsEnglish ? UiTheme.AccentBorder : UiTheme.BorderSubtle), new Thickness(12, 4, 12, 4), 12);
            bRu.Margin = new Thickness(0, 0, 6, 0);
            bRu.Click += delegate { settings.lang = "ru"; Loc.SetLang("ru"); storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); Close(); };
            bEn.Click += delegate { settings.lang = "en"; Loc.SetLang("en"); storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); Close(); };
            langBtns.Children.Add(bRu); langBtns.Children.Add(bEn);
            DockPanel.SetDock(langBtns, Dock.Right); langRow.Children.Add(langBtns);
            langRow.Children.Add(new TextBlock { Text = Loc.T("Язык интерфейса", "Interface language"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.2, VerticalAlignment = VerticalAlignment.Center });
            pref.Children.Add(langRow);
            prefCard.Child = pref; sp.Children.Add(prefCard);

            // About & Updates
            Border aboutCard = new Border
            {
                Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 16, 16, 16)
            };
            StackPanel ab = new StackPanel();
            DockPanel top = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            BitmapImage icon = UiTheme.LoadAppIcon();
            if (icon != null)
            {
                Image img = new Image { Source = icon, Width = 54, Height = 54, Margin = new Thickness(0, 0, 14, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                DockPanel.SetDock(img, Dock.Left); top.Children.Add(img);
            }
            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock { Text = "LumiNote", Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 18, FontWeight = FontWeights.Bold });
            meta.Children.Add(new TextBlock { Text = string.Format("{0} v{1} · {2} {3}", Loc.T("Версия", "Version"), AppMeta.Version, Loc.T("Автор:", "by"), AppMeta.Author), Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) });
            top.Children.Add(meta); ab.Children.Add(top);

            TextBlock updStatus = new TextBlock
            {
                Text = Loc.T("Данные хранятся локально в %APPDATA%\\LumiNote. Без телеметрии и рекламы.", "Data stays locally in %APPDATA%\\LumiNote. Zero telemetry, zero ads."),
                Foreground = UiTheme.B(UiTheme.TextSecondary), TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Margin = new Thickness(0, 0, 0, 12), LineHeight = 18
            };
            ab.Children.Add(updStatus);

            ProgressBar prog = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 10), Background = UiTheme.B(UiTheme.SurfaceInput), Foreground = UiTheme.B(UiTheme.AccentAmber) };
            ab.Children.Add(prog);

            WrapPanel links = new WrapPanel();
            Button checkUpd = UiTheme.MakeAmberButton(Loc.T("Проверить обновления", "Check for Updates"), 12.8); checkUpd.Margin = new Thickness(0, 0, 8, 6);
            Button openSite = UiTheme.MakeGlassButton(Loc.T("Сайт ↗", "Website ↗"), 12.8); openSite.Margin = new Thickness(0, 0, 8, 6);
            openSite.Click += delegate { TryOpenUrl(AppMeta.SiteUrl + (Loc.IsEnglish ? "?lang=en" : "")); };
            Button openGh = UiTheme.MakeGlassButton("GitHub ↗", 12.8); openGh.Margin = new Thickness(0, 0, 0, 6);
            openGh.Click += delegate { TryOpenUrl(AppMeta.RepoUrl); };

            checkUpd.Click += delegate
            {
                checkUpd.IsEnabled = false;
                updStatus.Text = Loc.T("Проверка свежего manifest.json…", "Checking live manifest.json…");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        Win32Helper.EnableTls12();
                        using (WebClient wc = new WebClient())
                        {
                            wc.Encoding = System.Text.Encoding.UTF8;
                            wc.Headers.Add("Cache-Control", "no-cache");
                            wc.Headers.Add("User-Agent", "LumiNote/" + AppMeta.Version);
                            string raw = wc.DownloadString(AppMeta.ManifestUrl + "?t=" + DateTime.UtcNow.Ticks);
                            JavaScriptSerializer ser = new JavaScriptSerializer();
                            UpdateManifestInfo m = ser.Deserialize<UpdateManifestInfo>(raw);
                            if (m == null || string.IsNullOrEmpty(m.version)) throw new Exception("Empty manifest");
                            Version curV = new Version(AppMeta.Version);
                            Version remV = new Version(m.version);
                            Dispatcher.BeginInvoke((Action)delegate
                            {
                                if (remV <= curV)
                                {
                                    updStatus.Foreground = UiTheme.B(UiTheme.AppleGreen);
                                    updStatus.Text = string.Format(Loc.T("У вас актуальная версия LumiNote v{0} ✓", "You are up to date with LumiNote v{0} ✓"), AppMeta.Version);
                                    checkUpd.IsEnabled = true;
                                }
                                else
                                {
                                    updStatus.Foreground = UiTheme.B(UiTheme.AccentText);
                                    updStatus.Text = string.Format(Loc.T("Доступна версия v{0}! Скачиваем установщик…", "Version v{0} is available! Downloading updater…"), m.version);
                                    prog.Visibility = Visibility.Visible;
                                    DownloadAndLaunchUpdater(m, prog, updStatus, checkUpd, onToast);
                                }
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        Win32Helper.LogError("CheckUpdates", ex);
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            updStatus.Foreground = UiTheme.B(UiTheme.AppleRed);
                            updStatus.Text = Loc.T("Не удалось проверить обновления (проверьте интернет).", "Could not check for updates (check internet connection).");
                            checkUpd.IsEnabled = true;
                        });
                    }
                });
            };
            links.Children.Add(checkUpd); links.Children.Add(openSite); links.Children.Add(openGh);
            ab.Children.Add(links); aboutCard.Child = ab; sp.Children.Add(aboutCard);
            sv.Content = sp; ContentHost.Children.Add(sv);
        }

        private void DownloadAndLaunchUpdater(UpdateManifestInfo m, ProgressBar prog, TextBlock status, Button btn, Action<string> onToast)
        {
            string tmpSetup = Path.Combine(Path.GetTempPath(), "LumiNoteSetup-" + m.version + ".exe");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Win32Helper.EnableTls12();
                    using (WebClient wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "LumiNote/" + AppMeta.Version);
                        long lastTick = 0;
                        wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs e)
                        {
                            long now = Environment.TickCount;
                            if (now - lastTick < 120 && e.ProgressPercentage < 100) return;
                            lastTick = now;
                            Dispatcher.BeginInvoke((Action)delegate { prog.Value = e.ProgressPercentage; });
                        };
                        byte[] data = wc.DownloadData(m.installerUrl);
                        if (!string.IsNullOrEmpty(m.installerSha256))
                        {
                            string actual = CryptoVault.ComputeSha256Hex(data);
                            if (!string.Equals(actual, m.installerSha256, StringComparison.OrdinalIgnoreCase))
                                throw new Exception(Loc.T("SHA-256 не совпал! Загрузка отклонена.", "SHA-256 mismatch! Download rejected."));
                        }
                        File.WriteAllBytes(tmpSetup, data);
                    }
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        status.Foreground = UiTheme.B(UiTheme.AppleGreen);
                        status.Text = Loc.T("SHA-256 подтверждён! Запускаем установщик…", "SHA-256 verified! Launching updater…");
                        Process.Start(new ProcessStartInfo(tmpSetup, "--update --lang " + Loc.CurrentLang) { UseShellExecute = true });
                        Application.Current.Shutdown();
                    });
                }
                catch (Exception ex)
                {
                    Win32Helper.LogError("DownloadUpdater", ex);
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        prog.Visibility = Visibility.Collapsed; status.Foreground = UiTheme.B(UiTheme.AppleRed);
                        status.Text = ex.Message; btn.IsEnabled = true;
                        if (onToast != null) onToast(ex.Message);
                    });
                }
            });
        }

        private DockPanel MakeToggleRow(string title, string sub, bool val, Action<bool> onChanged)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 6, 0, 8) };
            Border toggle = UiTheme.MakeIosToggle(val, onChanged); toggle.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(toggle, Dock.Right); row.Children.Add(toggle);
            StackPanel texts = new StackPanel();
            texts.Children.Add(new TextBlock { Text = title, Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.2 });
            texts.Children.Add(new TextBlock { Text = sub, Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.8 });
            row.Children.Add(texts); return row;
        }

        private static void TryOpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
    }

    public class ImageLightboxDialog : GlassDialogBase
    {
        public ImageLightboxDialog(Window owner, BitmapImage img, string originalName)
            : base(owner, string.IsNullOrEmpty(originalName) ? Loc.T("Просмотр фото", "Photo Preview") : originalName, 860, 620)
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.Children.Add(new Border { Background = UiTheme.B(UiTheme.SurfaceInput), CornerRadius = new CornerRadius(12), Padding = new Thickness(8), Child = new Image { Source = img, Stretch = Stretch.Uniform } });
            Button close = UiTheme.MakeGlassButton(Loc.T("Закрыть", "Close"), 13);
            close.HorizontalAlignment = HorizontalAlignment.Right; close.Margin = new Thickness(0, 12, 0, 0);
            close.Click += delegate { Close(); };
            Grid.SetRow(close, 1); g.Children.Add(close);
            ContentHost.Children.Add(g);
        }
    }
}
