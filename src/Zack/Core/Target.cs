using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Zack
{
    class Profile
    {
        /// <summary>Null means every profile.</summary>
        public string Id { get; set; }
        public string Name { get; set; }
    }

    /// <summary>A terminal whose look can be read and changed.</summary>
    abstract class Target
    {
        public string Id { get; protected set; }
        public string Name { get; protected set; }
        public Part Supports { get; protected set; }
        public string AppliedMessage { get; protected set; }

        public abstract List<Profile> Profiles();
        public abstract List<ColorScheme> OwnSchemes();
        public abstract Look Read(string profileId);
        public abstract void Apply(Look look, Part changes, string profileId);

        /// <summary>The full current state as text, good enough for Restore to bring it back.</summary>
        public abstract string Snapshot();
        public abstract void Restore(string snapshot);

        public static List<Target> FindAll(string settingsPath)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string packages = Path.Combine(local, "Packages");
            var found = new List<Target>();

            if (settingsPath != null)
                found.Add(new WindowsTerminal(IdFor(settingsPath), Path.GetFileName(settingsPath), Path.GetFullPath(settingsPath)));

            AddTerminal(found, "terminal", "Windows Terminal", Path.Combine(packages, @"Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState"));
            AddTerminal(found, "terminal-preview", "Windows Terminal Preview", Path.Combine(packages, @"Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState"));
            AddTerminal(found, "terminal-canary", "Windows Terminal Canary", Path.Combine(packages, @"Microsoft.WindowsTerminalCanary_8wekyb3d8bbwe\LocalState"));
            AddTerminal(found, "terminal-unpackaged", "Windows Terminal (unpackaged)", Path.Combine(local, @"Microsoft\Windows Terminal"));

            found.Add(new ClassicConsole("Console"));
            return found;
        }

        static void AddTerminal(List<Target> found, string id, string name, string folder)
        {
            if (Directory.Exists(folder))
                found.Add(new WindowsTerminal(id, name, Path.Combine(folder, "settings.json")));
        }

        // Keeps the undo history of two portable installs apart.
        static string IdFor(string settingsPath)
        {
            using (var md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(settingsPath).ToLowerInvariant()));
                return "custom-" + BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
