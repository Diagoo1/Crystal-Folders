using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace CrystalFolders
{
    /// <summary>A folder drawn in any colour, with an optional symbol. Drawn from shapes, so it is sharp at every size.</summary>
    public class FolderArt : FrameworkElement
    {
        public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(nameof(Color), typeof(Color), typeof(FolderArt),
            new FrameworkPropertyMetadata(Colors.Goldenrod, FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>The colour at the lower right, if it is another one.</summary>
        public static readonly DependencyProperty SecondProperty = DependencyProperty.Register(nameof(Second), typeof(Color?), typeof(FolderArt),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(FolderArt),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty GlyphFontProperty = DependencyProperty.Register(nameof(GlyphFont), typeof(FontFamily), typeof(FolderArt),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty PictureProperty = DependencyProperty.Register(nameof(Picture), typeof(ImageSource), typeof(FolderArt),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty BadgeProperty = DependencyProperty.Register(nameof(Badge), typeof(ImageSource), typeof(FolderArt),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty CoverProperty = DependencyProperty.Register(nameof(Cover), typeof(bool), typeof(FolderArt),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty FinishProperty = DependencyProperty.Register(nameof(Finish), typeof(Finish), typeof(FolderArt),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public FolderArt() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }

        public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }
        public Color? Second { get => (Color?)GetValue(SecondProperty); set => SetValue(SecondProperty, value); }
        public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
        public FontFamily? GlyphFont { get => (FontFamily?)GetValue(GlyphFontProperty); set => SetValue(GlyphFontProperty, value); }

        /// <summary>Shown in place of the drawn folder.</summary>
        public ImageSource? Picture { get => (ImageSource?)GetValue(PictureProperty); set => SetValue(PictureProperty, value); }

        /// <summary>A picture of the user on the front, in place of the symbol.</summary>
        public ImageSource? Badge { get => (ImageSource?)GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }
        /// <summary>The picture fills the whole front.</summary>
        public bool Cover { get => (bool)GetValue(CoverProperty); set => SetValue(CoverProperty, value); }

        /// <summary>How the symbol stands, and the mark in the corner.</summary>
        public Finish? Finish { get => (Finish?)GetValue(FinishProperty); set => SetValue(FinishProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            var size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 0) return;
            dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2, (ActualHeight - size) / 2));
            // The view is mirrored in Arabic; the icon in Windows is not
            var mirrored = FlowDirection == FlowDirection.RightToLeft;
            if (mirrored) dc.PushTransform(new ScaleTransform(-1, 1, size / 2, size / 2));
            if (Picture == null) Draw(dc, size, Color, Glyph, GlyphFont, Badge, Cover, Finish, Second);
            else dc.DrawImage(Picture, new Rect(0, 0, size, size));
            if (mirrored) dc.Pop();
            dc.Pop();
        }

        public static void Draw(DrawingContext dc, double size, Color color, string glyph, FontFamily? font, ImageSource? badge = null, bool cover = false, Finish? finish = null, Color? second = null)
        {
            var f = finish ?? Finish.Plain;
            var small = size <= 32;
            var shape = FolderShape.Of(f.Form);
            dc.PushTransform(new ScaleTransform(size / 100, size / 100));
            shape.Body(dc, color, small);
            Again(dc, second, c => shape.Body(dc, c, small));
            if (badge != null)
            {
                // Never stretched: the middle of it on the whole front, or all of it within the edges
                var front = shape.Front.Bounds;
                var room = cover ? front.Size : small ? new Size(64, 42) : new Size(52, 38);
                double w = badge.Width, h = badge.Height, scale = cover ? Math.Max(room.Width / w, room.Height / h) : Math.Min(room.Width / w, room.Height / h);
                if (!cover) scale = Math.Min(scale * f.Size / 100, Math.Min((shape.Room.Width - 6) / w, (shape.Room.Height - 4) / h));
                var middle = cover ? new Point(front.X + front.Width / 2, front.Y + front.Height / 2) : Spot(f, shape.Room, w * scale, h * scale);
                var place = new Rect(middle.X - w * scale / 2, middle.Y - h * scale / 2, w * scale, h * scale);
                dc.PushClip(cover ? shape.Front : new RectangleGeometry(place, 3, 3));
                dc.DrawImage(badge, place);
                dc.Pop();
            }
            shape.Light(dc, color, small);
            if (f.Form == FolderForm.Night) Again(dc, second, c => shape.Light(dc, c, small)); // the only one whose light has a colour

            var ink = f.InkOn(Middle(color, second));
            if (badge == null && !string.IsNullOrEmpty(glyph) && Lettering.Is(font))
            {
                var emoji = Lettering.IsEmoji(glyph);
                double wide = Math.Min(shape.Room.Width - (small ? 8 : 18), (small ? 76 : 66) * Math.Max(1, f.Size / 100.0)), high = Math.Min((emoji ? small ? 44 : 38 : small ? 34 : 26) * f.Size / 100.0, shape.Room.Height - 6);
                var seen = Lettering.Measure(glyph, wide, high);
                Lettering.Draw(dc, glyph, ink, Spot(f, shape.Room, seen.Width, seen.Height), wide, high);
            }
            else             if (badge == null && !string.IsNullOrEmpty(glyph) && font != null)
            {
                var em = Math.Min((small ? 40 : 32) * f.Size / 100.0, shape.Room.Height - 2); // larger on small icons, or it cannot be seen
                var text = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), em, new SolidColorBrush(ink), 1);
                var middle = Spot(f, shape.Room, em, em);
                dc.DrawText(text, new Point(middle.X - text.Width / 2, middle.Y - text.Height / 2));
            }
            if (f.Stamp != null)
            {
                // On the smallest icons only its colour can be seen
                var at = small ? new Point(74, 74) : new Point(79, 77);
                var r = small ? 22 : 17;
                dc.DrawEllipse(Brushes.White, null, at, r + 3, r + 3);
                dc.DrawEllipse(Fill(Mix(f.Stamp.Color, Colors.White, 0.15), f.Stamp.Color), null, at, r, r);
                var sign = new FormattedText(f.Stamp.Glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(f.Stamp.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), r * 1.3, Brushes.White, 1);
                dc.DrawText(sign, new Point(at.X - sign.Width / 2, at.Y - sign.Height / 2));
            }
            dc.Pop();
        }

        // The same once more in the second colour, stronger and stronger towards the lower right
        private static void Again(DrawingContext dc, Color? second, Action<Color> draw)
        {
            if (second is not { } color) return;
            var share = new LinearGradientBrush(Colors.Transparent, Colors.Black, new Point(14, 22), new Point(84, 84)) { MappingMode = BrushMappingMode.Absolute };
            share.Freeze();
            dc.PushOpacityMask(share);
            draw(color);
            dc.Pop();
        }

        public static Color Middle(Color first, Color? second) => second is { } other ? Mix(first, other, 0.5) : first;

        // The middle of a thing of this size that stands at one of nine places on the front
        private static Point Spot(Finish f, Rect room, double w, double h) =>
            new(room.X + room.Width / 2 + f.Column * Math.Max(0, (room.Width - w) / 2 - 5), room.Y + room.Height / 2 + f.Row * Math.Max(0, (room.Height - h) / 2 - 3));

        /// <summary>What a symbol on a folder of this colour is drawn with.</summary>
        public static Color Ink(Color color) => Luminance(color) > 0.42 ? Mix(color, Colors.Black, 0.58) : Colors.White;

        public static Color Mix(Color a, Color b, double part) => Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * part), (byte)(a.G + (b.G - a.G) * part), (byte)(a.B + (b.B - a.B) * part));

        private static double Luminance(Color c) => 0.2126 * c.ScR + 0.7152 * c.ScG + 0.0722 * c.ScB;

        private static Brush Fill(Color top, Color bottom)
        {
            var brush = new LinearGradientBrush(top, bottom, 90);
            brush.Freeze();
            return brush;
        }
    }
}
