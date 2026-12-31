using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Zack
{
    class WindowsTerminal : Target
    {
        static readonly object[] Defaults = { "profiles", "defaults" };

        readonly string path;

        public WindowsTerminal(string id, string name, string settingsPath)
        {
            Id = id;
            Name = name;
            Supports = Part.All;
            AppliedMessage = "Applied. Open terminals update right away.";
            path = settingsPath;
        }

        public override List<Profile> Profiles()
        {
            var result = new List<Profile> { new Profile { Name = "All profiles" } };
            foreach (JsonNode node in ProfileNodes(Open()))
            {
                JsonNode hidden = node.Child("hidden");
                JsonNode name = node.Child("name");
                if (hidden != null && hidden.AsBool() == true) continue;
                if (name == null || IdOf(node) == null) continue;
                result.Add(new Profile { Id = IdOf(node), Name = name.AsString() });
            }
            return result;
        }

        public override List<ColorScheme> OwnSchemes()
        {
            JsonNode schemes = Open().Find("schemes");
            if (schemes == null) return new List<ColorScheme>();
            ColorScheme fallback = ColorScheme.Campbell;
            return schemes.Children.Select(n => ColorScheme.FromJson(n, fallback)).Where(s => s != null).ToList();
        }

        public override Look Read(string profileId)
        {
            JsonDoc doc = Open();

            // "All profiles" shows what the default profile looks like right now.
            if (profileId == null)
            {
                JsonNode id = doc.Find("defaultProfile");
                profileId = id == null ? null : id.AsString();
            }

            JsonNode profile = ProfileNodes(doc).FirstOrDefault(n => IdOf(n) == profileId);
            var layers = new[] { profile, doc.Find(Defaults) }.Where(n => n != null).ToArray();
            var look = new Look();

            look.Scheme = ReadScheme(layers);
            look.FontFace = Text(layers, "font", "face") ?? Text(layers, "fontFace") ?? look.FontFace;
            look.FontSize = Number(layers, "font", "size") ?? Number(layers, "fontSize") ?? look.FontSize;
            look.Opacity = (int)(Number(layers, "opacity") ?? look.Opacity);
            look.Blur = Flag(layers, "useAcrylic");
            look.Image = Text(layers, "backgroundImage") ?? "";
            look.ImageOpacity = (int)Math.Round((Number(layers, "backgroundImageOpacity") ?? 1) * 100);
            look.Cursor = Text(layers, "cursorShape") ?? look.Cursor;
            look.Padding = ReadPadding(layers) ?? look.Padding;
            look.Retro = Flag(layers, "experimental.retroTerminalEffect");
            return look;
        }

        public override void Apply(Look look, Part changes, string profileId)
        {
            JsonDoc doc = Open();
            object[] scope = Defaults;
            var overrides = new List<object[]>();

            int count = ProfileNodes(doc).Count;
            for (int i = 0; i < count; i++)
            {
                object[] profile = ProfilePath(doc, i);
                if (profileId == null) overrides.Add(profile);
                else if (IdOf(doc.Find(profile)) == profileId) scope = profile;
            }
            if (profileId != null && scope == Defaults)
                throw new InvalidOperationException("This profile no longer exists in settings.json.");

            // Values set on a single profile win over the defaults, so "all profiles"
            // only works if the same setting is cleared on each of them.
            Action<object[]> clear = keys =>
            {
                foreach (object[] profile in overrides) Remove(doc, Join(profile, keys));
            };
            Action<string, object[]> set = (json, keys) =>
            {
                clear(keys);
                doc.Set(json, Join(scope, keys));
            };
            Action<string> drop = key =>
            {
                clear(new object[] { key });
                doc.Remove(Join(scope, new object[] { key }));
            };

            if (changes.HasFlag(Part.Scheme))
            {
                if (!look.Scheme.IsBuiltIn) WriteScheme(doc, look.Scheme);
                set(JsonDoc.Quote(look.Scheme.Name), new object[] { "colorScheme" });
                drop("foreground");
                drop("background");
                drop("cursorColor");
                drop("selectionBackground");
            }
            if (changes.HasFlag(Part.FontFace))
            {
                set(JsonDoc.Quote(look.FontFace), new object[] { "font", "face" });
                drop("fontFace");
            }
            if (changes.HasFlag(Part.FontSize))
            {
                set(Invariant(look.FontSize), new object[] { "font", "size" });
                drop("fontSize");
            }
            if (changes.HasFlag(Part.Opacity))
            {
                set(Invariant(look.Opacity), new object[] { "opacity" });
                drop("acrylicOpacity");
            }
            if (changes.HasFlag(Part.Blur))
                set(look.Blur ? "true" : "false", new object[] { "useAcrylic" });
            if (changes.HasFlag(Part.Image))
            {
                if (look.Image == "" && profileId == null) drop("backgroundImage");
                else set(JsonDoc.Quote(look.Image), new object[] { "backgroundImage" });
            }
            if (changes.HasFlag(Part.ImageOpacity))
                set(Invariant(look.ImageOpacity / 100.0), new object[] { "backgroundImageOpacity" });
            if (changes.HasFlag(Part.Cursor))
                set(JsonDoc.Quote(look.Cursor), new object[] { "cursorShape" });
            if (changes.HasFlag(Part.Padding))
                set("\"" + look.Padding + "\"", new object[] { "padding" });
            if (changes.HasFlag(Part.Retro))
                set(look.Retro ? "true" : "false", new object[] { "experimental.retroTerminalEffect" });

            Write(doc.Text);
        }

        public override string Snapshot()
        {
            return File.Exists(path) ? File.ReadAllText(path) : "{}";
        }

        public override void Restore(string snapshot)
        {
            Write(snapshot);
        }

        JsonDoc Open()
        {
            JsonDoc doc;
            try
            {
                doc = new JsonDoc(Snapshot());
            }
            catch (FormatException e)
            {
                throw new FormatException("Can't read " + path + "\n" + e.Message, e);
            }
            if (doc.Root.Kind != JsonKind.Object)
                throw new FormatException("Can't read " + path + "\nIt has to start with {");
            return doc;
        }

        void Write(string text)
        {
            // Plain overwrite instead of a temp file and rename: settings.json is often a
            // symlink into a dotfiles repo and a rename would replace the link.
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        // Old files have "profiles" as a plain array, newer ones as an object with a list.
        static List<JsonNode> ProfileNodes(JsonDoc doc)
        {
            JsonNode list = doc.Find("profiles", "list") ?? doc.Find("profiles");
            if (list == null || list.Kind != JsonKind.Array) return new List<JsonNode>();
            return list.Children;
        }

        static object[] ProfilePath(JsonDoc doc, int index)
        {
            if (doc.Find("profiles").Kind == JsonKind.Array)
                throw new NotSupportedException("settings.json uses a very old layout. Open the settings in Windows Terminal and save them once, then try again.");
            return new object[] { "profiles", "list", index };
        }

        static string IdOf(JsonNode profile)
        {
            JsonNode id = profile.Child("guid") ?? profile.Child("name");
            return id == null ? null : id.AsString();
        }

        static void WriteScheme(JsonDoc doc, ColorScheme scheme)
        {
            JsonNode schemes = doc.Find("schemes");
            int index = schemes == null ? -1 : schemes.Children.FindIndex(n =>
                n.Child("name") != null && n.Child("name").AsString() == scheme.Name);

            if (index >= 0 && ColorScheme.FromJson(schemes.Children[index], ColorScheme.Campbell).SameColors(scheme)) return;
            if (index >= 0) doc.Set(scheme.ToJson(), "schemes", index);
            else doc.Append(scheme.ToJson(), "schemes");
        }

        ColorScheme ReadScheme(JsonNode[] layers)
        {
            JsonNode node = Lookup(layers, "colorScheme");
            if (node != null && node.Kind == JsonKind.Object) node = node.Child("dark");
            string name = node == null ? "Campbell" : node.AsString() ?? "Campbell";

            ColorScheme scheme = OwnSchemes().Concat(ColorScheme.Presets).Concat(ColorScheme.Others).FirstOrDefault(s => s.Name == name)
                ?? ColorScheme.Campbell.Rename(name);

            foreach (string key in new[] { "foreground", "background", "cursorColor", "selectionBackground" })
            {
                System.Windows.Media.Color color;
                if (ColorScheme.TryParseHex(Text(layers, key), out color) && scheme[key] != color)
                    scheme = scheme.With(key, color);
            }
            return scheme;
        }

        static int? ReadPadding(JsonNode[] layers)
        {
            JsonNode node = Lookup(layers, "padding");
            if (node == null) return null;
            double value;
            string first = (node.Value ?? "").Split(',')[0];
            return double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? (int?)value : null;
        }

        static JsonNode Lookup(JsonNode[] layers, params string[] keys)
        {
            foreach (JsonNode layer in layers)
            {
                JsonNode node = layer;
                foreach (string key in keys) node = node == null ? null : node.Child(key);
                if (node != null && !(node.Kind == JsonKind.Literal && node.Value == "null")) return node;
            }
            return null;
        }

        static string Text(JsonNode[] layers, params string[] keys)
        {
            JsonNode node = Lookup(layers, keys);
            return node == null ? null : node.AsString();
        }

        static double? Number(JsonNode[] layers, params string[] keys)
        {
            JsonNode node = Lookup(layers, keys);
            return node == null ? null : node.AsNumber();
        }

        static bool Flag(JsonNode[] layers, string key)
        {
            JsonNode node = Lookup(layers, key);
            return node != null && node.AsBool() == true;
        }

        static void Remove(JsonDoc doc, object[] path)
        {
            doc.Remove(path);
            object[] parent = path.Take(path.Length - 1).ToArray();
            JsonNode node = doc.Find(parent);
            if (parent.Last() is string && node != null && node.Kind == JsonKind.Object && node.Children.Count == 0)
                doc.Remove(parent);
        }

        static object[] Join(object[] a, object[] b)
        {
            return a.Concat(b).ToArray();
        }

        static string Invariant(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
