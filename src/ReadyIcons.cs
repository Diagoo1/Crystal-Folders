using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using CrystalFolders.Engine;

namespace CrystalFolders
{
    public enum ReadyStyle { Glass, Tile, Neon, Card }

    /// <summary>Icons that come with the program. Drawn from shapes and symbols, so they take no space and are sharp at every size.</summary>
    public static class ReadyIcons
    {
        public class Topic
        {
            public Topic(string symbol, string color) { Symbol = Looks.FindSymbol(symbol)!; Color = Looks.FindColor(color)!.Color; }
            public Choice Symbol { get; }
            public Color Color { get; }
        }

        public static readonly Topic[] Topics =
        {
            new("Document", "Blue"), new("Image", "Teal"), new("Music", "Pink"), new("Video", "Red"), new("Download", "Green"), new("Work", "Brown"), new("Games", "Purple"),
            new("Code", "Indigo"), new("Book", "Orange"), new("Study", "Cyan"), new("Home", "Amber"), new("People", "Blue"), new("Heart", "Red"), new("Star", "Amber"),
            new("Money", "Green"), new("Cart", "Orange"), new("Travel", "Cyan"), new("Camera", "Black"), new("Food", "Red"), new("Health", "Pink"), new("Shield", "Indigo"),
            new("Archive", "Brown"), new("Cloud", "Blue"), new("Tools", "Grey"), new("Rocket", "Purple"), new("Paint", "Pink"), new("Plant", "Lime"), new("Settings", "Grey"),
        };

        public static ImageSource Picture(ReadyStyle style, Topic topic, int size) => Pictures.Render(size, dc => Draw(dc, size, style, topic));
        public static byte[] Create(ReadyStyle style, Topic topic) => IconFile.Create(Pictures.Sizes.Select(size => Pictures.Frame(size, dc => Draw(dc, size, style, topic))).ToArray());

        private static readonly Geometry FolderBack = Geometry.Parse("M17,14 H37 C40,14 42,15 44,17 L49,22 H83 C88,22 91,25 91,30 V70 H9 V22 C9,17 12,14 17,14 Z");

        // On a 100 x 100 field
        private static void Draw(DrawingContext dc, double size, ReadyStyle style, Topic topic)
        {
            var c = topic.Color;
            Color light = FolderArt.Mix(c, Colors.White, 0.35), dark = FolderArt.Mix(c, Colors.Black, 0.28);
            var small = size <= 32;
            dc.PushTransform(new ScaleTransform(size / 100, size / 100));
            switch (style)
            {
                case ReadyStyle.Tile:
                    dc.DrawRoundedRectangle(Down(light, FolderArt.Mix(c, Colors.Black, 0.12)), null, new Rect(6, 6, 88, 88), 22, 22);
                    dc.DrawRoundedRectangle(null, new Pen(Down(Color.FromArgb(0xB0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), 1.6), new Rect(6.8, 6.8, 86.4, 86.4), 21.2, 21.2);
                    if (!small) Symbol(dc, topic.Symbol, 52, 50, 53, new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)));
                    Symbol(dc, topic.Symbol, small ? 64 : 52, 50, 50, Brushes.White);
                    break;
                case ReadyStyle.Neon:
                    var bright = FolderArt.Mix(c, Colors.White, 0.45);
                    dc.DrawRoundedRectangle(Down(Color.FromRgb(0x2A, 0x2F, 0x3C), Color.FromRgb(0x12, 0x15, 0x1D)), null, new Rect(6, 6, 88, 88), 22, 22);
                    foreach (var (width, strength) in new[] { (9.0, 0x22), (5.0, 0x44), (2.0, 0xFF) })
                        dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)strength, bright.R, bright.G, bright.B)), width), new Rect(12, 12, 76, 76), 17, 17);
                    if (!small) dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0x90, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)), null, new Point(50, 50), 34, 34);
                    Symbol(dc, topic.Symbol, small ? 56 : 44, 50, 50, new SolidColorBrush(bright));
                    break;
                case ReadyStyle.Card:
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)), null, new Rect(6, 8, 88, 88), 22, 22);
                    dc.DrawRoundedRectangle(Down(Colors.White, Color.FromRgb(0xE8, 0xEC, 0xF2)), null, new Rect(6, 5, 88, 88), 22, 22);
                    Symbol(dc, topic.Symbol, small ? 66 : 54, 50, 49, Down(FolderArt.Mix(c, Colors.White, 0.12), dark));
                    break;
                default:
                    dc.DrawGeometry(Down(c, dark), null, FolderBack);
                    if (!small) dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x70, 255, 255, 255)), null, new Point(72, 38), 13, 13);
                    // The front is frosted: what is behind it shines through
                    dc.DrawRoundedRectangle(Down(Color.FromArgb(0xEA, light.R, light.G, light.B), Color.FromArgb(0xF4, c.R, c.G, c.B)), null, new Rect(9, 33, 82, 53), 11, 11);
                    dc.DrawRoundedRectangle(null, new Pen(Down(Color.FromArgb(0xD0, 255, 255, 255), Color.FromArgb(0x20, 255, 255, 255)), 1.4), new Rect(9.7, 33.7, 80.6, 51.6), 10.3, 10.3);
                    Symbol(dc, topic.Symbol, small ? 46 : 36, 50, 59.5, Brushes.White);
                    break;
            }
            dc.Pop();
        }

        private static void Symbol(DrawingContext dc, Choice symbol, double size, double x, double y, Brush ink)
        {
            var text = new FormattedText(symbol.Glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(symbol.Font!, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, ink, 1);
            dc.DrawText(text, new Point(x - text.Width / 2, y - text.Height / 2));
        }

        private static Brush Down(Color top, Color bottom) => new LinearGradientBrush(top, bottom, 90);
    }
}
