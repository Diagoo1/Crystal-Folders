using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media;
using CrystalFolders;
using CrystalFolders.Engine;
using Microsoft.Win32;
using Xunit;

public class LookTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CrystalFoldersTests", Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose()
    {
        foreach (var d in Directory.GetDirectories(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(d, FileAttributes.Directory);
        foreach (var f in Directory.GetFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(_root, true);
    }
    private static byte[] Icon(byte n) => IconFile.Create(new[] { new IconFrame(16, Enumerable.Repeat(n, 16 * 16 * 4).ToArray()) });

    [Theory]
    [InlineData("Photos 2024", "Image")]
    [InlineData("My_WorkFiles", "Work")]
    [InlineData("صور الرحلة", "Image")]
    [InlineData("الشغل", "Work")]
    [InlineData("فواتير شغل", "Receipt")]
    [InlineData("أغاني قديمة", "Archive")]
    [InlineData("Música", "Music")]
    [InlineData("Téléchargements", "Download")]
    [InlineData("Фотографии", "Image")]
    [InlineData("Carpet", null)] // a car is not in it
    [InlineData("xyz 12", null)]
    [InlineData("", null)]
    public void A_name_gets_the_symbol_that_suits_it(string name, string? symbol) => Assert.Equal(symbol, NameRules.Find(name)?.Symbol);

    [Fact]
    public void Every_rule_names_a_symbol_and_a_colour_of_the_program()
    {
        var code = File.ReadAllText(Path.Combine(LanguageTests.Source(), "Looks.cs"));
        Assert.All(NameRules.Rules, r =>
        {
            Assert.Matches($"new\\(\"{r.Symbol}\", I\\.", code);
            Assert.Matches($"new\\(\"{r.Color}\", \"#", code);
            Assert.DoesNotContain("", r.Words);
        });
    }

    [Fact]
    public void A_word_of_the_own_look_must_be_whole()
    {
        Assert.True(NameRules.Has("2024 عملاء القاهرة", "عملاء"));
        Assert.True(NameRules.Has("Big Clients Cairo", "clients big"));
        Assert.False(NameRules.Has("Clientsx", "Clients"));
        Assert.False(NameRules.Has("Clients", "12"));
    }

    [Fact]
    public void Looks_are_kept_and_one_of_the_same_name_is_replaced()
    {
        var store = new LookStore(_root);
        Assert.Empty(store.List());
        var a = store.Save(new SavedLook { Name = " Clients ", Color = "Blue", Symbol = "People", Size = 120, Stamp = "Done" }, Icon(1), null);
        store.Save(new SavedLook { Name = "Trips" }, Icon(2), new byte[] { 9 });
        var oldIcon = store.IconOf(a.Id);
        store.Save(new SavedLook { Name = "clients", Color = "Red" }, Icon(3), null);
        var list = new LookStore(_root).List();
        Assert.Equal(new[] { "clients/Red", "Trips/" }, list.Select(l => l.Name + "/" + l.Color));
        Assert.True(list[1].Picture && File.Exists(store.PictureOf(list[1].Id)));
        Assert.False(File.Exists(oldIcon));
        Assert.Equal(Icon(3), File.ReadAllBytes(store.IconOf(list[0].Id)));
        store.Delete(list[1].Id);
        Assert.Single(store.List());
        Assert.Equal(2, Directory.GetFiles(Path.Combine(_root, "Looks")).Length); // the list and one icon
        Assert.Throws<ArgumentException>(() => store.IconOf("..\\settings"));
        File.WriteAllText(Path.Combine(_root, "Looks", "looks.json"), "broken");
        Assert.Empty(store.List());
    }

    [Fact]
    public void Different_icons_are_put_on_as_one_step_and_undone_together()
    {
        var engine = new Customizer(Path.Combine(_root, "data"));
        string One(string n) => Directory.CreateDirectory(Path.Combine(_root, "f", n)).FullName;
        var icons = new Dictionary<string, byte[]> { [One("a")] = Icon(1), [One("b")] = Icon(2), [One("c")] = Icon(1) };
        Assert.DoesNotContain(icons.Keys, Customizer.HasIcon);
        var outcome = engine.ApplyEach(icons, true);
        Assert.Equal((3, 0), (outcome.Changed, outcome.Failures.Count));
        Assert.All(icons, i => { Assert.True(Customizer.HasIcon(i.Key)); Assert.Equal(i.Value, File.ReadAllBytes(Path.Combine(i.Key, Customizer.NameInside(Customizer.NameOf(i.Value))))); });
        Assert.Single(engine.Journal.List());
        engine.Undo(outcome.Operation!);
        Assert.All(icons.Keys, f => Assert.Empty(Directory.GetFiles(f)));
    }

    [Fact]
    public void The_menu_has_the_looks_and_loses_them_again()
    {
        var place = @"Software\CrystalFoldersTests\Looks" + Guid.NewGuid().ToString("N");
        try
        {
            var menu = new ExplorerMenu(place);
            var looks = Enumerable.Range(0, 20).Select(i => new ExplorerMenu.Look("id" + i, i == 0 ? "A & B" : "L" + i, $@"D:\{i}.ico")).ToList();
            menu.TurnOn(@"D:\My Programs\C.exe", "Change", "Convert", looks, "Looks", "Back", "--data \"D:\\x\"");
            using (var list = Registry.CurrentUser.OpenSubKey(place + @"\Directory\shell\CrystalFoldersLooks\shell")!)
            {
                Assert.Equal(16, list.SubKeyCount);
                using var first = list.OpenSubKey("00")!;
                Assert.Equal(("A && B", @"D:\0.ico"), (first.GetValue("MUIVerb"), first.GetValue("Icon")));
                using var start = first.OpenSubKey("command")!;
                Assert.Equal("\"D:\\My Programs\\C.exe\" --data \"D:\\x\" --look id0 \"%1\"", start.GetValue(""));
                using var last = list.OpenSubKey(@"99\command")!;
                Assert.EndsWith("--look reset \"%1\"", (string)last.GetValue("")!);
            }
            menu.TurnOn(@"D:\C.exe", "Change", "Convert", new List<ExplorerMenu.Look>());
            using (var shell = Registry.CurrentUser.OpenSubKey(place + @"\Directory\shell")!) Assert.Equal(new[] { "CrystalFolders" }, shell.GetSubKeyNames());
            menu.TurnOn(@"D:\C.exe", "Change", "Convert", looks);
            menu.TurnOff();
            using (var shell = Registry.CurrentUser.OpenSubKey(place + @"\Directory\shell")!) Assert.Empty(shell.GetSubKeyNames());
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(place, false); }
    }

    [Fact]
    public void Wrong_values_for_a_finish_become_the_usual_ones()
    {
        var finish = new Finish(9000, -3, "blue", null);
        Assert.True(finish.IsPlain);
        Assert.Equal((-1, 1), (new Finish(100, 6, "", null).Column, new Finish(100, 6, "", null).Row));
        Assert.Equal(Colors.White, new Finish(100, 4, "", null).InkOn(Colors.Black));
        Assert.Equal(Color.FromRgb(1, 2, 3), new Finish(100, 4, "#010203", null).InkOn(Colors.Black));
    }
}
