using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace CrystalFolders.Engine
{
    /// <summary>Makes open windows show the new icons at once, without closing Explorer or emptying its cache.</summary>
    internal static class ShellRefresh
    {
        /// <param name="folders">Each changed folder with the date it had before the change.</param>
        public static void Tell(IReadOnlyDictionary<string, DateTime> folders, string dataFolder)
        {
            if (folders.Count == 0) return;
            var empty = Path.Combine(dataFolder, "Refresh");
            foreach (var drive in folders.Keys.Where(Drives.Is)) TellDrive(drive);
            var dates = folders.Where(f => !Drives.Is(f.Key)).ToDictionary(f => f.Key, f => Step(f.Key, f.Value));
            if (dates.Count == 0) return;
            Send(dates.Keys, empty);
            foreach (var parent in folders.Keys.Select(Path.GetDirectoryName).Where(p => p != null).Distinct(StringComparer.OrdinalIgnoreCase))
                SHChangeNotify(0x00001000, 0x3005, parent!, IntPtr.Zero); // UPDATEDIR

            // Empty folders are right by now. For one with something in it, an open window is still busy with the old picture and
            // takes the new one only after that (measured on Windows 11: 1.2 s). The second time is for slow computers.
            // Not a background thread: the program may be closed right away.
            new Thread(() =>
            {
                foreach (var wait in new[] { 1200, 2300 })
                {
                    Thread.Sleep(wait);
                    // Not if someone has changed the folder in the meantime: then it has a date of its own
                    foreach (var folder in dates.Keys.ToList())
                        if (Directory.GetLastWriteTimeUtc(folder) == dates[folder]) dates[folder] = Step(folder, dates[folder]);
                    Send(dates.Keys, empty);
                }
            }) { IsBackground = false, Name = "Shell refresh" }.Start();
        }

        private static void Send(IEnumerable<string> folders, string empty)
        {
            ForgetFolderSettings(empty);
            foreach (var folder in folders) SHChangeNotify(0x00002000, 0x3005, folder, IntPtr.Zero); // UPDATEITEM, PATHW | FLUSHNOWAIT
        }

        private static void TellDrive(string drive)
        {
            SHChangeNotify(0x00000020, 0x3005, drive, IntPtr.Zero); // MEDIAINSERTED: the name and the icon are read again
            SHChangeNotify(0x00002000, 0x3005, drive, IntPtr.Zero);
        }

        // Windows keeps the picture of a folder with something in it by the date of the folder. So the date has to differ from
        // the one before, but by so little that nobody sees it and folders sorted by date stay in their order.
        private static DateTime Step(string folder, DateTime before)
        {
            try
            {
                Directory.SetLastWriteTimeUtc(folder, before.AddTicks(10));
                if (Directory.GetLastWriteTimeUtc(folder) == before) Directory.SetLastWriteTimeUtc(folder, before.AddSeconds(2)); // FAT counts in steps of 2 seconds
                return Directory.GetLastWriteTimeUtc(folder);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return before; }
        }

        // Every program keeps the desktop.ini settings of the folders it has shown, and no change message makes it read them again.
        // It does so after Windows itself has written the settings of any folder. So Windows writes those of an empty folder of ours.
        private static void ForgetFolderSettings(string empty)
        {
            try
            {
                Directory.CreateDirectory(empty);
                var settings = new FolderSettings { Size = (uint)Marshal.SizeOf(typeof(FolderSettings)), Mask = 0x10, IconFile = "none.ico" }; // FCSM_ICONFILE
                SHGetSetFolderCustomSettings(ref settings, empty, 2); // FCS_FORCEWRITE
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // the icons are right, only shown later
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FolderSettings
        {
            public uint Size, Mask;
            public IntPtr ViewId;
            public string? WebViewTemplate;
            public uint WebViewTemplateLength;
            public string? WebViewTemplateVersion;
            public string? InfoTip;
            public uint InfoTipLength;
            public IntPtr ClassId;
            public uint Flags;
            public string? IconFile;
            public uint IconFileLength;
            public int IconIndex;
            public string? Logo;
            public uint LogoLength;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHGetSetFolderCustomSettings(ref FolderSettings settings, string path, uint readWrite);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern void SHChangeNotify(int what, uint flags, string path, IntPtr other);
    }
}
