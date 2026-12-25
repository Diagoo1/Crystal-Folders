using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CrystalFolders.Engine
{
    /// <summary>The desktop.ini of a folder. Only the lines about the icon are changed: names and settings of others stay as they are.</summary>
    public class DesktopIni
    {
        private static readonly string[] IconKeys = { "IconResource", "IconFile", "IconIndex" };
        private readonly bool _drive; // the autorun.inf of a drive is written alike, with other words
        private string Section => _drive ? "[autorun]" : "[.ShellClassInfo]";
        private string IconKey => _drive ? "icon" : "IconResource";
        private string NoteKey => _drive ? "label" : "InfoTip";
        private readonly List<string> _lines;
        private readonly Encoding _encoding;

        private DesktopIni(List<string> lines, Encoding encoding, bool drive) { _lines = lines; _encoding = encoding; _drive = drive; }

        /// <param name="drive">It is the autorun.inf of a drive.</param>
        public static DesktopIni Parse(byte[]? bytes, bool drive = false)
        {
            if (bytes == null) return new DesktopIni(new List<string>(), drive ? Encoding.ASCII : Encoding.Unicode, drive);
            var encoding = bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE ? Encoding.Unicode
                : bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? Encoding.UTF8
                : Encoding.Default;
            using var reader = new StreamReader(new MemoryStream(bytes), encoding, false);
            var lines = reader.ReadToEnd().TrimStart('\uFEFF').Replace("\r\n", "\n").Split('\n').ToList();
            if (lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
            // Windows does not read UTF-8 with a mark, so such a file is written again as Unicode
            return new DesktopIni(lines, encoding == Encoding.UTF8 ? Encoding.Unicode : encoding, drive);
        }

        /// <summary>The icon file named here, without its number, or null.</summary>
        public string? Icon => (Value(IconKey) ?? Value("IconFile"))?.Split(',')[0].Trim().Trim('"', '\'') is { Length: > 0 } icon ? icon : null;

        /// <summary>Which of the icons in that file.</summary>
        public int IconNumber
        {
            get
            {
                var text = Value(IconKey) is { } both ? (both.LastIndexOf(',') is >= 0 and var at ? both.Substring(at + 1) : "") : Value("IconIndex") ?? "";
                return int.TryParse(text.Trim(), out var number) ? number : 0;
            }
        }

        /// <summary>IconResource as it is written, with its number.</summary>
        public string? IconResource => Value(IconKey);

        /// <summary>True when no setting is left, only empty sections or comments.</summary>
        public bool IsEmpty => !_lines.Any(l => KeyOf(l) != null);

        /// <summary>What Windows shows while the mouse rests on the folder, or the name of a drive; one of Windows itself is written as "@file,number".</summary>
        public string? Note => Value(NoteKey) is { Length: > 0 } note ? note : null;

        public DesktopIni WithIcon(string? resource) => Unsigned().With(_drive ? new[] { IconKey } : IconKeys, IconKey, resource);
        public DesktopIni WithNote(string? note) => With(new[] { NoteKey }, NoteKey, note);

        // Old versions of this program signed the file with a few lines of comment, in the language of the user. Comments of others stay.
        private static readonly string[] Signatures =
        {
            "; Folder Icon By: Crystal Folders", "; أيقونة المجلد بواسطة: كريستال فولدرز", "; Icono de carpeta por: Crystal Folders", "; Icône de dossier par : Crystal Folders", "; Значок папки: Crystal Folders",
        };
        private DesktopIni Unsigned()
        {
            var at = _lines.FindIndex(l => Signatures.Contains(l.Trim(), StringComparer.OrdinalIgnoreCase));
            if (at < 0) return this;
            bool Is(int i, string pattern) => i >= 0 && i < _lines.Count && System.Text.RegularExpressions.Regex.IsMatch(_lines[i].Trim(), pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            const string rule = "^;\\s*={5,}$";
            int from = Is(at - 1, rule) ? at - 1 : at, to = at + 1;
            if (Is(to, "^;[^:]+:.+$") && Is(to + 1, "^;\\s*\\d{4}-\\d\\d-\\d\\d ")) to += 2; // who made it, and when
            if (Is(to, rule)) to++;
            if (Is(to, "^$")) to++;
            return new DesktopIni(_lines.Take(from).Concat(_lines.Skip(to)).ToList(), _encoding, _drive);
        }

        private DesktopIni With(string[] instead, string key, string? value)
        {
            var lines = new List<string>();
            var inside = false;
            var written = value == null;
            foreach (var line in _lines)
            {
                var text = line.Trim();
                if (text.StartsWith("[")) inside = text.Equals(Section, StringComparison.OrdinalIgnoreCase);
                if (inside && instead.Contains(KeyOf(line), StringComparer.OrdinalIgnoreCase)) continue;
                lines.Add(line);
                if (inside && !written && text.StartsWith("[")) { lines.Add(key + "=" + value); written = true; }
            }
            if (!written) { lines.Insert(0, key + "=" + value); lines.Insert(0, Section); }
            return new DesktopIni(lines, _encoding, _drive);
        }

        public byte[] ToBytes()
        {
            var text = string.Concat(_lines.Select(l => l + "\r\n"));
            // Letters the old encoding does not have, such as Arabic on an English Windows, need Unicode
            var encoding = _encoding.GetString(_encoding.GetBytes(text)) == text ? _encoding : Encoding.Unicode;
            return encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();
        }

        private string? Value(string key)
        {
            var inside = false;
            foreach (var line in _lines)
            {
                var text = line.Trim();
                if (text.StartsWith("[")) inside = text.Equals(Section, StringComparison.OrdinalIgnoreCase);
                else if (inside && key.Equals(KeyOf(line), StringComparison.OrdinalIgnoreCase)) return line.Substring(line.IndexOf('=') + 1).Trim();
            }
            return null;
        }

        private static string? KeyOf(string line)
        {
            var text = line.Trim();
            var equals = text.IndexOf('=');
            return equals <= 0 || text[0] == ';' || text[0] == '[' ? null : text.Substring(0, equals).Trim();
        }
    }
}
