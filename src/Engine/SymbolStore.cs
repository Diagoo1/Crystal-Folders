using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CrystalFolders.Engine
{
    /// <summary>The user's own symbols: a folder for every group, a .png for every symbol. The files can also be put there by hand.</summary>
    public class SymbolStore
    {
        public SymbolStore(string dataFolder) { Folder = Path.Combine(dataFolder, "Symbols"); }
        public string Folder { get; }

        /// <summary>Paths, by name.</summary>
        public List<string> Groups() => !Directory.Exists(Folder) ? new List<string>()
            : Directory.GetDirectories(Folder).OrderBy(d => d, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>In the order they were added.</summary>
        public List<string> Symbols(string group) => !Directory.Exists(group) ? new List<string>()
            : new DirectoryInfo(group).GetFiles("*.png").OrderBy(f => f.CreationTimeUtc).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).Select(f => f.FullName).ToList();

        /// <summary>Gives the path of the group; one with this name is used again.</summary>
        public string AddGroup(string name)
        {
            var path = Path.Combine(Folder, Clean(name, "Symbols"));
            Directory.CreateDirectory(path);
            return path;
        }

        /// <summary>Gives the path in the group. The same picture is not stored twice.</summary>
        public string Add(string group, string name, byte[] png)
        {
            Mine(group);
            Directory.CreateDirectory(group);
            foreach (var file in new DirectoryInfo(group).GetFiles("*.png"))
                if (file.Length == png.Length && File.ReadAllBytes(file.FullName).SequenceEqual(png)) return file.FullName;
            name = Clean(name, "Symbol");
            var path = Path.Combine(group, name + ".png");
            for (var i = 2; File.Exists(path); i++) path = Path.Combine(group, $"{name} ({i}).png");
            File.WriteAllBytes(path, png);
            return path;
        }

        /// <summary>A symbol as the settings remember it, and back. Null if it is gone or lies elsewhere.</summary>
        public string NameOf(string path) => Path.Combine(Path.GetFileName(Path.GetDirectoryName(path)!), Path.GetFileName(path));
        public string? Find(string name)
        {
            if (name.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
            var path = Path.GetFullPath(Path.Combine(Folder, name));
            return IsMine(path) && File.Exists(path) ? path : null;
        }

        /// <summary>Throws for anything that is not in the store: nothing else is ever deleted.</summary>
        public void Mine(string path) { if (!IsMine(path)) throw new ArgumentException("Not among the symbols: " + path); }
        private bool IsMine(string path) => Path.GetFullPath(path).StartsWith(Path.GetFullPath(Folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private static string Clean(string name, string other)
        {
            name = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.');
            if (name.Length > 60) name = name.Substring(0, 60).Trim();
            return name == "" ? other : name;
        }
    }
}
