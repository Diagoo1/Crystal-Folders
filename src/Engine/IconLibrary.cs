using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CrystalFolders.Engine
{
    /// <summary>The user's own icons: copies in one folder, so they stay when the original is moved or deleted.</summary>
    public class IconLibrary
    {
        public IconLibrary(string dataFolder) { Folder = Path.Combine(dataFolder, "Library"); }
        public string Folder { get; }

        /// <summary>Newest first.</summary>
        public List<string> List() => !Directory.Exists(Folder) ? new List<string>()
            : new DirectoryInfo(Folder).GetFiles("*.ico").OrderByDescending(f => f.CreationTimeUtc).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).Select(f => f.FullName).ToList();

        /// <summary>Gives the path in the library. The same icon is not stored twice.</summary>
        public string Add(string name, byte[] icon)
        {
            Directory.CreateDirectory(Folder);
            foreach (var file in new DirectoryInfo(Folder).GetFiles("*.ico"))
                if (file.Length == icon.Length && File.ReadAllBytes(file.FullName).SequenceEqual(icon)) return file.FullName;
            var path = FreeName(Folder, name);
            File.WriteAllBytes(path, icon);
            return path;
        }

        public void Remove(string path)
        {
            if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(Folder), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Not in the library: " + path);
            File.Delete(path);
        }

        /// <summary>A path for a new .ico that does not replace a file.</summary>
        public static string FreeName(string folder, string name)
        {
            name = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.');
            if (name == "") name = "Icon";
            if (name.Length > 80) name = name.Substring(0, 80).Trim();
            var path = Path.Combine(folder, name + ".ico");
            for (var i = 2; File.Exists(path); i++) path = Path.Combine(folder, $"{name} ({i}).ico");
            return path;
        }
    }
}
