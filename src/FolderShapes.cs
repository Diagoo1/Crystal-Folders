using System;
using System.Windows;
using System.Windows.Media;

namespace CrystalFolders
{
    public enum FolderForm { Classic, Soft, Flat, Glass, Sleek, Open, Papers, Night }

    /// <summary>The body of a folder in each of its shapes, on a 100 x 100 field.</summary>
    public class FolderShape
    {
        /// <summary>Where the symbol stands and moves.</summary>
        public Rect Room { get; private set; }
        /// <summary>The front, which a picture can cover.</summary>
        public Geometry Front { get; private set; } = null!;
        private Action<DrawingContext, Color, bool> _body = null!, _light = (_, _, _) => { };

        /// <summary>Under the symbol.</summary>
        public void Body(DrawingContext dc, Color color, bool small) => _body(dc, color, small);
        /// <summary>Over the symbol or the picture.</summary>
        public void Light(DrawingContext dc, Color color, bool small) => _light(dc, color, small);

        public static FolderShape Of(FolderForm form) => All[(int)form < All.Length && form >= 0 ? (int)form : 0];

        private static readonly Color Black = Colors.Black, White = Colors.White;
        private static Color Mix(Color a, Color b, double part) => FolderArt.Mix(a, b, part);
        private static Color Clear(byte strength) => Color.FromArgb(strength, 255, 255, 255);

        private static Brush Down(Color top, Color bottom)
        {
            var brush = new LinearGradientBrush(top, bottom, 90);
            brush.Freeze();
            return brush;
        }

