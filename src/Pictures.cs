using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CrystalFolders.Engine;

namespace CrystalFolders
{
    public enum IconShape { Square, Rounded, Circle }

    /// <summary>Reads pictures and icons, and makes an .ico from a picture.</summary>
    public static class Pictures
    {
        public static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        public static readonly string[] Types = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };
        private const int Largest = 1024; // enough for 256, and a photo of 50 megapixels does not fill the memory

        /// <summary>A picture the right way up. Throws if it is not one: see <see cref="Unreadable"/>.</summary>
        public static BitmapSource Load(string path, int largest = Largest)
        {
            using var stream = new MemoryStream(File.ReadAllBytes(path));
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
            int w = frame.PixelWidth, h = frame.PixelHeight;
            var turn = Orientation(frame);

            stream.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (Math.Max(w, h) > largest) { if (w >= h) image.DecodePixelWidth = largest; else image.DecodePixelHeight = largest; }
            image.StreamSource = stream;
            image.EndInit();

            BitmapSource result = image;
            if (turn != Matrix.Identity) result = new CachedBitmap(new TransformedBitmap(image, new MatrixTransform(turn)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            result.Freeze();
            return result;
        }

        // Phones store photos lying down, with a note how to turn them
        private static Matrix Orientation(BitmapFrame frame)
        {
            try
            {
                if (frame.Metadata is BitmapMetadata data)
                    foreach (var query in new[] { "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" })
                        if (data.ContainsQuery(query) && data.GetQuery(query) is ushort turn)
                            return turn switch
                            {
                                2 => new Matrix(-1, 0, 0, 1, 0, 0), 3 => new Matrix(-1, 0, 0, -1, 0, 0), 4 => new Matrix(1, 0, 0, -1, 0, 0), 5 => new Matrix(0, 1, 1, 0, 0, 0),
                                6 => new Matrix(0, 1, -1, 0, 0, 0), 7 => new Matrix(0, -1, -1, 0, 0, 0), 8 => new Matrix(0, -1, 1, 0, 0, 0), _ => Matrix.Identity,
                            };
            }
            catch (Exception e) when (Unreadable(e) || e is InvalidOperationException) { }
            return Matrix.Identity;
        }

        public static byte[] ToIcon(BitmapSource picture, bool fill, IconShape shape) => IconFile.Create(Sizes.Select(size => Frame(size, dc => Draw(dc, size, picture, fill, shape))).ToArray());

        public static BitmapSource Preview(BitmapSource picture, int size, bool fill, IconShape shape) => Render(size, dc => Draw(dc, size, picture, fill, shape));

        // Never stretched: the whole picture with clear edges, or the middle of it
        private static void Draw(DrawingContext dc, double size, BitmapSource picture, bool fill, IconShape shape)
        {
            double w = picture.PixelWidth, h = picture.PixelHeight;
            var scale = fill || shape == IconShape.Circle ? size / Math.Min(w, h) : size / Math.Max(w, h);
            var place = new Rect((size - w * scale) / 2, (size - h * scale) / 2, w * scale, h * scale);
            var seen = Rect.Intersect(place, new Rect(0, 0, size, size));
            var radius = shape == IconShape.Circle ? size / 2 : shape == IconShape.Rounded ? size * 0.18 : 0;
            dc.PushClip(new RectangleGeometry(seen, Math.Min(radius, seen.Width / 2), Math.Min(radius, seen.Height / 2)));
            dc.DrawImage(picture, place);
            dc.Pop();
        }

        /// <summary>One size of an icon, drawn anew so that small ones stay sharp.</summary>
        public static IconFrame Frame(int size, Action<DrawingContext> draw)
        {
            var plain = new FormatConvertedBitmap(Render(size, draw), PixelFormats.Bgra32, null, 0);
            var pixels = new byte[size * size * 4];
            plain.CopyPixels(new Int32Rect(0, 0, size, size), pixels, size * 4, 0);
            if (size < 256) return new IconFrame(size, pixels);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(plain));
            var stream = new MemoryStream();
            png.Save(stream);
            return new IconFrame(size, pixels, stream.ToArray());
        }

        public static BitmapSource Render(int size, Action<DrawingContext> draw)
        {
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var dc = visual.RenderOpen()) draw(dc);
            var picture = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            picture.Render(visual);
            picture.Freeze();
            return picture;
        }

