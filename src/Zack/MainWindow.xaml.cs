using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Zack
{
    public partial class MainWindow : Window
    {
        static readonly string[,] CursorNames =
        {
            { "bar", "Bar" }, { "filledBox", "Block" }, { "emptyBox", "Outline" },
            { "underscore", "Underline" }, { "doubleUnderscore", "Double underline" }, { "vintage", "Vintage" }
        };

        // Windows Terminal brings these along, so they work even if Windows doesn't list them.
        static readonly string[] BundledFonts = { "Cascadia Code", "Cascadia Mono" };

        readonly Backups backups = new Backups(Backups.DefaultFolder);
        readonly ObservableCollection<ThemeCard> themes = new ObservableCollection<ThemeCard>();
        readonly Dictionary<string, Button> swatches = new Dictionary<string, Button>();

        List<string> installedFonts = new List<string>();
        Target target;
        Look saved;
        Look look;
        string editedColor;
        bool loading;

        public MainWindow(string settingsPath)
        {
            InitializeComponent();
            Chrome.MatchTitleBar(this);
            BuildCursorButtons();
            BuildSwatches();
            Picker.Changed += Picker_Changed;
            ThemeList.ItemsSource = themes;

            TargetBox.ItemsSource = Target.FindAll(settingsPath);
            TargetBox.SelectedIndex = 0;
            LoadFonts();
        }

        async void LoadFonts()
        {
            installedFonts = await Task.Run(() => MonoFonts.Installed());
            FillFontBox();
        }

        string ProfileId
        {
            get { return ProfileBox.SelectedItem == null ? null : ((Profile)ProfileBox.SelectedItem).Id; }
        }

        void Target_Changed(object sender, SelectionChangedEventArgs e)
        {
            target = (Target)TargetBox.SelectedItem;
            Status.Text = "";
            Guard(() =>
            {
                loading = true;
                ProfileBox.ItemsSource = target.Profiles();
                ProfileBox.SelectedIndex = 0;
                LoadLook();
            });
        }

        void Profile_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (loading) return;
            Status.Text = "";
            Guard(LoadLook);
        }

        void LoadLook()
        {
            saved = target.Read(ProfileId);
            look = saved.Clone();

            List<ColorScheme> own = target.OwnSchemes();
            IEnumerable<ColorScheme> all = own.Concat(ColorScheme.Presets.Where(p => own.All(o => o.Name != p.Name)));

            loading = true;
            themes.Clear();
            foreach (ColorScheme scheme in all) themes.Add(new ThemeCard(scheme));
            ShowControls();
            loading = false;

            SelectTheme();
            Refresh();
        }

        /// <summary>Selects the current theme in the list and adds it if it isn't there.</summary>
        void SelectTheme()
        {
            loading = true;
            ThemeCard card = themes.FirstOrDefault(t => t.Name == look.Scheme.Name);
            if (card == null || !card.Scheme.SameColors(look.Scheme))
            {
                int index = card == null ? 0 : themes.IndexOf(card);
                if (card != null) themes.RemoveAt(index);
                card = new ThemeCard(look.Scheme);
                themes.Insert(index, card);
            }
            ThemeList.SelectedItem = card;
            ThemeList.ScrollIntoView(card);
            loading = false;
        }

        void ShowControls()
        {
            FillFontBox();
            SizeSlider.Value = look.FontSize;
            OpacitySlider.Value = look.Opacity;
            PaddingSlider.Value = look.Padding;
            ImageSlider.Value = look.ImageOpacity;
            BlurBox.IsChecked = look.Blur;
            RetroBox.IsChecked = look.Retro;
            foreach (RadioButton button in CursorRow.Children) button.IsChecked = (string)button.Tag == look.Cursor;

            PaddingRow.Visibility = Visible(Part.Padding);
            EffectsRow.Visibility = Visible(Part.Blur);
            ImageRow.Visibility = Visible(Part.Image);
        }

        void FillFontBox()
        {
            if (look == null) return;
            IEnumerable<string> fonts = installedFonts;
            if (target is WindowsTerminal) fonts = fonts.Concat(BundledFonts);

            bool before = loading;
            loading = true;
            FontBox.ItemsSource = fonts.Concat(new[] { look.FontFace }).Distinct().OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
            FontBox.SelectedItem = look.FontFace;
            loading = before;
        }

        Visibility Visible(Part part)
        {
            return target.Supports.HasFlag(part) ? Visibility.Visible : Visibility.Collapsed;
        }

        void Refresh()
        {
            Preview.Show(look, target is ClassicConsole || ProfileId == null ? "Windows PowerShell" : ((Profile)ProfileBox.SelectedItem).Name, target is ClassicConsole);

            SizeText.Text = look.FontSize + " pt";
            OpacityText.Text = look.Opacity + "%";
            PaddingText.Text = look.Padding + " px";
            ImageText.Text = look.ImageOpacity + "%";
            ImageButton.Content = look.Image == "" ? "Background image..." : Path.GetFileName(look.Image);
            ImageButton.ToolTip = look.Image == "" ? null : look.Image;
            ImageClear.Visibility = look.Image == "" ? Visibility.Collapsed : Visibility.Visible;
            ImageOpacityRow.Visibility = look.Image == "" ? Visibility.Hidden : Visibility.Visible;

            foreach (var pair in swatches)
            {
                pair.Value.Background = new SolidColorBrush(look.Scheme[pair.Key]);
                pair.Value.ToolTip = Label(pair.Key) + "  " + ColorScheme.ToHex(look.Scheme[pair.Key]);
            }

            ApplyButton.IsEnabled = look.Diff(saved) != Part.None;
            UndoButton.IsEnabled = backups.CanUndo(target);
        }

        void Edited()
        {
            Status.Text = "";
            Refresh();
        }

        void Theme_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (loading || ThemeList.SelectedItem == null) return;
            look.Scheme = ((ThemeCard)ThemeList.SelectedItem).Scheme;
            Edited();
        }

        void Font_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (loading || FontBox.SelectedItem == null) return;
            look.FontFace = (string)FontBox.SelectedItem;
            Edited();
        }

        void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (loading || look == null) return;
            if (sender == SizeSlider) look.FontSize = SizeSlider.Value;
            if (sender == OpacitySlider) look.Opacity = (int)OpacitySlider.Value;
            if (sender == PaddingSlider) look.Padding = (int)PaddingSlider.Value;
            if (sender == ImageSlider) look.ImageOpacity = (int)ImageSlider.Value;
            Edited();
        }

        void Check_Changed(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            look.Blur = BlurBox.IsChecked == true;
            look.Retro = RetroBox.IsChecked == true;
            Edited();
        }

        void Image_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp" };
            if (dialog.ShowDialog(this) != true) return;

            // Full strength makes text hard to read on most pictures.
            if (look.Image == "" && look.ImageOpacity == 100) ImageSlider.Value = 30;
            look.Image = dialog.FileName;
            Edited();
        }

        void ImageClear_Click(object sender, RoutedEventArgs e)
        {
            look.Image = "";
            ImageSlider.Value = saved.Image == "" ? saved.ImageOpacity : look.ImageOpacity;
            Edited();
        }

        void Swatch_Click(object sender, RoutedEventArgs e)
        {
            editedColor = (string)((Button)sender).Tag;
            PickerPopup.PlacementTarget = (Button)sender;
            PickerPopup.IsOpen = true;
            Picker.Open(Label(editedColor), look.Scheme[editedColor]);
        }

        void Picker_Changed(Color color)
        {
            if (look.Scheme[editedColor] == color) return;
            look.Scheme = look.Scheme.With(editedColor, color);
            SelectTheme();
            Edited();
        }

        void Apply_Click(object sender, RoutedEventArgs e)
        {
            Guard(() =>
            {
                backups.Save(target);
                target.Apply(look, look.Diff(saved), ProfileId);
                LoadLook();
                Status.Text = target.AppliedMessage;
            });
        }

        void Undo_Click(object sender, RoutedEventArgs e)
        {
            Guard(() =>
            {
                backups.Undo(target);
                LoadLook();
                Status.Text = "Back to how it was before.";
            });
        }

        // Reading and writing can fail for reasons only the user can fix: a typo in a
        // hand-edited file, a locked file, missing rights. Show it and keep running.
        void Guard(Action action)
        {
            bool ok = false;
            try
            {
                action();
                ok = true;
            }
            catch (Exception e)
            {
                if (!(e is FormatException || e is IOException || e is UnauthorizedAccessException ||
                      e is InvalidOperationException || e is NotSupportedException)) throw;
                Status.Text = e.Message;
                ApplyButton.IsEnabled = false;
                UndoButton.IsEnabled = backups.CanUndo(target);
            }
            loading = false;
            ThemeList.IsEnabled = Options.IsEnabled = Swatches.IsEnabled = ok;
        }

        void BuildCursorButtons()
        {
            for (int i = 0; i < CursorNames.GetLength(0); i++)
            {
                string shape = CursorNames[i, 0];
                var button = new RadioButton
                {
                    Tag = shape,
                    ToolTip = CursorNames[i, 1],
                    Style = (Style)Resources["CursorButton"],
                    Content = CursorShapes.Draw(shape, (Brush)FindResource("Text"), 9, 18)
                };
                AutomationProperties.SetName(button, CursorNames[i, 1]);
                button.Checked += delegate
                {
                    if (loading) return;
                    look.Cursor = shape;
                    Edited();
                };
                CursorRow.Children.Add(button);
            }
        }

        void BuildSwatches()
        {
            foreach (string key in ColorScheme.Keys.Where(k => k != "selectionBackground"))
            {
                var button = new Button { Tag = key, Style = (Style)Resources["Swatch"] };
                AutomationProperties.SetName(button, Label(key));
                button.Click += Swatch_Click;
                swatches[key] = button;
                (ColorScheme.Ansi.Contains(key) ? AnsiSwatches : BaseSwatches).Children.Add(button);
            }
        }

        // "brightRed" becomes "Bright red"
        static string Label(string key)
        {
            if (key == "cursorColor") return "Cursor";
            string words = string.Concat(key.Select(c => char.IsUpper(c) ? " " + char.ToLower(c) : c.ToString()));
            return char.ToUpper(words[0]) + words.Substring(1);
        }
    }
}
