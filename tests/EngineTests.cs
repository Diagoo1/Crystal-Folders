using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using CrystalFolders.Engine;
using Xunit;

public class EngineTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CrystalFoldersTests", Guid.NewGuid().ToString("N"));
    private readonly Customizer _engine;
    private static readonly byte[] Blue = Icon(200), Red = Icon(90);

    public EngineTests() { Directory.CreateDirectory(_root); _engine = new Customizer(Path.Combine(_root, "data")); }

    public void Dispose()
    {
        foreach (var path in Directory.GetFileSystemEntries(_root, "*", SearchOption.TopDirectoryOnly))
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) Directory.Delete(path);
        foreach (var path in Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(path, Directory.Exists(path) ? FileAttributes.Directory : FileAttributes.Normal);
        Directory.Delete(_root, true);
    }

    private static byte[] Icon(byte tone) => IconFile.Create(new[] { 16, 32, 48 }.Select(n => new IconFrame(n, Enumerable.Repeat(tone, n * n * 4).ToArray())).ToArray());
    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
    private static string Ini(string folder) => Path.Combine(folder, "desktop.ini");
    private static DesktopIni Read(string folder) => DesktopIni.Parse(File.ReadAllBytes(Ini(folder)));
    private static string[] Files(string folder) => Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(n => n).ToArray()!;
    private Outcome Apply(string folder, byte[] icon, bool inside = true) => _engine.Apply(new[] { folder }, icon, inside);

    [Fact]
    public void Apply_writes_a_hidden_icon_that_Windows_can_read()
    {
        var f = Folder("صور العائلة");
        Assert.Equal(1, Apply(f, Blue).Changed);
        var icon = Path.Combine(f, Read(f).Icon!);
        Assert.False(Path.IsPathRooted(Read(f).Icon));
        Assert.Equal(FileAttributes.Hidden | FileAttributes.System, File.GetAttributes(icon) & (FileAttributes.Hidden | FileAttributes.System));
        Assert.True(File.GetAttributes(f).HasFlag(FileAttributes.ReadOnly));
        using var read = new System.Drawing.Icon(icon, 32, 32);
        Assert.Equal(32, read.Width);
    }

    [Fact] // Windows needs another date to show the new icon, but the order by date has to stay
    public void The_date_of_the_folder_stays_except_for_a_tiny_step()
    {
        var f = Folder("dated"); Folder(@"dated\inside");
        var date = new DateTime(2020, 5, 1, 10, 30, 0, DateTimeKind.Utc);
        Directory.SetLastWriteTimeUtc(f, date);
        var last = date;
        void Check()
        {
            var now = Directory.GetLastWriteTimeUtc(f);
            Assert.NotEqual(last, now);
            Assert.InRange(now, date, date.AddSeconds(8));
            last = now;
        }
        var first = Apply(f, Blue); Check();
        var second = Apply(f, Red); Check();
        _engine.Undo(second.Operation!); Check();
        _engine.Undo(first.Operation!); Check();
    }

    [Fact] // 0.3: the second time failed, and the folder lost its first icon
    public void Changing_the_icon_again_works_and_leaves_one_icon_file()
    {
        var f = Folder("a");
        Apply(f, Blue);
        var second = Apply(f, Red);
        Assert.Equal(1, second.Changed);
        Assert.Empty(second.Failures);
        Assert.Equal(2, Files(f).Length);
        Assert.True(File.Exists(Path.Combine(f, Read(f).Icon!)));
    }

    [Fact] // 0.3: the whole file was thrown away
    public void Names_and_settings_of_others_stay()
    {
        var f = Folder("docs");
        File.WriteAllText(Ini(f), "\r\n[.ShellClassInfo]\r\nLocalizedResourceName=@%SystemRoot%\\system32\\shell32.dll,-21770\r\nIconResource=%SystemRoot%\\system32\\imageres.dll,-112\r\nIconFile=%SystemRoot%\\system32\\shell32.dll\r\nIconIndex=-235\r\n[ViewState]\r\nMode=4\r\n", Encoding.Unicode);
        var before = File.ReadAllBytes(Ini(f));
        Apply(f, Blue);
        var text = File.ReadAllText(Ini(f), Encoding.Unicode);
        Assert.Contains("LocalizedResourceName=@%SystemRoot%\\system32\\shell32.dll,-21770", text);
        Assert.Contains("Mode=4", text);
        Assert.DoesNotContain("IconIndex", text);

        // Reset gives this folder back the icon of Windows, not a plain yellow one
        Assert.Equal(1, _engine.Reset(new[] { f }).Changed);
        Assert.Equal("%SystemRoot%\\system32\\imageres.dll,-112", Read(f).IconResource);
        Assert.Contains("LocalizedResourceName", File.ReadAllText(Ini(f), Encoding.Unicode));

        foreach (var step in _engine.Journal.List()) Assert.Empty(_engine.Undo(step).Failures);
        Assert.Equal(before, File.ReadAllBytes(Ini(f)));
    }

    [Fact]
    public void Nothing_in_the_folder_names_the_program()
    {
        var f = Folder("plain");
        Apply(f, Blue);
        Assert.DoesNotContain(Files(f), n => n.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0);
        Assert.Equal(new[] { "[.ShellClassInfo]", "IconResource=" + Files(f).Single(n => n.EndsWith(".ico")) + ",0" }, File.ReadAllLines(Ini(f)));
    }

    [Theory]
    [InlineData("Folder Icon By: Crystal Folders", "Developer: Tarek Sadek")]
    [InlineData("أيقونة المجلد بواسطة: كريستال فولدرز", "المطور: طارق صادق")]
    [InlineData("Icono de carpeta por: Crystal Folders", "Desarrollador: Tarek Sadek")]
    [InlineData("Icône de dossier par : Crystal Folders", "Développeur: Tarek Sadek")]
    [InlineData("Значок папки: Crystal Folders", "Разработчик: Tarek Sadek")]
    public void The_signature_of_old_versions_goes_and_undo_brings_it_back(string by, string who)
    {
        var f = Folder("signed");
        var line = "; " + new string('=', 45);
        File.WriteAllText(Ini(f), $"{line}\r\n; {by}\r\n; {who}\r\n; 2026-06-17 22:45:58\r\n{line}\r\n\r\n; mine\r\n[.ShellClassInfo]\r\nIconResource=folder_icon.ico,0\r\nInfoTip=x\r\n", Encoding.Unicode);
        File.WriteAllBytes(Path.Combine(f, "folder_icon.ico"), Red);
        var start = File.ReadAllBytes(Ini(f));
        Apply(f, Blue);
        var icon = Files(f).Single(n => n.EndsWith(".ico"));
        Assert.Equal(new[] { "; mine", "[.ShellClassInfo]", "IconResource=" + icon + ",0", "InfoTip=x" }, File.ReadAllLines(Ini(f)));
        _engine.Undo(_engine.Journal.List()[0]);
        Assert.Equal(start, File.ReadAllBytes(Ini(f)));
        Assert.Equal(new[] { "desktop.ini", "folder_icon.ico" }, Files(f));
    }

    [Fact]
    public void An_icon_file_of_version_1_0_is_replaced_and_a_strange_one_stays()
    {
        var f = Folder("before");
        var old = Customizer.NameOf(Red);
        File.WriteAllBytes(Path.Combine(f, old), Red);
        File.WriteAllText(Ini(f), "[.ShellClassInfo]\r\nIconResource=" + old + ",0\r\n", Encoding.Unicode);
        File.WriteAllText(Path.Combine(f, "icon-0123456789.ico"), "of the user");
        Apply(f, Red); // even with the same look
        Assert.Equal(new[] { "desktop.ini", "icon-0123456789.ico", Customizer.NameInside(old) }.OrderBy(n => n), Files(f));
        Apply(f, Blue);
        Assert.DoesNotContain(Customizer.NameInside(old), Files(f));
        _engine.Reset(new[] { f });
        Assert.Equal(new[] { "icon-0123456789.ico" }, Files(f));
    }

    // As another program left it, after a copy that lost the marks
    private string Copied(string name, string text = "[.ShellClassInfo]\r\nIconResource=\"EE511F77.ico\",0\r\n[Generator]\r\nName=LovelyFolders\r\n", bool icon = true)
    {
        var f = Folder(name);
        File.WriteAllText(Ini(f), text, Encoding.ASCII);
        if (icon) File.WriteAllBytes(Path.Combine(f, "EE511F77.ico"), Red);
        return f;
    }
    private static bool Has(string path, FileAttributes mark) => (File.GetAttributes(path) & mark) != 0;

    [Fact]
    public void Repair_shows_the_look_of_another_program_again_and_undo_takes_it_back()
    {
        var f = Copied("hotel");
        var icon = Path.Combine(f, "EE511F77.ico");
        var start = File.ReadAllBytes(Ini(f));
        var marks = new[] { Ini(f), icon }.Select(File.GetAttributes).ToArray();
        Assert.Equal(LookState.Repairable, _engine.StateOf(f));
        Assert.Equal(1, _engine.Repair(new[] { f }).Changed);
        Assert.Equal(start, File.ReadAllBytes(Ini(f)));
        Assert.True(Has(f, FileAttributes.ReadOnly) && Has(Ini(f), FileAttributes.Hidden) && Has(icon, FileAttributes.Hidden));
        Assert.Equal(LookState.Fine, _engine.StateOf(f));
        Assert.Equal(1, _engine.Repair(new[] { f }).AlreadyRight);

        var step = _engine.Journal.List().Single();
        Assert.Equal(OperationKind.Repair, step.Kind);
        Assert.Equal(1, _engine.Undo(step).Changed);
        Assert.Equal(marks, new[] { Ini(f), icon }.Select(File.GetAttributes));
        Assert.False(Has(f, FileAttributes.ReadOnly));
        Assert.Equal(LookState.Repairable, _engine.StateOf(f));
    }

    [Fact]
    public void Repair_finds_the_icon_that_came_along_with_the_folder()
    {
        var f = Copied("moved", "[.ShellClassInfo]\r\nIconResource=Q:\\Old place\\EE511F77.ico,0\r\nInfoTip=x\r\n");
        Assert.Equal(1, _engine.Repair(new[] { f }).Changed);
        Assert.Equal(new[] { "[.ShellClassInfo]", "IconResource=EE511F77.ico,0", "InfoTip=x" }, File.ReadAllLines(Ini(f)));
        Assert.Equal(LookState.Fine, _engine.StateOf(f));

        // Kept in the program, whose folder has another name since Windows was set up again
        Apply(Folder("other"), Blue, inside: false);
        var g = Copied("kept", "[.ShellClassInfo]\r\nIconResource=C:\\Users\\Before\\AppData\\Local\\Crystal Folders\\Icons\\" + Customizer.NameOf(Blue) + ",0\r\n", icon: false);
        Assert.Equal(1, _engine.Repair(new[] { g }).Changed);
        Assert.Equal(Blue, FolderIcon.Read(g));
    }

    [Fact]
    public void Only_a_look_that_is_there_is_offered_for_repair()
    {
        var gone = Copied("gone", icon: false);
        Assert.Equal(LookState.Lost, _engine.StateOf(gone));
        Assert.Equal(0, _engine.Repair(new[] { gone }).Changed);
        Assert.Equal(1, _engine.Reset(new[] { gone }).Changed);
        Assert.Equal(LookState.Fine, _engine.StateOf(gone));
        var mine = Folder("mine");
        Assert.Equal(LookState.Fine, _engine.StateOf(mine));
        Apply(mine, Blue);
        Assert.Equal(LookState.Fine, _engine.StateOf(mine));
        Assert.Equal(LookState.Fine, _engine.StateOf(Copied("note", "[.ShellClassInfo]\r\nInfoTip=x\r\n")));
        Assert.Equal(LookState.Fine, _engine.StateOf(Path.Combine(_root, "not there")));
    }

    [Fact]
    public void Pin_keeps_the_icon_each_folder_has_now_and_undo_takes_it_back()
    {
        string Given(string name, string resource)
        {
            var f = Copied(name, "[.ShellClassInfo]\r\nIconResource=" + resource + "\r\nInfoTip=x\r\n", icon: false);
            File.SetAttributes(Ini(f), FileAttributes.Hidden | FileAttributes.System);
            File.SetAttributes(f, FileAttributes.ReadOnly);
            return f;
        }
        var mine = Path.Combine(Folder("elsewhere"), "mine.ico");
        File.WriteAllBytes(mine, Red);
        var all = new[] { Given("windows", "%SystemRoot%\\system32\\imageres.dll,-108"), Given("shell", "%SystemRoot%\\System32\\SHELL32.dll,43"), Given("other", mine + ",0") };
        var start = all.Select(f => File.ReadAllBytes(Ini(f))).ToArray();
        var icons = all.Select(f => FolderIcon.Read(f)!).ToArray();
        Assert.All(all, f => Assert.True(_engine.CanPin(f)));
        Assert.Equal(3, _engine.Pin(all).Changed);
        File.Delete(mine);
        for (var i = 0; i < all.Length; i++)
        {
            Assert.False(_engine.CanPin(all[i]));
            Assert.Equal(icons[i], FolderIcon.Read(all[i]));
            Assert.Equal(icons[i], File.ReadAllBytes(Path.Combine(all[i], Read(all[i]).Icon!)));
            Assert.Equal("x", Read(all[i]).Note);
        }
        Assert.Equal(3, icons.Select(Convert.ToBase64String).Distinct().Count());
        Assert.Equal(3, _engine.Pin(all).AlreadyRight);
        Assert.Equal(3, _engine.Undo(_engine.Journal.List().Single()).Changed);
        Assert.Equal(start, all.Select(f => File.ReadAllBytes(Ini(f))));
        Assert.All(all, f => Assert.Equal(new[] { "desktop.ini" }, Files(f)));
    }

    [Fact]
    public void Only_an_icon_from_elsewhere_is_offered_to_be_kept()
    {
        Assert.False(_engine.CanPin(Folder("plain")));
        Assert.False(_engine.CanPin(Copied("broken")));
        var f = Folder("ours");
        Apply(f, Blue);
        Assert.False(_engine.CanPin(f));
        Apply(f, Blue, inside: false);
        Assert.True(_engine.CanPin(f));
        Assert.Equal(1, _engine.Pin(new[] { f }).Changed);
        Assert.Equal(new[] { "desktop.ini", Customizer.NameInside(Customizer.NameOf(Blue)) }, Files(f));
    }

    [Fact]
    public void A_program_that_lends_its_icon_stays_in_sight()
    {
        var f = Copied("tool", "[.ShellClassInfo]\r\nIconResource=tool.exe,0\r\n", icon: false);
        var tool = Path.Combine(f, "tool.exe");
        File.WriteAllText(tool, "x");
        Assert.Equal(1, _engine.Repair(new[] { f }).Changed);
        Assert.False(Has(tool, FileAttributes.Hidden));
        Apply(f, Blue);
        Assert.False(Has(tool, FileAttributes.Hidden));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void The_icon_of_another_program_is_hidden_and_not_deleted(bool reset)
    {
        var f = Copied("left");
        var icon = Path.Combine(f, "EE511F77.ico");
        if (reset) _engine.Reset(new[] { f }); else Apply(f, Blue);
        Assert.True(Has(icon, FileAttributes.Hidden));
        Assert.Equal(Red, File.ReadAllBytes(icon));
        _engine.Undo(_engine.Journal.List()[0]);
        Assert.False(Has(icon, FileAttributes.Hidden));
        Assert.Equal(new[] { "desktop.ini", "EE511F77.ico" }, Files(f));
    }

    [Fact]
    public void Reset_leaves_the_icon_of_Windows_alone()
    {
        var f = Folder("music");
        File.WriteAllText(Ini(f), "[.ShellClassInfo]\r\nIconResource=%SystemRoot%\\system32\\imageres.dll,-108\r\n", Encoding.Unicode);
        var before = File.ReadAllBytes(Ini(f));
        Assert.Equal(1, _engine.Reset(new[] { f }).AlreadyRight);
        Assert.Equal(before, File.ReadAllBytes(Ini(f)));
    }

    [Fact]
    public void Reset_removes_everything_this_program_added()
    {
        var f = Folder("b");
        File.WriteAllText(Path.Combine(f, "mine.ico"), "x");
        Apply(f, Blue);
        Assert.Equal(1, _engine.Reset(new[] { f }).Changed);
        Assert.Equal(new[] { "mine.ico" }, Files(f));
        Assert.False(File.GetAttributes(f).HasFlag(FileAttributes.ReadOnly));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Undo_brings_back_each_step_exactly(bool inside)
    {
        var f = Folder("c");
        File.WriteAllText(Ini(f), "[.ShellClassInfo]\r\nInfoTip=مرحبا\r\nIconResource=folder_icon.ico,0\r\n", Encoding.Unicode);
        File.SetAttributes(Ini(f), FileAttributes.Hidden | FileAttributes.System);
        File.WriteAllBytes(Path.Combine(f, "folder_icon.ico"), Red);
        File.SetAttributes(Path.Combine(f, "folder_icon.ico"), FileAttributes.Hidden | FileAttributes.System);
        var start = File.ReadAllBytes(Ini(f));

        Apply(f, Blue, inside);
        Assert.DoesNotContain("folder_icon.ico", Files(f));
        var middle = File.ReadAllBytes(Ini(f));
        var middleFiles = Files(f);
        Apply(f, Red, inside);

        var steps = _engine.Journal.List();
        // The older step has to wait for the newer one
        Assert.Equal(Problem.ChangedSince, _engine.Undo(steps[1]).Failures.Single().Problem);
        Assert.Equal(1, _engine.Undo(steps[0]).Changed);
        Assert.Equal(middle, File.ReadAllBytes(Ini(f)));
        Assert.Equal(middleFiles, Files(f));
        Assert.Equal(1, _engine.Undo(steps[1]).Changed);
        Assert.Equal(start, File.ReadAllBytes(Ini(f)));
        Assert.Equal(new[] { "desktop.ini", "folder_icon.ico" }, Files(f));
        Assert.Equal(Red, File.ReadAllBytes(Path.Combine(f, "folder_icon.ico")));
        Assert.False(File.GetAttributes(f).HasFlag(FileAttributes.ReadOnly));
        Assert.All(_engine.Journal.List(), s => Assert.True(s.Undone));
    }

    [Fact]
    public void Undo_does_not_overwrite_what_the_user_changed_since()
    {
        var f = Folder("d");
        var step = Apply(f, Blue).Operation!;
        File.SetAttributes(Ini(f), FileAttributes.Normal);
        File.WriteAllText(Ini(f), "[.ShellClassInfo]\r\nInfoTip=new\r\n");
        Assert.Equal(Problem.ChangedSince, _engine.Undo(step).Failures.Single().Problem);
        Assert.Contains("InfoTip=new", File.ReadAllText(Ini(f)));
    }

    [Fact] // 0.3 went out of the chosen folder through links
    public void Scanning_stays_inside_and_lists_each_folder_once()
    {
        var top = Folder("top"); var deep = Folder(@"top\one\two"); Folder("outside\\private");
        new DirectoryInfo(Folder(@"top\hidden")).Attributes |= FileAttributes.Hidden;
        var link = Path.Combine(top, "link");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{Path.Combine(_root, "outside")}\"") { UseShellExecute = false, CreateNoWindow = true })!.WaitForExit();
        try
        {
            Assert.True(Directory.Exists(Path.Combine(link, "private")));
            Assert.Equal(new[] { top, deep, Path.Combine(top, "one") }.OrderBy(p => p), FolderScanner.Collect(new[] { top, deep }, true).OrderBy(p => p));
            Assert.Equal(new[] { top }, FolderScanner.Collect(new[] { top }, false));
        }
        finally { Directory.Delete(link); }
    }

    [Fact]
    public void A_folder_that_refuses_is_named_and_the_others_go_on()
    {
        var locked = Folder("locked"); var good = Folder("good");
        var info = new DirectoryInfo(locked);
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles | FileSystemRights.WriteAttributes, AccessControlType.Deny);
        var rights = info.GetAccessControl(); rights.AddAccessRule(rule); info.SetAccessControl(rights);
        try
        {
            var result = _engine.Apply(new[] { locked, Path.Combine(_root, "gone"), Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.System), good }, Blue, true);
            Assert.Equal(1, result.Changed);
            Assert.Equal(new[] { Problem.Denied, Problem.Missing, Problem.Protected, Problem.Protected }, result.Failures.Select(x => x.Problem));
            Assert.Empty(Files(locked));
        }
        finally { rights.RemoveAccessRule(rule); info.SetAccessControl(rights); }
    }

    [Fact]
    public void A_file_in_use_leaves_the_folder_as_it_was()
    {
        var f = Folder("busy");
        Apply(f, Blue);
        var before = Files(f);
        using (new FileStream(Ini(f), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var result = Apply(f, Red);
            Assert.Equal(0, result.Changed);
            Assert.Contains(result.Failures.Single().Problem, new[] { Problem.InUse, Problem.Denied });
        }
        Assert.Equal(before, Files(f));
        Assert.True(File.Exists(Path.Combine(f, Read(f).Icon!)));
    }

    [Fact]
    public void Stopping_keeps_what_is_done_and_it_can_be_undone()
    {
        var folders = Enumerable.Range(0, 20).Select(i => Folder("many" + i)).ToArray();
        var stop = new CancellationTokenSource();
        var result = _engine.Apply(folders, Blue, true, progress: new Now(n => { if (n == 5) stop.Cancel(); }), stop: stop.Token);
        Assert.True(result.Stopped);
        Assert.Equal(5, result.Changed);
        Assert.Equal(5, _engine.Undo(_engine.Journal.List().Single()).Changed);
        Assert.All(folders, f => Assert.Empty(Files(f)));
    }

    [Fact]
    public void Applying_the_same_look_twice_does_nothing()
    {
        var f = Folder("same");
        Apply(f, Blue);
        Assert.Equal(1, Apply(f, Blue).AlreadyRight);
        Assert.Single(_engine.Journal.List());
    }

    [Fact]
    public void A_history_cut_short_by_a_power_cut_is_still_read()
    {
        Apply(Folder("p1"), Blue);
        File.AppendAllText(Directory.GetFiles(Path.Combine(_root, "data", "History"), "*.jsonl").Single(), "{\"Path\":\"C:\\\\hal");
        Assert.Equal(1, _engine.Journal.List().Single().Count);
        Assert.Equal(1, _engine.Undo(_engine.Journal.List().Single()).Changed);
    }

    [Fact]
    public void Arabic_text_survives_in_a_file_written_the_old_way()
    {
        var ini = DesktopIni.Parse(Encoding.Default.GetBytes("[.shellclassinfo]\nInfoTip=caf\n")).WithIcon(@"C:\صور\أيقونة.ico,0");
        var again = DesktopIni.Parse(ini.ToBytes());
        Assert.Equal(@"C:\صور\أيقونة.ico", again.Icon);
        Assert.False(again.IsEmpty);
        Assert.True(DesktopIni.Parse(Encoding.Unicode.GetBytes("; a comment\r\n[.ShellClassInfo]\r\n")).IsEmpty);
    }

    private class Now : IProgress<int>
    {
        private readonly Action<int> _act;
        public Now(Action<int> act) { _act = act; }
        public void Report(int value) => _act(value);
    }
}
