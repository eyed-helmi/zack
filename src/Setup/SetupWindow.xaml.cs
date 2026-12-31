using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Zack.Setup
{
    public partial class SetupWindow : Window
    {
        public SetupWindow()
        {
            InitializeComponent();
            Chrome.MatchTitleBar(this);

            // An Image element would take the smallest size in the .ico and blow it up.
            var icon = BitmapDecoder.Create(new Uri("pack://application:,,,/zack.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Logo.Source = icon.Frames.OrderBy(f => f.PixelWidth).Last();

            string installed = Installer.InstalledVersion;
            VersionText.Text = "Version " + Installer.Version;
            if (installed == Installer.Version) InstallButton.Content = "Reinstall";
            else if (installed != null) InstallButton.Content = "Update from " + installed;
        }

        void Install_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Installer.Install(DesktopBox.IsChecked == true);
                Process.Start(Installer.App);
                Close();
            }
            catch (Exception error)
            {
                Status.Text = error.Message;
                Status.Visibility = Visibility.Visible;
            }
        }
    }
}
