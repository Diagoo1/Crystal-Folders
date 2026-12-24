using System.Collections.Generic;
using System.IO;

namespace CrystalFolders.Engine
{
    /// <summary>One size of an icon: BGRA pixels from the top row down, or a finished PNG.</summary>
    public class IconFrame
    {
        public IconFrame(int size, byte[] pixels, byte[]? png = null) { Size = size; Pixels = pixels; Png = png; }
        public int Size { get; }
        public byte[] Pixels { get; }
        public byte[]? Png { get; }
    }

    public static class IconFile
    {
        /// <summary>Makes an .ico. Small sizes are plain pictures and not PNG, which every Windows reads.</summary>
        public static byte[] Create(IReadOnlyList<IconFrame> frames)
        {
            var images = new List<byte[]>();
            foreach (var frame in frames) images.Add(frame.Png ?? Bitmap(frame));
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write((short)0); w.Write((short)1); w.Write((short)frames.Count);
            var offset = 6 + 16 * frames.Count;
            for (var i = 0; i < frames.Count; i++)
            {
                var side = (byte)(frames[i].Size >= 256 ? 0 : frames[i].Size);
                w.Write(side); w.Write(side); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (var image in images) w.Write(image);
            return stream.ToArray();
        }

        private static byte[] Bitmap(IconFrame frame)
        {
            int n = frame.Size, maskRow = (n + 31) / 32 * 4;
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0);
            w.Write(n * n * 4 + maskRow * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (var y = n - 1; y >= 0; y--) w.Write(frame.Pixels, y * n * 4, n * 4);
            for (var y = n - 1; y >= 0; y--)
            {
                var row = new byte[maskRow];
                for (var x = 0; x < n; x++) if (frame.Pixels[(y * n + x) * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
                w.Write(row);
            }
            return stream.ToArray();
        }
    }
}
