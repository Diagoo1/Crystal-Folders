using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace CrystalFolders
{
    /// <summary>A column in two parts: the pages at the top, and what belongs to the program at the bottom, from its title on.</summary>
    public class EndsPanel : Panel
    {
        protected override Size MeasureOverride(Size room)
        {
            foreach (UIElement child in InternalChildren) child.Measure(new Size(room.Width, double.PositiveInfinity));
            var all = InternalChildren.Cast<UIElement>().ToList();
            var height = all.Sum(c => c.DesiredSize.Height);
            return new Size(all.Count == 0 ? 0 : all.Max(c => c.DesiredSize.Width), double.IsInfinity(room.Height) ? height : Math.Max(height, room.Height));
        }

        protected override Size ArrangeOverride(Size room)
        {
            var all = InternalChildren.Cast<UIElement>().ToList();
            var last = all.FindLastIndex(c => c is NavHead);
            var y = 0.0;
            for (var i = 0; i < all.Count; i++)
            {
                if (i == last) y = Math.Max(y, room.Height - all.Skip(last).Sum(c => c.DesiredSize.Height));
                all[i].Arrange(new Rect(0, y, room.Width, all[i].DesiredSize.Height));
                y += all[i].DesiredSize.Height;
            }
            return room;
        }
    }
}
