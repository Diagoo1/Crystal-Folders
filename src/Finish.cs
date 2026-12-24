using System;
using System.Windows.Media;

namespace CrystalFolders
{
    /// <summary>A small mark in the corner of the folder, such as "done".</summary>
    public class Stamp
    {
        public Stamp(string key, string glyph, FontFamily font, string color) { Key = key; Glyph = glyph; Font = font; Color = (Color)ColorConverter.ConvertFromString(color); }
        public string Key { get; }
        public string Glyph { get; }
        public FontFamily Font { get; }
        public Color Color { get; }
    }

    /// <summary>How the symbol stands on the folder, and the mark in the corner.</summary>
    public class Finish
    {
        public const int Smallest = 50, Largest = 150, Middle = 4;
        public static readonly Finish Plain = new(100, Middle, "", null);

        /// <param name="size">In percent.</param>
        /// <param name="place">0 to 8, row by row from the top left.</param>
        /// <param name="ink">A code such as "#1787E0"; empty: what suits the folder.</param>
        /// <param name="form">The shape of the folder itself.</param>
        public Finish(int size, int place, string ink, Stamp? stamp, FolderForm form = FolderForm.Classic)
        {
            Form = Enum.IsDefined(typeof(FolderForm), form) ? form : FolderForm.Classic;
            Size = size < Smallest || size > Largest ? 100 : size;
            Place = place < 0 || place > 8 ? Middle : place;
            Ink = Skin.TryRead(ink, out _) ? ink : "";
            Stamp = stamp;
        }

        public int Size { get; }
        public int Place { get; }
        public string Ink { get; }
        public Stamp? Stamp { get; }
        public FolderForm Form { get; }
        public bool IsPlain => !IsAdjusted && Form == FolderForm.Classic;
        /// <summary>Apart from the shape.</summary>
        public bool IsAdjusted => Size != 100 || Place != Middle || Ink != "" || Stamp != null;
        /// <summary>-1, 0 or 1: left, middle, right.</summary>
        public int Column => Place % 3 - 1;
        public int Row => Place / 3 - 1;
        public Color InkOn(Color folder) => Skin.TryRead(Ink, out var color) ? color : Form == FolderForm.Night ? FolderShape.Bright(folder) : FolderArt.Ink(folder);

        public Finish With(int? size = null, int? place = null, string? ink = null) => new(size ?? Size, place ?? Place, ink ?? Ink, Stamp, Form);
        public Finish With(Stamp? stamp) => new(Size, Place, Ink, stamp, Form);
        public Finish With(FolderForm form) => new(Size, Place, Ink, Stamp, form);
    }
}
