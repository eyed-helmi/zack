using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Win32;

namespace Zack.Setup
{
    /// <summary>Installs for the current user only, so Windows never has to ask for admin rights.</summary>
    static class Installer
    {
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Zack";

        static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Zack");

        static readonly string StartMenuLink = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Zack.lnk");

        static readonly string DesktopLink = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Zack.lnk");

        static readonly string Uninstaller = Path.Combine(Folder, "Uninstall.exe");

        public static readonly string App = Path.Combine(Folder, "Zack.exe");

        public static string Version
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); }
        }

        public static string InstalledVersion
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKey))
                    return key == null || !File.Exists(App) ? null : key.GetValue("DisplayVersion") as string;
            }
        }

        public static void Install(bool desktopLink)
        {
            CloseApp();
            Directory.CreateDirectory(Folder);

            using (Stream packed = Assembly.GetExecutingAssembly().GetManifestResourceStream("Zack.exe"))
            using (FileStream file = File.Create(App))
                packed.CopyTo(file);
            File.WriteAllBytes(Uninstaller, File.ReadAllBytes(Assembly.GetExecutingAssembly().Location));

            CreateLink(StartMenuLink);
            if (desktopLink) CreateLink(DesktopLink);

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", "Zack");
                key.SetValue("DisplayVersion", Version);
                key.SetValue("Publisher", "Zack contributors");
                key.SetValue("DisplayIcon", App);
                key.SetValue("InstallLocation", Folder);
                key.SetValue("UninstallString", "\"" + Uninstaller + "\" /uninstall");
                key.SetValue("QuietUninstallString", "\"" + Uninstaller + "\" /uninstall /silent");
                key.SetValue("EstimatedSize", (int)((new FileInfo(App).Length + new FileInfo(Uninstaller).Length) / 1024));
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
            }
        }

        public static void Uninstall()
        {
            CloseApp();

            // A running exe can't delete itself, so the last step happens from a copy in temp.
            string self = Assembly.GetExecutingAssembly().Location;
            if (string.Equals(self, Uninstaller, StringComparison.OrdinalIgnoreCase))
            {
                string copy = Path.Combine(Path.GetTempPath(), "ZackUninstall.exe");
                File.Copy(self, copy, true);
                Process.Start(new ProcessStartInfo(copy, "/uninstall /silent") { UseShellExecute = false });
                return;
            }

            File.Delete(StartMenuLink);
            File.Delete(DesktopLink);
            foreach (string file in new[] { App, Uninstaller }) DeleteWhenFree(file);
            if (Directory.Exists(Folder) && !Directory.EnumerateFileSystemEntries(Folder).Any()) Directory.Delete(Folder);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }

        static void DeleteWhenFree(string file)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(file)) File.Delete(file);
                    return;
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt == 50) throw;
                    System.Threading.Thread.Sleep(100);
                }
            }
        }

        static void CloseApp()
        {
            foreach (Process process in Process.GetProcessesByName("Zack"))
            {
                using (process)
                {
                    if (!IsInstalledApp(process)) continue;
                    process.CloseMainWindow();
                    if (!process.WaitForExit(3000)) throw new IOException("Zack is still running. Close it and try again.");
                }
            }
        }

        static bool IsInstalledApp(Process process)
        {
            try
            {
                return string.Equals(process.MainModule.FileName, App, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                // Already gone, or it belongs to another user.
                return false;
            }
        }

        static void CreateLink(string path)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(path);
            link.TargetPath = App;
            link.WorkingDirectory = Folder;
            link.Description = "Customize your terminal";
            link.Save();
        }
    }
}
