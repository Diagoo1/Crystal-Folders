using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace CrystalFolders.Engine
{
    /// <summary>
    /// The icon and the name of a whole drive. One that is carried around has them in a file of its own, so that every computer shows them.
    /// For the others Windows keeps them for this user: nothing is written on the drive, and no administrator is needed.
    /// </summary>
    public static class Drives
    {
        internal static string Classes = @"Software\Classes";
        internal static Func<string, bool> Travels = IsCarried;
        private static string KeyOf(string root) => Classes + @"\Applications\Explorer.exe\Drives\" + char.ToUpperInvariant(root[0]);

        /// <summary>"D:\", and nothing inside it.</summary>
        public static bool Is(string path) => path.Length is 2 or 3 && char.IsLetter(path[0]) && path[1] == ':' && (path.Length == 2 || path[2] == '\\');

        /// <summary>Discs cannot be changed.</summary>
        public static bool CanChange(string root) { try { return new DriveInfo(root.Substring(0, 1)).DriveType != DriveType.CDRom; } catch (ArgumentException) { return false; } }

        /// <summary>Those with something in them.</summary>
        public static List<string> All() => DriveInfo.GetDrives().Where(d => d.DriveType != DriveType.CDRom && d.IsReady).Select(d => d.Name).ToList();

        // ---- What Windows keeps, written like the file on the others ----

        public static byte[]? Read(string root)
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyOf(root));
            string? Value(string name) { using var part = key?.OpenSubKey(name); return part?.GetValue("") as string; }
            return Text(Value("DefaultIcon"), Value("DefaultLabel"));
        }

        public static void Write(string root, byte[]? ini)
        {
            var now = DesktopIni.Parse(ini, true);
            void Put(string name, string? value)
            {
                if (string.IsNullOrEmpty(value)) { Registry.CurrentUser.DeleteSubKeyTree(KeyOf(root) + "\\" + name, false); return; }
                using var key = Registry.CurrentUser.CreateSubKey(KeyOf(root) + "\\" + name);
                key.SetValue("", value);
            }
            Put("DefaultIcon", now.IconResource);
            Put("DefaultLabel", now.Note);
            // Nothing is left behind, not even an empty key
            for (var path = KeyOf(root); path.Length > Classes.Length + @"\Applications".Length; path = path.Substring(0, path.LastIndexOf('\\')))
            {
                using (var key = Registry.CurrentUser.OpenSubKey(path)) if (key != null && (key.SubKeyCount > 0 || key.ValueCount > 0)) break;
                Registry.CurrentUser.DeleteSubKey(path, false);
            }
        }

        /// <summary>As <see cref="Read"/> will give it back.</summary>
        public static byte[]? AsRead(byte[]? ini) => DesktopIni.Parse(ini, true) is var now ? Text(now.IconResource, now.Note) : null;

        private static byte[]? Text(string? icon, string? label) => string.IsNullOrEmpty(icon) && string.IsNullOrEmpty(label) ? null
            : Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("[autorun]\r\n" + (string.IsNullOrEmpty(icon) ? "" : "icon=" + icon + "\r\n") + (string.IsNullOrEmpty(label) ? "" : "label=" + label + "\r\n"))).ToArray();

        // ---- Is it carried from one computer to another? ----

        private static bool IsCarried(string root)
        {
            var type = new DriveInfo(root.Substring(0, 1)).DriveType;
            if (type != DriveType.Fixed) return type == DriveType.Removable;
            // Large disks at a USB port call themselves fixed
            using var drive = CreateFile(@"\\.\" + root[0] + ":", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (drive.IsInvalid) return false;
            var query = new byte[12]; // StorageDeviceProperty, PropertyStandardQuery
            var about = new byte[1024];
            if (!DeviceIoControl(drive, 0x2D1400, query, query.Length, about, about.Length, out var length, IntPtr.Zero) || length < 32) return false;
            return BitConverter.ToInt32(about, 28) is 4 or 7 or 12 or 13; // 1394, USB, SD, MMC
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int length, IntPtr overlapped);
    }
}
