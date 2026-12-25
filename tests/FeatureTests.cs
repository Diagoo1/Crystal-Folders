using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using CrystalFolders;
using CrystalFolders.Engine;
using Xunit;

public class FeatureTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CrystalFoldersTests", Guid.NewGuid().ToString("N"))).FullName;
    private static readonly string System32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
    public void Dispose() => Directory.Delete(_root, true);

    // ---- Icons inside programs ----

    [Theory]
    [InlineData("shell32.dll", 200)]
    [InlineData("imageres.dll", 100)] // in Windows 10 and 11 its icons are in another file
    public void Icons_of_windows_are_found_with_their_sizes(string file, int least)
    {
        var icons = IconExtractor.Read(Path.Combine(System32, file));
        Assert.True(icons.Count >= least, icons.Count.ToString());
        Assert.True(icons.Count(i => Pictures.FromIcon(i, 256).PixelWidth == 256) > least / 2);
        // Some of them are blank, and only in 16 x 16
        Assert.True(icons.Count(i => Pictures.IsBlank(Pictures.FromIcon(i, 256))) < 20);
        foreach (var icon in icons.Take(40).Where(i => !Pictures.IsBlank(Pictures.FromIcon(i, 256)))) Assert.True(Pictures.FromIcon(icon, 32).PixelWidth >= 32);
    }

    [Fact]
    public void An_icon_that_was_put_into_a_program_comes_out_the_same()
    {
        // The test program itself has none: one of Windows, out and in again as a file
        var icon = IconExtractor.Read(Path.Combine(System32, "shell32.dll"))[3];
        using var windows = new System.Drawing.Icon(new MemoryStream(icon), 32, 32);
        Assert.Equal(32, windows.Width);
        Assert.Equal(6 + BitConverter.ToUInt16(icon, 4) * 16, BitConverter.ToInt32(icon, 6 + 12)); // the first picture follows the head
    }

    [Fact]
    public void A_file_that_is_no_program_is_refused_as_expected()
    {
        var file = Path.Combine(_root, "text.exe");
        File.WriteAllText(file, "this is text");
        Assert.True(Pictures.Unreadable(Record.Exception(() => IconExtractor.Read(file))));
        Assert.True(Pictures.Unreadable(Record.Exception(() => IconExtractor.Read(Path.Combine(_root, "missing.dll")))));
        Assert.Empty(IconExtractor.Read(typeof(FeatureTests).Assembly.Location));
    }

    // ---- Colours ----

    [Fact]
    public void Colour_codes_are_read_and_written()
    {
        Assert.True(ColorPick.TryRead("1787e0", out var color));
        Assert.Equal("#1787E0", ColorPick.Write(color));
        foreach (var wrong in new[] { "", "#12345", "#1234567", "Blue", "#GG0000" }) Assert.False(ColorPick.TryRead(wrong, out _));
        Assert.Equal(new[] { Colors.Red, Colors.Lime, Colors.Blue, Colors.White, Colors.Black }, new[] { ColorPick.FromHsv(0, 1, 1), ColorPick.FromHsv(120, 1, 1), ColorPick.FromHsv(240, 1, 1), ColorPick.FromHsv(77, 0, 1), ColorPick.FromHsv(77, 1, 0) });
    }

    // ---- Update ----

    private const string From = "https://github.com/Diagoo1/";
    private static string Page(string tag, string file, string url, string? digest) =>
        $"{{\"tag_name\":\"{tag}\",\"extra\":[1],\"assets\":[{{\"name\":\"other.zip\",\"browser_download_url\":\"{url}\"}},{{\"name\":\"{file}\",\"browser_download_url\":\"{url}\"{(digest == null ? "" : $",\"digest\":\"{digest}\"")}}}]}}";

    [Fact] // V3.0 has a higher number than 1.0, but it is older
    public void The_old_release_3_is_not_taken_for_a_new_version() =>
        Assert.Null(Updater.Read(Page("V3.0", "Crystal.Folders.V3.0.exe", From + "x.exe", "sha256:00"), Updater.PortableName, From));

    [Fact]
    public void A_release_is_only_downloaded_from_the_project_and_with_a_checksum()
    {
        var good = Updater.Read(Page("v1.10", Updater.PortableName, From + "x.exe", "sha256:ab"), Updater.PortableName, From)!;
        Assert.Equal(("1.10", new Version(1, 10, 0, 0), From + "x.exe", "ab"), (good.Name, good.Version, good.Url, good.Sha256));
        Assert.Null(Updater.Read(Page("1.10", Updater.PortableName, "https://example.com/x.exe", "sha256:ab"), Updater.PortableName, From)!.Url);
        Assert.Null(Updater.Read(Page("1.10", Updater.PortableName, From + "x.exe", null), Updater.PortableName, From)!.Url);
    }

    [Theory]
    [InlineData("1.1", true, UpdateState.Ready, false)]
    [InlineData("1.0.1", true, UpdateState.Ready, true)] // to another place, over a file there
    [InlineData("1.1", false, UpdateState.Failed, false)] // the file is not the one GitHub speaks of
    [InlineData("1.0", true, UpdateState.UpToDate, false)]
    public async Task An_update_replaces_the_program_only_if_the_file_is_right(string tag, bool right, UpdateState end, bool elsewhere)
    {
        var next = Enumerable.Range(0, 300000).Select(i => (byte)(i * 7)).ToArray();
        var exe = Path.Combine(_root, "Crystal.exe");
        File.WriteAllText(exe, "old");
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var address = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}/";
        probe.Stop();
        using var sha = SHA256.Create();
        var digest = "sha256:" + BitConverter.ToString(sha.ComputeHash(right ? next : new byte[1])).Replace("-", "").ToLowerInvariant();
        using var server = new HttpListener();
        server.Prefixes.Add(address);
        server.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                HttpListenerContext c;
                try { c = await server.GetContextAsync(); } catch (Exception) { return; }
                var answer = c.Request.Url!.AbsolutePath == "/file" ? next : Encoding.UTF8.GetBytes(Page(tag, Updater.PortableName, address + "file", digest));
                c.Response.ContentLength64 = answer.Length;
                c.Response.OutputStream.Write(answer, 0, answer.Length);
                c.Response.Close();
            }
        });

        var updater = new Updater(address, address, exe, new Version(1, 0, 0, 0));
        var seen = new List<int>();
        updater.Changed += () => seen.Add(updater.Progress);
        await updater.Check();
        await updater.Download();
        Assert.Equal(end, updater.State);
        if (elsewhere)
        {
            // A place that does not work costs nothing: another one can be chosen
            Assert.Null(updater.Install(Path.Combine(_root, "not there", "New.exe")));
            Assert.Equal(UpdateState.Ready, updater.State);
            var other = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "other")).FullName, "New.exe");
            File.WriteAllText(other, "before");
            using (File.OpenRead(other)) Assert.Null(updater.Install(other)); // in use
            Assert.Equal(other, updater.Install(other)!.Value.Key);
            Assert.Equal(next, File.ReadAllBytes(other));
            Assert.Equal(new[] { other }, Directory.GetFiles(Path.GetDirectoryName(other)!));
            Assert.Equal("old", File.ReadAllText(exe));
            Assert.Equal(new[] { "Crystal.exe" }, Directory.GetFiles(_root).Select(Path.GetFileName));
            return;
        }
        var start = updater.Install();
        if (end == UpdateState.Ready)
        {
            Assert.Equal(exe, start!.Value.Key);
            Assert.Equal(next, File.ReadAllBytes(exe));
            Assert.Equal("old", File.ReadAllText(exe + ".old"));
            Assert.Contains(seen, p => p > 0);
            await updater.DeleteOld();
        }
        else { Assert.Null(start); Assert.Equal("old", File.ReadAllText(exe)); }
        Assert.Equal(new[] { "Crystal.exe" }, Directory.GetFiles(_root).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Without_a_connection_it_says_so()
    {
        var updater = new Updater("http://localhost:9/", From, Path.Combine(_root, "a.exe"), new Version(1, 0));
        await updater.Check();
        Assert.Equal(UpdateState.Failed, updater.State);
    }
}
