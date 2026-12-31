using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Zack
{
    public partial class ColorPicker : UserControl
    {
        double hue, saturation, brightness;
        bool updating;

        public event Action<Color> Changed;

        public ColorPicker()
        {
            InitializeComponent();
            Loaded += delegate { Refresh(false); };
        }

        public void Open(string title, Color color)
        {
            Title.Text = title;
            SetColor(color);
            Refresh(true);
        }

        void Square_Drag(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            Square.CaptureMouse();
            Point p = e.GetPosition(Square);
            saturation = Clamp(p.X / Square.ActualWidth);
            brightness = 1 - Clamp(p.Y / Square.ActualHeight);
            Refresh(true);
            Raise();
        }

        void HueBar_Drag(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            HueBar.CaptureMouse();
            hue = Clamp(e.GetPosition(HueBar).X / HueBar.ActualWidth) * 360;
            Refresh(true);
            Raise();
        }

        void Release(object sender, MouseButtonEventArgs e)
        {
            ((UIElement)sender).ReleaseMouseCapture();
        }

        void Hex_TextChanged(object sender, TextChangedEventArgs e)
        {
            Color color;
            if (updating || !ColorScheme.TryParseHex(Hex.Text, out color)) return;
            SetColor(color);
            Refresh(false);
            Raise();
        }

        void Raise()
        {
            if (Changed != null) Changed(FromHsv(hue, saturation, brightness));
        }

        void Refresh(bool includeText)
        {
            HueFill.Fill = new SolidColorBrush(FromHsv(hue, 1, 1));
            Canvas.SetLeft(Marker, saturation * Square.ActualWidth);
            Canvas.SetTop(Marker, (1 - brightness) * Square.ActualHeight);
            Canvas.SetLeft(HueMarker, hue / 360 * HueBar.ActualWidth);

            if (!includeText) return;
            updating = true;
            Hex.Text = ColorScheme.ToHex(FromHsv(hue, saturation, brightness));
            updating = false;
        }

        void SetColor(Color c)
        {
            double max = Math.Max(c.R, Math.Max(c.G, c.B));
            double min = Math.Min(c.R, Math.Min(c.G, c.B));
            double range = max - min;

            brightness = max / 255;
            saturation = max == 0 ? 0 : range / max;
            // Grays have no hue. Keeping the old one stops the slider from jumping to red.
            if (range == 0) return;

            if (max == c.R) hue = 60 * ((c.G - c.B) / range);
            else if (max == c.G) hue = 60 * ((c.B - c.R) / range + 2);
            else hue = 60 * ((c.R - c.G) / range + 4);
            if (hue < 0) hue += 360;
        }

        static Color FromHsv(double h, double s, double v)
        {
            Func<double, byte> channel = n =>
            {
                double k = (n + h / 60) % 6;
                return (byte)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1))));
            };
            return Color.FromRgb(channel(5), channel(3), channel(1));
        }

        static double Clamp(double value)
        {
            return Math.Max(0, Math.Min(1, value));
        }
    }
}
