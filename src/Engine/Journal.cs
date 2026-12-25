using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CrystalFolders.Engine
{
    public enum OperationKind { Apply, Reset, Note, Name, Repair, Pin }

    /// <summary>One press of "Apply" or "Reset": what it was, and below it a line for each folder.</summary>
    [DataContract]
    public class Operation
    {
        [DataMember] public string Id { get; set; } = "";
        [DataMember] public string Time { get; set; } = "";
        [DataMember] public OperationKind Kind { get; set; }
        [DataMember] public string Color { get; set; } = "";
        [DataMember] public string Symbol { get; set; } = "";
        public int Count { get; set; }
        public bool Undone { get; set; }
        public string FirstFolder { get; set; } = "";
        public DateTime When => DateTime.TryParse(Time, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) ? t.ToLocalTime() : default;
    }

    /// <summary>How a folder was before, with all that is needed to bring it back.</summary>
    [DataContract]
    public class Entry
    {
        [DataMember] public string Path { get; set; } = "";
        [DataMember] public string? OldIni { get; set; }          // whole file, base64; null: there was none
        [DataMember] public int OldIniAttributes { get; set; }
        [DataMember] public int OldFolderAttributes { get; set; }
        [DataMember] public string? NewIniHash { get; set; }      // null: the file was removed
        [DataMember] public string? AddedIcon { get; set; }       // an icon file put into the folder
        [DataMember] public List<StoredFile> Removed { get; set; } = new List<StoredFile>();
        [DataMember] public StoredFile? Hidden { get; set; }      // an icon file that stays, but is no longer seen
    }

    [DataContract]
    public class StoredFile
    {
        [DataMember] public string Name { get; set; } = "";
        [DataMember] public string Stored { get; set; } = "";     // its copy in the icon store
        [DataMember] public int Attributes { get; set; }
    }

    /// <summary>The history on disk. A folder is written here before it is touched, so a power cut can be undone too.</summary>
    public class Journal
    {
        private readonly string _folder;
        public Journal(string folder) { _folder = folder; }

        public Operation Begin(OperationKind kind, string color, string symbol)
        {
            Directory.CreateDirectory(_folder);
            var now = DateTime.UtcNow;
            return new Operation { Id = now.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture), Time = now.ToString("o", CultureInfo.InvariantCulture), Kind = kind, Color = color, Symbol = symbol };
        }

        public void Add(Operation operation, Entry entry)
        {
            using var file = new FileStream(FileOf(operation), FileMode.Append, FileAccess.Write, FileShare.Read);
            var text = (file.Position == 0 ? ToJson(operation) + "\n" : "") + ToJson(entry) + "\n";
            var bytes = Encoding.UTF8.GetBytes(text);
            file.Write(bytes, 0, bytes.Length);
            file.Flush(true);
            operation.Count++;
        }

        public List<Entry> Entries(Operation operation) => Lines(FileOf(operation)).Skip(1).Select(FromJson<Entry>).Where(e => e != null).Select(e => e!).ToList();

        public void MarkUndone(Operation operation)
        {
            File.WriteAllText(UndoneOf(operation), "");
            operation.Undone = true;
        }

        /// <summary>Newest first.</summary>
        public List<Operation> List()
        {
            var all = new List<Operation>();
            if (!Directory.Exists(_folder)) return all;
            foreach (var file in Directory.GetFiles(_folder, "*.jsonl").OrderByDescending(f => f, StringComparer.Ordinal))
            {
                var lines = Lines(file);
                if (lines.Count < 2 || FromJson<Operation>(lines[0]) is not { } operation) continue;
                operation.Count = lines.Count - 1;
                operation.FirstFolder = FromJson<Entry>(lines[1])?.Path ?? "";
                operation.Undone = File.Exists(UndoneOf(operation));
                all.Add(operation);
            }
            return all;
        }

        private string FileOf(Operation operation) => Path.Combine(_folder, operation.Id + ".jsonl");
        private string UndoneOf(Operation operation) => Path.Combine(_folder, operation.Id + ".undone");

        // The last line may be cut short by a power cut; then its folder was not touched yet
        private static List<string> Lines(string file)
        {
            try
            {
                var text = File.ReadAllText(file, Encoding.UTF8);
                return text.Substring(0, text.LastIndexOf('\n') + 1).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            }
            catch (IOException) { return new List<string>(); }
        }

        private static string ToJson<T>(T value)
        {
            var stream = new MemoryStream();
            new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
            return Encoding.UTF8.GetString(stream.ToArray());
        }

        private static T? FromJson<T>(string text) where T : class
        {
            try { return (T?)new DataContractJsonSerializer(typeof(T)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(text))); }
            catch (SerializationException) { return null; }
        }
    }
}