        private static Brush Plain(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static Geometry Path(string path)
        {
            var geometry = Geometry.Parse(path);
            geometry.Freeze();
            return geometry;
        }

        private static Geometry Box(double x, double y, double w, double h, double r)
        {
            var geometry = new RectangleGeometry(new Rect(x, y, w, h), r, r);
            geometry.Freeze();
            return geometry;
        }

        private static void Edge(DrawingContext dc, byte strength, double x, double y, double w, double h, double r) =>
            dc.DrawRoundedRectangle(null, new Pen(Down(Clear(strength), Clear(0)), 1), new Rect(x + 0.5, y + 0.5, w - 1, h - 1), r - 0.5, r - 0.5);

        private static void Sheet(DrawingContext dc, double turn, Rect at, Color color)
        {
            dc.PushTransform(new RotateTransform(turn, at.X + at.Width / 2, at.Bottom));
            dc.DrawRoundedRectangle(Plain(Color.FromArgb(0x26, 0, 0, 0)), null, new Rect(at.X - 0.8, at.Y - 0.6, at.Width + 1.6, at.Height + 1.2), 4, 4);
            dc.DrawRoundedRectangle(Plain(color), null, at, 3.5, 3.5);
            dc.Pop();
        }

        private static readonly Geometry
            ClassicBack = Path("M15,17 H36 C39,17 41,18 43,20 L48,25 H85 C89.5,25 92,27.5 92,32 V74 H8 V24 C8,19.5 10.5,17 15,17 Z"),
            SoftBack = Path("M20,13 H34 C40,13 42,16 45,20 C47,23 49,24 53,24 H80 C88,24 93,29 93,37 V68 H7 V26 C7,18 12,13 20,13 Z"),
            FlatBack = Path("M12,17 H38 L46,26 H88 C90.2,26 92,27.8 92,30 V74 H8 V21 C8,18.8 9.8,17 12,17 Z"),
            GlassBack = Path("M17,14 H37 C40,14 42,15 44,17 L49,22 H83 C88,22 91,25 91,30 V70 H9 V22 C9,17 12,14 17,14 Z"),
            SleekBack = Path("M15,18 H33 C36,18 37.5,19 39.5,21 C41.5,23 43,24 46,24 H86 C90.5,24 93,26.5 93,31 V60 H7 V26 C7,21 10,18 15,18 Z"),
            OpenBack = Path("M14,17 H34 C37,17 39,18 41,20 L46,25 H81 C85.5,25 88,27.5 88,32 V80 H7 V24 C7,19.5 9.5,17 14,17 Z"),
            OpenFront = Path("M24,42 H93 C96.6,42 98.4,44.4 97.4,47.8 L89,79 C88,82.6 86,84 82.4,84 H11.6 C7.8,84 6.2,81.6 7.2,78.2 L16,48 C17.2,43.8 19.4,42 24,42 Z"),
            PapersBack = Path("M15,27 H34 C37,27 39,28 41,30 L45,34 H85 C89.5,34 92,36.5 92,41 V76 H8 V34 C8,29.5 10.5,27 15,27 Z"),
            NightBack = Path("M16,16 H36 C39,16 41,17 43,19 L48,24 H84 C88.5,24 91,26.5 91,31 V74 H9 V23 C9,18.5 11.5,16 16,16 Z");

        private static readonly FolderShape[] All =
        {
            new() // Classic
            {
                Room = new Rect(8, 36, 84, 48), Front = Box(8, 36, 84, 48, 7),
                _body = (dc, c, _) =>
                {
                    dc.DrawGeometry(Down(Mix(c, Black, 0.16), Mix(c, Black, 0.30)), null, ClassicBack);
                    dc.DrawRoundedRectangle(Plain(Clear(0xD8)), null, new Rect(14, 30, 72, 30), 3, 3);
                    dc.DrawRoundedRectangle(Down(Mix(c, White, 0.34), c), null, new Rect(8, 36, 84, 48), 7, 7);
                },
                _light = (dc, _, _) => Edge(dc, 0xA0, 8, 36, 84, 48, 7),
            },
            new() // Soft: round as a pebble
            {
                Room = new Rect(6, 34, 88, 50), Front = Box(6, 34, 88, 50, 17),
                _body = (dc, c, _) =>
                {
                    dc.DrawGeometry(Down(Mix(c, Black, 0.10), Mix(c, Black, 0.26)), null, SoftBack);
                    dc.DrawRoundedRectangle(Down(Mix(c, White, 0.44), Mix(c, White, 0.04)), null, new Rect(6, 34, 88, 50), 17, 17);
                },
                _light = (dc, _, _) => Edge(dc, 0xC0, 6, 34, 88, 50, 17),
            },
            new() // Flat: two plain colours
            {
                Room = new Rect(8, 35, 84, 48), Front = Box(8, 35, 84, 48, 4),
                _body = (dc, c, _) =>
                {
                    dc.DrawGeometry(Plain(Mix(c, Black, 0.24)), null, FlatBack);
                    dc.DrawRoundedRectangle(Plain(c), null, new Rect(8, 35, 84, 48), 4, 4);
                },
            },
            new() // Glass: what is behind the front shines through
            {
                Room = new Rect(9, 33, 82, 53), Front = Box(9, 33, 82, 53, 11),
                _body = (dc, c, small) =>
                {
                    dc.DrawGeometry(Down(c, Mix(c, Black, 0.28)), null, GlassBack);
                    if (!small) dc.DrawEllipse(Plain(Clear(0x78)), null, new Point(73, 37), 14, 14);
                    var light = Mix(c, White, 0.38);
                    dc.DrawRoundedRectangle(Down(Color.FromArgb(0xD8, light.R, light.G, light.B), Color.FromArgb(0xF0, c.R, c.G, c.B)), null, new Rect(9, 33, 82, 53), 11, 11);
                },
                _light = (dc, _, _) => dc.DrawRoundedRectangle(null, new Pen(Down(Clear(0xD8), Clear(0x24)), 1.4), new Rect(9.7, 33.7, 80.6, 51.6), 10.3, 10.3),
            },
            new() // Sleek: a high front with a thin line of light
            {
                Room = new Rect(7, 31, 86, 54), Front = Box(7, 30, 86, 55, 8),
                _body = (dc, c, _) =>
                {
                    dc.DrawGeometry(Down(Mix(c, Black, 0.12), Mix(c, Black, 0.22)), null, SleekBack);
                    dc.DrawRoundedRectangle(Down(Mix(c, White, 0.26), Mix(c, Black, 0.05)), null, new Rect(7, 30, 86, 55), 8, 8);
                },
                _light = (dc, _, small) => { if (!small) dc.DrawRoundedRectangle(Plain(Clear(0x90)), null, new Rect(12, 30.6, 76, 1.3), 0.65, 0.65); },
            },
            new() // Open: the front leans forward
            {
                Room = new Rect(16, 42, 72, 42), Front = OpenFront,
                _body = (dc, c, _) =>
                {
                    dc.DrawGeometry(Down(Mix(c, Black, 0.18), Mix(c, Black, 0.36)), null, OpenBack);
                    dc.DrawRoundedRectangle(Plain(Color.FromRgb(0xF4, 0xF6, 0xF9)), null, new Rect(13, 31, 69, 40), 3, 3);
                    dc.DrawGeometry(Down(Mix(c, White, 0.40), c), null, OpenFront);
                },
                _light = (dc, _, small) => { if (!small) dc.DrawRoundedRectangle(Plain(Clear(0x90)), null, new Rect(23, 42.5, 69, 1.2), 0.6, 0.6); },
            },
            new() // Papers: full to the top
            {
                Room = new Rect(8, 43, 84, 41), Front = Box(8, 43, 84, 41, 7),
                _body = (dc, c, _) =>
                {
                    dc.DrawGeometry(Down(Mix(c, Black, 0.18), Mix(c, Black, 0.32)), null, PapersBack);
                    Sheet(dc, -7, new Rect(19, 15, 46, 56), Mix(c, White, 0.72));
                    Sheet(dc, 5, new Rect(35, 12, 46, 58), Color.FromRgb(0xFB, 0xFC, 0xFE));
                    dc.DrawRoundedRectangle(Down(Mix(c, White, 0.34), c), null, new Rect(8, 43, 84, 41), 7, 7);
                },
                _light = (dc, _, _) => Edge(dc, 0xA0, 8, 43, 84, 41, 7),
            },
            new() // Night: dark, with an edge of the colour
            {
                Room = new Rect(9, 35, 82, 49), Front = Box(9, 35, 82, 49, 8),
                _body = (dc, c, small) =>
                {
                    var bright = Bright(c);
                    dc.DrawGeometry(Down(Mix(c, Black, 0.42), Mix(c, Black, 0.62)), null, NightBack);
                    dc.DrawRoundedRectangle(Down(Color.FromRgb(0x30, 0x36, 0x44), Color.FromRgb(0x16, 0x1A, 0x23)), null, new Rect(9, 35, 82, 49), 8, 8);
                    if (small) return;
                    var glow = new RadialGradientBrush(Color.FromArgb(0x70, bright.R, bright.G, bright.B), Color.FromArgb(0, bright.R, bright.G, bright.B));
                    dc.DrawEllipse(glow, null, new Point(50, 59.5), 30, 23);
                },
                _light = (dc, c, small) => dc.DrawRoundedRectangle(null, new Pen(Plain(Bright(c)), small ? 4 : 2.2), small ? new Rect(11, 37, 78, 45) : new Rect(10.1, 36.1, 79.8, 46.8), 7, 7),
            },
        };

        /// <summary>The colour as it shines in the dark.</summary>
        public static Color Bright(Color c) => Mix(c, White, 0.42);
    }
}
