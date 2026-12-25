using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CrystalFolders;
using CrystalFolders.Engine;
using Microsoft.Win32;
using Xunit;

/// <summary>On a drive that is made up of a folder for a moment; the drives of the computer are not touched.</summary>
public class DriveTests : IDisposable
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool DefineDosDevice(int flags, string drive, string folder);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cf-drive-" + Guid.NewGuid().ToString("N").Substring(0, 8)), _drive, _keys = @"Software\CrystalFoldersTests-" + Guid.NewGuid().ToString("N").Substring(0, 8);
    private readonly Customizer _engine;
    private static readonly byte[] Icon = IconFile.Create(new[] { new IconFrame(16, new byte[1024]) }), Other = IconFile.Create(new[] { new IconFrame(16, Enumerable.Repeat((byte)9, 1024).ToArray()) });
    private readonly string _classes = Drives.Classes;
    private readonly Func<string, bool> _travels = Drives.Travels;

    public DriveTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "drive", "inside"));
        var used = DriveInfo.GetDrives().Select(d => d.Name[0]).ToList();
        _drive = "ZYXWVU".First(c => !used.Contains(c)) + @":\";
        Assert.True(DefineDosDevice(8, _drive.Substring(0, 2), Path.Combine(_root, "drive"))); // 8: open windows are not told
        _engine = new Customizer(Path.Combine(_root, "data"));
        Drives.Classes = _keys;
    }

    public void Dispose()
    {
        DefineDosDevice(8 | 2 | 4, _drive.Substring(0, 2), Path.Combine(_root, "drive"));
        (Drives.Classes, Drives.Travels) = (_classes, _travels);
        Registry.CurrentUser.DeleteSubKeyTree(_keys, false);
        foreach (var file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, true);
    }

    private string? Kept(string name) { using var key = Registry.CurrentUser.OpenSubKey(_keys + @"\Applications\Explorer.exe\Drives\" + _drive[0] + "\\" + name); return key?.GetValue("") as string; }
    private string[] On() => Directory.GetFiles(_drive).Select(Path.GetFileName).ToArray()!;

    [Fact]
    public void A_drive_of_the_computer_is_kept_by_Windows_and_nothing_is_written_on_it()
    {
        Drives.Travels = _ => false;
        Assert.Equal(1, _engine.Apply(new[] { _drive }, Icon, true).Changed);
        Assert.Equal(_engine.StoredIcon(Customizer.NameOf(Icon)) + ",0", Kept("DefaultIcon"));
        Assert.True(Customizer.HasIcon(_drive));
        Assert.Equal(Icon, FolderIcon.Read(_drive));
        Assert.Equal(1, _engine.Apply(new[] { _drive }, Icon, true).AlreadyRight);
        Assert.Equal(1, _engine.Note(_drive, "بيانات").Changed);
        Assert.Equal("بيانات", Kept("DefaultLabel"));
        Assert.Equal("بيانات", Customizer.NoteOf(_drive));
        Assert.Empty(On());

        foreach (var step in _engine.Journal.List()) Assert.Empty(_engine.Undo(step).Failures);
        Assert.Null(Kept("DefaultIcon"));
        using var left = Registry.CurrentUser.OpenSubKey(_keys + @"\Applications\Explorer.exe");
        Assert.Null(left);
    }

    [Fact]
    public void A_drive_that_is_carried_has_its_icon_and_name_with_it()
    {
        Drives.Travels = _ => true;
        File.WriteAllText(_drive + "autorun.inf", "[autorun]\r\nopen=setup.exe\r\nicon=old.ico\r\n");
        var before = File.ReadAllBytes(_drive + "autorun.inf");
        Assert.Equal(1, _engine.Apply(new[] { _drive }, Icon, false).Changed);
        Assert.Equal(1, _engine.Apply(new[] { _drive }, Other, false).Changed);
        Assert.Equal(1, _engine.Note(_drive, "My disk").Changed);
        Assert.Equal(new[] { "autorun.inf", Customizer.NameInside(Customizer.NameOf(Other)) }.OrderBy(f => f), On().OrderBy(f => f));
        var text = File.ReadAllText(_drive + "autorun.inf");
        Assert.Contains("icon=" + Customizer.NameInside(Customizer.NameOf(Other)) + ",0", text);
        Assert.Contains("label=My disk", text);
        Assert.Contains("open=setup.exe", text);
        Assert.DoesNotContain("old.ico", text);
        Assert.Null(Kept("DefaultIcon"));
        // Windows reads the file with this function, also when it is written in Unicode
        Assert.Equal("My disk", ReadLikeWindows());
        Assert.Equal(1, _engine.Note(_drive, "ملفات").Changed);
        Assert.Equal("ملفات", ReadLikeWindows());

        foreach (var step in _engine.Journal.List()) Assert.Empty(_engine.Undo(step).Failures);
        Assert.Equal(before, File.ReadAllBytes(_drive + "autorun.inf"));
        Assert.Equal(new[] { "autorun.inf" }, On());
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetPrivateProfileString(string section, string key, string other, StringBuilder text, int size, string file);
    private string ReadLikeWindows() { var text = new StringBuilder(200); GetPrivateProfileString("autorun", "label", "", text, 200, _drive + "autorun.inf"); return text.ToString(); }

    [Fact]
    public void Back_to_the_icon_of_Windows_keeps_the_name()
    {
        Drives.Travels = _ => false;
        _engine.Apply(new[] { _drive }, Icon, true);
        _engine.Note(_drive, "Data");
        Assert.Equal(1, _engine.Reset(new[] { _drive }).Changed);
        Assert.Null(Kept("DefaultIcon"));
        Assert.Equal("Data", Kept("DefaultLabel"));
    }

    [Fact]
    public void A_drive_is_meant_itself_and_not_all_that_is_on_it() => Assert.Equal(new[] { _drive }, FolderScanner.Collect(new[] { _drive }, true));

    [Theory]
    [InlineData(@"D:\", true)] [InlineData("d:", true)] [InlineData(@"D:\a", false)] [InlineData(@"\\server\share", false)] [InlineData("", false)]
    public void Knows_a_drive(string path, bool drive) => Assert.Equal(drive, Drives.Is(path));

    // ---- Own words, two colours, letters ----

    [Theory]
    [InlineData("عقود 2026", "عقود، اتفاقيات", true)] [InlineData("العقود القديمة", "عقود", true)] [InlineData("Client files A", "invoices, client files", true)]
    [InlineData("Client A", "client files", false)] [InlineData("Anything", "", false)] [InlineData("Anything", " , ", false)]
    public void Own_words_are_found_in_a_name(string name, string words, bool found) => Assert.Equal(found, NameRules.HasAny(name, words));

    [Fact]
    public void Words_stay_with_their_look()
    {
        var store = new LookStore(Path.Combine(_root, "data"));
        var look = store.Save(new SavedLook { Name = "A" }, Icon, null);
        store.SetWords(look.Id, "one, two");
        Assert.Equal("one, two", store.List().Single().Words);
        store.Save(new SavedLook { Name = "a" }, Other, null); // saved again from the list of looks
        Assert.Equal("one, two", store.List().Single().Words);
    }

    private static Color At(BitmapSource picture, int x, int y) { var p = new byte[4]; new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(new System.Windows.Int32Rect(x, y, 1, 1), p, 4, 0); return Color.FromArgb(p[3], p[2], p[1], p[0]); }

    [Fact]
    public void Two_colours_run_from_the_upper_left_to_the_lower_right()
    {
        foreach (FolderForm form in Enum.GetValues(typeof(FolderForm)))
        {
            var picture = Pictures.Render(200, dc => FolderArt.Draw(dc, 200, Colors.Red, "", null, finish: Finish.Plain.With(form), second: Colors.Blue));
            Color first = At(picture, 24, 60), last = At(picture, 172, 152);
            Assert.True(first.R > first.B, form + " " + first);
            Assert.True(last.B > last.R, form + " " + last);
            Assert.Equal(0, At(picture, 2, 2).A);
        }
    }

    [Theory]
    [InlineData("  a  b ", "a b")] [InlineData("1234567890", "123456")] [InlineData("👨‍👩‍👧🔥🎵", "👨‍👩‍👧🔥🎵")] [InlineData("   ", "")]
    public void A_text_is_short_and_an_emoji_stays_whole(string text, string clean) => Assert.Equal(clean, Lettering.Clean(text));

    [Fact]
    public void Letters_fit_on_every_folder_and_emoji_have_their_colours()
    {
        foreach (var text in new[] { "A", "2026", "عقود", "WWWWWW", "🔥", "A🔥" })
            foreach (var size in new[] { 60.0, 20 })
            {
                var seen = Lettering.Measure(text, 60, size);
                Assert.InRange(seen.Width, 1, 60.01);
                Assert.InRange(seen.Height, 1, size + 0.01);
            }
        if (Environment.OSVersion.Version.Major < 10) return;
        Assert.True(Lettering.IsEmoji("🔥"));
        Assert.False(Lettering.IsEmoji("2026"));
        var picture = Pictures.Render(100, dc => Lettering.Draw(dc, "🔥", Colors.Black, new System.Windows.Point(50, 50), 90, 90));
        var colors = Enumerable.Range(10, 80).Select(y => At(picture, 50, y)).Where(c => c.A > 200).ToList();
        Assert.Contains(colors, c => c.R > 200 && c.B < 120);
    }

}
