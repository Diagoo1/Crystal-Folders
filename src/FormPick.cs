using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace CrystalFolders
{
    /// <summary>The shapes of a folder, each shown with the colour and the symbol of now.</summary>
    public class FormPick : StackPanel
    {
        public event Action<FolderForm>? Chosen;

        public FormPick(FolderForm now, Func<FolderForm, FolderArt> draw)
        {
            Width = 368;
            var head = new TextBlock { Text = App.Text("Look_Form"), Margin = new Thickness(4, 0, 0, 10) };
            head.SetResourceReference(StyleProperty, "Head");
            Children.Add(head);
            var all = new UniformGrid { Columns = 4 };
            foreach (FolderForm form in Enum.GetValues(typeof(FolderForm)))
            {
                var art = draw(form);
                (art.Width, art.Height, art.HorizontalAlignment) = (62, 62, HorizontalAlignment.Center);
                var name = new TextBlock { Text = App.Text("Form_" + form), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                var tile = new Button { Content = new StackPanel { Children = { art, name } }, Height = 94, Padding = new Thickness(2, 0, 2, 2), Margin = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Stretch };
                Skin.SetRadius(tile, 12);
                tile.SetResourceReference(FocusVisualStyleProperty, "FocusTile");
                AutomationProperties.SetName(tile, name.Text);
                if (form == now) tile.SetResourceReference(Control.BackgroundProperty, "BrandMark");
                tile.Click += (_, _) => Chosen?.Invoke(form);
                all.Children.Add(tile);
            }
            Children.Add(all);
        }
    }
}
