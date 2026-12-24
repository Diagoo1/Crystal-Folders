using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace CrystalFolders.Engine
{
    /// <summary>A look the user has given a name.</summary>
    [DataContract]
    public class SavedLook
    {
        [DataMember] public string Id { get; set; } = "";
        [DataMember] public string Name { get; set; } = "";
        [DataMember] public string Color { get; set; } = "";
        [DataMember] public string Symbol { get; set; } = "";
        [DataMember] public int Size { get; set; } = 100;
        [DataMember] public int Place { get; set; } = 4;
        [DataMember] public string Ink { get; set; } = "";
        [DataMember] public string Stamp { get; set; } = "";
        [DataMember] public string Form { get; set; } = "";
        /// <summary>Words in the name of a folder that ask for this look, with commas between them.</summary>
        [DataMember] public string Words { get; set; } = "";
        /// <summary>A picture is on the folder; it is kept beside the icon.</summary>
        [DataMember] public bool Picture { get; set; }
        [DataMember] public bool Cover { get; set; }
        /// <summary>A ready icon and not a folder with a symbol.</summary>
        [DataMember] public bool Ready { get; set; }
    }

    /// <summary>The user's looks. Each has its finished icon, so that the right-click menu needs nothing else.</summary>
    public class LookStore
    {
        private readonly string _folder, _list;
        public LookStore(string dataFolder) { _folder = Path.Combine(dataFolder, "Looks"); _list = Path.Combine(_folder, "looks.json"); }

        public string IconOf(string id) => Path.Combine(_folder, Checked(id) + ".ico");
        public string PictureOf(string id) => Path.Combine(_folder, Checked(id) + ".png");

        public List<SavedLook> List()
        {
            try
            {
                using var stream = File.OpenRead(_list);
                return Read(stream).Where(l => File.Exists(IconOf(l.Id))).ToList();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new List<SavedLook>(); }
        }

        /// <summary>Nothing from a broken list, and from an older one what it has.</summary>
        public static List<SavedLook> Read(Stream stream)
        {
            try
            {
                var looks = (List<SavedLook>?)new DataContractJsonSerializer(typeof(List<SavedLook>)).ReadObject(stream) ?? new List<SavedLook>();
                foreach (var look in looks) (look.Color, look.Symbol, look.Ink, look.Stamp, look.Form, look.Words) = (look.Color ?? "", look.Symbol ?? "", look.Ink ?? "", look.Stamp ?? "", look.Form ?? "", look.Words ?? "");
                return looks.Where(l => l.Name is { Length: > 0 } && IsId(l.Id)).ToList();
            }
            catch (SerializationException) { return new List<SavedLook>(); }
        }

        /// <summary>One with the same name is replaced, at its place in the list.</summary>
        public SavedLook Save(SavedLook look, byte[] icon, byte[]? picture)
        {
            look.Name = look.Name.Trim();
            // A new name for the files: Windows keeps old pictures by name
            look.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            look.Picture = picture != null;
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(IconOf(look.Id), icon);
            if (picture != null) File.WriteAllBytes(PictureOf(look.Id), picture);
            var looks = List();
            var old = looks.FindIndex(l => l.Name.Equals(look.Name, StringComparison.CurrentCultureIgnoreCase));
            var gone = old >= 0 ? looks[old].Id : null;
            if (old >= 0 && look.Words == "") look.Words = looks[old].Words;
            if (old >= 0) looks[old] = look; else looks.Add(look);
            Write(looks);
            if (gone != null) DeleteFiles(gone);
            return look;
        }

        public void SetWords(string id, string words)
        {
            var looks = List();
            foreach (var look in looks.Where(l => l.Id == id)) look.Words = words;
            Write(looks);
        }

        public void Delete(string id)
        {
            Write(List().Where(l => l.Id != id).ToList());
            DeleteFiles(id);
        }

        private void DeleteFiles(string id)
        {
            foreach (var file in new[] { IconOf(id), PictureOf(id) })
                try { File.Delete(file); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // in use: it is not in the list any more
        }

        private void Write(List<SavedLook> looks)
        {
            var part = _list + ".part";
            using (var stream = File.Create(part)) new DataContractJsonSerializer(typeof(List<SavedLook>)).WriteObject(stream, looks);
            if (File.Exists(_list)) File.Replace(part, _list, null); else File.Move(part, _list);
        }

        public static bool IsId(string? id) => id != null && Regex.IsMatch(id, "^[0-9a-f]{12}$");
        private static string Checked(string id) => IsId(id) ? id : throw new ArgumentException("Not a look: " + id);
    }
}
