using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Zack
{
    /// <summary>One file per apply. Undo restores the newest one and removes it, so it can be repeated.</summary>
    class Backups
    {
        readonly string folder;

        public Backups(string folder)
        {
            this.folder = folder;
        }

        public static string DefaultFolder
        {
            get
            {
                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(roaming, "Zack", "backups");
            }
        }

        public void Save(Target target)
        {
            Directory.CreateDirectory(folder);
            string name = target.Id + "_" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".json";
            File.WriteAllText(Path.Combine(folder, name), target.Snapshot(), new UTF8Encoding(false));
        }

        public bool CanUndo(Target target)
        {
            return Newest(target) != null;
        }

        public void Undo(Target target)
        {
            string file = Newest(target);
            if (file == null) return;
            target.Restore(File.ReadAllText(file));
            File.Delete(file);
        }

        string Newest(Target target)
        {
            if (!Directory.Exists(folder)) return null;
            return Directory.GetFiles(folder, target.Id + "_*.json").OrderBy(f => f, StringComparer.Ordinal).LastOrDefault();
        }
    }
}
