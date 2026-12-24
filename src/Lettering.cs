using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace CrystalFolders
{
    /// <summary>
    /// Letters, numbers and emoji in place of a symbol. WPF draws emoji in one colour only, so their coloured layers are read
    /// from the emoji font of Windows; without one they are drawn like letters.
    /// </summary>
    public static class Lettering
    {
        public const int Most = 6;
        /// <summary>Of the letters. A symbol with this font is a text of the user.</summary>
        public static FontFamily Font { get; set; } = new("Segoe UI");
        private const double Em = 100;

        /// <summary>Without empty edges and not longer than fits.</summary>
        public static string Clean(string text) => string.Concat(Elements(string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))).Take(Most)).Trim();

        public static bool Is(FontFamily? font) => ReferenceEquals(font, Font);

        /// <summary>The text around its own middle, within this size.</summary>
        public static void Draw(DrawingContext dc, string text, Color ink, Point middle, double width, double height)
        {
            var (drawing, seen) = Make(text, ink);
            if (seen.IsEmpty || seen.Width <= 0) return;
            var scale = Math.Min(height / Math.Max(seen.Height, 62), width / seen.Width); // a small letter does not grow to a large one
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, middle.X - (seen.X + seen.Width / 2) * scale, middle.Y - (seen.Y + seen.Height / 2) * scale));
            dc.DrawDrawing(drawing);
            dc.Pop();
        }

        /// <summary>How large the text is within these limits.</summary>
        public static Size Measure(string text, double width, double height)
        {
            var seen = Make(text, Colors.Black).Seen;
            if (seen.IsEmpty || seen.Width <= 0) return new Size(0, 0);
            var scale = Math.Min(height / Math.Max(seen.Height, 62), width / seen.Width);
            return new Size(seen.Width * scale, seen.Height * scale);
        }

        /// <summary>There is nothing but emoji in it.</summary>
        public static bool IsEmoji(string text) => text != "" && Elements(text).All(e => e == " " || Emoji.Find(e) != null);

        private static (Drawing Drawing, Rect Seen) Make(string text, Color ink)
        {
            var all = new DrawingGroup();
            var arabic = text.Any(c => c >= 0x0590 && c < 0x0900);
            var parts = new List<KeyValuePair<bool, string>>(); // letters next to each other belong together
            foreach (var element in Elements(text))
            {
                var emoji = Emoji.Find(element) != null;
                if (!emoji && parts.Count > 0 && !parts[parts.Count - 1].Key) parts[parts.Count - 1] = new(false, parts[parts.Count - 1].Value + element);
                else parts.Add(new(emoji, element));
            }
            if (arabic) parts.Reverse();
            var brush = new SolidColorBrush(ink);
            brush.Freeze();
            double x = 0;
            foreach (var part in parts)
            {
                if (part.Key)
                {
                    var emoji = Emoji.Find(part.Value)!;
                    var placed = new DrawingGroup { Transform = new TranslateTransform(x, 0) };
                    placed.Children.Add(emoji.Draw(brush));
                    all.Children.Add(placed);
                    x += emoji.Width;
                    continue;
                }
                var letters = new FormattedText(part.Value, CultureInfo.InvariantCulture, arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, new Typeface(Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), Em, brush, 1);
                var width = letters.WidthIncludingTrailingWhitespace;
                all.Children.Add(new GeometryDrawing(brush, null, letters.BuildGeometry(new Point(arabic ? x + width : x, -letters.Baseline))));
                x += width;
            }
            all.Freeze();
            return (all, all.Bounds);
        }

        private static IEnumerable<string> Elements(string text)
        {
            // The parts of one emoji stand together: joined ones, marks for the colour of the skin, and the choice of the picture
            var one = new StringBuilder();
            var joined = false;
            for (var i = 0; i < text.Length; i++)
            {
                var pair = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
                var code = pair ? char.ConvertToUtf32(text[i], text[i + 1]) : text[i];
                var more = joined || code is 0x200D or 0xFE0F or 0xFE0E or 0x20E3 || code is >= 0x1F3FB and <= 0x1F3FF || (!pair && CharUnicodeInfo.GetUnicodeCategory(text[i]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark);
                if (!more && one.Length > 0) { yield return one.ToString(); one.Clear(); }
                one.Append(text[i]);
                if (pair) one.Append(text[++i]);
                joined = code == 0x200D;
            }
            if (one.Length > 0) yield return one.ToString();
        }

        /// <summary>One emoji in the colours of the font of Windows.</summary>
        private class Emoji
        {
            private static readonly object Door = new();
            private static readonly Dictionary<int, Emoji?> Known = new();
            private static bool _read;
            private static GlyphTypeface? _font;
            private static byte[] _layers = new byte[0], _colors = new byte[0];

            private readonly List<KeyValuePair<Geometry, Color?>> _parts = new();
            public double Width { get; private set; }

            public Drawing Draw(Brush ink)
            {
                var all = new DrawingGroup();
                foreach (var part in _parts)
                {
                    var brush = part.Value is { } color ? new SolidColorBrush(color) : ink;
                    if (brush.CanFreeze) brush.Freeze();
                    all.Children.Add(new GeometryDrawing(brush, null, part.Key));
                }
                all.Freeze();
                return all;
            }

            /// <summary>Of several that are joined the first one, as the font has the others only as a whole.</summary>
            public static Emoji? Find(string element)
            {
                var code = char.IsHighSurrogate(element[0]) && element.Length > 1 ? char.ConvertToUtf32(element, 0) : element[0];
                if (code < 0x203C) return null; // digits and letters
                lock (Door)
                {
                    if (Known.TryGetValue(code, out var known)) return known;
                    Emoji? found = null;
                    try { ReadFont(); found = Make(code); }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is IndexOutOfRangeException || e is NotSupportedException || e is FileFormatException) { _font = null; }
                    return Known[code] = found;
                }
            }

            private static void ReadFont()
            {
                if (_read) return;
                _read = true;
                if (!new Typeface("Segoe UI Emoji").TryGetGlyphTypeface(out var font) || !font.FamilyNames.Values.Contains("Segoe UI Emoji")) return;
                using var stream = font.GetFontStream();
                byte[] Take(long at, int length)
                {
                    stream.Position = at;
                    var bytes = new byte[length];
                    for (int got = 0, n; got < length; got += n) if ((n = stream.Read(bytes, got, length - got)) == 0) throw new EndOfStreamException();
                    return bytes;
                }
                var head = Take(0, 12);
                var tables = Take(12, Two(head, 4) * 16);
                byte[]? layers = null, colors = null;
                for (var i = 0; i < tables.Length; i += 16)
                {
                    var name = Encoding.ASCII.GetString(tables, i, 4);
                    if (name == "COLR") layers = Take(Four(tables, i + 8), Four(tables, i + 12));
                    else if (name == "CPAL") colors = Take(Four(tables, i + 8), Four(tables, i + 12));
                }
                if (layers == null || colors == null) return; // before Windows 8.1
                (_font, _layers, _colors) = (font, layers, colors);
            }

            // COLR: which shapes lie on each other. CPAL: their colours, blue first
            private static Emoji? Make(int code)
            {
                if (_font == null || !_font.CharacterToGlyphMap.TryGetValue(code, out var glyph)) return null;
                int low = 0, high = Two(_layers, 2) - 1, table = Four(_layers, 4), record = -1;
                while (low <= high)
                {
                    var middle = (low + high) / 2;
                    var here = Two(_layers, table + middle * 6);
                    if (here == glyph) { record = table + middle * 6; break; }
                    if (here < glyph) low = middle + 1; else high = middle - 1;
                }
                if (record < 0) return null;
                var emoji = new Emoji { Width = _font.AdvanceWidths[glyph] * Em };
                int first = Two(_layers, record + 2), count = Two(_layers, record + 4), start = Four(_layers, 8), palette = Four(_colors, 8) + Two(_colors, 12) * 4;
                for (var i = first; i < first + count; i++)
                {
                    int shape = Two(_layers, start + i * 4), color = Two(_layers, start + i * 4 + 2);
                    var geometry = _font.GetGlyphOutline((ushort)shape, Em, Em);
                    geometry.Freeze();
                    var at = palette + color * 4;
                    emoji._parts.Add(new(geometry, color == 0xFFFF ? null : Color.FromArgb(_colors[at + 3], _colors[at + 2], _colors[at + 1], _colors[at])));
                }
                return emoji;
            }

            private static int Two(byte[] b, int at) => b[at] << 8 | b[at + 1];
            private static int Four(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
        }
    }

    /// <summary>A text of the user on a tile.</summary>
    public class SignArt : FrameworkElement
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(SignArt), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(SignArt), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
        public Brush? Ink { get => (Brush?)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        public SignArt() { FlowDirection = FlowDirection.LeftToRight; IsHitTestVisible = false; }

        protected override void OnRender(DrawingContext dc)
        {
            if (string.IsNullOrEmpty(Text) || ActualWidth <= 0) return;
            Lettering.Draw(dc, Text, (Ink as SolidColorBrush)?.Color ?? Colors.Gray, new Point(ActualWidth / 2, ActualHeight / 2), ActualWidth, Lettering.IsEmoji(Text) ? ActualHeight : ActualHeight * 0.78);
        }
    }
}
