using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Zack
{
    public partial class Preview : UserControl
    {
        // One row per line, pieces separated by |, each piece starts with its color.
        static readonly string[] Session =
        {
            "foreground:PS C:\\dev\\zack> |brightYellow:git |foreground:status",
            "foreground:On branch main",
            "foreground:Changes to be committed:",
            "green:        new file:   themes/aurora.json",
            "foreground:Changes not staged for commit:",
            "red:        modified:   README.md",
            "",
            "foreground:PS C:\\dev\\zack> |brightYellow:.\\build.cmd |brightBlack:/test",
            "blue:info  |foreground:compiling 14 files",
            "yellow:warn  |foreground:2 themes have no cursor color",
            "purple:test  |foreground:31 passed in |cyan:0.8s",
            "brightGreen:done  |foreground:dist\\zack.exe |brightBlack:(212 KB)",
            ""
        };

        internal static string WallpaperPath = FindWallpaper();

        Look current;
        string loadedImage;

        public Preview()
        {
            InitializeComponent();
            Brush wallpaper = LoadWallpaper();
            Wallpaper.Fill = wallpaper;
            Blurred.Fill = wallpaper;
            SizeChanged += delegate
            {
                Arrange();
                if (current != null) DrawScreen(current);
            };
        }

        internal void Show(Look look, string title, bool classic)
        {
            ColorScheme scheme = look.Scheme;
            Color back = scheme["background"];

            TabTitle.Text = title;
            Tab.Background = new SolidColorBrush(classic ? Colors.Transparent : back);
            TabTitle.Foreground = classic || Luminance(back) < 0.4 ? Brushes.White : Brushes.Black;

            Tint.Fill = new SolidColorBrush(back) { Opacity = look.Opacity / 100.0 };
            Blurred.Visibility = look.Blur ? Visibility.Visible : Visibility.Collapsed;
            Scanlines.Visibility = look.Retro ? Visibility.Visible : Visibility.Collapsed;

            if (look.Image != loadedImage)
            {
                loadedImage = look.Image;
                Picture.Fill = LoadBrush(look.Image == "desktopWallpaper" ? WallpaperPath : look.Image);
            }
            Picture.Opacity = look.ImageOpacity / 100.0;

            current = look;
            DrawScreen(look);
        }

        void DrawScreen(Look look)
        {
            ColorScheme scheme = look.Scheme;
            Screen.Children.Clear();
            Screen.Margin = new Thickness(look.Padding);
            Screen.Effect = look.Retro
                ? new DropShadowEffect { ShadowDepth = 0, BlurRadius = 8, Color = scheme["foreground"], Opacity = 0.8 }
                : null;

            foreach (string line in Session)
            {
                TextBlock row = Row(look);
                foreach (string piece in line.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int colon = piece.IndexOf(':');
                    row.Inlines.Add(new Run(piece.Substring(colon + 1)) { Foreground = new SolidColorBrush(scheme[piece.Substring(0, colon)]) });
                }
                Screen.Children.Add(row);
            }

            for (int start = 0; start < 16; start += 8)
            {
                TextBlock row = Row(look);
                for (int i = start; i < start + 8; i++)
                    row.Inlines.Add(new Run("    ") { Background = new SolidColorBrush(scheme[ColorScheme.Ansi[i]]) });
                Screen.Children.Add(row);
            }
            Screen.Children.Add(Row(look));

            TextBlock prompt = Row(look);
            prompt.Text = "PS C:\\dev\\zack> ";
            prompt.Foreground = new SolidColorBrush(scheme["foreground"]);
            prompt.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            double cell = prompt.DesiredSize.Width / prompt.Text.Length;
            FrameworkElement cursor = CursorShapes.Draw(look.Cursor, new SolidColorBrush(scheme["cursorColor"]), cell, prompt.DesiredSize.Height);
            if (SystemParameters.ClientAreaAnimation) Blink(cursor);

            var last = new StackPanel { Orientation = Orientation.Horizontal };
            last.Children.Add(prompt);
            last.Children.Add(cursor);
            Screen.Children.Add(last);

            // Scroll like a real terminal: whole lines disappear at the top.
            if (Body.ActualHeight == 0) return;
            int fits = Math.Max(1, (int)((Body.ActualHeight - 2 * look.Padding) / prompt.DesiredSize.Height));
            if (Screen.Children.Count > fits) Screen.Children.RemoveRange(0, Screen.Children.Count - fits);
        }

        static TextBlock Row(Look look)
        {
            return new TextBlock
            {
                FontFamily = new FontFamily(look.FontFace + ", Cascadia Mono, Consolas"),
                FontSize = look.FontSize * 96 / 72,
                TextWrapping = TextWrapping.NoWrap
            };
        }

        static void Blink(UIElement cursor)
        {
            var blink = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(1.06), RepeatBehavior = RepeatBehavior.Forever };
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0)));
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(0.5)));
            cursor.BeginAnimation(OpacityProperty, blink);
        }

        // The blurred copy has to line up with the sharp wallpaper around the window.
        void Arrange()
        {
            Blurred.Width = Stage.ActualWidth;
            Blurred.Height = Stage.ActualHeight;
            Point offset = Body.TranslatePoint(new Point(0, 0), Stage);
            Canvas.SetLeft(Blurred, -offset.X);
            Canvas.SetTop(Blurred, -offset.Y);
            Frame.Clip = new RectangleGeometry(new Rect(Frame.RenderSize), 8, 8);
        }

        static double Luminance(Color c)
        {
            return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        }

        static string FindWallpaper()
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string;
        }

        static Brush LoadWallpaper()
        {
            return LoadBrush(WallpaperPath) ?? new LinearGradientBrush(
                Color.FromRgb(0x5B, 0x7C, 0x99), Color.FromRgb(0xC9, 0xA2, 0x7E), 60);
        }

        static Brush LoadBrush(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            path = Environment.ExpandEnvironmentVariables(path);
            if (!File.Exists(path)) return null;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 1400;
                image.UriSource = new Uri(path);
                image.EndInit();
                return new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception)
            {
                // Not an image, or a format this Windows has no codec for.
                return null;
            }
        }
    }
}
