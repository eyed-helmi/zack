using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Zack
{
    /// <summary>
    /// Colors of the app itself. They stay gray on purpose so the terminal themes
    /// are the only thing on screen with color.
    /// </summary>
    static class Chrome
    {
        const string PersonalizeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        static bool IsDark
        {
            get { return (Registry.GetValue(PersonalizeKey, "AppsUseLightTheme", 1) as int?) == 0; }
        }

        public static void Load(ResourceDictionary resources)
        {
            bool dark = IsDark;
            Add(resources, "Back", dark ? "#1B1B1D" : "#F4F4F5");
            Add(resources, "Field", dark ? "#29292C" : "#FFFFFF");
            Add(resources, "FieldHover", dark ? "#343438" : "#EAEAEC");
            Add(resources, "Line", dark ? "#3D3D42" : "#D0D0D5");
            Add(resources, "Text", dark ? "#F1F1F3" : "#1B1B1D");
            Add(resources, "Muted", dark ? "#A3A3AB" : "#5E5E66");
        }

        public static void MatchTitleBar(Window window)
        {
            window.SourceInitialized += delegate
            {
                int dark = IsDark ? 1 : 0;
                IntPtr handle = new WindowInteropHelper(window).Handle;
                // 20 is the documented attribute, 19 is what Windows 10 used before 20H1.
                if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
            };
        }

        static void Add(ResourceDictionary resources, string key, string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            resources[key] = brush;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
