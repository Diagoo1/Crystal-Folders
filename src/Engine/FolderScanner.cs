using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace CrystalFolders.Engine
{
    public static class FolderScanner
    {
        /// <summary>
        /// The folders given, and with <paramref name="deep"/> everything inside them, each one once.
        /// Links to other places are not followed, and hidden folders are left alone. A drive is meant itself, never all that is on it.
        /// </summary>
        public static List<string> Collect(IEnumerable<string> roots, bool deep, CancellationToken stop = default)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var all = new List<string>();
            var waiting = new Queue<string>();
            foreach (var root in roots)
                if (seen.Add(root)) { all.Add(root); if (!Drives.Is(root)) waiting.Enqueue(root); }
            while (deep && waiting.Count > 0)
            {
                stop.ThrowIfCancellationRequested();
                foreach (var child in Children(waiting.Dequeue()))
                    if (seen.Add(child)) { all.Add(child); waiting.Enqueue(child); }
            }
            return all;
        }

        private static IEnumerable<string> Children(string folder)
        {
            var find = FindFirstFile(Path.Combine(folder, "*"), out var data);
            if (find == new IntPtr(-1)) yield break; // not allowed in, or gone
            try
            {
                do
                {
                    var attributes = (FileAttributes)data.Attributes;
                    if ((attributes & FileAttributes.Directory) == 0 || data.Name == "." || data.Name == "..") continue;
                    if ((attributes & FileAttributes.Hidden) != 0) continue;
                    // Junctions and links only: OneDrive folders also carry this attribute, with another tag
                    if ((attributes & FileAttributes.ReparsePoint) != 0 && (data.Tag == 0xA0000003 || data.Tag == 0xA000000C)) continue;
                    yield return Path.Combine(folder, data.Name);
                }
                while (FindNextFile(find, out data));
            }
            finally { FindClose(find); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindFirstFile(string path, out FindData data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool FindNextFile(IntPtr find, out FindData data);
        [DllImport("kernel32.dll")] private static extern bool FindClose(IntPtr find);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        private struct FindData
        {
            public uint Attributes;
            public long Created, Accessed, Written;
            public uint SizeHigh, SizeLow, Tag, Reserved;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }
    }
}
