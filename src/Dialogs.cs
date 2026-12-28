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
using System.Windows.Threading;

namespace LumiNote
{
    public static class UiTheme
    {
        public static bool IsLight = false;

        // Calm, warm-neutral minimalist palette — ONE accent color (#FF9F0A)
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

        // Single accent token (warm amber-gold, WCAG AA verified)
        public static Color AccentAmber { get { return ColorFrom(IsLight ? "#FF9E00" : "#FF9F0A"); } }
        public static Color AccentText { get { return ColorFrom(IsLight ? "#A35B00" : "#FFAD1F"); } }
        public static Color AccentSoftBg { get { return ColorFrom(IsLight ? "#20FF9E00" : "#28FF9F0A"); } }
        public static Color AccentBorder { get { return ColorFrom(IsLight ? "#66FF9E00" : "#66FF9F0A"); } }
        public static Color AccentOnBtn { get { return ColorFrom("#1C1202"); } }

        // Semantic states only
        public static Color StatusGreen { get { return ColorFrom(IsLight ? "#28A745" : "#30D158"); } }
        public static Color StatusRed { get { return ColorFrom(IsLight ? "#E53935" : "#FF453A"); } }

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
            return new FontFamily("Segoe UI Variable Text, Segoe UI, Arial");
        }

        // ====== Interruptible Spring Motion Engine (144+ FPS, C# 5) ======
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
            FunnelWindowAnimator.ApplyMotionResources(resources);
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
                "<TextBlock Text='{TemplateBinding Content}' Foreground='" + tipFg + "' FontSize='12' FontFamily='Segoe UI Variable Text, Segoe UI'/>" +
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
            return MakeInteractiveButton(text, bg, fg, border, padding, fontSize, 10.0, false, false, false);
        }

        public static Button MakeInteractiveButton(string text, Brush bg, Brush fg, Brush border, Thickness padding,
            double fontSize, double cornerRadius, bool isPrimary, bool isDanger, bool attachSpotlight)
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
            btn.SnapsToDevicePixels = true;
            btn.RenderTransformOrigin = new Point(0.5, 0.5);

            TransformGroup tg = new TransformGroup();
            ScaleTransform sc = new ScaleTransform(1.0, 1.0);
            TranslateTransform tr = new TranslateTransform(0.0, 0.0);
            tg.Children.Add(sc);
            tg.Children.Add(tr);
            btn.RenderTransform = tg;

            double innerR = Math.Max(4.0, cornerRadius - 1.0);
            double focusR = cornerRadius + 2.0;
            string hlHex = IsLight ? "#000000" : "#FFFFFF";
            string rimTop = IsLight ? (isPrimary ? "#68FFFFFF" : "#D4FFFFFF") : (isPrimary ? "#5EFFFFFF" : "#3EFFFFFF");
            string rimBot = IsLight ? "#18000000" : "#18FFFFFF";

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Grid Background='Transparent'>" +
                "<Border x:Name='focusRing' Margin='-3' CornerRadius='" + focusR.ToString(System.Globalization.CultureInfo.InvariantCulture) + "' BorderThickness='2' BorderBrush='#99FF9F0A' Opacity='0' IsHitTestVisible='False'/>" +
                "<Border x:Name='chrome' CornerRadius='" + cornerRadius.ToString(System.Globalization.CultureInfo.InvariantCulture) + "' Background='{TemplateBinding Background}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "<Border.BorderBrush><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>" +
                "<GradientStop Color='" + rimTop + "' Offset='0'/><GradientStop Color='" + rimBot + "' Offset='1'/>" +
                "</LinearGradientBrush></Border.BorderBrush>" +
                "<Grid ClipToBounds='True'>" +
                "<Border x:Name='hoverGlow' CornerRadius='" + innerR.ToString(System.Globalization.CultureInfo.InvariantCulture) + "' Background='" + hlHex + "' Opacity='0' IsHitTestVisible='False'/>" +
                "<Border x:Name='spotLayer' CornerRadius='" + innerR.ToString(System.Globalization.CultureInfo.InvariantCulture) + "' Opacity='0' IsHitTestVisible='False'/>" +
                "<Border x:Name='pressShade' CornerRadius='" + innerR.ToString(System.Globalization.CultureInfo.InvariantCulture) + "' Background='#000000' Opacity='0' IsHitTestVisible='False'/>" +
                "<ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Grid></Border></Grid>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focusRing' Property='Opacity' Value='1'/></Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.40'/><Setter Property='Cursor' Value='Arrow'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);

            bool liftOnHover = isPrimary || isDanger;
            if (isPrimary)
                btn.Effect = new DropShadowEffect { Color = ColorFrom("#FF9500"), BlurRadius = 16, ShadowDepth = 4, Opacity = IsLight ? 0.22 : 0.28 };
            else if (isDanger)
                btn.Effect = new DropShadowEffect { Color = ColorFrom("#FF453A"), BlurRadius = 12, ShadowDepth = 3, Opacity = 0.0 };

            bool wired = false;
            btn.Loaded += delegate
            {
                if (wired) return;
                wired = true;
                Border hoverGlow = btn.Template.FindName("hoverGlow", btn) as Border;
                Border spotLayer = btn.Template.FindName("spotLayer", btn) as Border;
                Border pressShade = btn.Template.FindName("pressShade", btn) as Border;
                if (attachSpotlight && spotLayer != null) AttachPointerSpotlight(spotLayer, btn, 0.78);

                double targetGlow = IsLight ? 0.08 : 0.13;
                btn.MouseEnter += delegate
                {
                    if (!btn.IsEnabled) return;
                    if (hoverGlow != null) hoverGlow.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, targetGlow, 150));
                    if (liftOnHover) tr.BeginAnimation(TranslateTransform.YProperty, MakeEase(null, -1.0, 160));
                    if (isDanger && btn.Effect is DropShadowEffect)
                        ((DropShadowEffect)btn.Effect).BeginAnimation(DropShadowEffect.OpacityProperty, MakeEase(null, 0.34, 160));
                    if (isPrimary && btn.Effect is DropShadowEffect)
                        ((DropShadowEffect)btn.Effect).BeginAnimation(DropShadowEffect.OpacityProperty, MakeEase(null, IsLight ? 0.34 : 0.44, 160));
                };
                btn.MouseLeave += delegate
                {
                    if (hoverGlow != null) hoverGlow.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 0.0, 240));
                    if (pressShade != null) pressShade.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 0.0, 180));
                    tr.BeginAnimation(TranslateTransform.YProperty, MakeEase(null, 0.0, 240));
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, MakeEase(null, 1.0, 220));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, MakeEase(null, 1.0, 220));
                    if (isDanger && btn.Effect is DropShadowEffect)
                        ((DropShadowEffect)btn.Effect).BeginAnimation(DropShadowEffect.OpacityProperty, MakeEase(null, 0.0, 240));
                    if (isPrimary && btn.Effect is DropShadowEffect)
                        ((DropShadowEffect)btn.Effect).BeginAnimation(DropShadowEffect.OpacityProperty, MakeEase(null, IsLight ? 0.22 : 0.28, 240));
                };
                btn.PreviewMouseLeftButtonDown += delegate
                {
                    if (!btn.IsEnabled) return;
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, MakeEase(null, 0.955, 75));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, MakeEase(null, 0.955, 75));
                    tr.BeginAnimation(TranslateTransform.YProperty, MakeEase(null, 0.5, 75));
                    if (pressShade != null) pressShade.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 0.12, 75));
                };
                btn.PreviewMouseLeftButtonUp += delegate
                {
                    if (!btn.IsEnabled) return;
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, MakeSpring(null, 1.0, 320, 0.45));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, MakeSpring(null, 1.0, 320, 0.45));
                    tr.BeginAnimation(TranslateTransform.YProperty, MakeEase(null, btn.IsMouseOver && liftOnHover ? -1.0 : 0.0, 240));
                    if (pressShade != null) pressShade.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 0.0, 180));
                };
            };
            return btn;
        }

        public static void AttachPointerSpotlight(Border overlayLayer, FrameworkElement host, double radius)
        {
            byte alpha = (byte)(IsLight ? 28 : 42);
            RadialGradientBrush brush = new RadialGradientBrush(Color.FromArgb(alpha, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
            brush.RadiusX = radius;
            brush.RadiusY = radius;
            overlayLayer.Background = brush;
            overlayLayer.Opacity = 0;
            overlayLayer.IsHitTestVisible = false;

            host.MouseEnter += delegate
            {
                if (ReducedMotion) return;
                overlayLayer.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 1.0, 150));
            };
            host.MouseLeave += delegate
            {
                overlayLayer.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 0.0, 240));
            };
            host.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (host.ActualWidth < 1 || host.ActualHeight < 1) return;
                Point p = e.GetPosition(host);
                Point rel = new Point(p.X / host.ActualWidth, p.Y / host.ActualHeight);
                brush.Center = rel;
                brush.GradientOrigin = rel;
            };
        }

        public static Button MakeGlassButton(string text, double fontSize)
        {
            return MakeInteractiveButton(text,
                B(IsLight ? "#EBEBEF" : "#1FFFFFFF"),
                B(TextPrimary),
                B(BorderSubtle),
                new Thickness(14, 7, 14, 7), fontSize, 11.0, false, false, false);
        }

        public static Button MakePrimaryButton(string text, double fontSize)
        {
            return MakeAmberButton(text, fontSize);
        }

        public static Button MakeAmberButton(string text, double fontSize)
        {
            return MakeInteractiveButton(text, MakeAmberButtonBrush(), B(AccentOnBtn), B("#48FFFFFF"),
                new Thickness(16, 8, 16, 8), fontSize, 12.0, true, false, true);
        }

        public static Button MakeDangerButton(string text, double fontSize)
        {
            return MakeInteractiveButton(text,
                B(IsLight ? "#1AE53935" : "#24FF453A"),
                B(IsLight ? "#C62828" : "#FF7B73"),
                B(IsLight ? "#44E53935" : "#48FF453A"),
                new Thickness(14, 7, 14, 7), fontSize, 11.0, false, true, false);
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

            string hoverBg = IsLight ? "#14000000" : "#1CFFFFFF";
            string hoverFg = IsLight ? "#1A1A1C" : "#FFFFFF";
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Grid><Border x:Name='focusRing' Margin='-2' CornerRadius='11' BorderThickness='2' BorderBrush='#99FF9F0A' Opacity='0' IsHitTestVisible='False'/>" +
                "<Border x:Name='bd' CornerRadius='9' Background='{TemplateBinding Background}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Border></Grid>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='" + hoverBg + "'/>" +
                "<Setter Property='Foreground' Value='" + hoverFg + "'/>" +
                "</Trigger>" +
                "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focusRing' Property='Opacity' Value='1'/></Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.35'/><Setter Property='Cursor' Value='Arrow'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            AttachSpringPress(btn, 0.90);
            return btn;
        }

        public static void AttachSpringPress(FrameworkElement el)
        {
            AttachSpringPress(el, 0.955);
        }

        public static void AttachSpringPress(FrameworkElement el, double pressedScale)
        {
            el.PreviewMouseLeftButtonDown += delegate
            {
                ScaleTransform st = el.RenderTransform as ScaleTransform;
                if (st == null) return;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, MakeEase(null, pressedScale, 75));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, MakeEase(null, pressedScale, 75));
            };
            el.PreviewMouseLeftButtonUp += delegate
            {
                ScaleTransform st = el.RenderTransform as ScaleTransform;
                if (st == null) return;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, MakeSpring(null, 1.0, 320, 0.45));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, MakeSpring(null, 1.0, 320, 0.45));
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

            string vAlign = multiline ? "Top" : "Center";
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type TextBox}'>" +
                "<Border x:Name='bd' CornerRadius='10' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "<ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='" + vAlign + "'/>" +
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

        public static Border MakeSwitchToggle(bool initial, Action<bool> onChanged)
        {
            bool state = initial;
            Color offTrack = ColorFrom(IsLight ? "#D2D2D8" : "#3A3A40");
            SolidColorBrush bgBrush = new SolidColorBrush(state ? StatusGreen : offTrack);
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
                ColorAnimation ca = new ColorAnimation(state ? StatusGreen : offTrack, TimeSpan.FromMilliseconds(Dur(220)));
                bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, ca);
                tt.BeginAnimation(TranslateTransform.XProperty, MakeSpring(null, state ? 19 : 0, 290, 0.35));
                if (onChanged != null) onChanged(state);
            };
            return track;
        }

        // Glass Circles window controls: 28x28 px, pure vector Path, ALWAYS on the RIGHT (Min -> Max -> Close)
        public static StackPanel MakeGlassCircleControls(Window win, bool showMin, bool showMax, Action onMin, Action onMax, Action onClose)
        {
            StackPanel group = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (showMin)
            {
                Button bMin = MakeGlassCircleButton(
                    "M 2.5,6 L 9.5,6",
                    Loc.T("Свернуть", "Minimize"),
                    "#FEBC2E", "#FFD56E", "#3D2800", 0.45, onMin);
                bMin.Margin = new Thickness(0, 0, 6, 0);
                group.Children.Add(bMin);
            }
            if (showMax)
            {
                Button bMax = MakeGlassCircleButton(
                    "M 2.5,6.5 L 2.5,9.5 L 5.5,9.5 M 9.5,5.5 L 9.5,2.5 L 6.5,2.5",
                    Loc.T("Развернуть", "Maximize"),
                    "#28C840", "#5CE470", "#05330D", 0.45, onMax);
                bMax.Margin = new Thickness(0, 0, 6, 0);
                group.Children.Add(bMax);
            }
            Button bCls = MakeGlassCircleButton(
                "M 3.2,3.2 L 8.8,8.8 M 8.8,3.2 L 3.2,8.8",
                Loc.T("Закрыть", "Close"),
                "#FF5F57", "#FF8780", "#FFFFFF", 0.55, onClose);
            group.Children.Add(bCls);

            if (win != null)
            {
                win.Activated += delegate { group.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 1.0, 150)); };
                win.Deactivated += delegate { group.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 0.45, 150)); };
            }
            return group;
        }

        private static Button MakeGlassCircleButton(string pathData, string tooltip,
            string hoverBgHex, string hoverBorderHex, string hoverIconHex, double glowOpacity, Action onClick)
        {
            Color restBgColor = IsLight ? ColorFrom("#0E000000") : ColorFrom("#14FFFFFF");
            Color restIconColor = IsLight ? ColorFrom("#C41A1A1C") : ColorFrom("#D6F5F7FA");
            Color hoverBgColor = ColorFrom(hoverBgHex);
            Color hoverBorderColor = ColorFrom(hoverBorderHex);
            Color hoverIconColor = ColorFrom(hoverIconHex);

            SolidColorBrush bgBrush = new SolidColorBrush(restBgColor);
            SolidColorBrush iconBrush = new SolidColorBrush(restIconColor);

            LinearGradientBrush restRim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            restRim.GradientStops.Add(new GradientStop(IsLight ? ColorFrom("#2E000000") : ColorFrom("#38FFFFFF"), 0.0));
            restRim.GradientStops.Add(new GradientStop(IsLight ? ColorFrom("#18000000") : ColorFrom("#1AFFFFFF"), 1.0));
            restRim.Freeze();

            SolidColorBrush hoverBorderBrush = B(hoverBorderColor);
            DropShadowEffect glow = new DropShadowEffect { Color = hoverBgColor, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.0 };

            Border bg = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                Background = bgBrush, BorderThickness = new Thickness(1), BorderBrush = restRim,
                Effect = glow
            };

            System.Windows.Shapes.Path glyph = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = iconBrush,
                StrokeThickness = 1.4,
                Stretch = Stretch.None,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 12, Height = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            bg.Child = glyph;

            ScaleTransform sc = new ScaleTransform(1.0, 1.0);
            Button btn = new Button
            {
                Width = 28, Height = 28, ToolTip = tooltip, Cursor = Cursors.Hand,
                FocusVisualStyle = null, Background = Brushes.Transparent,
                Content = bg, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = sc
            };
            btn.Template = (ControlTemplate)XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                "<Grid Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></ControlTemplate>");

            btn.MouseEnter += delegate
            {
                bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hoverBgColor, TimeSpan.FromMilliseconds(Dur(160))));
                iconBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hoverIconColor, TimeSpan.FromMilliseconds(Dur(160))));
                bg.BorderBrush = hoverBorderBrush;
                glow.BeginAnimation(DropShadowEffect.OpacityProperty, MakeEase(null, glowOpacity, 180));
            };
            btn.MouseLeave += delegate
            {
                bgBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(restBgColor, TimeSpan.FromMilliseconds(Dur(180))));
                iconBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(restIconColor, TimeSpan.FromMilliseconds(Dur(180))));
                bg.BorderBrush = restRim;
                glow.BeginAnimation(DropShadowEffect.OpacityProperty, MakeEase(null, 0.0, 180));
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, MakeEase(null, 1.0, 200));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, MakeEase(null, 1.0, 200));
            };
            btn.PreviewMouseLeftButtonDown += delegate
            {
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, MakeEase(null, 0.88, 75));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, MakeEase(null, 0.88, 75));
            };
            btn.PreviewMouseLeftButtonUp += delegate
            {
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, MakeSpring(null, 1.0, 280, 0.45));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, MakeSpring(null, 1.0, 280, 0.45));
            };
            btn.Click += delegate { if (onClick != null) onClick(); };
            return btn;
        }

        // Neutral-glass concentric segmented switch (28 px high, CornerRadius 9 / 7)
        public static Border MakeSegmentedSwitch(string[] labels, int activeIndex, double itemWidth, Action<int> onChanged)
        {
            int cur = Math.Max(0, Math.Min(labels.Length - 1, activeIndex));
            double innerH = 24;
            Border shell = new Border
            {
                Height = 28,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(2),
                Background = B(IsLight ? "#14000000" : "#12FFFFFF"),
                BorderThickness = new Thickness(1),
                BorderBrush = B(IsLight ? "#1F000000" : "#22FFFFFF"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid g = new Grid { Width = itemWidth * labels.Length, Height = innerH };
            TranslateTransform thumbTt = new TranslateTransform(cur * itemWidth, 0);
            Border thumb = new Border
            {
                Width = itemWidth, Height = innerH,
                CornerRadius = new CornerRadius(7),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = B(IsLight ? "#FFFFFF" : "#2BFFFFFF"),
                BorderThickness = new Thickness(1),
                BorderBrush = B(IsLight ? "#24000000" : "#38FFFFFF"),
                RenderTransform = thumbTt
            };
            g.Children.Add(thumb);

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            List<Button> btns = new List<Button>();
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                Button b = new Button
                {
                    Content = labels[i], Width = itemWidth, Height = innerH,
                    FontFamily = AppFont(), FontSize = 12, FontWeight = FontWeights.SemiBold,
                    Foreground = B(idx == cur ? TextPrimary : TextSecondary),
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand, FocusVisualStyle = null
                };
                b.Template = (ControlTemplate)XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                    "<Grid Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></ControlTemplate>");
                b.Click += delegate
                {
                    if (cur == idx) return;
                    cur = idx;
                    thumbTt.BeginAnimation(TranslateTransform.XProperty, MakeSpring(null, cur * itemWidth, 300, 0.30));
                    for (int k = 0; k < btns.Count; k++)
                        btns[k].Foreground = B(k == cur ? TextPrimary : TextSecondary);
                    if (onChanged != null) onChanged(cur);
                };
                btns.Add(b);
                row.Children.Add(b);
            }
            g.Children.Add(row);
            shell.Child = g;
            return shell;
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
        protected Border HeaderBar;
        protected TextBlock HeaderTitleLbl;
        public Grid ContentHost;
        private bool _closingAnimated = false;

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
                RenderTransform = new ScaleTransform(1.0, 1.0)
            };

            DockPanel layout = new DockPanel();
            HeaderBar = new Border
            {
                Height = 48,
                Padding = new Thickness(20, 0, 12, 0),
                Background = UiTheme.B(UiTheme.IsLight ? "#F2F2F5" : "#1A1A1E"),
                BorderBrush = UiTheme.B(UiTheme.Divider),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };

            DockPanel headerRow = new DockPanel();
            StackPanel winBtns = UiTheme.MakeGlassCircleControls(this, false, false, null, null, delegate { SmoothCancel(); });
            DockPanel.SetDock(winBtns, Dock.Right);
            headerRow.Children.Add(winBtns);

            HeaderTitleLbl = new TextBlock
            {
                Text = title, Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 14.2, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            headerRow.Children.Add(HeaderTitleLbl);
            HeaderBar.Child = headerRow;
            DockPanel.SetDock(HeaderBar, Dock.Top);
            layout.Children.Add(HeaderBar);

            FunnelWindowAnimator.AttachNativeDrag(this, HeaderBar, null);

            ContentHost = new Grid { Margin = new Thickness(22, 18, 22, 20) };
            layout.Children.Add(ContentHost);
            RootFrame.Child = layout;
            Content = RootFrame;

            Loaded += delegate
            {
                Win32Helper.ApplyModernChrome(this, !UiTheme.IsLight);
                ScaleTransform sc = RootFrame.RenderTransform as ScaleTransform;
                if (sc != null && !FunnelWindowAnimator.ReduceMotion)
                {
                    RootFrame.Opacity = 0;
                    RootFrame.BeginAnimation(UIElement.OpacityProperty, UiTheme.MakeEase(0, 1, 180));
                    sc.BeginAnimation(ScaleTransform.ScaleXProperty, UiTheme.MakeSpring(0.94, 1.0, 260, 0.28));
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, UiTheme.MakeSpring(0.94, 1.0, 260, 0.28));
                }
            };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; SmoothCancel(); } };
        }

        protected void RefreshDialogChromeColors(string titleText)
        {
            Background = UiTheme.B(UiTheme.BgBase);
            RootFrame.Background = UiTheme.B(UiTheme.SurfaceElevated);
            RootFrame.BorderBrush = UiTheme.MakeSpecularBorder();
            HeaderBar.Background = UiTheme.B(UiTheme.IsLight ? "#F2F2F5" : "#1A1A1E");
            HeaderBar.BorderBrush = UiTheme.B(UiTheme.Divider);
            Title = titleText;
            HeaderTitleLbl.Text = titleText;
            HeaderTitleLbl.Foreground = UiTheme.B(UiTheme.TextPrimary);
            UiTheme.ApplySlimScrollbars(Resources);
            Win32Helper.ApplyModernChrome(this, !UiTheme.IsLight);
        }

        private void SmoothCancel()
        {
            if (_closingAnimated) return;
            _closingAnimated = true;
            if (FunnelWindowAnimator.ReduceMotion)
            {
                try { DialogResult = false; } catch { }
                Close();
                return;
            }
            DoubleAnimation fade = UiTheme.MakeEaseIn(null, 0.0, 145);
            fade.Completed += delegate
            {
                try { DialogResult = false; } catch { }
                Close();
            };
            ScaleTransform sc = RootFrame.RenderTransform as ScaleTransform;
            if (sc != null)
            {
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, UiTheme.MakeEaseIn(null, 0.94, 145));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, UiTheme.MakeEaseIn(null, 0.94, 145));
            }
            RootFrame.BeginAnimation(UIElement.OpacityProperty, fade);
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

            TextBlock err = new TextBlock { Foreground = UiTheme.B(UiTheme.StatusRed), FontSize = 12.2, Margin = new Thickness(0, 2, 0, 4), Visibility = Visibility.Collapsed };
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
            : base(owner, existing == null ? Loc.T("Новая группа", "New Group") : Loc.T("Редактировать группу", "Edit Group"), 460, 396)
        {
            SelectedIcon = existing != null ? existing.Icon : "📁";
            SelectedColor = existing != null ? existing.ColorHex : "#FF9F0A";

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("Название группы", "Group name"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 0, 0, 5) });
            TextBox nameBox = UiTheme.MakeGlassTextBox(existing != null ? Loc.FolderDisplayName(existing.Id, existing.Name) : "", 14, false); sp.Children.Add(nameBox);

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

    public class ManageGroupsDialog : GlassDialogBase
    {
        private readonly AppDataStore _store;
        private readonly Action _onChanged;
        private readonly Action<Window, FolderItem> _onDeleteFolder;
        private readonly StackPanel _listHost;

        public ManageGroupsDialog(Window owner, AppDataStore store, Action onChanged, Action<Window, FolderItem> onDeleteFolder)
            : base(owner, Loc.T("Управление группами", "Manage Groups"), 500, 520)
        {
            _store = store;
            _onChanged = onChanged;
            _onDeleteFolder = onDeleteFolder;

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel top = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            Button addBtn = UiTheme.MakeAmberButton(Loc.T("+ Добавить группу", "+ Add group"), 12.6);
            addBtn.Click += delegate
            {
                FolderDialog fd = new FolderDialog(this, null);
                if (fd.ShowDialog() == true)
                {
                    _store.Folders.Add(new FolderItem { Name = fd.FolderName, Icon = fd.SelectedIcon, ColorHex = "#FF9F0A", IsSystem = false });
                    if (_onChanged != null) _onChanged();
                    RenderList();
                }
            };
            DockPanel.SetDock(addBtn, Dock.Right);
            top.Children.Add(addBtn);
            top.Children.Add(new TextBlock
            {
                Text = Loc.T("Можно добавлять, переименовывать и удалять любые группы", "Add, rename, or delete any custom group"),
                Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.4,
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            });
            Grid.SetRow(top, 0); g.Children.Add(top);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _listHost = new StackPanel();
            sv.Content = _listHost;
            Grid.SetRow(sv, 1); g.Children.Add(sv);

            DockPanel foot = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            Button doneBtn = UiTheme.MakeGlassButton(Loc.T("Готово", "Done"), 12.8);
            doneBtn.Click += delegate { Close(); };
            DockPanel.SetDock(doneBtn, Dock.Right);
            foot.Children.Add(doneBtn);
            foot.Children.Add(new TextBlock
            {
                Text = Loc.T("Разделы «Все», «Скрытые» и «Корзина» защищены от удаления.", "Built-in sections All, Hidden, and Trash cannot be deleted."),
                Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.6,
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            });
            Grid.SetRow(foot, 2); g.Children.Add(foot);

            ContentHost.Children.Add(g);
            RenderList();
        }

        private void RenderList()
        {
            _listHost.Children.Clear();
            if (_store.Folders == null || _store.Folders.Count == 0)
            {
                _listHost.Children.Add(new Border
                {
                    Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(18, 24, 18, 24), Margin = new Thickness(0, 4, 0, 4),
                    Child = new TextBlock
                    {
                        Text = Loc.T("Групп пока нет — нажмите «+ Добавить группу», чтобы создать первую.", "No groups yet — click \"+ Add group\" to create one."),
                        Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 13,
                        TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center
                    }
                });
                return;
            }

            foreach (FolderItem folder in _store.Folders)
            {
                FolderItem cap = folder;
                int count = 0;
                foreach (NoteItem n in _store.Notes)
                    if (!n.IsTrashed && !n.IsHidden && n.FolderId == cap.Id) count++;

                Border card = new Border
                {
                    Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(13, 9, 10, 9), Margin = new Thickness(0, 0, 0, 7)
                };
                DockPanel row = new DockPanel();
                StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                TextBlock cntLbl = new TextBlock
                {
                    Text = count.ToString(), Foreground = UiTheme.B(UiTheme.TextMuted),
                    FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
                };
                System.Windows.Documents.Typography.SetNumeralAlignment(cntLbl, FontNumeralAlignment.Tabular);
                right.Children.Add(cntLbl);

                Button editBtn = UiTheme.MakeFlatIconButton("✎", Loc.T("Изменить", "Edit"), 30, 13.5);
                editBtn.Margin = new Thickness(0, 0, 2, 0);
                editBtn.Click += delegate
                {
                    FolderDialog fd = new FolderDialog(this, cap);
                    if (fd.ShowDialog() == true)
                    {
                        cap.Name = fd.FolderName;
                        cap.Icon = fd.SelectedIcon;
                        if (_onChanged != null) _onChanged();
                        RenderList();
                    }
                };
                Button delBtn = UiTheme.MakeFlatIconButton("🗑", Loc.T("Удалить группу", "Delete group"), 30, 13.5);
                delBtn.Foreground = UiTheme.B(UiTheme.StatusRed);
                delBtn.Click += delegate
                {
                    if (_onDeleteFolder != null)
                    {
                        _onDeleteFolder(this, cap);
                        RenderList();
                    }
                };
                right.Children.Add(editBtn);
                right.Children.Add(delBtn);
                DockPanel.SetDock(right, Dock.Right);
                row.Children.Add(right);

                StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                left.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(cap.Icon) ? "📁" : cap.Icon, FontSize = 15.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) });
                left.Children.Add(new TextBlock { Text = Loc.FolderDisplayName(cap.Id, cap.Name), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.8, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(left);

                card.Child = row;
                _listHost.Children.Add(card);
            }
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

            TextBlock err = new TextBlock { Foreground = UiTheme.B(UiTheme.StatusRed), FontSize = 12, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 4) };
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
                Loc.T("Сохраняет папки, заметки, задачи, рисунки, голосовые записи и фото в один архив. Скрытые заметки остаются зашифрованными AES-256.",
                        "Packs folders, notes, tasks, sketches, voice memos, and photos into one archive. Hidden notes stay AES-256 encrypted."),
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
                            foreach (string f in ofd.FileNames) { store.Notes.Insert(0, storage.ImportTextFile(f, "")); count++; }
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
                    left.Children.Add(UiTheme.MakeSwitchToggle(settings.autoCloudBackup, delegate(bool val) { settings.autoCloudBackup = val; storage.SaveSettings(settings); }));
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
        private enum UpdateUiState { Idle, Checking, UpToDate, Found, Downloading, Error }

        private readonly StorageService _storage;
        private readonly AppSettings _settings;
        private readonly Action _onSettingsChanged;
        private readonly Action _onChangeVaultPassword;
        private readonly Action<string> _onToast;
        private readonly Action _onExitForUpdate;

        private volatile bool _updateBusy;
        private volatile bool _cancelRequested;
        private HttpWebRequest _activeRequest;
        private readonly object _reqLock = new object();
        private UpdateUiState _updState = UpdateUiState.Idle;
        private UpdateManifestInfo _foundManifest;
        private string _updErrorText = "";
        private int _dlPercent = 0;
        private long _dlDone = 0;
        private long _dlTotal = 0;
        private DispatcherTimer _upToDateResetTimer;

        // Live references for smooth in-place updater UI transitions
        private Button _btnCheckUpd;
        private StackPanel _btnCheckContent;
        private System.Windows.Shapes.Path _spinnerPath;
        private RotateTransform _spinnerRot;
        private TextBlock _btnCheckLabel;
        private TextBlock _updStatusLbl;
        private Border _updDetailCard;

        public SettingsAboutDialog(Window owner, StorageService storage, AppSettings settings,
            Action onSettingsChanged, Action onChangeVaultPassword, Action<string> onToast, Action onExitForUpdate)
            : base(owner, Loc.T("Настройки и о приложении", "Settings & About"), 610, 676)
        {
            _storage = storage;
            _settings = settings;
            _onSettingsChanged = onSettingsChanged;
            _onChangeVaultPassword = onChangeVaultPassword;
            _onToast = onToast;
            _onExitForUpdate = onExitForUpdate;
            Closed += delegate
            {
                AbortActiveNetwork();
                StopUpToDateTimer();
            };
            BuildBody();
        }

        private void TrackRequest(HttpWebRequest req)
        {
            lock (_reqLock) { _activeRequest = req; }
        }

        private void AbortActiveNetwork()
        {
            _cancelRequested = true;
            HttpWebRequest req;
            lock (_reqLock) { req = _activeRequest; }
            if (req != null)
            {
                try { req.Abort(); } catch { }
            }
        }

        private void StopUpToDateTimer()
        {
            if (_upToDateResetTimer != null)
            {
                try { _upToDateResetTimer.Stop(); } catch { }
                _upToDateResetTimer = null;
            }
        }

        private void BuildBody()
        {
            ContentHost.Children.Clear();
            RefreshDialogChromeColors(Loc.T("Настройки и о приложении", "Settings & About"));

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

            pref.Children.Add(MakeToggleRow(Loc.T("Светлая тема (Бумага)", "Light Theme (Paper)"), Loc.T("Переключает между светлой и тёмной темами", "Switch between light paper and dark mode"), _settings.theme == "light",
                delegate(bool v) { _settings.theme = v ? "light" : "dark"; UiTheme.IsLight = v; _storage.SaveSettings(_settings); if (_onSettingsChanged != null) _onSettingsChanged(); BuildBody(); }));

            pref.Children.Add(MakeToggleRow(Loc.T("Сворачивать в трей при закрытии", "Minimize to tray on close"), Loc.T("Сохраняет напоминания в фоне (повторный запуск всегда открывает окно)", "Keeps reminders active in background (re-launching always restores the window)"), _settings.minimizeToTray,
                delegate(bool v) { _settings.minimizeToTray = v; _settings.trayPrefVersion = 2; _storage.SaveSettings(_settings); if (_onSettingsChanged != null) _onSettingsChanged(); }));

            pref.Children.Add(MakeToggleRow(Loc.T("Автоблокировка сейфа «Скрытые»", "Auto-lock Hidden Vault"), Loc.T("Блокирует сейф при сворачивании окна", "Locks vault when window minimizes"), _settings.autoLockVault,
                delegate(bool v) { _settings.autoLockVault = v; _storage.SaveSettings(_settings); }));

            pref.Children.Add(MakeToggleRow(Loc.T("Закреплять поверх всех окон", "Always on top"), Loc.T("Удобно для быстрых заметок рядом с другими окнами", "Handy for quick notes alongside other apps"), _settings.topMost,
                delegate(bool v) { _settings.topMost = v; _storage.SaveSettings(_settings); if (_onSettingsChanged != null) _onSettingsChanged(); }));

            pref.Children.Add(MakeToggleRow(
                Loc.T("Анонимная диагностика (Opt-In)", "Anonymous Diagnostics (Opt-In)"),
                Loc.T("По умолчанию выключена. Без текстов заметок, путей, ссылок и личных данных.", "OFF by default. Zero note content, paths, URLs, or personal data."),
                _settings.telemetryEnabled,
                delegate(bool v)
                {
                    string nextId;
                    TelemetryClient.SetEnabled(v, out nextId);
                    _settings.telemetryEnabled = v;
                    _settings.telemetryPromptShown = true;
                    _settings.telemetryInstallId = nextId;
                    _storage.SaveSettings(_settings);
                    TelemetryClient.RecordAction("telemetry_toggle", true, 0, v ? "on" : "off");
                    if (v) TelemetryClient.TrackEventAsync("op", "telemetry_enabled", null, 0, true, null);
                    if (_onToast != null) _onToast(v ? Loc.T("Анонимная диагностика включена", "Anonymous diagnostics enabled") : Loc.T("Диагностика выключена, очередь очищена", "Diagnostics disabled & queue cleared"));
                }));

            WrapPanel diagRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 10) };
            Button btnWhatSent = UiTheme.MakeGlassButton(Loc.T("Что именно отправляется?", "What is sent?"), 11.8);
            btnWhatSent.Margin = new Thickness(0, 0, 6, 4);
            btnWhatSent.Click += delegate { new JsonPreviewDialog(this, Loc.T("Пример анонимного JSON", "Sample Anonymous JSON"), TelemetryClient.BuildSamplePreviewJson()).ShowDialog(); };
            Button btnViewLog = UiTheme.MakeGlassButton(Loc.T("Лог действий", "Action log"), 11.8);
            btnViewLog.Margin = new Thickness(0, 0, 6, 4);
            btnViewLog.Click += delegate
            {
                List<string> lines = TelemetryClient.GetActionLogSnapshot(60);
                string body = lines.Count > 0 ? string.Join(Environment.NewLine, lines.ToArray()) : Loc.T("(журнал пуст)", "(action log is empty)");
                new JsonPreviewDialog(this, Loc.T("Журнал действий (локально)", "Local Action Log"), body).ShowDialog();
            };
            Button btnSendLog = UiTheme.MakeGlassButton(Loc.T("Отправить лог в Discord", "Send log to Discord"), 11.8);
            btnSendLog.Margin = new Thickness(0, 0, 0, 4);
            btnSendLog.Click += delegate
            {
                btnSendLog.IsEnabled = false;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = TelemetryClient.SendActionLogNow("settings_send_logs");
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        btnSendLog.IsEnabled = true;
                        if (_onToast != null) _onToast(ok ? Loc.T("Лог действий отправлен ✓", "Action log sent ✓") : Loc.T("Не удалось отправить лог", "Could not send action log"));
                    });
                });
            };
            diagRow.Children.Add(btnWhatSent);
            diagRow.Children.Add(btnViewLog);
            diagRow.Children.Add(btnSendLog);
            pref.Children.Add(diagRow);

            DockPanel pwRow = new DockPanel { Margin = new Thickness(0, 10, 0, 2) };
            Button chPw = UiTheme.MakeGlassButton(Loc.T("Пароль сейфа…", "Vault password…"), 12.2);
            chPw.Click += delegate { if (_onChangeVaultPassword != null) _onChangeVaultPassword(); };
            DockPanel.SetDock(chPw, Dock.Right); pwRow.Children.Add(chPw);
            pwRow.Children.Add(new TextBlock { Text = Loc.T("Приватное хранилище AES-256", "AES-256 Private Vault"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.2, VerticalAlignment = VerticalAlignment.Center });
            pref.Children.Add(pwRow);

            DockPanel langRow = new DockPanel { Margin = new Thickness(0, 12, 0, 2) };
            Border langSeg = UiTheme.MakeSegmentedSwitch(
                new string[] { "Русский", "English" },
                Loc.IsEnglish ? 1 : 0,
                84,
                delegate(int idx)
                {
                    string nextLang = idx == 1 ? "en" : "ru";
                    _settings.lang = nextLang;
                    Loc.SetLang(nextLang);
                    _storage.SaveSettings(_settings);
                    if (_onSettingsChanged != null) _onSettingsChanged();
                    BuildBody();
                });
            DockPanel.SetDock(langSeg, Dock.Right);
            langRow.Children.Add(langSeg);
            langRow.Children.Add(new TextBlock { Text = Loc.T("Язык / Language", "Language / Язык"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.2, VerticalAlignment = VerticalAlignment.Center });
            pref.Children.Add(langRow);
            prefCard.Child = pref; sp.Children.Add(prefCard);

            // About & Updates Card (6 states, zero jitter, zero version mixing)
            Border aboutCard = new Border
            {
                Background = UiTheme.B(UiTheme.Surface), BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 16, 16, 16)
            };
            StackPanel ab = new StackPanel();
            DockPanel top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            BitmapImage icon = UiTheme.LoadAppIcon();
            if (icon != null)
            {
                Image img = new Image { Source = icon, Width = 52, Height = 52, Margin = new Thickness(0, 0, 14, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                DockPanel.SetDock(img, Dock.Left); top.Children.Add(img);
            }
            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock { Text = "LumiNote", Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 18, FontWeight = FontWeights.Bold });
            meta.Children.Add(new TextBlock { Text = string.Format("{0} v{1} · {2} {3}", Loc.T("Версия", "Version"), AppMeta.Version, Loc.T("Автор:", "by"), AppMeta.Author), Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) });
            top.Children.Add(meta); ab.Children.Add(top);

            _updStatusLbl = new TextBlock
            {
                Text = Loc.T("Данные хранятся локально в %APPDATA%\\LumiNote. Без телеметрии и рекламы.", "Data stays locally in %APPDATA%\\LumiNote. Zero telemetry, zero ads."),
                Foreground = UiTheme.B(UiTheme.TextSecondary), TextWrapping = TextWrapping.Wrap, FontSize = 12.4, Margin = new Thickness(0, 0, 0, 10), LineHeight = 17.5
            };
            ab.Children.Add(_updStatusLbl);

            // Dynamic update details panel (Found / Downloading / Error)
            _updDetailCard = new Border
            {
                Background = UiTheme.B(UiTheme.SurfaceInput),
                BorderBrush = UiTheme.B(UiTheme.BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(13, 11, 13, 11),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };
            ab.Children.Add(_updDetailCard);

            // Action row (fixed MinWidth on Updates button to prevent width jumps)
            WrapPanel links = new WrapPanel();
            _spinnerRot = new RotateTransform(0, 6.5, 6.5);
            _spinnerPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 6.5,1 A 5.5,5.5 0 1 1 1,6.5"),
                Stroke = UiTheme.B(UiTheme.AccentOnBtn),
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 13, Height = 13,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransform = _spinnerRot,
                Visibility = Visibility.Collapsed
            };
            _btnCheckLabel = new TextBlock
            {
                Text = Loc.T("Обновления", "Updates"),
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold
            };
            _btnCheckContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnCheckContent.Children.Add(_spinnerPath);
            _btnCheckContent.Children.Add(_btnCheckLabel);

            _btnCheckUpd = UiTheme.MakeAmberButton("", 12.8);
            _btnCheckUpd.Content = _btnCheckContent;
            _btnCheckUpd.MinWidth = 192;
            _btnCheckUpd.Margin = new Thickness(0, 0, 8, 6);
            _btnCheckUpd.Click += delegate { StartCheckForUpdates(); };

            Button openSite = UiTheme.MakeGlassButton(Loc.T("Сайт ↗", "Website ↗"), 12.8); openSite.Margin = new Thickness(0, 0, 8, 6);
            openSite.Click += delegate { TryOpenUrl(AppMeta.SiteUrl + (Loc.IsEnglish ? "?lang=en" : "")); };
            Button openGh = UiTheme.MakeGlassButton("GitHub ↗", 12.8); openGh.Margin = new Thickness(0, 0, 0, 6);
            openGh.Click += delegate { TryOpenUrl(AppMeta.RepoUrl); };

            links.Children.Add(_btnCheckUpd); links.Children.Add(openSite); links.Children.Add(openGh);
            ab.Children.Add(links); aboutCard.Child = ab; sp.Children.Add(aboutCard);
            sv.Content = sp; ContentHost.Children.Add(sv);

            RenderUpdateState();
        }

        private void SetSpinnerActive(bool active)
        {
            if (_spinnerPath == null || _spinnerRot == null) return;
            _spinnerPath.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            if (active && !FunnelWindowAnimator.ReduceMotion)
            {
                DoubleAnimation spin = new DoubleAnimation(0, 360, new Duration(TimeSpan.FromMilliseconds(750)));
                spin.RepeatBehavior = RepeatBehavior.Forever;
                _spinnerRot.BeginAnimation(RotateTransform.AngleProperty, spin);
            }
            else
            {
                _spinnerRot.BeginAnimation(RotateTransform.AngleProperty, null);
                _spinnerRot.Angle = 0;
            }
        }

        private void RenderUpdateState()
        {
            if (_btnCheckUpd == null || _updStatusLbl == null || _updDetailCard == null) return;

            if (_updState == UpdateUiState.Idle)
            {
                SetSpinnerActive(false);
                _btnCheckUpd.IsEnabled = true;
                _btnCheckLabel.Text = Loc.T("Обновления", "Updates");
                _updStatusLbl.Foreground = UiTheme.B(UiTheme.TextSecondary);
                _updStatusLbl.Text = Loc.T("Данные хранятся локально в %APPDATA%\\LumiNote. Без телеметрии и рекламы.", "Data stays locally in %APPDATA%\\LumiNote. Zero telemetry, zero ads.");
                _updDetailCard.Visibility = Visibility.Collapsed;
            }
            else if (_updState == UpdateUiState.Checking)
            {
                SetSpinnerActive(true);
                _btnCheckUpd.IsEnabled = false;
                _btnCheckLabel.Text = Loc.T("Проверка…", "Checking…");
                _updStatusLbl.Foreground = UiTheme.B(UiTheme.TextSecondary);
                _updStatusLbl.Text = Loc.T("Запрашиваем свежий manifest.json без кэша…", "Fetching fresh manifest.json without cache…");
                _updDetailCard.Visibility = Visibility.Collapsed;
            }
            else if (_updState == UpdateUiState.UpToDate)
            {
                SetSpinnerActive(false);
                _btnCheckUpd.IsEnabled = true;
                _btnCheckLabel.Text = string.Format(Loc.T("✓ Версия {0} актуальна", "✓ Version {0} is current"), AppMeta.Version);
                _updStatusLbl.Foreground = UiTheme.B(UiTheme.StatusGreen);
                _updStatusLbl.Text = string.Format(Loc.T("Установлена последняя версия LumiNote v{0} ✓", "You are running the latest LumiNote v{0} ✓"), AppMeta.Version);
                _updDetailCard.Visibility = Visibility.Collapsed;
            }
            else if (_updState == UpdateUiState.Found && _foundManifest != null)
            {
                SetSpinnerActive(false);
                _btnCheckUpd.IsEnabled = true;
                _btnCheckLabel.Text = Loc.T("Проверить снова", "Check again");
                _updStatusLbl.Foreground = UiTheme.B(UiTheme.AccentText);
                _updStatusLbl.Text = string.Format(Loc.T("Доступна новая версия LumiNote v{0} (у вас v{1})", "New version LumiNote v{0} is available (current v{1})"), _foundManifest.version, AppMeta.Version);

                StackPanel box = new StackPanel();
                DockPanel head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                if (_foundManifest.installerSize > 0)
                {
                    TextBlock szLbl = new TextBlock
                    {
                        Text = Loc.FormatBytes(_foundManifest.installerSize),
                        Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.8, VerticalAlignment = VerticalAlignment.Center
                    };
                    System.Windows.Documents.Typography.SetNumeralAlignment(szLbl, FontNumeralAlignment.Tabular);
                    DockPanel.SetDock(szLbl, Dock.Right);
                    head.Children.Add(szLbl);
                }
                head.Children.Add(new TextBlock
                {
                    Text = string.Format(Loc.T("Что нового в v{0}", "What's new in v{0}"), _foundManifest.version),
                    Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.2, FontWeight = FontWeights.SemiBold
                });
                box.Children.Add(head);

                List<string> notes = Loc.IsEnglish && _foundManifest.notes_en != null && _foundManifest.notes_en.Count > 0
                    ? _foundManifest.notes_en
                    : _foundManifest.notes;
                if (notes != null)
                {
                    int limit = Math.Min(notes.Count, 4);
                    for (int i = 0; i < limit; i++)
                    {
                        box.Children.Add(new TextBlock
                        {
                            Text = "•  " + notes[i],
                            Foreground = UiTheme.B(UiTheme.TextSecondary),
                            FontSize = 12.0, TextWrapping = TextWrapping.Wrap,
                            Margin = new Thickness(0, 2, 0, 3), LineHeight = 16.8
                        });
                    }
                }

                StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                Button btnInstall = UiTheme.MakeAmberButton(string.Format(Loc.T("Обновить до {0}", "Update to {0}"), _foundManifest.version), 12.4);
                btnInstall.Margin = new Thickness(0, 0, 8, 0);
                btnInstall.Click += delegate { StartDownloadAndLaunch(_foundManifest); };

                Button btnLater = UiTheme.MakeGlassButton(Loc.T("Позже", "Later"), 12.4);
                btnLater.Click += delegate
                {
                    _foundManifest = null;
                    _updState = UpdateUiState.Idle;
                    RenderUpdateState();
                };

                actions.Children.Add(btnInstall);
                actions.Children.Add(btnLater);
                box.Children.Add(actions);

                _updDetailCard.BorderBrush = UiTheme.B(UiTheme.AccentBorder);
                _updDetailCard.Child = box;
                _updDetailCard.Visibility = Visibility.Visible;
            }
            else if (_updState == UpdateUiState.Downloading && _foundManifest != null)
            {
                SetSpinnerActive(true);
                _btnCheckUpd.IsEnabled = false;
                _btnCheckLabel.Text = Loc.T("Загрузка…", "Downloading…");
                _updStatusLbl.Foreground = UiTheme.B(UiTheme.AccentText);
                _updStatusLbl.Text = string.Format(Loc.T("Скачиваем проверенный установщик v{0} в изолированную папку…", "Downloading verified v{0} installer to isolated temp folder…"), _foundManifest.version);

                StackPanel box = new StackPanel();
                DockPanel rowTop = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
                TextBlock pctLbl = new TextBlock
                {
                    Text = _dlPercent + "%",
                    Foreground = UiTheme.B(UiTheme.AccentText), FontSize = 12.6, FontWeight = FontWeights.Bold
                };
                System.Windows.Documents.Typography.SetNumeralAlignment(pctLbl, FontNumeralAlignment.Tabular);
                DockPanel.SetDock(pctLbl, Dock.Right);
                rowTop.Children.Add(pctLbl);

                string bytesInfo = _dlTotal > 0
                    ? string.Format("{0} / {1}", Loc.FormatBytes(_dlDone), Loc.FormatBytes(_dlTotal))
                    : Loc.T("Подготовка загрузки…", "Preparing download…");
                TextBlock bytesLbl = new TextBlock { Text = bytesInfo, Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.0 };
                System.Windows.Documents.Typography.SetNumeralAlignment(bytesLbl, FontNumeralAlignment.Tabular);
                rowTop.Children.Add(bytesLbl);
                box.Children.Add(rowTop);

                ProgressBar bar = new ProgressBar
                {
                    Height = 7, Minimum = 0, Maximum = 100, Value = _dlPercent,
                    Background = UiTheme.B(UiTheme.IsLight ? "#18000000" : "#22FFFFFF"),
                    Foreground = UiTheme.B(UiTheme.AccentAmber), BorderThickness = new Thickness(0)
                };
                box.Children.Add(bar);

                Button btnCancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 12.0);
                btnCancel.HorizontalAlignment = HorizontalAlignment.Right;
                btnCancel.Margin = new Thickness(0, 9, 0, 0);
                btnCancel.Click += delegate { AbortActiveNetwork(); };
                box.Children.Add(btnCancel);

                _updDetailCard.BorderBrush = UiTheme.B(UiTheme.BorderSubtle);
                _updDetailCard.Child = box;
                _updDetailCard.Visibility = Visibility.Visible;
            }
            else if (_updState == UpdateUiState.Error)
            {
                SetSpinnerActive(false);
                _btnCheckUpd.IsEnabled = true;
                _btnCheckLabel.Text = Loc.T("Повторить", "Retry");
                _updStatusLbl.Foreground = UiTheme.B(UiTheme.StatusRed);
                _updStatusLbl.Text = _updErrorText;

                StackPanel box = new StackPanel();
                box.Children.Add(new TextBlock
                {
                    Text = _updErrorText, Foreground = UiTheme.B(UiTheme.StatusRed),
                    FontSize = 12.2, TextWrapping = TextWrapping.Wrap, LineHeight = 17
                });
                Button btnRetry = UiTheme.MakeGlassButton(Loc.T("Повторить проверку", "Retry check"), 12.2);
                btnRetry.HorizontalAlignment = HorizontalAlignment.Left;
                btnRetry.Margin = new Thickness(0, 8, 0, 0);
                btnRetry.Click += delegate { StartCheckForUpdates(); };
                box.Children.Add(btnRetry);

                _updDetailCard.BorderBrush = UiTheme.B(UiTheme.StatusRed);
                _updDetailCard.Child = box;
                _updDetailCard.Visibility = Visibility.Visible;
            }
        }

        private void StartCheckForUpdates()
        {
            if (_updateBusy) return;
            StopUpToDateTimer();
            _updateBusy = true;
            _cancelRequested = false;
            _updState = UpdateUiState.Checking;
            _updErrorText = "";
            RenderUpdateState();

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string raw = UpdateEngine.FetchManifestNoCache(AppMeta.ManifestUrl, UpdateEngine.DefaultTimeoutMs, TrackRequest);
                    if (_cancelRequested) return;
                    UpdateManifestInfo m = UpdateEngine.ParseManifest(raw);
                    if (m == null || string.IsNullOrWhiteSpace(m.version))
                        throw new InvalidDataException(Loc.T("Манифест обновления пустой или повреждён.", "Update manifest is empty or malformed."));

                    int cmp = UpdateEngine.CompareVersions(m.version, AppMeta.Version);
                    if (cmp <= 0)
                    {
                        // Never downgrade or loop on equal version
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            _updateBusy = false;
                            _foundManifest = null;
                            _updState = UpdateUiState.UpToDate;
                            RenderUpdateState();
                            StopUpToDateTimer();
                            _upToDateResetTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
                            _upToDateResetTimer.Tick += delegate
                            {
                                StopUpToDateTimer();
                                if (_updState == UpdateUiState.UpToDate && !_updateBusy)
                                {
                                    _updState = UpdateUiState.Idle;
                                    RenderUpdateState();
                                }
                            };
                            _upToDateResetTimer.Start();
                        });
                        return;
                    }

                    string errRu, errEn;
                    if (!UpdateEngine.ValidateManifestIntegrity(m, m.version, out errRu, out errEn))
                        throw new InvalidDataException(Loc.T(errRu, errEn));

                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        _updateBusy = false;
                        _foundManifest = m;
                        _updState = UpdateUiState.Found;
                        RenderUpdateState();
                    });
                }
                catch (Exception ex)
                {
                    bool cancelled = _cancelRequested || ex is OperationCanceledException;
                    if (!cancelled) Win32Helper.LogError("CheckUpdates", ex);
                    string msg = ClassifyUpdaterError(ex);
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        _updateBusy = false;
                        if (cancelled)
                        {
                            _updState = UpdateUiState.Idle;
                        }
                        else
                        {
                            _updErrorText = msg;
                            _updState = UpdateUiState.Error;
                        }
                        RenderUpdateState();
                    });
                }
            });
        }

        private void StartDownloadAndLaunch(UpdateManifestInfo m)
        {
            if (_updateBusy || m == null) return;

            // Re-validate manifest integrity & version invariants before touching disk
            if (UpdateEngine.CompareVersions(m.version, AppMeta.Version) <= 0)
            {
                _updState = UpdateUiState.UpToDate;
                RenderUpdateState();
                return;
            }
            string errRu, errEn;
            if (!UpdateEngine.ValidateManifestIntegrity(m, m.version, out errRu, out errEn))
            {
                _updErrorText = Loc.T(errRu, errEn);
                _updState = UpdateUiState.Error;
                RenderUpdateState();
                return;
            }

            // Disk space check (2.5x installer + files) on BOTH %LOCALAPPDATA% and install directory
            string updatesRoot = UpdateEngine.GetUpdatesRootDir();
            string installDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            long payloadBytes = UpdateEngine.ComputeRequiredPayloadBytes(m);
            long availLocal, availInstall;
            if (!UpdateEngine.HasSufficientDiskSpace(updatesRoot, payloadBytes, out availLocal) ||
                !UpdateEngine.HasSufficientDiskSpace(installDir, payloadBytes, out availInstall))
            {
                _updErrorText = Loc.T("Недостаточно свободного места на диске для безопасного обновления.", "Not enough free disk space for a safe update.");
                _updState = UpdateUiState.Error;
                RenderUpdateState();
                return;
            }

            _updateBusy = true;
            _cancelRequested = false;
            _dlPercent = 0;
            _dlDone = 0;
            _dlTotal = m.installerSize;
            _updState = UpdateUiState.Downloading;
            RenderUpdateState();

            string currentLang = Loc.CurrentLang;
            int currentPid = Process.GetCurrentProcess().Id;

            ThreadPool.QueueUserWorkItem(delegate
            {
                string workDir = null;
                string partPath = null;
                bool launched = false;
                try
                {
                    Directory.CreateDirectory(updatesRoot);
                    UpdateEngine.CleanupOldUpdateDirs(updatesRoot, null);

                    string runId = Guid.NewGuid().ToString("N").Substring(0, 6);
                    workDir = Path.Combine(updatesRoot, "v" + m.version.Trim().TrimStart('v', 'V') + "-" + runId);
                    Directory.CreateDirectory(workDir);
                    partPath = Path.Combine(workDir, "LumiNoteSetup.exe." + runId + ".part");
                    string setupPath = Path.Combine(workDir, "LumiNoteSetup.exe");

                    UpdateEngine.DownloadFileToPart(
                        m.installerUrl, partPath, m.installerSize, UpdateEngine.DownloadTimeoutMs,
                        TrackRequest, delegate { return _cancelRequested; },
                        delegate(int pct, long done, long total)
                        {
                            Dispatcher.BeginInvoke((Action)delegate
                            {
                                if (_updState != UpdateUiState.Downloading) return;
                                _dlPercent = pct; _dlDone = done; _dlTotal = total;
                                RenderUpdateState();
                            });
                        });

                    if (_cancelRequested) throw new OperationCanceledException();

                    if (m.installerSize > 0 && new FileInfo(partPath).Length != m.installerSize)
                        throw new InvalidDataException(Loc.T("Размер загруженного установщика не совпал с манифестом.", "Downloaded installer size mismatch."));

                    string actualSha = UpdateEngine.ComputeSha256(partPath);
                    if (!string.Equals(actualSha, m.installerSha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(Loc.T("Не совпал SHA-256 установщика — загрузка отклонена.", "Installer SHA-256 mismatch — download rejected."));

                    if (File.Exists(setupPath)) File.Delete(setupPath);
                    File.Move(partPath, setupPath);

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = setupPath;
                    psi.Arguments = string.Format(
                        "--update --dir \"{0}\" --pid {1} --target-ver \"{2}\" --lang \"{3}\"",
                        installDir, currentPid, m.version.Trim().TrimStart('v', 'V'), currentLang);
                    psi.WorkingDirectory = workDir;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    launched = true;

                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        _updateBusy = false;
                        try { Close(); } catch { }
                        if (_onExitForUpdate != null) _onExitForUpdate();
                        else if (Application.Current != null) Application.Current.Shutdown(0);
                    });
                }
                catch (Exception ex)
                {
                    bool cancelled = _cancelRequested || ex is OperationCanceledException;
                    if (!cancelled) Win32Helper.LogError("DownloadUpdater", ex);
                    string msg = ClassifyUpdaterError(ex);
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        _updateBusy = false;
                        if (cancelled)
                        {
                            _updState = _foundManifest != null ? UpdateUiState.Found : UpdateUiState.Idle;
                            if (_onToast != null) _onToast(Loc.T("Загрузка обновления отменена", "Update download cancelled"));
                        }
                        else
                        {
                            _updErrorText = msg;
                            _updState = UpdateUiState.Error;
                            if (_onToast != null) _onToast(msg);
                        }
                        RenderUpdateState();
                    });
                }
                finally
                {
                    if (!launched)
                    {
                        try { if (!string.IsNullOrEmpty(partPath) && File.Exists(partPath)) File.Delete(partPath); } catch { }
                        try { if (!string.IsNullOrEmpty(workDir) && Directory.Exists(workDir)) Directory.Delete(workDir, true); } catch { }
                    }
                }
            });
        }

        private static string ClassifyUpdaterError(Exception ex)
        {
            if (ex is InvalidDataException) return ex.Message;
            WebException wex = ex as WebException;
            if (wex != null)
            {
                if (wex.Status == WebExceptionStatus.Timeout)
                    return Loc.T("Таймаут сети: сервер обновлений не ответил за 8 сек.", "Network timeout: update server did not respond.");
                return Loc.T("Нет сети или сервер обновлений недоступен.", "No internet connection or update server unreachable.");
            }
            if (ex is IOException || ex is UnauthorizedAccessException)
                return Loc.T("Файл занят или нет прав на запись в папку обновления.", "File is in use or write access denied.");
            return ex != null ? ex.Message : Loc.T("Ошибка обновления.", "Update error.");
        }

        public static Version ParseVersionSafe(string raw)
        {
            int mj, mn, pt;
            if (UpdateEngine.TryParseVersion(raw, out mj, out mn, out pt))
                return new Version(mj, mn, pt, 0);
            return new Version(1, 0, 0, 0);
        }

        private DockPanel MakeToggleRow(string title, string sub, bool val, Action<bool> onChanged)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 6, 0, 8) };
            Border toggle = UiTheme.MakeSwitchToggle(val, onChanged); toggle.VerticalAlignment = VerticalAlignment.Center;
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

    public class JsonPreviewDialog : GlassDialogBase
    {
        public JsonPreviewDialog(Window owner, string title, string content)
            : base(owner, title, 580, 440)
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBox box = UiTheme.MakeGlassTextBox(content ?? "", 12.2, true);
            box.IsReadOnly = true;
            box.FontFamily = new FontFamily("Consolas, Courier New");
            g.Children.Add(box);

            StackPanel foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            Button copyBtn = UiTheme.MakeGlassButton(Loc.T("Копировать", "Copy"), 12.6);
            copyBtn.Margin = new Thickness(0, 0, 8, 0);
            copyBtn.Click += delegate { try { Clipboard.SetText(content ?? ""); copyBtn.Content = Loc.T("Скопировано ✓", "Copied ✓"); } catch { } };
            Button closeBtn = UiTheme.MakeAmberButton(Loc.T("Закрыть", "Close"), 12.6);
            closeBtn.Click += delegate { Close(); };
            foot.Children.Add(copyBtn); foot.Children.Add(closeBtn);
            Grid.SetRow(foot, 1); g.Children.Add(foot);
            ContentHost.Children.Add(g);
        }
    }

    public class TelemetryConsentDialog : GlassDialogBase
    {
        public bool OptInEnabled { get; private set; }

        public TelemetryConsentDialog(Window owner)
            : base(owner, Loc.T("Анонимная диагностика (Opt-In)", "Anonymous Diagnostics (Opt-In)"), 490, 326)
        {
            OptInEnabled = false;
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = Loc.T(
                    "Помогает быстрее находить и исправлять ошибки LumiNote. Отправка строго добровольна и выключена по умолчанию.",
                    "Helps fix LumiNote bugs faster. Telemetry is strictly optional and turned OFF by default."),
                Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13.4, TextWrapping = TextWrapping.Wrap, LineHeight = 20
            });
            sp.Children.Add(new TextBlock
            {
                Text = Loc.T(
                    "Без содержимого заметок, заголовков, имён файлов, ссылок, путей и личных данных.",
                    "Zero note contents, titles, file names, URLs, paths, or personal data."),
                Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 14), LineHeight = 18
            });

            DockPanel optRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            Border sw = UiTheme.MakeSwitchToggle(false, delegate(bool v) { OptInEnabled = v; });
            DockPanel.SetDock(sw, Dock.Right); optRow.Children.Add(sw);
            optRow.Children.Add(new TextBlock
            {
                Text = Loc.T("Отправлять анонимную статистику и отчёты о вылетах", "Send anonymous diagnostics & crash reports"),
                Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 12.8, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 12, 0)
            });
            sp.Children.Add(optRow);

            Button whatBtn = UiTheme.MakeGlassButton(Loc.T("Что именно отправляется?", "What exactly is sent?"), 12.0);
            whatBtn.HorizontalAlignment = HorizontalAlignment.Left;
            whatBtn.Click += delegate { new JsonPreviewDialog(this, Loc.T("Пример анонимного JSON", "Sample Anonymous JSON"), TelemetryClient.BuildSamplePreviewJson()).ShowDialog(); };
            sp.Children.Add(whatBtn);
            g.Children.Add(sp);

            Button save = UiTheme.MakeAmberButton(Loc.T("Сохранить и продолжить", "Save & Continue"), 13.0);
            save.HorizontalAlignment = HorizontalAlignment.Right;
            save.Margin = new Thickness(0, 14, 0, 0);
            save.Click += delegate { DialogResult = true; Close(); };
            Grid.SetRow(save, 1); g.Children.Add(save);
            ContentHost.Children.Add(g);
        }
    }

    public class CrashReportDialog : GlassDialogBase
    {
        public CrashReportDialog(Window owner, string jsonReport, string shortMessage)
            : base(owner, Loc.T("LumiNote — произошла ошибка", "LumiNote — An Error Occurred"), 490, 290)
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = Loc.T("Обнаружена непредвиденная ошибка. Вы можете один раз отправить анонимный отчёт разработчику — это не включает фоновую телеметрию.",
                             "An unexpected error occurred. You can send a one-time anonymous report to help fix it without enabling background telemetry."),
                Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 12.8, TextWrapping = TextWrapping.Wrap, LineHeight = 18.5
            });
            sp.Children.Add(new Border
            {
                Background = UiTheme.B(UiTheme.SurfaceInput), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 12, 0, 0),
                Child = new TextBlock { Text = shortMessage ?? "", Foreground = UiTheme.B(UiTheme.StatusRed), FontSize = 12.2, TextWrapping = TextWrapping.Wrap }
            });
            g.Children.Add(sp);

            StackPanel foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Button viewBtn = UiTheme.MakeGlassButton(Loc.T("Посмотреть JSON", "View JSON"), 12.4);
            viewBtn.Margin = new Thickness(0, 0, 8, 0);
            viewBtn.Click += delegate { new JsonPreviewDialog(this, Loc.T("Отчёт об ошибке", "Crash Report JSON"), jsonReport).ShowDialog(); };
            Button sendBtn = UiTheme.MakeAmberButton(Loc.T("Отправить отчёт", "Send Report"), 12.4);
            sendBtn.Margin = new Thickness(0, 0, 8, 0);
            sendBtn.Click += delegate
            {
                sendBtn.IsEnabled = false;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = TelemetryClient.SendReportNow(jsonReport);
                    Dispatcher.BeginInvoke((Action)delegate { sendBtn.Content = ok ? Loc.T("Отправлено ✓", "Sent ✓") : Loc.T("Нет сети", "Offline"); });
                });
            };
            Button closeBtn = UiTheme.MakeGlassButton(Loc.T("Закрыть", "Close"), 12.4);
            closeBtn.Click += delegate { Close(); };
            foot.Children.Add(viewBtn); foot.Children.Add(sendBtn); foot.Children.Add(closeBtn);
            Grid.SetRow(foot, 1); g.Children.Add(foot);
            ContentHost.Children.Add(g);
        }
    }
}
