using System;
using System.IO;

namespace CrystalFolders.Engine
{
    /// <summary>The icon a folder has now, whoever gave it.</summary>
    public static class FolderIcon
    {
        /// <summary>The .ico with all its sizes, or null: the folder has none, or it cannot be found.</summary>
        public static byte[]? Read(string folder)
        {
            var ini = Customizer.IniNow(folder);
            if (ini.Icon is not { } icon) return null;
            icon = Environment.ExpandEnvironmentVariables(icon);
            if (icon.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
            var path = Path.Combine(folder, icon);
            // Only a name: in the folder itself, or in the folder of Windows
            if (!File.Exists(path)) path = Path.Combine(Environment.SystemDirectory, Path.GetFileName(icon));
            if (!File.Exists(path)) return null;
            return IconExtractor.Handles(path) ? IconExtractor.Read(path, ini.IconNumber) : File.ReadAllBytes(path);
        }
    }
}