        /// <summary>The picture in an .ico that suits a size best. Throws if it is not an icon.</summary>
        public static BitmapSource FromIcon(byte[] icon, int size)
        {
            if (icon.Length < 6 || icon[0] != 0 || icon[1] != 0 || icon[2] != 1 || icon[3] != 0) throw new FileFormatException();
            var frames = new IconBitmapDecoder(new MemoryStream(icon), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
            // Old icons have the same size several times, with fewer colours
            var best = frames.Where(f => f.PixelWidth >= size).OrderBy(f => f.PixelWidth).ThenByDescending(f => f.Format.BitsPerPixel).FirstOrDefault()
                ?? frames.OrderByDescending(f => f.PixelWidth).ThenByDescending(f => f.Format.BitsPerPixel).First();
            best.Freeze();
            return best;
        }

        /// <summary>Windows has some icons in which there is nothing to see.</summary>
        public static bool IsBlank(BitmapSource picture)
        {
            var plain = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[plain.PixelWidth * plain.PixelHeight * 4];
            plain.CopyPixels(pixels, plain.PixelWidth * 4, 0);
            for (var i = 3; i < pixels.Length; i += 4) if (pixels[i] != 0) return false;
            return true;
        }

        /// <summary>A shape in a single grey, black or white: a mark to be painted, not a picture to be kept.</summary>
        public static bool IsPlain(BitmapSource picture)
        {
            if (!HasClearParts(picture)) return false;
            var pixels = Pixels(picture);
            int low = 255, high = 0;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] < 200) continue;
                int b = pixels[i], g = pixels[i + 1], r = pixels[i + 2], most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b));
                if (most - least > 14) return false;
                (low, high) = (Math.Min(low, least), Math.Max(high, most));
            }
            return high - low <= 40;
        }

        /// <summary>The same shape in another colour.</summary>
        public static BitmapSource Paint(BitmapSource picture, Color color)
        {
            var pixels = Pixels(picture);
            for (var i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 1], pixels[i + 2]) = (color.B, color.G, color.R);
            var result = BitmapSource.Create(picture.PixelWidth, picture.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, picture.PixelWidth * 4);
            result.Freeze();
            return result;
        }

        /// <summary>A square .png without empty edges, so that all symbols look equally large. Throws if there is nothing to see.</summary>
        public static byte[] ToSymbol(BitmapSource picture)
        {
            var pixels = Pixels(picture);
            int w = picture.PixelWidth, h = picture.PixelHeight, left = w, top = h, right = -1, bottom = -1;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (pixels[(y * w + x) * 4 + 3] > 12) (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
            if (right < 0) throw new FileFormatException();
            var seen = new CroppedBitmap(picture, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
            return Frame(256, dc => Draw(dc, 256, seen, false, IconShape.Square)).Png!;
        }

        private static byte[] Pixels(BitmapSource picture)
        {
            var plain = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[plain.PixelWidth * plain.PixelHeight * 4];
            plain.CopyPixels(pixels, plain.PixelWidth * 4, 0);
            return pixels;
        }

        public static bool HasClearParts(BitmapSource picture)
        {
            var small = Render(32, dc => dc.DrawImage(picture, new Rect(0, 0, 32, 32)));
            var pixels = new byte[32 * 32 * 4];
            small.CopyPixels(pixels, 32 * 4, 0);
            return Enumerable.Range(0, 32 * 32).Count(i => pixels[i * 4 + 3] < 128) > 40;
        }

        public static bool Unreadable(Exception e) => e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is FileFormatException || e is ArgumentException
            || e is OverflowException || e is System.Runtime.InteropServices.COMException || e is OutOfMemoryException;
    }
}
