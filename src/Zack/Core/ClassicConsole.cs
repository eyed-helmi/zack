using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using Microsoft.Win32;

namespace Zack
{
    /// <summary>
    /// The old console window that cmd and PowerShell open in when Windows Terminal
    /// isn't the default. Its settings live in HKEY_CURRENT_USER\Console.
    /// </summary>
    class ClassicConsole : Target
    {
        // The registry stores the 16 colors in the old DOS order.
        static readonly string[] Table =
        {
            "black", "blue", "green", "cyan", "red", "purple", "yellow", "white",
            "brightBlack", "brightBlue", "brightGreen", "brightCyan", "brightRed", "brightPurple", "brightYellow", "brightWhite"
        };

        // Shells that can have their own subkey, which would win over the general settings.
        static readonly string[] Shells =
        {
            "%SystemRoot%_System32_cmd.exe",
            "%SystemRoot%_SysWOW64_cmd.exe",
            "%SystemRoot%_System32_WindowsPowerShell_v1.0_powershell.exe",
            "%SystemRoot%_SysWOW64_WindowsPowerShell_v1.0_powershell.exe"
        };

        static readonly string[] Cursors = { "vintage", "bar", "underscore", "emptyBox", "filledBox", "doubleUnderscore" };

        // Everything Apply can write. Undo saves and restores exactly this list.
        static readonly string[] Values = Enumerable.Range(0, 16).Select(ColorValue).Concat(new[]
        {
            "DefaultForeground", "DefaultBackground", "CursorColor", "ScreenColors",
            "FaceName", "FontFamily", "FontWeight", "FontSize", "WindowAlpha", "CursorType", "CursorSize"
        }).ToArray();

        readonly string root;

        public ClassicConsole(string rootKey)
        {
            Id = "console";
            Name = "Classic console";
            Supports = Part.Scheme | Part.FontFace | Part.FontSize | Part.Opacity | Part.Cursor;
            AppliedMessage = "Applied. New console windows will use it.";
            root = rootKey;
        }

        public override List<Profile> Profiles()
        {
            return new List<Profile> { new Profile { Name = "cmd and PowerShell" } };
        }

        public override List<ColorScheme> OwnSchemes()
        {
            return new List<ColorScheme>();
        }

        public override Look Read(string profileId)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(root))
            {
                var look = new Look { FontFace = "Consolas", Padding = 0 };
                look.Scheme = ReadScheme(key);

                string face = key.GetValue("FaceName") as string;
                if (!string.IsNullOrEmpty(face) && !face.StartsWith("__")) look.FontFace = face;

                int height = Number(key, "FontSize", 16 << 16) >> 16;
                if (height > 0) look.FontSize = Math.Round(height * 72 / 96.0);

                look.Opacity = (int)Math.Round(Number(key, "WindowAlpha", 255) / 2.55);

                int cursor = Number(key, "CursorType", 0);
                if (cursor >= 0 && cursor < Cursors.Length) look.Cursor = Cursors[cursor];
                return look;
            }
        }

        public override void Apply(Look look, Part changes, string profileId)
        {
            var values = new Dictionary<string, object>();

            if (changes.HasFlag(Part.Scheme))
            {
                for (int i = 0; i < 16; i++) values[ColorValue(i)] = ToColorRef(look.Scheme[Table[i]]);
                values["DefaultForeground"] = ToColorRef(look.Scheme["foreground"]);
                values["DefaultBackground"] = ToColorRef(look.Scheme["background"]);
                values["CursorColor"] = ToColorRef(look.Scheme["cursorColor"]);
                values["ScreenColors"] = 0x07;
            }
            if (changes.HasFlag(Part.FontFace))
            {
                values["FaceName"] = look.FontFace;
                values["FontFamily"] = 0x36;
                values["FontWeight"] = 400;
            }
            if (changes.HasFlag(Part.FontSize))
                values["FontSize"] = (int)Math.Round(look.FontSize * 96 / 72) << 16;
            if (changes.HasFlag(Part.Opacity))
                values["WindowAlpha"] = (int)Math.Round(look.Opacity * 2.55);
            if (changes.HasFlag(Part.Cursor))
            {
                values["CursorType"] = Math.Max(0, Array.IndexOf(Cursors, look.Cursor));
                values["CursorSize"] = 25;
            }

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(root))
                foreach (var pair in values) SetValue(key, pair.Key, pair.Value);

            foreach (string shell in Shells)
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(root + "\\" + shell, true))
                    if (key != null)
                        foreach (string name in values.Keys) key.DeleteValue(name, false);
        }

        public override string Snapshot()
        {
            var doc = new JsonDoc("{}");
            foreach (string sub in new[] { "" }.Concat(Shells))
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(sub == "" ? root : root + "\\" + sub))
                {
                    if (key == null) continue;
                    foreach (string name in Values)
                    {
                        object value = key.GetValue(name);
                        if (value is int) doc.Set(((int)value).ToString(), sub, name);
                        else if (value is string) doc.Set(JsonDoc.Quote((string)value), sub, name);
                        else doc.Set("null", sub, name);
                    }
                }
            }
            return doc.Text;
        }

        public override void Restore(string snapshot)
        {
            foreach (JsonNode sub in new JsonDoc(snapshot).Root.Children)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(sub.Key == "" ? root : root + "\\" + sub.Key))
                {
                    foreach (JsonNode value in sub.Children)
                    {
                        if (value.Kind == JsonKind.String) SetValue(key, value.Key, value.Value);
                        else if (value.Kind == JsonKind.Number) SetValue(key, value.Key, int.Parse(value.Value));
                        else key.DeleteValue(value.Key, false);
                    }
                }
            }
        }

        static ColorScheme ReadScheme(RegistryKey key)
        {
            ColorScheme fallback = ColorScheme.Campbell;
            var colors = new Dictionary<string, Color>();
            for (int i = 0; i < 16; i++) colors[Table[i]] = ReadColor(key, ColorValue(i), fallback[Table[i]]);

            int screen = Number(key, "ScreenColors", 0x07);
            colors["foreground"] = ReadColor(key, "DefaultForeground", colors[Table[screen & 15]]);
            colors["background"] = ReadColor(key, "DefaultBackground", colors[Table[(screen >> 4) & 15]]);
            colors["cursorColor"] = ReadColor(key, "CursorColor", colors["foreground"]);
            colors["selectionBackground"] = colors["foreground"];

            // The registry has no theme name and no selection color, so compare the rest.
            ColorScheme match = ColorScheme.Presets.FirstOrDefault(preset =>
                ColorScheme.Keys.All(k => k == "selectionBackground" || preset[k] == colors[k]));
            return match ?? new ColorScheme("Current colors", colors);
        }

        static string ColorValue(int index)
        {
            return "ColorTable" + index.ToString("00");
        }

        static Color ReadColor(RegistryKey key, string name, Color fallback)
        {
            int value = Number(key, name, -1);
            return value == -1 ? fallback : Color.FromRgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));
        }

        static int ToColorRef(Color c)
        {
            return c.R | c.G << 8 | c.B << 16;
        }

        static int Number(RegistryKey key, string name, int fallback)
        {
            object value = key.GetValue(name);
            return value is int ? (int)value : fallback;
        }

        static void SetValue(RegistryKey key, string name, object value)
        {
            key.SetValue(name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
        }
    }
}
