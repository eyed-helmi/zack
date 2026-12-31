using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using Microsoft.Win32;

namespace Zack
{
    static class TerminalTests
    {
        const string Settings = @"{
    // my settings
    ""defaultProfile"": ""{ps}"",
    ""profiles"":
    {
        ""defaults"":
        {
            // Put settings here that you want to apply to all profiles.
        },
        ""list"":
        [
            { ""guid"": ""{ps}"", ""name"": ""PowerShell"" },
            {
                ""guid"": ""{cmd}"",
                ""name"": ""cmd"",
                ""colorScheme"": ""Vintage"",
                ""font"": { ""face"": ""Consolas"" },
                ""startingDirectory"": ""C:\\"" // home
            },
            { ""guid"": ""{old}"", ""name"": ""Old"", ""hidden"": true, }
        ]
    },
    ""schemes"": [],
    ""actions"": [ { ""command"": ""paste"", ""keys"": ""ctrl+v"" } ],
}
";

        static void WithFile(string text, Action<WindowsTerminal, string> test)
        {
            string folder = Path.Combine(Path.GetTempPath(), "zack-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "settings.json");
                if (text != null) File.WriteAllText(path, text);
                test(new WindowsTerminal("test", "Test", path), path);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        static ColorScheme Preset(string name)
        {
            return ColorScheme.Presets.First(s => s.Name == name);
        }

        static Look EverythingChanged()
        {
            return new Look
            {
                Scheme = Preset("Dracula"), FontFace = "Consolas", FontSize = 14, Opacity = 80, Blur = true,
                Image = "C:\\pics\\a \"b\".png", ImageOpacity = 35, Cursor = "filledBox", Padding = 16, Retro = true
            };
        }

        [Test]
        public static void PresetsAreCompleteAndUnique()
        {
            var all = ColorScheme.Presets.Concat(ColorScheme.Others).ToList();
            Check.Equal(27, all.Count);
            Check.Equal(27, all.Select(p => p.Name).Distinct().Count());
        }

        [Test]
        public static void HidesHiddenProfiles()
        {
            WithFile(Settings, (terminal, path) =>
                Check.Equal("All profiles,PowerShell,cmd", string.Join(",", terminal.Profiles().Select(p => p.Name))));
        }

        [Test]
        public static void WritesAndReadsBackEverything()
        {
            WithFile(Settings, (terminal, path) =>
            {
                Look look = EverythingChanged();
                terminal.Apply(look, Part.All, null);
                foreach (var profile in terminal.Profiles())
                    Check.Equal(Part.None, terminal.Read(profile.Id).Diff(look));
            });
        }

        [Test]
        public static void AllProfilesClearsOverridesButNothingElse()
        {
            WithFile(Settings, (terminal, path) =>
            {
                terminal.Apply(EverythingChanged(), Part.Scheme | Part.FontFace, null);
                string text = File.ReadAllText(path);
                var cmd = new JsonDoc(text).Find("profiles", "list", 1);
                Check.Equal("guid,name,startingDirectory", string.Join(",", cmd.Children.Select(c => c.Key)));
                foreach (string kept in new[] { "// my settings", "// Put settings here", "// home", "\"keys\": \"ctrl+v\"" })
                    Check.Equal(true, text.Contains(kept));
            });
        }

        [Test]
        public static void SingleProfileLeavesTheOthersAlone()
        {
            WithFile(Settings, (terminal, path) =>
            {
                Look look = terminal.Read("{cmd}");
                look.Scheme = Preset("Nord");
                terminal.Apply(look, Part.Scheme, "{cmd}");
                Check.Equal("Nord", terminal.Read("{cmd}").Scheme.Name);
                Check.Equal("Campbell", terminal.Read("{ps}").Scheme.Name);
            });
        }

        [Test]
        public static void ImageCanBeTurnedOffForOneProfile()
        {
            WithFile(Settings, (terminal, path) =>
            {
                terminal.Apply(EverythingChanged(), Part.Image, null);
                terminal.Apply(new Look { Scheme = Preset("Nord") }, Part.Image, "{cmd}");
                Check.Equal("", terminal.Read("{cmd}").Image);
                Check.Equal(EverythingChanged().Image, terminal.Read("{ps}").Image);
            });
        }

        [Test]
        public static void SameThemeIsStoredOnce()
        {
            WithFile(Settings, (terminal, path) =>
            {
                Look look = EverythingChanged();
                terminal.Apply(look, Part.Scheme, null);
                terminal.Apply(look, Part.Scheme, "{cmd}");
                look.Scheme = look.Scheme.With("red", Colors.Red).With("green", Colors.Lime);
                terminal.Apply(look, Part.Scheme, null);
                Check.Equal("Dracula,Dracula (custom)", string.Join(",", terminal.OwnSchemes().Select(s => s.Name)));
                Check.Equal(Colors.Red, terminal.Read(null).Scheme["red"]);
            });
        }

        [Test]
        public static void BuiltInThemesAreNotCopied()
        {
            WithFile(Settings, (terminal, path) =>
            {
                terminal.Apply(new Look { Scheme = Preset("One Half Dark") }, Part.Scheme, null);
                Check.Equal(0, terminal.OwnSchemes().Count);
                Check.Equal("One Half Dark", terminal.Read(null).Scheme.Name);
            });
        }

        [Test]
        public static void ReadsOldKeysAndReplacesThem()
        {
            const string old = "{ \"profiles\": { \"defaults\": { \"fontFace\": \"Consolas\", \"fontSize\": 10, \"padding\": \"4, 8\" }, \"list\": [] } }";
            WithFile(old, (terminal, path) =>
            {
                Look look = terminal.Read(null);
                Check.Equal("Consolas", look.FontFace);
                Check.Equal(10.0, look.FontSize);
                Check.Equal(4, look.Padding);

                look.FontFace = "Courier New";
                look.FontSize = 11;
                terminal.Apply(look, Part.FontFace | Part.FontSize, null);
                Check.Equal(false, File.ReadAllText(path).Contains("fontFace"));
                Check.Equal(Part.None, terminal.Read(null).Diff(look));
            });
        }

        [Test]
        public static void ReadsLightAndDarkPair()
        {
            WithFile("{ \"profiles\": { \"defaults\": { \"colorScheme\": { \"light\": \"One Half Light\", \"dark\": \"Vintage\" } } } }",
                (terminal, path) => Check.Equal("Vintage", terminal.Read(null).Scheme.Name));
        }

        [Test]
        public static void UnknownThemeCanStillBeReplacedByCampbell()
        {
            WithFile("{ \"profiles\": { \"defaults\": { \"colorScheme\": \"From the future\" } } }", (terminal, path) =>
            {
                Look look = terminal.Read(null);
                look.Scheme = Preset("Campbell");
                Check.Equal(Part.Scheme, look.Diff(terminal.Read(null)));
                terminal.Apply(look, Part.Scheme, null);
                Check.Equal("Campbell", terminal.Read(null).Scheme.Name);
            });
        }

        [Test]
        public static void WorksWithoutASettingsFile()
        {
            WithFile(null, (terminal, path) =>
            {
                Look look = EverythingChanged();
                terminal.Apply(look, Part.All, null);
                Check.Equal(Part.None, terminal.Read(null).Diff(look));
            });
        }

        [Test]
        public static void BrokenFileIsNeverOverwritten()
        {
            WithFile("{ \"profiles\": ", (terminal, path) =>
            {
                Check.Throws<FormatException>(() => terminal.Apply(EverythingChanged(), Part.All, null));
                Check.Equal("{ \"profiles\": ", File.ReadAllText(path));
            });
        }

        [Test]
        public static void UndoWalksBackStepByStep()
        {
            WithFile(Settings, (terminal, path) =>
            {
                var backups = new Backups(Path.Combine(Path.GetDirectoryName(path), "backups"));
                Check.Equal(false, backups.CanUndo(terminal));

                backups.Save(terminal);
                terminal.Apply(EverythingChanged(), Part.Scheme, null);
                string second = File.ReadAllText(path);
                System.Threading.Thread.Sleep(5);
                backups.Save(terminal);
                terminal.Apply(EverythingChanged(), Part.All, null);

                backups.Undo(terminal);
                Check.Equal(second, File.ReadAllText(path));
                backups.Undo(terminal);
                Check.Equal(Settings, File.ReadAllText(path));
                Check.Equal(false, backups.CanUndo(terminal));
            });
        }

        [Test]
        public static void ClassicConsoleRoundTripAndUndo()
        {
            const string root = @"Software\ZackTests";
            const string shell = root + @"\%SystemRoot%_System32_cmd.exe";
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(root)) key.SetValue("FaceName", "Lucida Console");
                using (var key = Registry.CurrentUser.CreateSubKey(shell)) key.SetValue("ScreenColors", 0x56);

                var console = new ClassicConsole(root);
                Look before = console.Read(null);
                string snapshot = console.Snapshot();

                Look look = EverythingChanged();
                console.Apply(look, console.Supports, null);
                Check.Equal(Part.None, console.Read(null).Diff(look) & console.Supports);
                using (var key = Registry.CurrentUser.OpenSubKey(shell)) Check.Equal(null, key.GetValue("ScreenColors"));
                using (var key = Registry.CurrentUser.OpenSubKey(root)) Check.Equal(0x362A28, key.GetValue("DefaultBackground"));

                console.Restore(snapshot);
                Check.Equal(Part.None, console.Read(null).Diff(before));
                Check.Equal(snapshot, console.Snapshot());
                using (var key = Registry.CurrentUser.OpenSubKey(shell)) Check.Equal(0x56, key.GetValue("ScreenColors"));
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(root, false);
            }
        }
    }
}
