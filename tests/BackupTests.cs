using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Media;
using CrystalFolders;
using CrystalFolders.Engine;
using Xunit;

public class BackupTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CrystalFoldersTests", Guid.NewGuid().ToString("N"))).FullName;
    private string Old => Path.Combine(_root, "old");
    private string New => Path.Combine(_root, "new");
    private string Copy => Path.Combine(_root, "my.cfbackup");

    public void Dispose()
    {
        foreach (var d in Directory.GetDirectories(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(d, FileAttributes.Directory);
        foreach (var f in Directory.GetFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(_root, true);
    }

    private static byte[] Icon(byte n) => IconFile.Create(new[] { new IconFrame(16, Enumerable.Repeat(n, 16 * 16 * 4).ToArray()) });

    private void Fill()
    {
        var symbols = new SymbolStore(Old);
        var group = symbols.AddGroup("عائلتي");
        symbols.Add(group, "one", new byte[] { 1 });
        new IconLibrary(Old).Add("first", Icon(1));
        Thread.Sleep(30);
        new IconLibrary(Old).Add("second", Icon(2));
        new LookStore(Old).Save(new SavedLook { Name = "Clients", Color = "Red", Form = "Glass", Picture = true }, Icon(3), new byte[] { 9 });
        var settings = Settings.Load(Old);
        (settings.Color, settings.Form, settings.Width, settings.RightClick) = ("Red", "Night", 1234, true);
        settings.Save();
    }

    [Fact]
    public void Everything_comes_back_on_another_computer_and_twice_is_as_once()
    {
        Fill();
        var made = Backup.Save(Old, Copy);
        Assert.Equal((1, 1, 2), (made.Looks, made.Symbols, made.Icons));
        Assert.True(Math.Abs((DateTime.Now - made.When).TotalMinutes) < 5);
        Assert.False(File.Exists(Copy + ".part"));
        for (var i = 0; i < 2; i++)
        {
            var settings = Backup.Restore(New, Copy)!;
            Assert.Equal(("Red", "Night"), (settings.Color, settings.Form));
            var symbols = new SymbolStore(New);
            Assert.Equal("عائلتي", Path.GetFileName(Assert.Single(symbols.Groups())));
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Assert.Single(symbols.Symbols(symbols.Groups()[0]))));
            Assert.Equal(new IconLibrary(Old).List().Select(Path.GetFileName), new IconLibrary(New).List().Select(Path.GetFileName));
            var looks = new LookStore(New);
            var look = Assert.Single(looks.List());
            Assert.Equal(("Clients", "Red", "Glass", true), (look.Name, look.Color, look.Form, look.Picture));
            Assert.Equal(Icon(3), File.ReadAllBytes(looks.IconOf(look.Id)));
            Assert.Equal(new byte[] { 9 }, File.ReadAllBytes(looks.PictureOf(look.Id)));
        }
    }

    [Fact]
    public void What_is_here_already_stays()
    {
        Fill();
        Backup.Save(Old, Copy);
        var looks = new LookStore(New);
        looks.Save(new SavedLook { Name = "Mine" }, Icon(7), null);
        looks.Save(new SavedLook { Name = "clients", Color = "Blue" }, Icon(8), null);
        new IconLibrary(New).Add("mine", Icon(6));
        Backup.Restore(New, Copy);
        Assert.Equal(new[] { "Clients", "Mine" }, looks.List().Select(l => l.Name).OrderBy(n => n));
        Assert.Equal("Red", looks.List().Single(l => l.Name == "Clients").Color);
        Assert.Equal(3, new IconLibrary(New).List().Count);
    }

    [Fact]
    public void Settings_of_the_computer_itself_are_not_taken_over()
    {
        Fill();
        Backup.Save(Old, Copy);
        var here = Settings.Load(New);
        var width = here.Width;
        here.TakeBackup(Backup.Restore(New, Copy)!);
        Assert.Equal(("Red", width, false), (here.Color, here.Width, here.RightClick));
    }

    [Fact]
    public void Another_file_is_refused()
    {
        File.WriteAllText(Copy, "no zip at all");
        Assert.Throws<InvalidDataException>(() => Backup.Look(Copy));
        File.WriteAllBytes(Copy, new byte[0]);
        Assert.Throws<InvalidDataException>(() => Backup.Look(Copy));
        File.Delete(Copy);
        using (var zip = ZipFile.Open(Copy, ZipArchiveMode.Create)) Put(zip, "settings.json", "{}");
        Assert.Throws<InvalidDataException>(() => Backup.Restore(New, Copy));
        File.Delete(Copy);
        using (var zip = ZipFile.Open(Copy, ZipArchiveMode.Create)) Put(zip, "backup.json", "broken");
        Assert.Throws<InvalidDataException>(() => Backup.Look(Copy));
        Assert.False(Directory.Exists(New));
    }

    [Fact]
    public void Nothing_is_written_outside()
    {
        using (var zip = ZipFile.Open(Copy, ZipArchiveMode.Create))
        {
            Put(zip, "backup.json", "{\"Program\":\"Crystal Folders\",\"Version\":1,\"Time\":\"\"}");
            Put(zip, "Library/../../evil.ico", "x");
            Put(zip, "Library/..\\..\\evil.ico", "x");
            Put(zip, "Icons/../evil.ico", "x");
            Put(zip, "Icons/other.ico", "x");
            Put(zip, "Symbols/../evil.png", "x");
            Put(zip, "Symbols/a:b/c.png", "x");
            Put(zip, "evil.txt", "x");
            Put(zip, "Looks/looks.json", "[{\"Id\":\"../../evil\",\"Name\":\"evil\"}]");
        }
        Assert.Null(Backup.Restore(New, Copy));
        Assert.Equal(new[] { Copy }, Directory.GetFiles(_root));
        Assert.DoesNotContain(Directory.GetFiles(_root, "*", SearchOption.AllDirectories), f => f.Contains("evil") || f.Contains("other"));
        Assert.Empty(new LookStore(New).List());
    }

    private static void Put(ZipArchive zip, string name, string text)
    {
        using var to = zip.CreateEntry(name).Open();
        var bytes = Encoding.UTF8.GetBytes(text);
        to.Write(bytes, 0, bytes.Length);
    }

    [Fact]
    public void The_icon_of_a_folder_is_read_whoever_gave_it()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "a")).FullName;
        Assert.Null(FolderIcon.Read(folder));
        new Customizer(Old).Apply(new[] { folder }, Icon(5), true);
        Assert.Equal(Icon(5), FolderIcon.Read(folder));
        void Name(string text) { File.SetAttributes(Path.Combine(folder, "desktop.ini"), FileAttributes.Normal); File.WriteAllText(Path.Combine(folder, "desktop.ini"), "[.ShellClassInfo]\r\n" + text, Encoding.Unicode); }
        Name("IconResource=%SystemRoot%\\System32\\shell32.dll,3");
        Assert.NotNull(FolderIcon.Read(folder));
        Name("IconFile=shell32.dll\r\nIconIndex=-4");
        Assert.Equal(new byte[] { 0, 0, 1, 0 }, FolderIcon.Read(folder)!.Take(4));
        Name("IconResource=C:\\nowhere\\none.ico,0");
        Assert.Null(FolderIcon.Read(folder));
        Name("IconResource=a|<b\",0");
        Assert.Null(FolderIcon.Read(folder));
    }

    [Fact]
    public void A_note_is_put_on_a_folder_without_touching_its_icon()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "n")).FullName;
        var engine = new Customizer(Old);
        Assert.Equal("", Customizer.NoteOf(folder));
        Assert.Equal(1, engine.Note(folder, "  عقود\r\n2026 = مهم ").Changed);
        Assert.Equal("عقود 2026 = مهم", Customizer.NoteOf(folder));
        var iconOp = engine.Apply(new[] { folder }, Icon(5), true);
        Assert.Equal("عقود 2026 = مهم", Customizer.NoteOf(folder));
        var step = engine.Note(folder, "@other");
        Assert.Equal("other", Customizer.NoteOf(folder));
        Assert.Equal(Icon(5), FolderIcon.Read(folder));
        engine.Undo(step.Operation!);
        Assert.Equal("عقود 2026 = مهم", Customizer.NoteOf(folder));
        engine.Reset(new[] { folder });
        Assert.Equal("عقود 2026 = مهم", Customizer.NoteOf(folder));
        Assert.Null(FolderIcon.Read(folder));
        Assert.Equal(1, engine.Note(folder, " ").Changed);
        Assert.Empty(Directory.GetFiles(folder));
        Assert.Equal(1, engine.Note(folder, "").AlreadyRight);
        engine.Note(folder, new string('x', 900));
        Assert.Equal(Customizer.LongestNote, Customizer.NoteOf(folder).Length);
        // The text of Windows on its own folders stays
        File.SetAttributes(Path.Combine(folder, "desktop.ini"), FileAttributes.Normal);
        File.WriteAllText(Path.Combine(folder, "desktop.ini"), "[.ShellClassInfo]\r\nInfoTip=@%SystemRoot%\\system32\\shell32.dll,-12688\r\n", Encoding.Unicode);
        Assert.Equal("", Customizer.NoteOf(folder));
        Assert.Equal(1, engine.Note(folder, "").AlreadyRight);
    }

    [Fact]
    public void Every_shape_is_drawn_and_none_is_like_another()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                foreach (var size in new[] { 16, 48, 256 })
                {
                    var all = Enum.GetValues(typeof(FolderForm)).Cast<FolderForm>().Select(f =>
                    {
                        var frame = Pictures.Frame(size, dc => FolderArt.Draw(dc, size, Colors.Teal, "", Letters, null, false, Finish.Plain.With(f)));
                        return Convert.ToBase64String(IconFile.Create(new[] { frame }));
                    }).ToList();
                    Assert.Equal(all.Count, all.Distinct().Count());
                }
                foreach (FolderForm f in Enum.GetValues(typeof(FolderForm)))
                {
                    var shape = FolderShape.Of(f);
                    Assert.True(shape.Front.Bounds.Width > 50 && new System.Windows.Rect(0, 0, 100, 100).Contains(shape.Room));
                }
            }
            catch (Exception e) { error = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
        Assert.Equal(FolderForm.Classic, new Finish(100, 4, "", null, (FolderForm)99).Form);
        Assert.False(Finish.Plain.With(FolderForm.Open).IsAdjusted);
    }

    private static readonly FontFamily Letters = new("Segoe UI");
}
