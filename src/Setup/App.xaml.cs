using System;
using System.Linq;
using System.Windows;

namespace Zack.Setup
{
    public partial class App : Application
    {
        // ZackSetup.exe             shows the window
        // ZackSetup.exe /silent     installs without asking anything
        // Uninstall.exe /uninstall  removes everything, /silent skips the question
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Chrome.Load(Resources);

            bool silent = e.Args.Contains("/silent");
            bool uninstall = e.Args.Contains("/uninstall");

            if (!silent && !uninstall)
            {
                new SetupWindow().Show();
                return;
            }

            int exitCode = 0;
            try
            {
                if (!uninstall) Installer.Install(false);
                else if (silent || Confirm()) Installer.Uninstall();
            }
            catch (Exception error)
            {
                exitCode = 1;
                if (!silent) MessageBox.Show(error.Message, "Zack", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            Shutdown(exitCode);
        }

        static bool Confirm()
        {
            return MessageBox.Show("Remove Zack? Your terminal keeps its current look.", "Zack",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        }
    }
}
