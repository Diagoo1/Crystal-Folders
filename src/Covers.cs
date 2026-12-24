using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;

namespace CrystalFolders
{
    /// <summary>The picture inside a folder that shows best what the folder is about.</summary>
    public static class Covers
    {
        private const int Size = 320, Tries = 4, MostFolders = 20;
        private static readonly string[] Names = { "cover", "folder", "front", "album", "poster", "albumart", "thumb" };
        private static readonly string[] Films = { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v", ".webm", ".mp3", ".m4a", ".flac", ".wma", ".aac" };

        /// <summary>A cover first, then the first picture, then what Windows shows for a film or a song; at last the same in the folders inside. Null if there is none.</summary>
        public static KeyValuePair<string, BitmapSource>? Find(string folder) => Here(folder) ?? Inside(folder).Take(MostFolders).Select(Here).FirstOrDefault(p => p != null);

        private static KeyValuePair<string, BitmapSource>? Here(string folder)
        {
            List<FileInfo> files;
            try { files = new DirectoryInfo(folder).GetFiles().Where(Ready).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return null; }
            var pictures = files.Where(f => Pictures.Types.Contains(f.Extension.ToLowerInvariant())).ToList();
            foreach (var file in pictures.Where(f => Rank(f) < Names.Length).OrderBy(Rank).Concat(pictures.Where(f => Rank(f) == Names.Length && (f.Attributes & FileAttributes.Hidden) == 0)).Take(Tries))
                try
                {
                    var picture = Pictures.Load(file.FullName, Size);
                    if (Math.Max(picture.PixelWidth, picture.PixelHeight) >= 48) return new(file.FullName, picture); // smaller ones are parts of a page
                }
                catch (Exception e) when (Pictures.Unreadable(e)) { }
            foreach (var file in files.Where(f => Films.Contains(f.Extension.ToLowerInvariant()) && (f.Attributes & FileAttributes.Hidden) == 0).Take(Tries))
                if (Shell.Thumbnail(file.FullName, 256) is { } picture) return new(file.FullName, picture);
            return null;
        }

        private static int Rank(FileInfo file)
        {
            var name = Path.GetFileNameWithoutExtension(file.Name);
            var rank = Array.FindIndex(Names, n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase));
            return rank < 0 ? Names.Length : rank;
        }

        // Reading a file that is only in the cloud would download it
        private static bool Ready(FileInfo file) => (file.Attributes & (FileAttributes.Offline | (FileAttributes)0x440000)) == 0;

        private static IEnumerable<string> Inside(string folder)
        {
            try { return new DirectoryInfo(folder).GetDirectories().Where(d => (d.Attributes & (FileAttributes.Hidden | FileAttributes.ReparsePoint)) == 0).Select(d => d.FullName).OrderBy(d => d, StringComparer.CurrentCultureIgnoreCase).ToList(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return Enumerable.Empty<string>(); }
        }
    }
}
