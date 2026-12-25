using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace CrystalFolders.Engine
{
    /// <summary>What the program remembers between two starts.</summary>
    [DataContract]
    public class Settings
    {
        private string _file = "";

        [DataMember] public string Language { get; set; } = "";      // empty: the language of Windows
        [DataMember] public string Theme { get; set; } = "";         // empty: the theme of Windows; "light", "dark"
        [DataMember] public string Accent { get; set; } = Skin.First;
        [DataMember] public string Accent2 { get; set; } = Skin.Second; // empty: one colour and no gradient
        [DataMember] public bool KeepSize { get; set; } = true;
        [DataMember] public bool AutoUpdate { get; set; } = true;
        [DataMember] public bool IconInside { get; set; } = true;
        [DataMember] public bool Subfolders { get; set; }
        [DataMember] public bool SuggestLooks { get; set; } = true;
        [DataMember] public bool ClearAfter { get; set; }
        [DataMember] public bool FillSquare { get; set; }
        [DataMember] public string Shape { get; set; } = "Square";   // a name of IconShape

        /// <summary>The right-click menu. Windows keeps this one and not the file.</summary>
        public bool RightClick { get; set; }

        // Not on the settings page
        [DataMember] public string Color { get; set; } = "Amber";    // or a code such as "#1787E0"
        [DataMember] public string Recent { get; set; } = "";        // the last colours that are not in the list, with ; between them
        [DataMember] public string Symbol { get; set; } = "Star";
        [DataMember] public int MarkSize { get; set; } = 100;        // see Finish
        [DataMember] public int MarkPlace { get; set; } = 4;
        [DataMember] public string MarkInk { get; set; } = "";
        [DataMember] public string Stamp { get; set; } = "";
        [DataMember] public string Form { get; set; } = "";          // a name of FolderForm; empty: the first
        [DataMember] public bool MenuOpen { get; set; }              // the bar at the side
        [DataMember(Name = "WindowWidth")] public double Width { get; set; }
        [DataMember(Name = "WindowHeight")] public double Height { get; set; }
        [DataMember] public bool Maximized { get; set; }
        [DataMember] public string LastCheck { get; set; } = "";     // when there was no newer version
        [DataMember] public string Ignored { get; set; } = "";       // folders whose look is not offered for repair, with | between them

        private static readonly PropertyInfo[] All = typeof(Settings).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        private static readonly string[] Kept = { nameof(Language), nameof(Color), nameof(Recent), nameof(Symbol), nameof(MarkSize), nameof(MarkPlace), nameof(MarkInk), nameof(Stamp), nameof(Form), nameof(MenuOpen), nameof(Width), nameof(Height), nameof(Maximized), nameof(LastCheck), nameof(Ignored) };

        // Reading does not run the initial values above; a file of an older version may lack some
        [OnDeserializing]
        private void Defaults(StreamingContext context) { _file = ""; new Settings().CopyTo(this); }

        public void CopyTo(Settings other) { foreach (var p in All) p.SetValue(other, p.GetValue(this)); }

        /// <summary>Everything as in a new program, except the language, the last look and the size of the window.</summary>
        public void Restore()
        {
            var fresh = new Settings();
            foreach (var p in All.Where(p => !Kept.Contains(p.Name))) p.SetValue(this, p.GetValue(fresh));
        }

        /// <summary>Carries out what was changed in the draft, and nothing else: the rest may have changed elsewhere since.</summary>
        public static void Commit(Settings draft, Settings before, Settings live)
        {
            foreach (var p in All.Where(p => !Equals(p.GetValue(draft), p.GetValue(before)))) p.SetValue(live, p.GetValue(draft));
        }

        private static readonly HashSet<string> OfComputer = new() { nameof(Width), nameof(Height), nameof(Maximized), nameof(LastCheck), nameof(RightClick), nameof(Ignored) };

        /// <summary>Takes over a backup, without what belongs to the computer it was made on.</summary>
        public void TakeBackup(Settings backup)
        {
            foreach (var p in All.Where(p => !OfComputer.Contains(p.Name))) p.SetValue(this, p.GetValue(backup));
        }

        /// <summary>Takes over what was changed elsewhere; what waits in the draft stays.</summary>
        public static void Rebase(Settings draft, Settings before, Settings live)
        {
            foreach (var p in All)
            {
                if (Equals(p.GetValue(draft), p.GetValue(before))) p.SetValue(draft, p.GetValue(live));
                p.SetValue(before, p.GetValue(live));
            }
        }

        /// <summary>The folders the user wants to keep as they are.</summary>
        public HashSet<string> IgnoredFolders() => new(Ignored.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

        public void Ignore(IEnumerable<string> folders, bool on = true)
        {
            var all = IgnoredFolders();
            if (on) all.UnionWith(folders); else all.ExceptWith(folders);
            Ignored = string.Join("|", all);
        }

        public static Settings Load(string dataFolder)
        {
            var file = Path.Combine(dataFolder, "settings.json");
            Settings? settings = null;
            try
            {
                using var stream = File.OpenRead(file);
                settings = Read(stream);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            settings ??= new Settings();
            settings._file = file;
            return settings;
        }

        /// <summary>Null if it is broken.</summary>
        public static Settings? Read(Stream stream)
        {
            Settings? settings;
            try { settings = (Settings?)new DataContractJsonSerializer(typeof(Settings)).ReadObject(stream); }
            catch (SerializationException) { return null; }
            if (settings == null) return null;
            var fresh = new Settings();
            foreach (var p in All.Where(p => p.GetValue(settings) == null)) p.SetValue(settings, p.GetValue(fresh));
            // Before 1.0 the colour of the program was a name, and the first folder blue
            if (!settings.Accent.StartsWith("#", StringComparison.Ordinal))
            {
                (settings.Accent, settings.Accent2) = (fresh.Accent, fresh.Accent2);
                if (settings.Color == "Blue") settings.Color = fresh.Color;
            }
            return settings;
        }

        /// <summary>False if it could not be written; the program goes on without it.</summary>
        public bool Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                var part = _file + ".part";
                using (var stream = File.Create(part)) new DataContractJsonSerializer(typeof(Settings)).WriteObject(stream, this);
                if (File.Exists(_file)) File.Replace(part, _file, null); else File.Move(part, _file);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }
    }
}
