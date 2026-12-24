using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CrystalFolders
{
    /// <summary>The Windows folder window, and the icon a folder has now. Both work from Windows 7 on.</summary>
    internal static class Shell
    {
        public static IReadOnlyList<string> PickFolders(Window owner, string title, bool several = true)
        {
            var paths = new List<string>();
            var dialog = (IFileOpenDialog)new FileOpenDialog();
            try
            {
                dialog.GetOptions(out var options);
                dialog.SetOptions(options | 0x20 | 0x40 | (several ? 0x200u : 0)); // PICKFOLDERS, FORCEFILESYSTEM, ALLOWMULTISELECT
                dialog.SetTitle(title);
                if (dialog.Show(new WindowInteropHelper(owner).Handle) != 0) return paths;
                dialog.GetResults(out var items);
                items.GetCount(out var count);
                for (uint i = 0; i < count; i++)
                {
                    items.GetItemAt(i, out var item);
                    item.GetDisplayName(0x80058000, out var path); // FILESYSPATH
                    paths.Add(path);
                }
            }
            finally { Marshal.ReleaseComObject(dialog); }
            return paths;
        }

        /// <summary>"Data (D:)", as Windows shows it.</summary>
        public static string DisplayName(string path)
        {
            var info = new SHFILEINFO();
            return SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), 0x200) != IntPtr.Zero && info.szDisplayName is { Length: > 0 } name ? name : path;
        }

        public static ImageSource? CurrentIcon(string path)
        {
            var info = new SHFILEINFO();
            if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), 0x100) == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            try
            {
                var image = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally { DestroyIcon(info.hIcon); }
        }

        /// <summary>The icon in the size asked for, as an Explorer window shows it.</summary>
        public static ImageSource? LargeIcon(string path, int size) => Picture(path, size, 0x4); // ICONONLY
        /// <summary>What Windows shows for a film or a song, or null if it has only the icon of the program.</summary>
        public static BitmapSource? Thumbnail(string path, int size) => Picture(path, size, 0x8); // THUMBNAILONLY

        private static BitmapSource? Picture(string path, int size, int flags)
        {
            object? item = null;
            var picture = IntPtr.Zero;
            try
            {
                var type = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref type, out item) != 0 || item == null) return null;
                if (((IShellItemImageFactory)item).GetImage(new SIZE { cx = size, cy = size }, flags, out picture) != 0) return null;
                var info = new BITMAP();
                if (GetObject(picture, Marshal.SizeOf(info), ref info) == 0 || info.bmBits == IntPtr.Zero || info.bmBitsPixel != 32) return null;
                var stride = info.bmWidthBytes;
                var pixels = new byte[stride * info.bmHeight];
                Marshal.Copy(info.bmBits, pixels, 0, pixels.Length);
                BitmapSource image = BitmapSource.Create(info.bmWidth, info.bmHeight, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
                image = new TransformedBitmap(image, new ScaleTransform(1, -1)); // kept from the bottom up
                image.Freeze();
                return image;
            }
            catch (COMException) { return null; }
            finally
            {
                if (picture != IntPtr.Zero) DeleteObject(picture);
                if (item != null) Marshal.ReleaseComObject(item);
            }
        }

        /// <summary>What a shortcut points to, or the path itself.</summary>
        public static string Target(string path)
        {
            if (!System.IO.Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase)) return path;
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
                string target = shell.CreateShortcut(path).TargetPath;
                return target == "" ? path : target;
            }
            catch (Exception e) when (e is COMException || e is ArgumentException || e is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return path; }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object? item);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
        [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] private static extern int GetObject(IntPtr thing, int size, ref BITMAP info);
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] private struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public short bmPlanes, bmBitsPixel; public IntPtr bmBits; }
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr picture); }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon; public int iIcon; public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialog { }

        // The order of the methods is the interface: unused ones must stay
        [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint count, IntPtr types);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetResult(out IShellItem item);
            void AddPlace(IShellItem item, int place);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
            void Close(int result);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filter);
            void GetResults(out IShellItemArray items);
            void GetSelectedItems(out IShellItemArray items);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid type, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
            void GetAttributes(uint mask, out uint attributes);
            void Compare(IShellItem other, uint hint, out int order);
        }

        [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemArray
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid type, out IntPtr result);
            void GetPropertyStore(int flags, ref Guid type, out IntPtr store);
            void GetPropertyDescriptionList(IntPtr key, ref Guid type, out IntPtr list);
            void GetAttributes(int flags, uint mask, out uint attributes);
            void GetCount(out uint count);
            void GetItemAt(uint index, out IShellItem item);
            void EnumItems(out IntPtr items);
        }

        /// <summary>Windows moves the window as if its title bar were held: also out of full size, and to the edges of the screen.</summary>
        public static void MoveWindow(IntPtr window)
        {
            ReleaseCapture();
            GetCursorPos(out var at);
            SendMessage(window, 0xA1, new IntPtr(2), new IntPtr((at.Y << 16) | (at.X & 0xFFFF)));
        }

        [StructLayout(LayoutKind.Sequential)] private struct ScreenPoint { public int X, Y; }
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out ScreenPoint point);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        /// <summary>A file or a folder. Throws if it is still there afterwards.</summary>
        public static void ToRecycleBin(string path)
        {
            var job = new FileJob { Do = 3, From = path + "\0\0", Flags = 0x40 | 0x10 | 0x4 | 0x400 }; // can be undone, without any questions or windows
            var result = SHFileOperation(ref job);
            if (result != 0 || System.IO.File.Exists(path) || System.IO.Directory.Exists(path)) throw new System.IO.IOException(path + " (" + result + ")");
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileJob { public IntPtr Window; public uint Do; public string From; public string? To; public ushort Flags; public bool Stopped; public IntPtr Names; public string? Title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHFileOperation(ref FileJob job);
    }
}
