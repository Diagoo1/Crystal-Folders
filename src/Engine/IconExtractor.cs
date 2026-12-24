using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace CrystalFolders.Engine
{
    /// <summary>Reads the icons inside programs and libraries. The file is only read, none of it runs.</summary>
    public static class IconExtractor
    {
        public static readonly string[] Types = { ".exe", ".dll", ".icl", ".ocx", ".cpl", ".scr", ".mun" };
        public static bool Handles(string path) => Types.Contains(Path.GetExtension(path).ToLowerInvariant());

        /// <summary>Every icon as an .ico with all its sizes, in the order of the file. Throws an IOException if the file cannot be read.</summary>
        public static List<byte[]> Read(string file)
        {
            var icons = ReadFrom(file);
            if (icons.Count > 0) return icons;
            // Windows 10 and 11 keep the icons of their own libraries in a file beside them
            var beside = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemResources", Path.GetFileName(file) + ".mun");
            return File.Exists(beside) ? ReadFrom(beside) : icons;
        }

        /// <summary>One of them, as a desktop.ini names it: from 0 on by its place, below 0 by its number in the file. Null if it is not there.</summary>
        public static byte[]? Read(string file, int number)
        {
            if (number >= 0) return Read(file) is var all && number < all.Count ? all[number] : null;
            var beside = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemResources", Path.GetFileName(file) + ".mun");
            foreach (var place in new[] { file, beside }.Where(File.Exists))
            {
                var module = LoadLibraryEx(place, IntPtr.Zero, 0x22);
                if (module == IntPtr.Zero) continue;
                try { if (Resource(module, (IntPtr)(-(long)number), 14) is { } group && Join(group, id => Resource(module, (IntPtr)id, 3)) is { } icon) return icon; }
                finally { FreeLibrary(module); }
            }
            return null;
        }

        private static List<byte[]> ReadFrom(string file)
        {
            var module = LoadLibraryEx(file, IntPtr.Zero, 0x22); // AS_DATAFILE, AS_IMAGE_RESOURCE
            if (module == IntPtr.Zero) throw new IOException(new Win32Exception().Message);
            try
            {
                var icons = new List<byte[]>();
                EnumResourceNames(module, (IntPtr)14, (_, _, name, _) => // GROUP_ICON
                {
                    if (Resource(module, name, 14) is { } group && Join(group, id => Resource(module, (IntPtr)id, 3)) is { } icon) icons.Add(icon);
                    return true;
                }, IntPtr.Zero);
                return icons;
            }
            finally { FreeLibrary(module); }
        }

        // The group is the head of an .ico, but with the number of each picture in place of its position
        private static byte[]? Join(byte[] group, Func<ushort, byte[]?> picture)
        {
            if (group.Length < 6) return null;
            var parts = new List<KeyValuePair<int, byte[]>>();
            for (var at = 6; at + 14 <= group.Length && parts.Count < BitConverter.ToUInt16(group, 4); at += 14)
                if (picture(BitConverter.ToUInt16(group, at + 12)) is { Length: > 0 } data) parts.Add(new KeyValuePair<int, byte[]>(at, data));
            if (parts.Count == 0) return null;
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write((short)0); w.Write((short)1); w.Write((short)parts.Count);
            var offset = 6 + 16 * parts.Count;
            foreach (var part in parts)
            {
                w.Write(group, part.Key, 8);
                w.Write(part.Value.Length); w.Write(offset);
                offset += part.Value.Length;
            }
            foreach (var part in parts) w.Write(part.Value);
            return stream.ToArray();
        }

        private static byte[]? Resource(IntPtr module, IntPtr name, int type)
        {
            var found = FindResource(module, name, (IntPtr)type);
            if (found == IntPtr.Zero) return null;
            var size = (int)SizeofResource(module, found);
            var data = LockResource(LoadResource(module, found));
            if (data == IntPtr.Zero || size <= 0) return null;
            var bytes = new byte[size];
            Marshal.Copy(data, bytes, 0, size);
            return bytes;
        }

        private delegate bool EachName(IntPtr module, IntPtr type, IntPtr name, IntPtr extra);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
        [DllImport("kernel32.dll")] private static extern bool FreeLibrary(IntPtr module);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumResourceNames(IntPtr module, IntPtr type, EachName each, IntPtr extra);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindResource(IntPtr module, IntPtr name, IntPtr type);
        [DllImport("kernel32.dll")] private static extern IntPtr LoadResource(IntPtr module, IntPtr resource);
        [DllImport("kernel32.dll")] private static extern IntPtr LockResource(IntPtr data);
        [DllImport("kernel32.dll")] private static extern uint SizeofResource(IntPtr module, IntPtr resource);
    }
}
