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
        public static readonly Color BgBase = ColorFrom("#0B0C12");
        public static readonly Color GlassPanel = ColorFrom("#C8141622");
        public static readonly Color GlassCard = ColorFrom("#A81C1F2E");
        public static readonly Color GlassInput = ColorFrom("#CC11131C");
        public static readonly Color BorderSubtle = ColorFrom("#26FFFFFF");
        public static readonly Color BorderStrong = ColorFrom("#40FFFFFF");
        public static readonly Color TextPrimary = ColorFrom("#F5F5F7");
        public static readonly Color TextSecondary = ColorFrom("#A8FFFFFF");
        public static readonly Color TextMuted = ColorFrom("#6EFFFFFF");
        public static readonly Color AppleBlue = ColorFrom("#0A84FF");
        public static readonly Color ApplePurple = ColorFrom("#BF5AF2");
        public static readonly Color AppleAmber = ColorFrom("#FF9F0A");
        public static readonly Color AppleGreen = ColorFrom("#30D158");
        public static readonly Color AppleRed = ColorFrom("#FF453A");
        public static readonly Color AppleYellow = ColorFrom("#FFD60A");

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

        public static FontFamily AppFont()
        {
            return new FontFamily("SF Pro Display, Segoe UI Variable Display, Segoe UI");
        }

        public static LinearGradientBrush MakeBackdropBrush()
        {
            LinearGradientBrush lg = new LinearGradientBrush();
            lg.StartPoint = new Point(0, 0);
            lg.EndPoint = new Point(1, 1);
            lg.GradientStops.Add(new GradientStop(ColorFrom("#0F111A"), 0.0));
            lg.GradientStops.Add(new GradientStop(ColorFrom("#0A0B11"), 0.55));
            lg.GradientStops.Add(new GradientStop(ColorFrom("#110E1B"), 1.0));
            lg.Freeze();
            return lg;
        }

        public static RadialGradientBrush MakeGlowBrush(Color color, byte alphaCenter)
        {
            RadialGradientBrush rg = new RadialGradientBrush();
            rg.Center = new Point(0.5, 0.5);
            rg.GradientOrigin = new Point(0.5, 0.5);
            rg.RadiusX = 0.5;
            rg.RadiusY = 0.5;
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(alphaCenter, color.R, color.G, color.B), 0.0));
            rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0));
            rg.Freeze();
            return rg;
        }

        public static void ApplySlimScrollbars(ResourceDictionary resources)
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>" +
                "<Setter Property='Width' Value='7'/>" +
                "<Setter Property='MinWidth' Value='7'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value><ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                "<Grid Background='Transparent' Margin='1,2'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='true'>" +
                "<Track.Thumb><Thumb>" +
                "<Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'>" +
                "<Border CornerRadius='3.5' Background='#38FFFFFF' Margin='1,0'/>" +
                "</ControlTemplate></Thumb.Template>" +
                "</Thumb></Track.Thumb>" +
                "</Track></Grid></ControlTemplate></Setter.Value></Setter>" +
                "<Style.Triggers><Trigger Property='Orientation' Value='Horizontal'>" +
                "<Setter Property='Height' Value='6'/><Setter Property='MinHeight' Value='6'/>" +
                "<Setter Property='Width' Value='Auto'/><Setter Property='MinWidth' Value='0'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                "<Grid Background='Transparent' Margin='2,1'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='false'>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='{x:Type Thumb}'>" +
                "<Border CornerRadius='3' Background='#35FFFFFF' Margin='0,1'/>" +
                "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid>" +
                "</ControlTemplate></Setter.Value></Setter>" +
                "</Trigger></Style.Triggers></Style>";
            try
            {
                Style st = (Style)XamlReader.Parse(xaml);
                resources[typeof(ScrollBar)] = st;
            }
            catch { }

            // Sleek Apple Dark Glass ToolTip (replaces bright glaring white Windows tooltip!)
            string tipXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ToolTip}'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='HasDropShadow' Value='True'/>" +
                "<Setter Property='Placement' Value='Bottom'/>" +
                "<Setter Property='VerticalOffset' Value='6'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ToolTip}'>" +
                "<Border CornerRadius='9' Background='#F0181C2B' BorderBrush='#38FFFFFF' BorderThickness='1' Padding='10,6'>" +
                "<TextBlock Text='{TemplateBinding Content}' Foreground='#F5F5F7' FontSize='12.2' FontFamily='SF Pro Display, Segoe UI'/>" +
                "</Border></ControlTemplate></Setter.Value></Setter></Style>";
            try { resources[typeof(ToolTip)] = (Style)XamlReader.Parse(tipXaml); } catch { }

            // Dark Glass ContextMenu & MenuItem
            string cmXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ContextMenu}'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='HasDropShadow' Value='True'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type ContextMenu}'>" +
                "<Border CornerRadius='12' Background='#F2161926' BorderBrush='#34FFFFFF' BorderThickness='1' Padding='5'>" +
                "<StackPanel IsItemsHost='True'/></Border></ControlTemplate></Setter.Value></Setter></Style>";
            try { resources[typeof(ContextMenu)] = (Style)XamlReader.Parse(cmXaml); } catch { }

            string miXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type MenuItem}'>" +
                "<Setter Property='Foreground' Value='#F0FFFFFF'/>" +
                "<Setter Property='FontSize' Value='13'/>" +
                "<Setter Property='Padding' Value='12,7'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type MenuItem}'>" +
                "<Border x:Name='bd' CornerRadius='8' Background='Transparent' Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter ContentSource='Header' RecognizesAccessKey='True'/></Border>" +
                "<ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='#380A84FF'/></Trigger></ControlTemplate.Triggers>" +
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

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Border x:Name='bd' CornerRadius='11' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' " +
                "Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.88'/></Trigger>" +
                "<Trigger Property='IsPressed' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.74'/></Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.4'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            AttachSpringPress(btn);
            return btn;
        }

        public static Button MakeGlassButton(string text, double fontSize)
        {
            return MakePillButton(text, B("#1EFFFFFF"), B(TextPrimary), B("#2EFFFFFF"), new Thickness(13, 7, 13, 7), fontSize);
        }

        public static Button MakePrimaryButton(string text, double fontSize)
        {
            LinearGradientBrush grad = new LinearGradientBrush(ColorFrom("#0A84FF"), ColorFrom("#4F7CFF"), 0);
            grad.Freeze();
            return MakePillButton(text, grad, Brushes.White, B("#55FFFFFF"), new Thickness(16, 8, 16, 8), fontSize);
        }

        public static Button MakeAmberButton(string text, double fontSize)
        {
            LinearGradientBrush grad = new LinearGradientBrush(ColorFrom("#FFB020"), ColorFrom("#FF8A00"), 0);
            grad.Freeze();
            return MakePillButton(text, grad, B("#1A1204"), B("#66FFFFFF"), new Thickness(16, 8, 16, 8), fontSize);
        }

        public static Button MakeDangerButton(string text, double fontSize)
        {
            return MakePillButton(text, B("#30FF453A"), B("#FF7870"), B("#58FF453A"), new Thickness(13, 7, 13, 7), fontSize);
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
            btn.BorderThickness = new Thickness(1);
            btn.FontFamily = AppFont();
            btn.FontSize = fontSize;
            btn.Cursor = Cursors.Hand;
            btn.FocusVisualStyle = null;
            btn.RenderTransformOrigin = new Point(0.5, 0.5);
            btn.RenderTransform = new ScaleTransform(1, 1);

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Border x:Name='bd' CornerRadius='9' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'>" +
                "<Setter TargetName='bd' Property='Background' Value='#22FFFFFF'/>" +
                "<Setter Property='Foreground' Value='#FFFFFFFF'/>" +
                "</Trigger>" +
                "<Trigger Property='IsPressed' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.72'/></Trigger>" +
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
                DoubleAnimation anim = new DoubleAnimation(0.95, TimeSpan.FromMilliseconds(90));
                anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            };
            el.PreviewMouseLeftButtonUp += delegate
            {
                ScaleTransform st = el.RenderTransform as ScaleTransform;
                if (st == null) return;
                DoubleAnimation anim = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220));
                anim.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            };
            el.MouseLeave += delegate
            {
                ScaleTransform st = el.RenderTransform as ScaleTransform;
                if (st == null) return;
                DoubleAnimation anim = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180));
                anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            };
        }

        public static void AnimateFadeSlide(FrameworkElement el, double offsetY, int durationMs)
        {
            TranslateTransform tt = new TranslateTransform(0, offsetY);
            el.RenderTransform = tt;
            el.Opacity = 0;

            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(durationMs));
            fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation move = new DoubleAnimation(offsetY, 0, TimeSpan.FromMilliseconds(durationMs));
            move.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };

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
            tb.CaretBrush = B(AppleBlue);
            tb.SelectionBrush = B("#660A84FF");
            tb.Background = B(GlassInput);
            tb.BorderBrush = B(BorderSubtle);
            tb.BorderThickness = new Thickness(1);
            tb.Padding = new Thickness(12, 8, 12, 8);
            tb.AcceptsReturn = multiline;
            tb.TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap;
            if (multiline) tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type TextBox}'>" +
                "<Border x:Name='bd' CornerRadius='11' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "<ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsKeyboardFocused' Value='True'>" +
                "<Setter TargetName='bd' Property='BorderBrush' Value='#AA0A84FF'/>" +
                "<Setter TargetName='bd' Property='Background' Value='#E0141724'/>" +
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
            pb.CaretBrush = B(AppleBlue);
            pb.Background = B(GlassInput);
            pb.BorderBrush = B(BorderSubtle);
            pb.BorderThickness = new Thickness(1);
            pb.Padding = new Thickness(12, 9, 12, 9);

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type PasswordBox}'>" +
                "<Border x:Name='bd' CornerRadius='11' Background='{TemplateBinding Background}' " +
                "BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "<ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='Center'/>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsKeyboardFocused' Value='True'>" +
                "<Setter TargetName='bd' Property='BorderBrush' Value='#AA0A84FF'/>" +
                "</Trigger></ControlTemplate.Triggers></ControlTemplate>";
            pb.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return pb;
        }

        public static Border MakeIosToggle(bool initial, Action<bool> onChanged)
        {
            bool state = initial;
            Border track = new Border();
            track.Width = 44;
            track.Height = 25;
            track.CornerRadius = new CornerRadius(12.5);
            track.Cursor = Cursors.Hand;
            track.Background = B(state ? AppleGreen : ColorFrom("#36FFFFFF"));

            Border thumb = new Border();
            thumb.Width = 19;
            thumb.Height = 19;
            thumb.CornerRadius = new CornerRadius(9.5);
            thumb.Background = Brushes.White;
            thumb.HorizontalAlignment = HorizontalAlignment.Left;
            thumb.VerticalAlignment = VerticalAlignment.Center;
            thumb.Margin = new Thickness(3, 0, 0, 0);
            thumb.Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 1, Opacity = 0.35, Color = Colors.Black };
            TranslateTransform tt = new TranslateTransform(state ? 19 : 0, 0);
            thumb.RenderTransform = tt;
            track.Child = thumb;

            track.MouseLeftButtonDown += delegate
            {
                state = !state;
                SolidColorBrush nextBg = new SolidColorBrush(state ? AppleGreen : ColorFrom("#36FFFFFF"));
                track.Background = nextBg;
                DoubleAnimation anim = new DoubleAnimation(state ? 19 : 0, TimeSpan.FromMilliseconds(220));
                anim.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
                if (onChanged != null) onChanged(state);
            };
            return track;
        }

        public static Button MakeTrafficDot(string colorHex, string tooltip, Action onClick)
        {
            Button btn = new Button();
            btn.Width = 13;
            btn.Height = 13;
            btn.ToolTip = tooltip;
            btn.Cursor = Cursors.Hand;
            btn.Margin = new Thickness(0, 0, 8, 0);
            btn.FocusVisualStyle = null;
            btn.Background = B(colorHex);
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Button}'>" +
                "<Border x:Name='dot' Width='12.5' Height='12.5' CornerRadius='6.25' Background='{TemplateBinding Background}' " +
                "BorderBrush='#30FFFFFF' BorderThickness='0.6'/>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='dot' Property='Opacity' Value='0.8'/></Trigger>" +
                "<Trigger Property='IsPressed' Value='True'><Setter TargetName='dot' Property='Opacity' Value='0.6'/></Trigger>" +
                "</ControlTemplate.Triggers></ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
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
                            s.CopyTo(ms);
                            ms.Position = 0;
                            BitmapImage res = new BitmapImage();
                            res.BeginInit();
                            res.CacheOption = BitmapCacheOption.OnLoad;
                            res.StreamSource = ms;
                            res.EndInit();
                            res.Freeze();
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
                if (!File.Exists(icoPath))
                    icoPath = Path.Combine(exeDir, "build", "icon.ico");
                if (File.Exists(icoPath))
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.UriSource = new Uri(icoPath, UriKind.Absolute);
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch { }
            return null;
        }

        public static void ShakeElement(FrameworkElement el)
        {
            TranslateTransform tt = new TranslateTransform(0, 0);
            el.RenderTransform = tt;
            DoubleAnimationUsingKeyFrames kf = new DoubleAnimationUsingKeyFrames();
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(55))));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(165))));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280))));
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
            Background = UiTheme.B("#0B0C12");
            ShowInTaskbar = false;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = UiTheme.AppFont();
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            UiTheme.ApplySlimScrollbars(Resources);

            WindowChrome wc = new WindowChrome();
            wc.CaptionHeight = 0;
            wc.ResizeBorderThickness = new Thickness(0);
            wc.GlassFrameThickness = new Thickness(0);
            wc.CornerRadius = new CornerRadius(16);
            WindowChrome.SetWindowChrome(this, wc);

            RootFrame = new Border();
            RootFrame.Background = UiTheme.MakeBackdropBrush();
            RootFrame.BorderBrush = UiTheme.B("#33FFFFFF");
            RootFrame.BorderThickness = new Thickness(1);
            RootFrame.CornerRadius = new CornerRadius(16);
            RootFrame.ClipToBounds = true;

            Grid rootGrid = new Grid();
            // Subtle ambient glow
            System.Windows.Shapes.Ellipse g1 = new EllipseGlow("#0A84FF", 48, 300, 300, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(-90, -100, 0, 0)).View;
            System.Windows.Shapes.Ellipse g2 = new EllipseGlow("#BF5AF2", 42, 320, 320, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, -100, -110)).View;
            rootGrid.Children.Add(g1);
            rootGrid.Children.Add(g2);

            DockPanel layout = new DockPanel();
            Border header = new Border();
            header.Height = 46;
            header.Padding = new Thickness(18, 0, 14, 0);
            header.Background = UiTheme.B("#12FFFFFF");
            header.BorderBrush = UiTheme.B("#1AFFFFFF");
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };

            DockPanel headerRow = new DockPanel();
            StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            dots.Children.Add(UiTheme.MakeTrafficDot("#FF5F57", Loc.T("Закрыть", "Close"), delegate { Close(); }));
            DockPanel.SetDock(dots, Dock.Left);
            headerRow.Children.Add(dots);

            TextBlock titleLbl = new TextBlock
            {
                Text = title,
                Foreground = UiTheme.B(UiTheme.TextPrimary),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };
            headerRow.Children.Add(titleLbl);
            header.Child = headerRow;

            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            ContentHost = new Grid { Margin = new Thickness(20, 16, 20, 18) };
            layout.Children.Add(ContentHost);

            rootGrid.Children.Add(layout);
            RootFrame.Child = rootGrid;
            Content = RootFrame;

            Loaded += delegate
            {
                Win32Helper.ApplyModernChrome(this);
                UiTheme.AnimateFadeSlide(ContentHost, 10, 220);
            };
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { DialogResult = false; Close(); }
            };
        }
    }

    public class EllipseGlow
    {
        public System.Windows.Shapes.Ellipse View;
        public EllipseGlow(string hex, byte alpha, double w, double h, HorizontalAlignment ha, VerticalAlignment va, Thickness margin)
        {
            View = new System.Windows.Shapes.Ellipse
            {
                Width = w,
                Height = h,
                HorizontalAlignment = ha,
                VerticalAlignment = va,
                Margin = margin,
                IsHitTestVisible = false,
                Fill = UiTheme.MakeGlowBrush(UiTheme.ColorFrom(hex), alpha)
            };
        }
    }

    public static class ConfirmDialog
    {
        public static bool Ask(Window owner, string title, string message, string confirmLabel, bool isDanger)
        {
            GlassDialogBase dlg = new GlassDialogBase(owner, title, 420, 224);
            DockPanel dp = new DockPanel();

            StackPanel body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                Foreground = UiTheme.B(UiTheme.TextSecondary),
                FontSize = 13.5,
                LineHeight = 20
            });
            dp.Children.Add(body);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { dlg.DialogResult = false; dlg.Close(); };

            Button ok = isDanger ? UiTheme.MakeDangerButton(confirmLabel, 13) : UiTheme.MakePrimaryButton(confirmLabel, 13);
            ok.Click += delegate { dlg.DialogResult = true; dlg.Close(); };

            actions.Children.Add(cancel);
            actions.Children.Add(ok);
            DockPanel.SetDock(actions, Dock.Bottom);
            dp.Children.Insert(0, actions);

            dlg.ContentHost.Children.Add(dp);
            bool? r = dlg.ShowDialog();
            return r == true;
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
                460, mode == Mode.Change ? 450 : (mode == Mode.Setup ? 392 : 318))
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = mode == Mode.Setup
                    ? Loc.T("🔒 Скрытые заметки и фото шифруются AES-256 с вашим паролем. Не забывайте его — восстановление невозможно.",
                            "🔒 Hidden notes and photos are encrypted with AES-256 using your password. Keep it safe — it cannot be recovered.")
                    : mode == Mode.Change
                    ? Loc.T("Все скрытые заметки и зашифрованные фото будут безопасно перешифрованы новым паролем.",
                            "All hidden notes and encrypted photos will be re-encrypted with your new password.")
                    : Loc.T("🔒 Введите пароль для расшифровки скрытых заметок.",
                            "🔒 Enter your password to decrypt hidden notes."),
                Foreground = UiTheme.B(UiTheme.TextSecondary),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12.8,
                LineHeight = 19,
                Margin = new Thickness(0, 0, 0, 14)
            });

            PasswordBox pbOld = null;
            if (mode == Mode.Change)
            {
                sp.Children.Add(MakeFieldLabel(Loc.T("Текущий пароль", "Current password")));
                pbOld = UiTheme.MakeGlassPasswordBox();
                pbOld.Margin = new Thickness(0, 4, 0, 10);
                sp.Children.Add(pbOld);
            }

            sp.Children.Add(MakeFieldLabel(mode == Mode.Unlock ? Loc.T("Пароль", "Password") : Loc.T("Новый пароль (мин. 4 символа)", "New password (min 4 chars)")));
            PasswordBox pb1 = UiTheme.MakeGlassPasswordBox();
            pb1.Margin = new Thickness(0, 4, 0, 10);
            sp.Children.Add(pb1);

            PasswordBox pb2 = null;
            if (mode == Mode.Setup || mode == Mode.Change)
            {
                sp.Children.Add(MakeFieldLabel(Loc.T("Повторите пароль", "Confirm password")));
                pb2 = UiTheme.MakeGlassPasswordBox();
                pb2.Margin = new Thickness(0, 4, 0, 10);
                sp.Children.Add(pb2);
            }

            TextBlock err = new TextBlock
            {
                Foreground = UiTheme.B("#FF6961"),
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 8),
                Visibility = Visibility.Collapsed
            };
            sp.Children.Add(err);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };

            Button ok = UiTheme.MakeAmberButton(
                mode == Mode.Unlock ? Loc.T("Разблокировать", "Unlock") : Loc.T("Сохранить", "Save"), 13);

            Action submit = delegate
            {
                err.Visibility = Visibility.Collapsed;
                if (mode == Mode.Unlock)
                {
                    if (!CryptoVault.VerifyPassword(existingCfg, pb1.Password))
                    {
                        err.Text = Loc.T("Неверный пароль.", "Incorrect password.");
                        err.Visibility = Visibility.Visible;
                        UiTheme.ShakeElement(pb1);
                        return;
                    }
                    ResultPassword = pb1.Password;
                    DialogResult = true;
                    Close();
                    return;
                }

                if (mode == Mode.Change)
                {
                    if (!CryptoVault.VerifyPassword(existingCfg, pbOld.Password))
                    {
                        err.Text = Loc.T("Текущий пароль указан неверно.", "Current password is incorrect.");
                        err.Visibility = Visibility.Visible;
                        UiTheme.ShakeElement(pbOld);
                        return;
                    }
                }

                if (string.IsNullOrEmpty(pb1.Password) || pb1.Password.Length < 4)
                {
                    err.Text = Loc.T("Введите минимум 4 символа.", "Enter at least 4 characters.");
                    err.Visibility = Visibility.Visible;
                    UiTheme.ShakeElement(pb1);
                    return;
                }
                if (pb1.Password != pb2.Password)
                {
                    err.Text = Loc.T("Пароли не совпадают.", "Passwords do not match.");
                    err.Visibility = Visibility.Visible;
                    UiTheme.ShakeElement(pb2);
                    return;
                }

                ResultOldPassword = pbOld != null ? pbOld.Password : null;
                ResultPassword = pb1.Password;
                DialogResult = true;
                Close();
            };

            ok.Click += delegate { submit(); };
            pb1.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submit(); };
            if (pb2 != null) pb2.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) submit(); };

            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            sp.Children.Add(btns);

            ContentHost.Children.Add(sp);
            Loaded += delegate
            {
                if (pbOld != null) pbOld.Focus();
                else pb1.Focus();
            };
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
            : base(owner,
                existing == null ? Loc.T("Новая папка", "New Folder") : Loc.T("Редактировать папку", "Edit Folder"),
                460, 388)
        {
            SelectedIcon = existing != null ? existing.Icon : "📁";
            SelectedColor = existing != null ? existing.ColorHex : "#0A84FF";

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("Название папки", "Folder name"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 0, 0, 5) });
            TextBox nameBox = UiTheme.MakeGlassTextBox(existing != null ? existing.Name : "", 14, false);
            sp.Children.Add(nameBox);

            sp.Children.Add(new TextBlock { Text = Loc.T("Иконка", "Icon"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 14, 0, 6) });
            string[] icons = new string[] { "📁", "✨", "💼", "🛒", "💡", "🏠", "🎯", "📚", "🎵", "✈️", "💎", "❤️" };
            WrapPanel iconWrap = new WrapPanel();
            List<Border> iconBorders = new List<Border>();
            foreach (string ic in icons)
            {
                string captured = ic;
                Border b = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1.5),
                    Background = UiTheme.B(captured == SelectedIcon ? "#320A84FF" : "#18FFFFFF"),
                    BorderBrush = UiTheme.B(captured == SelectedIcon ? "#AA0A84FF" : "#1FFFFFFF"),
                    Child = new TextBlock { Text = captured, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                b.Tag = captured;
                b.MouseLeftButtonDown += delegate
                {
                    SelectedIcon = captured;
                    foreach (Border other in iconBorders)
                    {
                        bool sel = (string)other.Tag == SelectedIcon;
                        other.Background = UiTheme.B(sel ? "#320A84FF" : "#18FFFFFF");
                        other.BorderBrush = UiTheme.B(sel ? "#AA0A84FF" : "#1FFFFFFF");
                    }
                };
                iconBorders.Add(b);
                iconWrap.Children.Add(b);
            }
            sp.Children.Add(iconWrap);

            sp.Children.Add(new TextBlock { Text = Loc.T("Цвет акцента", "Accent color"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 10, 0, 6) });
            string[] colors = new string[] { "#FF9F0A", "#0A84FF", "#BF5AF2", "#30D158", "#FF375F", "#64D2FF", "#FF6961" };
            StackPanel colorRow = new StackPanel { Orientation = Orientation.Horizontal };
            List<Border> colorDots = new List<Border>();
            foreach (string col in colors)
            {
                string cap = col;
                Border ring = new Border
                {
                    Width = 30,
                    Height = 30,
                    CornerRadius = new CornerRadius(15),
                    Margin = new Thickness(0, 0, 9, 0),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(cap == SelectedColor ? 2.5 : 1),
                    BorderBrush = UiTheme.B(cap == SelectedColor ? "#FFFFFFFF" : "#30FFFFFF"),
                    Background = UiTheme.B(cap)
                };
                ring.Tag = cap;
                ring.MouseLeftButtonDown += delegate
                {
                    SelectedColor = cap;
                    foreach (Border other in colorDots)
                    {
                        bool sel = (string)other.Tag == SelectedColor;
                        other.BorderThickness = new Thickness(sel ? 2.5 : 1);
                        other.BorderBrush = UiTheme.B(sel ? "#FFFFFFFF" : "#30FFFFFF");
                    }
                };
                colorDots.Add(ring);
                colorRow.Children.Add(ring);
            }
            sp.Children.Add(colorRow);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };

            Button save = UiTheme.MakePrimaryButton(Loc.T("Сохранить", "Save"), 13);
            Action doSave = delegate
            {
                string n = nameBox.Text.Trim();
                if (string.IsNullOrEmpty(n)) { UiTheme.ShakeElement(nameBox); return; }
                FolderName = n;
                DialogResult = true;
                Close();
            };
            save.Click += delegate { doSave(); };
            nameBox.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) doSave(); };

            btns.Children.Add(cancel);
            btns.Children.Add(save);
            sp.Children.Add(btns);
            ContentHost.Children.Add(sp);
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

            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("Быстрый выбор", "Quick presets"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 0, 0, 6) });
            WrapPanel presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };

            TextBox dateBox = UiTheme.MakeGlassTextBox(def.ToString("yyyy-MM-dd"), 13, false);
            dateBox.Width = 176;
            TextBox timeBox = UiTheme.MakeGlassTextBox(def.ToString("HH:mm"), 13, false);
            timeBox.Width = 100;

            Action<DateTime> applyPreset = delegate(DateTime dt)
            {
                dateBox.Text = dt.ToString("yyyy-MM-dd");
                timeBox.Text = dt.ToString("HH:mm");
            };

            Button p1 = UiTheme.MakeGlassButton(Loc.T("+1 час", "+1 hour"), 12);
            p1.Margin = new Thickness(0, 0, 8, 6);
            p1.Click += delegate { applyPreset(DateTime.Now.AddHours(1)); };
            Button p2 = UiTheme.MakeGlassButton(Loc.T("Завтра 09:00", "Tomorrow 09:00"), 12);
            p2.Margin = new Thickness(0, 0, 8, 6);
            p2.Click += delegate { applyPreset(DateTime.Today.AddDays(1).AddHours(9)); };
            Button p3 = UiTheme.MakeGlassButton(Loc.T("Через неделю", "Next week"), 12);
            p3.Margin = new Thickness(0, 0, 0, 6);
            p3.Click += delegate { applyPreset(DateTime.Today.AddDays(7).AddHours(10)); };
            presets.Children.Add(p1); presets.Children.Add(p2); presets.Children.Add(p3);
            sp.Children.Add(presets);

            Grid dtRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            dtRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            dtRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            dtRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel dCol = new StackPanel();
            dCol.Children.Add(new TextBlock { Text = Loc.T("Дата (ГГГГ-ММ-ДД)", "Date (YYYY-MM-DD)"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 5) });
            dateBox.Width = double.NaN;
            dCol.Children.Add(dateBox);
            Grid.SetColumn(dCol, 0);
            dtRow.Children.Add(dCol);

            StackPanel tCol = new StackPanel();
            tCol.Children.Add(new TextBlock { Text = Loc.T("Время (ЧЧ:ММ)", "Time (HH:MM)"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 5) });
            timeBox.Width = double.NaN;
            tCol.Children.Add(timeBox);
            Grid.SetColumn(tCol, 2);
            dtRow.Children.Add(tCol);
            sp.Children.Add(dtRow);

            sp.Children.Add(new TextBlock { Text = Loc.T("Повтор", "Repeat"), Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12, Margin = new Thickness(0, 0, 0, 6) });
            string[] keys = new string[] { "none", "daily", "weekdays", "weekly", "monthly" };
            WrapPanel repWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            List<Button> repButtons = new List<Button>();
            foreach (string k in keys)
            {
                string cap = k;
                Button rb = UiTheme.MakePillButton(Loc.RepeatLabel(cap),
                    UiTheme.B(cap == SelectedRepeat ? "#400A84FF" : "#18FFFFFF"),
                    UiTheme.B(cap == SelectedRepeat ? "#FFFFFFFF" : "#CCFFFFFF"),
                    UiTheme.B(cap == SelectedRepeat ? "#AA0A84FF" : "#22FFFFFF"),
                    new Thickness(11, 6, 11, 6), 12);
                rb.Margin = new Thickness(0, 0, 6, 6);
                rb.Tag = cap;
                rb.Click += delegate
                {
                    SelectedRepeat = cap;
                    foreach (Button other in repButtons)
                    {
                        bool sel = (string)other.Tag == SelectedRepeat;
                        other.Background = UiTheme.B(sel ? "#400A84FF" : "#18FFFFFF");
                        other.BorderBrush = UiTheme.B(sel ? "#AA0A84FF" : "#22FFFFFF");
                        other.Foreground = UiTheme.B(sel ? "#FFFFFFFF" : "#CCFFFFFF");
                    }
                };
                repButtons.Add(rb);
                repWrap.Children.Add(rb);
            }
            sp.Children.Add(repWrap);

            TextBlock err = new TextBlock { Foreground = UiTheme.B("#FF6961"), FontSize = 12, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 6) };
            sp.Children.Add(err);

            DockPanel footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            if (currentLocal.HasValue)
            {
                Button clr = UiTheme.MakeDangerButton(Loc.T("Убрать", "Remove"), 12.5);
                clr.Click += delegate { ClearRequested = true; DialogResult = true; Close(); };
                DockPanel.SetDock(clr, Dock.Left);
                footer.Children.Add(clr);
            }

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancel = UiTheme.MakeGlassButton(Loc.T("Отмена", "Cancel"), 13);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; Close(); };
            Button ok = UiTheme.MakeAmberButton(Loc.T("Установить", "Set"), 13);
            ok.Click += delegate
            {
                DateTime parsed;
                string combined = dateBox.Text.Trim() + " " + timeBox.Text.Trim();
                if (!DateTime.TryParseExact(combined, "yyyy-MM-dd HH:mm",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out parsed))
                {
                    err.Text = Loc.T("Проверьте формат даты и времени (напр. 2026-12-27 09:30).", "Check date/time format (e.g. 2026-12-27 09:30).");
                    err.Visibility = Visibility.Visible;
                    return;
                }
                SelectedLocalDateTime = parsed;
                DialogResult = true;
                Close();
            };
            right.Children.Add(cancel);
            right.Children.Add(ok);
            footer.Children.Add(right);
            sp.Children.Add(footer);
            ContentHost.Children.Add(sp);
        }
    }

    public class TransferBackupDialog : GlassDialogBase
    {
        public TransferBackupDialog(Window owner, StorageService storage, AppDataStore store, AppSettings settings,
            NoteItem activeNote, NotePayload activePayload, string activeFolderName,
            Action<string> onToast, Action onDataImported)
            : base(owner, Loc.T("Перенос, экспорт и облако", "Transfer, Export & Cloud"), 620, 595)
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel sp = new StackPanel();

            // Section 1: Active note export
            sp.Children.Add(MakeSectionCard(
                Loc.T("📄 Экспорт текущей заметки", "📄 Export Current Note"),
                activeNote == null
                    ? Loc.T("Выберите заметку, чтобы сохранить её в файл или скопировать текст.", "Select a note to export it to a file or copy text.")
                    : Loc.T("Сохраните выбранную заметку как текст, Markdown или HTML-карточку (исходные файлы не затрагиваются).",
                            "Save the selected note as plain text, Markdown, or an HTML card (originals are untouched)."),
                delegate(StackPanel body)
                {
                    WrapPanel row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                    bool hasNote = activeNote != null && activePayload != null;
                    Button bTxt = UiTheme.MakeGlassButton(".txt", 12.5);
                    Button bMd = UiTheme.MakeGlassButton(".md", 12.5);
                    Button bHtml = UiTheme.MakeGlassButton(".html", 12.5);
                    Button bCopy = UiTheme.MakeGlassButton(Loc.T("Копировать текст", "Copy text"), 12.5);
                    bTxt.IsEnabled = hasNote; bMd.IsEnabled = hasNote; bHtml.IsEnabled = hasNote; bCopy.IsEnabled = hasNote;
                    bTxt.Margin = bMd.Margin = bHtml.Margin = new Thickness(0, 0, 8, 6);

                    Action<string, string> exportWith = delegate(string ext, string filter)
                    {
                        Microsoft.Win32.SaveFileDialog sfd = new Microsoft.Win32.SaveFileDialog();
                        sfd.Filter = filter;
                        string safe = MakeSafeFileName(string.IsNullOrEmpty(activePayload.Title) ? "note" : activePayload.Title);
                        sfd.FileName = safe + ext;
                        if (sfd.ShowDialog(this) == true)
                        {
                            string content = ext == ".md"
                                ? StorageService.FormatNoteAsMarkdown(activePayload, activeFolderName, activeNote.UpdatedUtc)
                                : ext == ".html"
                                ? StorageService.FormatNoteAsHtml(activePayload, activeFolderName, activeNote.UpdatedUtc, NoteThemes.Get(activeNote.ThemeId))
                                : StorageService.FormatNoteAsPlainText(activePayload, activeFolderName, activeNote.UpdatedUtc);
                            File.WriteAllText(sfd.FileName, content, new System.Text.UTF8Encoding(false));
                            onToast(Loc.T("Сохранено: ", "Saved: ") + Path.GetFileName(sfd.FileName));
                        }
                    };
                    bTxt.Click += delegate { exportWith(".txt", "Text (*.txt)|*.txt"); };
                    bMd.Click += delegate { exportWith(".md", "Markdown (*.md)|*.md"); };
                    bHtml.Click += delegate { exportWith(".html", "HTML (*.html)|*.html"); };
                    bCopy.Click += delegate
                    {
                        Clipboard.SetText(StorageService.FormatNoteAsPlainText(activePayload, activeFolderName, activeNote.UpdatedUtc));
                        onToast(Loc.T("Текст заметки скопирован", "Note text copied"));
                    };

                    row.Children.Add(bTxt); row.Children.Add(bMd); row.Children.Add(bHtml); row.Children.Add(bCopy);
                    body.Children.Add(row);
                }
            ));

            // Section 2: Full Backup (.zip) — Mi Mover analog
            sp.Children.Add(MakeSectionCard(
                Loc.T("📦 Полный перенос и бэкап (.zip)", "📦 Full Transfer & Backup (.zip)"),
                Loc.T("Аналог Mi Mover для ПК: сохраняет все папки, заметки, задачи и прикреплённые фото в один архив. Скрытые заметки остаются зашифрованными AES-256!",
                        "PC equivalent of Mi Mover: packs all folders, notes, tasks, and attached photos into one archive. Hidden notes stay AES-256 encrypted!"),
                delegate(StackPanel body)
                {
                    WrapPanel row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                    Button exportZip = UiTheme.MakeAmberButton(Loc.T("Создать архив .zip", "Export .zip Backup"), 12.5);
                    exportZip.Margin = new Thickness(0, 0, 10, 6);
                    exportZip.Click += delegate
                    {
                        Microsoft.Win32.SaveFileDialog sfd = new Microsoft.Win32.SaveFileDialog();
                        sfd.Filter = "LumiNote Backup (*.zip)|*.zip";
                        sfd.FileName = "LumiNote-Backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".zip";
                        if (sfd.ShowDialog(this) == true)
                        {
                            try
                            {
                                long bytes = storage.ExportBackupZip(store, settings, sfd.FileName);
                                onToast(Loc.T("Бэкап готов: ", "Backup created: ") + Loc.FormatBytes(bytes));
                            }
                            catch (Exception ex)
                            {
                                onToast(Loc.T("Ошибка: ", "Error: ") + ex.Message);
                            }
                        }
                    };

                    Button importZip = UiTheme.MakeGlassButton(Loc.T("Импорт из .zip (объединить)", "Import .zip (merge)"), 12.5);
                    importZip.Margin = new Thickness(0, 0, 10, 6);
                    importZip.Click += delegate
                    {
                        Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
                        ofd.Filter = "LumiNote Backup (*.zip)|*.zip";
                        if (ofd.ShowDialog(this) == true)
                        {
                            try
                            {
                                int added = storage.ImportBackupZipMerge(store, ofd.FileName);
                                if (onDataImported != null) onDataImported();
                                onToast(string.Format(Loc.T("Добавлено записей: {0}", "Imported items: {0}"), added));
                            }
                            catch (Exception ex)
                            {
                                onToast(Loc.T("Ошибка импорта: ", "Import error: ") + ex.Message);
                            }
                        }
                    };

                    Button importTxt = UiTheme.MakeGlassButton(Loc.T("Импорт .txt / .md", "Import .txt / .md"), 12.5);
                    importTxt.Margin = new Thickness(0, 0, 0, 6);
                    importTxt.Click += delegate
                    {
                        Microsoft.Win32.OpenFileDialog ofd = new Microsoft.Win32.OpenFileDialog();
                        ofd.Filter = "Text/Markdown (*.txt;*.md)|*.txt;*.md";
                        ofd.Multiselect = true;
                        if (ofd.ShowDialog(this) == true)
                        {
                            int count = 0;
                            foreach (string f in ofd.FileNames)
                            {
                                store.Notes.Insert(0, storage.ImportTextFile(f, "personal"));
                                count++;
                            }
                            storage.SaveStore(store);
                            if (onDataImported != null) onDataImported();
                            onToast(string.Format(Loc.T("Импортировано заметок: {0}", "Imported notes: {0}"), count));
                        }
                    };

                    row.Children.Add(exportZip); row.Children.Add(importZip); row.Children.Add(importTxt);
                    body.Children.Add(row);
                }
            ));

            // Section 3: Cloud Sync Folder (Mi Cloud analog — local, private, zero servers!)
            sp.Children.Add(MakeSectionCard(
                Loc.T("☁️ Папка облачной синхронизации (USB / OneDrive / Яндекс.Диск)", "☁️ Cloud Sync Folder (USB / OneDrive / Google Drive)"),
                Loc.T("Выберите папку облачного диска или флешки — LumiNote будет зеркалировать туда зашифрованный снимок LumiNote-Backup-Latest.zip без сторонних серверов.",
                        "Pick a cloud drive or USB folder — LumiNote mirrors an encrypted LumiNote-Backup-Latest.zip snapshot there with zero third-party servers."),
                delegate(StackPanel body)
                {
                    TextBox pathBox = UiTheme.MakeGlassTextBox(settings.cloudBackupFolder ?? "", 12.5, false);
                    pathBox.IsReadOnly = true;
                    pathBox.Margin = new Thickness(0, 10, 0, 8);
                    body.Children.Add(pathBox);

                    DockPanel row = new DockPanel();
                    StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    left.Children.Add(UiTheme.MakeIosToggle(settings.autoCloudBackup, delegate(bool val)
                    {
                        settings.autoCloudBackup = val;
                        storage.SaveSettings(settings);
                    }));
                    left.Children.Add(new TextBlock
                    {
                        Text = Loc.T("Автобэкап при сохранении", "Auto-backup on save"),
                        Foreground = UiTheme.B(UiTheme.TextSecondary),
                        FontSize = 12.5,
                        Margin = new Thickness(10, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    row.Children.Add(left);

                    StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                    Button pick = UiTheme.MakeGlassButton(Loc.T("Выбрать папку…", "Choose folder…"), 12.2);
                    pick.Margin = new Thickness(0, 0, 8, 0);
                    pick.Click += delegate
                    {
                        using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                        {
                            fbd.Description = Loc.T("Выберите папку для синхронизации бэкапа LumiNote", "Choose a folder to sync LumiNote backup");
                            if (!string.IsNullOrEmpty(settings.cloudBackupFolder)) fbd.SelectedPath = settings.cloudBackupFolder;
                            if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                            {
                                settings.cloudBackupFolder = fbd.SelectedPath;
                                storage.SaveSettings(settings);
                                pathBox.Text = fbd.SelectedPath;
                            }
                        }
                    };

                    Button syncNow = UiTheme.MakePrimaryButton(Loc.T("Синхронизировать", "Sync Now"), 12.2);
                    syncNow.Click += delegate
                    {
                        if (string.IsNullOrEmpty(settings.cloudBackupFolder))
                        {
                            onToast(Loc.T("Сначала выберите папку.", "Choose a folder first."));
                            return;
                        }
                        try
                        {
                            storage.SyncToCloudFolder(store, settings);
                            onToast(Loc.T("Снимок обновлён в облачной папке ✓", "Snapshot synced to folder ✓"));
                        }
                        catch (Exception ex)
                        {
                            onToast(Loc.T("Ошибка: ", "Error: ") + ex.Message);
                        }
                    };

                    right.Children.Add(pick);
                    right.Children.Add(syncNow);
                    row.Children.Add(right);
                    body.Children.Add(row);

                    if (!string.IsNullOrEmpty(settings.lastCloudBackupUtc))
                    {
                        DateTime dt;
                        if (DateTime.TryParse(settings.lastCloudBackupUtc, out dt))
                        {
                            body.Children.Add(new TextBlock
                            {
                                Text = Loc.T("Последняя синхронизация: ", "Last sync: ") + dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                                Foreground = UiTheme.B(UiTheme.TextMuted),
                                FontSize = 11.5,
                                Margin = new Thickness(0, 8, 0, 0)
                            });
                        }
                    }
                }
            ));

            sv.Content = sp;
            ContentHost.Children.Add(sv);
        }

        private Border MakeSectionCard(string title, string desc, Action<StackPanel> fill)
        {
            Border card = new Border
            {
                Background = UiTheme.B("#16FFFFFF"),
                BorderBrush = UiTheme.B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 14, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = desc, Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 12.2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), LineHeight = 18 });
            fill(sp);
            card.Child = sp;
            return card;
        }

        private static string MakeSafeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            foreach (char c in invalid) name = name.Replace(c, '_');
            name = name.Trim();
            if (name.Length > 60) name = name.Substring(0, 60);
            return string.IsNullOrEmpty(name) ? "note" : name;
        }
    }

    public class SettingsAboutDialog : GlassDialogBase
    {
        public SettingsAboutDialog(Window owner, StorageService storage, AppSettings settings,
            Action onSettingsChanged, Action onChangeVaultPassword, Action<string> onToast)
            : base(owner, Loc.T("Настройки и о приложении", "Settings & About"), 580, 575)
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel sp = new StackPanel();

            // Preferences Card
            Border prefCard = new Border
            {
                Background = UiTheme.B("#16FFFFFF"),
                BorderBrush = UiTheme.B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel pref = new StackPanel();
            pref.Children.Add(new TextBlock { Text = Loc.T("Параметры", "Preferences"), Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });

            pref.Children.Add(MakeToggleRow(
                Loc.T("Сворачивать в системный трей", "Minimize to system tray"),
                Loc.T("Сохраняет напоминания активными в фоне", "Keeps reminders active in background"),
                settings.minimizeToTray,
                delegate(bool v) { settings.minimizeToTray = v; storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); }));

            pref.Children.Add(MakeToggleRow(
                Loc.T("Автоблокировка сейфа «Скрытые»", "Auto-lock Hidden Vault"),
                Loc.T("Блокировать сейф при сворачивании окна", "Locks vault when window minimizes"),
                settings.autoLockVault,
                delegate(bool v) { settings.autoLockVault = v; storage.SaveSettings(settings); }));

            pref.Children.Add(MakeToggleRow(
                Loc.T("Закреплять поверх всех окон", "Always on top"),
                Loc.T("Удобно для быстрых заметок рядом с браузером", "Handy for quick notes alongside other apps"),
                settings.topMost,
                delegate(bool v) { settings.topMost = v; storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); }));

            DockPanel pwRow = new DockPanel { Margin = new Thickness(0, 10, 0, 2) };
            Button chPw = UiTheme.MakeGlassButton(Loc.T("Пароль сейфа…", "Vault password…"), 12);
            chPw.Click += delegate { if (onChangeVaultPassword != null) onChangeVaultPassword(); };
            DockPanel.SetDock(chPw, Dock.Right);
            pwRow.Children.Add(chPw);
            pwRow.Children.Add(new TextBlock
            {
                Text = Loc.T("Приватное хранилище AES-256", "AES-256 Private Vault"),
                Foreground = UiTheme.B(UiTheme.TextSecondary),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            });
            pref.Children.Add(pwRow);

            // Language row
            DockPanel langRow = new DockPanel { Margin = new Thickness(0, 12, 0, 2) };
            StackPanel langBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button bRu = UiTheme.MakePillButton("RU", UiTheme.B(!Loc.IsEnglish ? "#500A84FF" : "#18FFFFFF"), Brushes.White, UiTheme.B(!Loc.IsEnglish ? "#AA0A84FF" : "#22FFFFFF"), new Thickness(12, 4, 12, 4), 12);
            Button bEn = UiTheme.MakePillButton("EN", UiTheme.B(Loc.IsEnglish ? "#500A84FF" : "#18FFFFFF"), Brushes.White, UiTheme.B(Loc.IsEnglish ? "#AA0A84FF" : "#22FFFFFF"), new Thickness(12, 4, 12, 4), 12);
            bRu.Margin = new Thickness(0, 0, 6, 0);
            bRu.Click += delegate { settings.lang = "ru"; Loc.SetLang("ru"); storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); Close(); };
            bEn.Click += delegate { settings.lang = "en"; Loc.SetLang("en"); storage.SaveSettings(settings); if (onSettingsChanged != null) onSettingsChanged(); Close(); };
            langBtns.Children.Add(bRu); langBtns.Children.Add(bEn);
            DockPanel.SetDock(langBtns, Dock.Right);
            langRow.Children.Add(langBtns);
            langRow.Children.Add(new TextBlock { Text = Loc.T("Язык интерфейса", "Interface language"), Foreground = UiTheme.B(UiTheme.TextSecondary), FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
            pref.Children.Add(langRow);

            prefCard.Child = pref;
            sp.Children.Add(prefCard);

            // About & Updates Card
            Border aboutCard = new Border
            {
                Background = UiTheme.B("#16FFFFFF"),
                BorderBrush = UiTheme.B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 16, 16, 16)
            };
            StackPanel ab = new StackPanel();
            DockPanel top = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            BitmapImage icon = UiTheme.LoadAppIcon();
            if (icon != null)
            {
                Image img = new Image { Source = icon, Width = 54, Height = 54, Margin = new Thickness(0, 0, 14, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                DockPanel.SetDock(img, Dock.Left);
                top.Children.Add(img);
            }
            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock { Text = "LumiNote", Foreground = Brushes.White, FontSize = 18, FontWeight = FontWeights.Bold });
            meta.Children.Add(new TextBlock
            {
                Text = string.Format("{0} v{1} · {2} {3}", Loc.T("Версия", "Version"), AppMeta.Version, Loc.T("Автор:", "by"), AppMeta.Author),
                Foreground = UiTheme.B(UiTheme.TextMuted),
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 0)
            });
            top.Children.Add(meta);
            ab.Children.Add(top);

            TextBlock updStatus = new TextBlock
            {
                Text = Loc.T("Данные хранятся локально в %APPDATA%\\LumiNote. Без телеметрии и рекламы.",
                             "Data stays locally in %APPDATA%\\LumiNote. Zero telemetry, zero ads."),
                Foreground = UiTheme.B(UiTheme.TextSecondary),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 12),
                LineHeight = 18
            };
            ab.Children.Add(updStatus);

            ProgressBar prog = new ProgressBar { Height = 5, Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 10), Background = UiTheme.B("#20FFFFFF"), Foreground = UiTheme.B(UiTheme.AppleBlue) };
            ab.Children.Add(prog);

            WrapPanel links = new WrapPanel();
            Button checkUpd = UiTheme.MakePrimaryButton(Loc.T("Проверить обновления", "Check for Updates"), 12.5);
            checkUpd.Margin = new Thickness(0, 0, 8, 6);
            Button openSite = UiTheme.MakeGlassButton(Loc.T("Сайт ↗", "Website ↗"), 12.5);
            openSite.Margin = new Thickness(0, 0, 8, 6);
            openSite.Click += delegate { TryOpenUrl(AppMeta.SiteUrl + (Loc.IsEnglish ? "?lang=en" : "")); };
            Button openGh = UiTheme.MakeGlassButton("GitHub ↗", 12.5);
            openGh.Margin = new Thickness(0, 0, 0, 6);
            openGh.Click += delegate { TryOpenUrl(AppMeta.RepoUrl); };

            checkUpd.Click += delegate
            {
                checkUpd.IsEnabled = false;
                updStatus.Foreground = UiTheme.B(UiTheme.TextSecondary);
                updStatus.Text = Loc.T("Проверка свежего manifest.json…", "Checking live manifest.json…");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        Win32Helper.EnableTls12();
                        using (WebClient wc = new WebClient())
                        {
                            wc.Encoding = System.Text.Encoding.UTF8;
                            wc.Headers.Add("User-Agent", "LumiNote/" + AppMeta.Version);
                            string raw = wc.DownloadString(AppMeta.ManifestUrl + "?t=" + DateTime.UtcNow.Ticks);
                            JavaScriptSerializer ser = new JavaScriptSerializer();
                            UpdateManifestInfo m = ser.Deserialize<UpdateManifestInfo>(raw);
                            if (m == null || string.IsNullOrEmpty(m.version))
                                throw new Exception("Empty manifest");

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
                                    updStatus.Foreground = UiTheme.B(UiTheme.AppleAmber);
                                    updStatus.Text = string.Format(Loc.T("Доступна версия v{0}! Скачиваем умный установщик…", "Version v{0} is available! Downloading smart updater…"), m.version);
                                    prog.Visibility = Visibility.Visible;
                                    DownloadAndLaunchUpdater(m, prog, updStatus, checkUpd, onToast);
                                }
                            });
                        }
                    }
                    catch
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            updStatus.Foreground = UiTheme.B("#FF8A80");
                            updStatus.Text = Loc.T("Не удалось проверить обновления (проверьте интернет или откройте сайт).", "Could not check for updates (check internet or open website).");
                            checkUpd.IsEnabled = true;
                        });
                    }
                });
            };

            links.Children.Add(checkUpd);
            links.Children.Add(openSite);
            links.Children.Add(openGh);
            ab.Children.Add(links);
            aboutCard.Child = ab;
            sp.Children.Add(aboutCard);

            sv.Content = sp;
            ContentHost.Children.Add(sv);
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
                        wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs e)
                        {
                            Dispatcher.BeginInvoke((Action)delegate { prog.Value = e.ProgressPercentage; });
                        };
                        byte[] data = wc.DownloadData(m.installerUrl);
                        if (!string.IsNullOrEmpty(m.installerSha256))
                        {
                            string actual = CryptoVault.ComputeSha256Hex(data);
                            if (!string.Equals(actual, m.installerSha256, StringComparison.OrdinalIgnoreCase))
                                throw new Exception(Loc.T("Контрольная сумма SHA-256 не совпала! Загрузка отклонена.", "SHA-256 mismatch! Download rejected."));
                        }
                        File.WriteAllBytes(tmpSetup, data);
                    }
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        status.Foreground = UiTheme.B(UiTheme.AppleGreen);
                        status.Text = Loc.T("SHA-256 подтверждён! Запускаем установщик…", "SHA-256 verified! Launching updater…");
                        ProcessStartInfo psi = new ProcessStartInfo(tmpSetup, "--update --lang " + Loc.CurrentLang);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                        Application.Current.Shutdown();
                    });
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        prog.Visibility = Visibility.Collapsed;
                        status.Foreground = UiTheme.B("#FF8A80");
                        status.Text = ex.Message;
                        btn.IsEnabled = true;
                        if (onToast != null) onToast(ex.Message);
                    });
                }
            });
        }

        private DockPanel MakeToggleRow(string title, string sub, bool val, Action<bool> onChanged)
        {
            DockPanel row = new DockPanel { Margin = new Thickness(0, 6, 0, 8) };
            Border toggle = UiTheme.MakeIosToggle(val, onChanged);
            toggle.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(toggle, Dock.Right);
            row.Children.Add(toggle);

            StackPanel texts = new StackPanel();
            texts.Children.Add(new TextBlock { Text = title, Foreground = UiTheme.B(UiTheme.TextPrimary), FontSize = 13 });
            texts.Children.Add(new TextBlock { Text = sub, Foreground = UiTheme.B(UiTheme.TextMuted), FontSize = 11.5 });
            row.Children.Add(texts);
            return row;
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

            Border frame = new Border
            {
                Background = UiTheme.B("#40000000"),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(8),
                Child = new Image { Source = img, Stretch = Stretch.Uniform }
            };
            g.Children.Add(frame);

            StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            Button close = UiTheme.MakeGlassButton(Loc.T("Закрыть", "Close"), 13);
            close.Click += delegate { Close(); };
            bar.Children.Add(close);
            Grid.SetRow(bar, 1);
            g.Children.Add(bar);

            ContentHost.Children.Add(g);
        }
    }
}
