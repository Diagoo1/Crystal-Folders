using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace CrystalFolders.Engine
{
    public enum UpdateState { Idle, Checking, UpToDate, Available, Downloading, Ready, OnlyOnPage, Failed }

    /// <summary>A version on GitHub that has a file for this program.</summary>
    public class Release
    {
        public string Name = "";
        public Version Version = new Version(0, 0);
        public string? Url, Sha256; // empty: only by hand from the page
    }

    /// <summary>Looks at the releases on GitHub, downloads a newer one and checks it against the SHA-256 that GitHub publishes for it.</summary>
    public class Updater
    {
        public const string SetupName = "CrystalFolders-Setup.exe", PortableName = "CrystalFolders.exe";
        private readonly string _feed, _exe, _from;
        private readonly Version _current;
        private Release? _release;
        private string? _file;
        private bool _busy;

        /// <param name="from">What the address of a file must begin with.</param>
        public Updater(string feed, string from, string exe, Version current)
        {
            _feed = feed; _from = from; _exe = exe; _current = current;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // not a matter of course on Windows 7
        }

        /// <summary>Setup leaves its uninstaller beside the program.</summary>
        public bool IsInstalled => File.Exists(Path.Combine(Path.GetDirectoryName(_exe)!, "unins000.exe"));
        public UpdateState State { get; private set; }
        public int Progress { get; private set; }
        public string NewVersion => _release?.Name ?? "";
        public event Action? Changed;

        /// <summary>Null: no release with a file of ours. The releases before 1.0 had other names and higher numbers.</summary>
        public static Release? Read(string json, string wanted, string from)
        {
            var page = (Page?)new DataContractJsonSerializer(typeof(Page)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)));
            var name = (page?.Tag ?? "").TrimStart('v', 'V');
            if (!Version.TryParse(name, out var version)) return null;
            var asset = page!.Assets?.FirstOrDefault(a => a.Name == wanted);
            if (asset?.Url == null) return null;
            var release = new Release { Name = name, Version = Full(version) };
            if (asset.Digest?.StartsWith("sha256:") == true && asset.Url.StartsWith(from, StringComparison.Ordinal)) { release.Url = asset.Url; release.Sha256 = asset.Digest.Substring(7); }
            return release;
        }

        public async Task Check()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                Set(UpdateState.Checking);
                using var http = Client(TimeSpan.FromSeconds(30));
                _release = Read(await http.GetStringAsync(_feed), IsInstalled ? SetupName : PortableName, _from);
                Set(_release == null || _release.Version <= Full(_current) ? UpdateState.UpToDate : _release.Url == null ? UpdateState.OnlyOnPage : UpdateState.Available);
            }
            catch (Exception e) when (Expected(e)) { Set(UpdateState.Failed); }
            finally { _busy = false; }
        }

        public async Task Download()
        {
            if (_busy || State != UpdateState.Available || _release?.Url == null) return;
            _busy = true;
            var file = Path.Combine(Path.GetTempPath(), "CrystalFolders-" + Guid.NewGuid().ToString("N"), IsInstalled ? SetupName : PortableName);
            try
            {
                Set(UpdateState.Downloading);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using (var http = Client(TimeSpan.FromMinutes(20)))
                using (var response = await http.GetAsync(_release.Url, HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();
                    long size = response.Content.Headers.ContentLength ?? 0, done = 0;
                    using var from = await response.Content.ReadAsStreamAsync();
                    using var to = File.Create(file);
                    var buffer = new byte[128 * 1024];
                    for (int read; (read = await from.ReadAsync(buffer, 0, buffer.Length)) > 0;)
                    {
                        await to.WriteAsync(buffer, 0, read);
                        done += read;
                        var percent = size > 0 ? (int)(100 * done / size) : 0;
                        if (percent != Progress) { Progress = percent; Changed?.Invoke(); }
                    }
                }
                if (!IsRight(file)) throw new InvalidDataException("The file does not match the SHA-256 on GitHub.");
                _file = file;
                Set(UpdateState.Ready);
            }
            catch (Exception e) when (Expected(e))
            {
                try { File.Delete(file); } catch (Exception e2) when (Expected(e2)) { }
                Set(UpdateState.Failed);
            }
            finally { _busy = false; }
        }

        /// <summary>
        /// Puts the new program in place of this one, or, if it is not installed, at another place, and then this one stays.
        /// Gives what to start once this one has closed, or null if it did not work: still <see cref="UpdateState.Ready"/> if only the place was not right.
        /// </summary>
        public KeyValuePair<string, string>? Install(string? to = null)
        {
            if (State != UpdateState.Ready || _file == null) return null;
            try { if (!IsRight(_file)) throw new InvalidDataException(); } // changed by someone since
            catch (Exception e) when (Expected(e)) { Set(UpdateState.Failed); return null; }
            to = to == null ? _exe : Path.GetFullPath(to);
            var part = to + ".new"; // whole beside its place first
            try
            {
                if (IsInstalled) return new KeyValuePair<string, string>(_file, "/SILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1");
                File.Copy(_file, part, true);
                if (!to.Equals(_exe, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(to);
                    File.Move(part, to);
                    Forget(Path.GetDirectoryName(_file)!, PortableName);
                    return new KeyValuePair<string, string>(to, "");
                }
                // Windows lets a running program be renamed, not replaced
                File.Delete(_exe + ".old");
                File.Move(_exe, _exe + ".old");
                try { File.Move(part, _exe); }
                catch { File.Move(_exe + ".old", _exe); throw; }
                Forget(Path.GetDirectoryName(_file)!, PortableName);
                return new KeyValuePair<string, string>(_exe, "");
            }
            catch (Exception e) when (Expected(e))
            {
                try { File.Delete(part); } catch (Exception e2) when (Expected(e2)) { }
                return null;
            }
        }

        /// <summary>The program of before, and the file that brought this one, stay until they have closed.</summary>
        public async Task DeleteOld()
        {
            try
            {
                foreach (var folder in Directory.GetDirectories(Path.GetTempPath(), "CrystalFolders-*"))
                    Forget(folder, SetupName, PortableName);
            }
            catch (Exception e) when (Expected(e)) { } // the next start does it
            for (var i = 0; i < 10 && File.Exists(_exe + ".old"); i++)
            {
                try { File.Delete(_exe + ".old"); }
                catch (Exception e) when (Expected(e)) { await Task.Delay(1500); }
            }
        }

        private static void Forget(string folder, params string[] names)
        {
            try
            {
                foreach (var name in names) File.Delete(Path.Combine(folder, name));
                if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
            }
            catch (Exception e) when (Expected(e)) { } // the next start does it
        }

        private bool IsRight(string file)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(file);
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").Equals(_release!.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        private static HttpClient Client(TimeSpan time)
        {
            var http = new HttpClient { Timeout = time };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("CrystalFolders"); // GitHub asks for a name
            return http;
        }

        private static Version Full(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
        private static bool Expected(Exception e) => e is HttpRequestException || e is IOException || e is UnauthorizedAccessException || e is OperationCanceledException || e is SerializationException || e is InvalidDataException || e is WebException;
        private void Set(UpdateState state) { State = state; Progress = 0; Changed?.Invoke(); }

        [DataContract]
        private class Page
        {
            [DataMember(Name = "tag_name")] public string? Tag { get; set; }
            [DataMember(Name = "assets")] public List<Asset>? Assets { get; set; }
        }

        [DataContract]
        private class Asset
        {
            [DataMember(Name = "name")] public string? Name { get; set; }
            [DataMember(Name = "browser_download_url")] public string? Url { get; set; }
            [DataMember(Name = "digest")] public string? Digest { get; set; }
        }
    }
}
