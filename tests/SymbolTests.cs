using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CrystalFolders;
using CrystalFolders.Engine;
using Xunit;

public class SymbolTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CrystalFoldersTests", Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void Own_symbols_are_kept_in_groups()
    {
        var store = new SymbolStore(_root);
        Assert.Empty(store.Groups());
        var group = store.AddGroup(" My: work? ");
        Assert.Equal(group, store.AddGroup("My: work?"));
        var first = store.Add(group, "a/b", new byte[] { 1, 2 });
        Assert.Equal(first, store.Add(group, "other", new byte[] { 1, 2 }));
        var second = store.Add(group, "a/b", new byte[] { 3 });
        Assert.NotEqual(first, second);
        Assert.Equal(new[] { first, second }.OrderBy(f => f), store.Symbols(group).OrderBy(f => f));
        Assert.Equal(new[] { group }, store.Groups());
        Assert.Equal(first, store.Find(store.NameOf(first)));
        Assert.Null(store.Find("missing\\x.png"));
    }

    [Theory]
    [InlineData("..\\settings.json")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("a|b")]
    public void Nothing_outside_the_store_is_touched(string name)
    {
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{}");
        var store = new SymbolStore(_root);
        Assert.Null(store.Find(name));
        Assert.Throws<ArgumentException>(() => store.Mine(_root));
        Assert.Throws<ArgumentException>(() => store.Mine(store.Folder));
        Assert.Throws<ArgumentException>(() => store.Add(_root, "x", new byte[1]));
    }

    [Fact]
    public void A_mark_of_one_colour_is_painted_and_a_logo_is_not()
    {
        BitmapSource Draw(params Color[] colors) => Pictures.Render(64, dc => { for (var i = 0; i < colors.Length; i++) dc.DrawEllipse(new SolidColorBrush(colors[i]), null, new Point(20 + i * 24, 32), 11, 11); });
        Assert.True(Pictures.IsPlain(Draw(Colors.Black)));
        Assert.True(Pictures.IsPlain(Draw(Colors.White)));
        Assert.False(Pictures.IsPlain(Draw(Colors.Red)));
        Assert.False(Pictures.IsPlain(Draw(Colors.Black, Colors.White)));
        Assert.False(Pictures.IsPlain(Pictures.Render(64, dc => dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 64, 64))))); // no shape at all

        var pixel = new byte[4];
        Pictures.Paint(Draw(Colors.Black), Colors.Orange).CopyPixels(new Int32Rect(20, 32, 1, 1), pixel, 4, 0);
        Assert.Equal(new[] { Colors.Orange.B, Colors.Orange.G, Colors.Orange.R, (byte)255 }, pixel);
    }

    [Fact]
    public void Empty_edges_are_cut_off_a_symbol()
    {
        var png = Pictures.ToSymbol(Pictures.Render(100, dc => dc.DrawRectangle(Brushes.Black, null, new Rect(40, 45, 20, 10))));
        var file = Path.Combine(_root, "s.png");
        File.WriteAllBytes(file, png);
        var picture = Pictures.Load(file);
        Assert.Equal((256, 256), (picture.PixelWidth, picture.PixelHeight));
        byte Alpha(int x, int y) { var p = new byte[4]; new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, 1, 1), p, 4, 0); return p[3]; }
        Assert.Equal((255, 255, 0), (Alpha(4, 128), Alpha(251, 128), Alpha(128, 40)));
        Assert.True(Pictures.Unreadable(Record.Exception(() => Pictures.ToSymbol(Pictures.Render(20, _ => { })))));
    }
}
