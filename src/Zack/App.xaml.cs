using System;
using System.Windows;

namespace Zack
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Chrome.Load(Resources);

            // --settings <file> is for portable installs, whose settings.json can be anywhere.
            int option = Array.IndexOf(e.Args, "--settings");
            string settings = option >= 0 && option + 1 < e.Args.Length ? e.Args[option + 1] : null;

            new MainWindow(settings).Show();
        }
    }
}
