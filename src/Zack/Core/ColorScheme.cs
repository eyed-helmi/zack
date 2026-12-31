using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Media;

namespace Zack
{
    class ColorScheme
    {
        public static readonly string[] Ansi =
        {
            "black", "red", "green", "yellow", "blue", "purple", "cyan", "white",
            "brightBlack", "brightRed", "brightGreen", "brightYellow", "brightBlue", "brightPurple", "brightCyan", "brightWhite"
        };

        public static readonly string[] Keys =
            new[] { "background", "foreground", "cursorColor", "selectionBackground" }.Concat(Ansi).ToArray();

        /// <summary>The themes offered in the list.</summary>
        public static readonly List<ColorScheme> Presets = Load("themes.json");

        /// <summary>Windows Terminal's other themes. Only needed to show them if they are in use.</summary>
        public static readonly List<ColorScheme> Others = Load("builtin-themes.json");

        // Presets that every Windows Terminal version already knows by name.
        static readonly string[] BuiltInPresets = { "Campbell", "One Half Dark", "One Half Light", "Solarized Dark", "Solarized Light" };

        const string CustomSuffix = " (custom)";

        readonly Dictionary<string, Color> colors;

        public string Name { get; private set; }

        public ColorScheme(string name, IDictionary<string, Color> colors)
        {
            Name = name;
            this.colors = new Dictionary<string, Color>(colors);
        }

        public Color this[string key]
        {
            get { return colors[key]; }
        }

        public static ColorScheme Campbell
        {
            get { return Presets.First(s => s.Name == "Campbell"); }
        }

        /// <summary>Built-in themes never have to be written to settings.json.</summary>
        public bool IsBuiltIn
        {
            get { return BuiltInPresets.Contains(Name) || Others.Any(s => s.Name == Name); }
        }

        public ColorScheme Rename(string name)
        {
            return new ColorScheme(name, colors);
        }

        public ColorScheme With(string key, Color color)
        {
            string name = Name.EndsWith(CustomSuffix) ? Name : Name + CustomSuffix;
            var copy = new ColorScheme(name, colors);
            copy.colors[key] = color;
            return copy;
        }

        public bool SameColors(ColorScheme other)
        {
            return Keys.All(k => colors[k] == other.colors[k]);
        }

        public string ToJson()
        {
            var lines = new List<string> { "\"name\": " + JsonDoc.Quote(Name) };
            lines.AddRange(Keys.Select(k => "\"" + k + "\": \"" + ToHex(colors[k]) + "\""));
            return "{\n\t" + string.Join(",\n\t", lines) + "\n}";
        }

        /// <summary>Returns null if the entry has no name. Missing colors fall back to Campbell.</summary>
        public static ColorScheme FromJson(JsonNode node, ColorScheme fallback)
        {
            JsonNode name = node.Child("name");
            if (name == null || name.AsString() == null) return null;

            var colors = new Dictionary<string, Color>();
            foreach (string key in Keys)
            {
                Color color;
                JsonNode value = node.Child(key);
                if (value != null && TryParseHex(value.AsString(), out color)) colors[key] = color;
                else if (fallback != null) colors[key] = fallback[key];
                else throw new FormatException(name.AsString() + ": \"" + key + "\" is missing or not a color");
            }
            return new ColorScheme(name.AsString(), colors);
        }

        static List<ColorScheme> Load(string resource)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
                return new JsonDoc(reader.ReadToEnd()).Root.Children.Select(n => FromJson(n, null)).ToList();
        }

        public static string ToHex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static bool TryParseHex(string text, out Color color)
        {
            color = Colors.Black;
            if (text == null) return false;

            string hex = text.Trim().TrimStart('#');
            if (hex.Length == 3) hex = string.Concat(hex.Select(c => new string(c, 2)));

            int rgb;
            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb))
                return false;

            color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }
    }
}
