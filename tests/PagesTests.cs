using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CrystalFolders;
using CrystalFolders.Engine;
using Microsoft.Win32;
using Xunit;

public class PagesTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CrystalFoldersTests", Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() => Directory.Delete(_root, true);

    // Left half red, right half blue, opaque
    private static BitmapSource Halves(int w, int h)
    {
        var pixels = new byte[w * h * 4];
        for (var i = 0; i < w * h; i++) { pixels[i * 4 + (i % w < w / 2 ? 2 : 0)] = 255; pixels[i * 4 + 3] = 255; }
        return BitmapSource.Create(w, h, 300, 300, PixelFormats.Bgra32, null, pixels, w * 4);
    }

    private static Color At(BitmapSource picture, int x, int y)
    {
        var p = new byte[4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, 1, 1), p, 4, 0);
        return Color.FromArgb(p[3], p[2], p[1], p[0]);
    }

    [Fact]
    public void Folders_that_are_to_stay_as_they_are_are_remembered_on_this_computer_only()
    {
        var settings = Settings.Load(_root);
        settings.Ignore(new[] { @"D:\صور العائلة", @"D:\b" });
        settings.Ignore(new[] { @"d:\B" }, false);
        settings.Save();
        var again = Settings.Load(_root);
        Assert.Equal(new[] { @"D:\صور العائلة" }, again.IgnoredFolders());
        again.TakeBackup(new Settings());
        again.Restore();
        Assert.Contains(@"d:\صور العائلة", again.IgnoredFolders());
    }

    [Fact] // 0.3 stretched every picture into a square
    public void A_wide_picture_is_not_stretched()
    {
        var whole = Pictures.Preview(Halves(400, 200), 64, false, IconShape.Square);
        Assert.Equal(0, At(whole, 32, 8).A);
        Assert.Equal(0, At(whole, 32, 56).A);
        Assert.Equal(Colors.Red, At(whole, 4, 32));
        Assert.Equal(Colors.Blue, At(whole, 60, 32));
        var full = Pictures.Preview(Halves(400, 200), 64, true, IconShape.Square);
        Assert.Equal(255, At(full, 2, 2).A);
        Assert.Equal(255, At(full, 61, 61).A);
        var circle = Pictures.Preview(Halves(400, 200), 64, false, IconShape.Circle);
        Assert.Equal(0, At(circle, 2, 2).A);
        Assert.Equal(255, At(circle, 32, 2).A);
    }

    [Fact]
    public void An_icon_has_every_size_and_can_be_read_again()
    {
        var icon = Pictures.ToIcon(Halves(300, 300), true, IconShape.Rounded);
        foreach (var size in Pictures.Sizes) Assert.Equal(size, Pictures.FromIcon(icon, size).PixelWidth);
        using var windows = new System.Drawing.Icon(new MemoryStream(icon), 48, 48);
        Assert.Equal(48, windows.Width);
    }

    [Theory]
    [InlineData(6, 200, 400)] // a photo taken upright
    [InlineData(3, 400, 200)]
    public void A_photo_from_a_phone_stands_the_right_way_up(int turn, int w, int h)
    {
        var data = new BitmapMetadata("jpg");
        data.SetQuery("/app1/ifd/{ushort=274}", (ushort)turn);
        var jpg = new JpegBitmapEncoder { QualityLevel = 100 };
        jpg.Frames.Add(BitmapFrame.Create(Halves(400, 200), null, data, null));
        var file = Path.Combine(_root, "photo.jpg");
        using (var stream = File.Create(file)) jpg.Save(stream);

        var picture = Pictures.Load(file);
        Assert.Equal((w, h), (picture.PixelWidth, picture.PixelHeight));
        // Red was at the left: at 6 it belongs at the top, at 3 at the right
        var red = turn == 6 ? At(picture, 100, 40) : At(picture, 360, 100);
        Assert.True(red.R > 200 && red.B < 60, red.ToString());
    }

    [Fact]
    public void A_file_that_is_no_picture_is_refused_as_expected()
    {
        var file = Path.Combine(_root, "text.png");
        File.WriteAllText(file, "this is text");
        Assert.True(Pictures.Unreadable(Record.Exception(() => Pictures.Load(file))));
        Assert.True(Pictures.Unreadable(Record.Exception(() => Pictures.Load(_root))));
        Assert.True(Pictures.Unreadable(Record.Exception(() => Pictures.FromIcon(File.ReadAllBytes(file), 48))));
        Assert.True(Pictures.Unreadable(Record.Exception(() => Pictures.FromIcon(new byte[] { 0, 0, 1, 0, 1, 0, 9, 9 }, 48))));
    }

    [Fact]
    public void The_library_replaces_nothing_and_stores_an_icon_once()
    {
        var library = new IconLibrary(_root);
        var one = library.Add("work: 1", new byte[] { 1 });
        Assert.Equal(one, library.Add("other", new byte[] { 1 }));
        var two = library.Add("work: 1", new byte[] { 2 });
        Assert.Equal("work_ 1 (2).ico", Path.GetFileName(two));
        Assert.Equal(2, library.List().Count);
        library.Remove(one);
        Assert.Equal(new[] { two }, library.List());
        var outside = Path.Combine(_root, "mine.ico");
        File.WriteAllText(outside, "");
        Assert.Throws<ArgumentException>(() => library.Remove(outside));
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public void Settings_come_back_and_a_broken_file_does_no_harm()
    {
        var settings = Settings.Load(_root);
        Assert.True(settings.IconInside);
        settings.Language = "ar"; settings.IconInside = false;
        Assert.True(settings.Save());
        settings.Theme = "dark";
        Assert.True(settings.Save());
        var again = Settings.Load(_root);
        Assert.Equal(("ar", "dark", false, "Amber"), (again.Language, again.Theme, again.IconInside, again.Color));
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{\"Language\":\"fr\"}");
        Assert.Equal(("fr", true, "Star"), (Settings.Load(_root).Language, Settings.Load(_root).IconInside, Settings.Load(_root).Symbol));
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{\"Lang");
        Assert.Equal("", Settings.Load(_root).Language);
    }

    [Fact]
    public void What_waits_for_apply_stays_when_something_else_changes_and_only_that_is_carried_out()
    {
        Settings live = Settings.Load(_root), draft = new Settings(), before = new Settings();
        Settings.Rebase(draft, before, live);
        draft.Accent = "#DC2626"; draft.RightClick = true;
        live.Theme = "dark"; // the button in the title bar
        Settings.Rebase(draft, before, live);
        Assert.Equal(("#DC2626", true, "dark"), (draft.Accent, draft.RightClick, draft.Theme));
        live.Subfolders = true;
        Settings.Commit(draft, before, live);
        Assert.Equal(("#DC2626", true, "dark", true), (live.Accent, live.RightClick, live.Theme, live.Subfolders));
        Assert.True(live.Save());
        Assert.Equal(("#DC2626", false), (Settings.Load(_root).Accent, Settings.Load(_root).RightClick)); // Windows keeps the menu
    }

    [Fact]
    public void Restoring_keeps_the_language_the_look_and_the_window()
    {
        var settings = new Settings { Language = "ar", Theme = "dark", Accent = "#DC2626", KeepSize = false, IconInside = false, Subfolders = true, ClearAfter = true, FillSquare = true, Shape = "Circle", RightClick = true, Color = "Pink", Symbol = "Heart", Width = 1000, Height = 700, Maximized = true };
        settings.Restore();
        Assert.Equal(("ar", "Pink", "Heart", 1000d, 700d, true), (settings.Language, settings.Color, settings.Symbol, settings.Width, settings.Height, settings.Maximized));
        Assert.Equal(("", "#5CCBEA", true, true, false, false, false, "Square", false), (settings.Theme, settings.Accent, settings.KeepSize, settings.IconInside, settings.Subfolders, settings.ClearAfter, settings.FillSquare, settings.Shape, settings.RightClick));
    }

    [Theory]
    [InlineData("#5CCBEA")] [InlineData("#D4AF37")] [InlineData("#FFFFFF")] [InlineData("#000000")] [InlineData("#22C55E")] [InlineData("#6366F1")]
    public void Any_accent_can_be_read(string code)
    {
        Assert.True(Skin.TryRead(code, out var color));
        Assert.True(Skin.Contrast(Skin.Fit(color, true), System.Windows.Media.Colors.White) >= 4.5);
        Assert.True(Skin.Contrast(Skin.Fit(color, false), System.Windows.Media.Color.FromRgb(0x2B, 0x2B, 0x2B)) >= 5);
    }

    [Fact]
    public void Settings_of_a_trial_version_take_the_new_colours()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{\"Accent\":\"Blue\",\"Color\":\"Blue\",\"Theme\":\"dark\"}");
        var s = Settings.Load(_root);
        Assert.Equal(("#5CCBEA", "#3B9EE5", "Amber", "dark"), (s.Accent, s.Accent2, s.Color, s.Theme));
    }

    [Fact]
    public void The_right_click_menu_is_added_and_removed_without_a_trace()
    {
        var place = @"Software\CrystalFoldersTests\" + Guid.NewGuid().ToString("N");
        try
        {
            using (var other = Registry.CurrentUser.CreateSubKey(place + @"\Directory\shell\Other")) other.SetValue("", "stays");
            var menu = new ExplorerMenu(place);
            Assert.False(menu.IsOn);
            menu.TurnOn(@"D:\My Programs\Crystal.exe", "Change", "Convert");
            Assert.True(menu.IsOn && menu.IsFor(@"D:\My Programs\Crystal.exe") && !menu.IsFor(@"D:\Crystal.exe"));
            using (var command = Registry.CurrentUser.OpenSubKey(place + @"\SystemFileAssociations\.png\shell\CrystalFoldersConvert\command"))
                Assert.Equal("\"D:\\My Programs\\Crystal.exe\" \"%1\"", command!.GetValue(""));
            menu.TurnOff();
            menu.TurnOff();
            Assert.False(menu.IsOn);
            using var shell = Registry.CurrentUser.OpenSubKey(place + @"\Directory\shell");
            Assert.Equal(new[] { "Other" }, shell!.GetSubKeyNames());
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(place, false); }
    }
}
