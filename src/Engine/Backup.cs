using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace CrystalFolders.Engine
{
    /// <summary>
    /// Everything the user has made, in one file: looks, symbols, icons and settings. Taking it back adds what is missing and deletes nothing.
    /// The history is not in it: it belongs to the folders of one computer.
    /// </summary>
    public static class Backup
    {
        public const string Type = ".cfbackup";
        private const string Sign = "backup.json", SettingsFile = "settings.json", LooksFile = "Looks/looks.json";
        private const long Largest = 64L << 20; // of one file
        private const int Most = 50000;

        [DataContract]
        private class Head
        {
            [DataMember] public string Program { get; set; } = "";
            [DataMember] public int Version { get; set; }
            [DataMember] public string Time { get; set; } = "";
        }

        public class Contents
        {
            public DateTime When { get; set; }
            public int Looks { get; set; }
            public int Symbols { get; set; }
            public int Icons { get; set; }
        }

        /// <summary>An older file stays as it is until the new one is whole.</summary>
        public static Contents Save(string data, string file)
        {
            var part = file + ".part";
            try
            {
                using (var zip = new ZipArchive(File.Create(part), ZipArchiveMode.Create))
                {
                    using (var to = zip.CreateEntry(Sign).Open())
                        new DataContractJsonSerializer(typeof(Head)).WriteObject(to, new Head { Program = "Crystal Folders", Version = 1, Time = DateTime.UtcNow.ToString("o") });
                    var settings = Path.Combine(data, SettingsFile);
                    if (File.Exists(settings)) Put(zip, SettingsFile, settings);
                    var looks = new LookStore(data);
                    if (looks.List().Count > 0) Put(zip, LooksFile, Path.Combine(data, "Looks", "looks.json"));
                    foreach (var look in looks.List())
                    {
                        Put(zip, "Looks/" + look.Id + ".ico", looks.IconOf(look.Id));
                        if (look.Picture && File.Exists(looks.PictureOf(look.Id))) Put(zip, "Looks/" + look.Id + ".png", looks.PictureOf(look.Id));
                    }
                    var symbols = new SymbolStore(data);
                    foreach (var symbol in symbols.Groups().SelectMany(symbols.Symbols)) Put(zip, "Symbols/" + symbols.NameOf(symbol).Replace('\\', '/'), symbol);
                    // Newest first there; the other way around they come back in the same order
                    foreach (var icon in Enumerable.Reverse(new IconLibrary(data).List())) Put(zip, "Library/" + Path.GetFileName(icon), icon);
                    // Folders without an icon file of their own need these
                    var stored = Path.Combine(data, "Icons");
                    if (Directory.Exists(stored)) foreach (var icon in Directory.GetFiles(stored, "*.ico")) Put(zip, "Icons/" + Path.GetFileName(icon), icon);
                }
                if (File.Exists(file)) File.Replace(part, file, null); else File.Move(part, file);
            }
            finally { File.Delete(part); }
            return Look(file);
        }

        private static void Put(ZipArchive zip, string name, string file) => zip.CreateEntryFromFile(file, name);

        /// <summary>What is inside. Throws <see cref="InvalidDataException"/> if it is not a backup of this program.</summary>
        public static Contents Look(string file)
        {
            using var zip = Open(file, out var when);
            return new Contents
            {
                When = when, Looks = ReadLooks(zip).Count, Symbols = Files(zip, "Symbols", ".png").Count(), Icons = Files(zip, "Library", ".ico").Count(),
            };
        }

        /// <summary>Gives the settings of the backup, or null if there are none; it is up to the caller to use them.</summary>
        public static Settings? Restore(string data, string file)
        {
            using var zip = Open(file, out _);

            var symbols = new SymbolStore(data);
            foreach (var entry in Files(zip, "Symbols", ".png"))
            {
                var name = entry.FullName.Split('/');
                if (name.Length != 3) continue;
                var group = symbols.AddGroup(name[1]);
                Later(() => symbols.Symbols(group), () => symbols.Add(group, Path.GetFileNameWithoutExtension(name[2]), Bytes(entry)));
            }
            var library = new IconLibrary(data);
            foreach (var entry in Files(zip, "Library", ".ico"))
                Later(library.List, () => library.Add(Path.GetFileNameWithoutExtension(entry.Name), Bytes(entry)));

            var engine = new Customizer(data);
            foreach (var entry in Files(zip, "Icons", ".ico"))
            {
                var icon = Bytes(entry);
                var path = engine.StoredIcon(Customizer.NameOf(icon)); // the name comes from what is in it
                if (entry.Name != Path.GetFileName(path) || File.Exists(path)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, icon);
            }

            var store = new LookStore(data);
            foreach (var look in ReadLooks(zip))
            {
                var icon = Bytes(zip.GetEntry("Looks/" + look.Id + ".ico")!);
                var picture = look.Picture && zip.GetEntry("Looks/" + look.Id + ".png") is { } png ? Bytes(png) : null;
                var here = store.List().FirstOrDefault(l => l.Name.Equals(look.Name, StringComparison.CurrentCultureIgnoreCase));
                if (here != null && File.ReadAllBytes(store.IconOf(here.Id)).SequenceEqual(icon)) continue; // the same one
                store.Save(look, icon, picture);
            }

            if (zip.GetEntry(SettingsFile) is not { } settings) return null;
            using var stream = new MemoryStream(Bytes(settings));
            return Settings.Read(stream);
        }

        // Shown by the time they were made: one of these must not have the time of the one before it
        private static void Later(Func<List<string>> all, Func<string> add)
        {
            var before = all();
            var path = add();
            if (before.Contains(path, StringComparer.OrdinalIgnoreCase) || before.Count == 0) return;
            var last = before.Max(File.GetCreationTimeUtc);
            if (File.GetCreationTimeUtc(path) <= last) File.SetCreationTimeUtc(path, last.AddMilliseconds(10));
        }

        private static ZipArchive Open(string file, out DateTime when)
        {
            ZipArchive? zip = null;
            try
            {
                zip = ZipFile.OpenRead(file);
                if (zip.Entries.Count > Most || zip.Entries.Any(e => e.Length > Largest) || zip.GetEntry(Sign) is not { } sign) throw new InvalidDataException();
                using var stream = new MemoryStream(Bytes(sign));
                if (new DataContractJsonSerializer(typeof(Head)).ReadObject(stream) is not Head { Program: "Crystal Folders" } head) throw new InvalidDataException();
                when = DateTime.TryParse(head.Time, null, System.Globalization.DateTimeStyles.RoundtripKind, out var time) ? time.ToLocalTime() : default;
                return zip;
            }
            catch (Exception e)
            {
                zip?.Dispose();
                if (e is SerializationException) throw new InvalidDataException(e.Message, e);
                throw;
            }
        }

        private static IEnumerable<ZipArchiveEntry> Files(ZipArchive zip, string folder, string type) =>
            zip.Entries.Where(e => e.FullName.StartsWith(folder + "/", StringComparison.Ordinal) && e.Name.EndsWith(type, StringComparison.OrdinalIgnoreCase) && !e.FullName.Contains("..") && !e.FullName.Contains("\\"));

        private static List<SavedLook> ReadLooks(ZipArchive zip)
        {
            if (zip.GetEntry(LooksFile) is not { } entry) return new List<SavedLook>();
            using var stream = new MemoryStream(Bytes(entry));
            return LookStore.Read(stream).Where(l => zip.GetEntry("Looks/" + l.Id + ".ico") != null).ToList();
        }

        // Never more than it says: a prepared file could unpack without an end
        private static byte[] Bytes(ZipArchiveEntry entry)
        {
            using var from = entry.Open();
            var to = new MemoryStream();
            var part = new byte[81920];
            int n;
            while ((n = from.Read(part, 0, part.Length)) > 0)
            {
                to.Write(part, 0, n);
                if (to.Length > Largest) throw new InvalidDataException();
            }
            return to.ToArray();
        }
    }
}
