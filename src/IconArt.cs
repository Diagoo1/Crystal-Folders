using System.Linq;
using System.Windows.Media;
using CrystalFolders.Engine;

namespace CrystalFolders
{
    /// <summary>Makes the .ico of a look.</summary>
    public static class IconArt
    {
        public static byte[] Create(Color color, string glyph, FontFamily? font, ImageSource? badge = null, bool cover = false, Finish? finish = null, Color? second = null) =>
            IconFile.Create(Pictures.Sizes.Select(size => Pictures.Frame(size, dc => FolderArt.Draw(dc, size, color, glyph, font, badge, cover, finish, second))).ToArray());
    }
}
