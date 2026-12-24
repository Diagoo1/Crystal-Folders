using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace CrystalFolders
{
    /// <summary>A tab at the head of a page. Its look is the style "PillItem".</summary>
    public class PageTab
    {
        public PageTab(string name, FontIconData? icon) { Name = name; Icon = icon; }
        public string Name { get; }
        public FontIconData? Icon { get; }
    }
}
