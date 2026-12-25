using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace CrystalFolders.Engine
{
    public enum Problem { Missing, Denied, InUse, Protected, ChangedSince, NoSpace, Other }

    /// <summary>Lost: the look names an icon that is nowhere to be found.</summary>
    public enum LookState { Fine, Repairable, Lost }

    public class Failure
    {
        public Failure(string path, Problem problem, string details = "") { Path = path; Problem = problem; Details = details; }
        public string Path { get; }
        public Problem Problem { get; }
        public string Details { get; }
    }

    public class Outcome
    {
        public int Changed { get; set; }
        public int AlreadyRight { get; set; }
        public bool Stopped { get; set; }
        public List<Failure> Failures { get; } = new List<Failure>();
        public Operation? Operation { get; set; }
    }

    /// <summary>Puts icons on folders, takes them off, and undoes both. A folder that fails is left as it was.</summary>
    public class Customizer
    {
        private const FileAttributes Hidden = FileAttributes.Hidden | FileAttributes.System;
        private const string OldAppIcon = "folder_icon.ico"; // Crystal Folders 0.2 and 0.3
        private readonly string _data, _icons;

        public Customizer(string dataFolder)
        {
            _data = dataFolder;
            _icons = Path.Combine(dataFolder, "Icons");
            Journal = new Journal(Path.Combine(dataFolder, "History"));
        }

        public Journal Journal { get; }

        public static string NameOf(byte[] icon) => "CrystalFolders-" + Hash(icon).Substring(0, 10) + ".ico";
        /// <summary>What the same icon is called inside a folder of the user: nothing there names this program.</summary>
        public static string NameInside(string name) => name.Replace("CrystalFolders-", "icon-");
        public string StoredIcon(string name) => Path.Combine(_icons, name);

        public Outcome Apply(IReadOnlyList<string> folders, byte[] icon, bool insideFolder, string color = "", string symbol = "", IProgress<int>? progress = null, CancellationToken stop = default)
        {
            // A name of its own for each look: Windows keeps old pictures by name
            var name = NameOf(icon);
            var stored = Path.Combine(_icons, name);
            Directory.CreateDirectory(_icons);
            if (!File.Exists(stored)) WriteWhole(stored, icon, FileAttributes.Normal);

            return Run(OperationKind.Apply, color, symbol, folders, progress, stop, (folder, old) => WithIcon(folder, old, name, insideFolder));
        }

        private Change WithIcon(string folder, byte[]? old, string name, bool inside)
        {
            if (Drives.Is(folder)) inside = Drives.Travels(folder);
            return new Change(Parse(folder, old).WithIcon((inside ? NameInside(name) : StoredIcon(name)) + ",0").ToBytes(), inside ? name : null);
        }

        /// <summary>An icon of its own for every folder, as one step of the history.</summary>
        public Outcome ApplyEach(IReadOnlyDictionary<string, byte[]> icons, bool insideFolder, string color = "", string symbol = "", IProgress<int>? progress = null, CancellationToken stop = default)
        {
            Directory.CreateDirectory(_icons);
            var names = new Dictionary<byte[], string>();
            foreach (var icon in icons.Values.Distinct())
            {
                names[icon] = NameOf(icon);
                if (!File.Exists(StoredIcon(names[icon]))) WriteWhole(StoredIcon(names[icon]), icon, FileAttributes.Normal);
            }
            return Run(OperationKind.Apply, color, symbol, icons.Keys.ToList(), progress, stop, (folder, old) => WithIcon(folder, old, names[icons[folder]], insideFolder));
        }

        /// <summary>The folder has an icon already, from this program or another.</summary>
        public static bool HasIcon(string folder)
        {
            try { return IniNow(folder).Icon != null; }
            catch (Exception e) when (Expected(e)) { return false; }
        }

        public const int LongestNote = 250, LongestName = 32;

        /// <summary>The note of the user on this folder, or the name the user gave a drive, or "".</summary>
        public static string NoteOf(string folder)
        {
            try { return IniNow(folder).Note is { } note && note[0] != '@' ? note : ""; }
            catch (Exception e) when (Expected(e)) { return ""; }
        }

        /// <summary>Windows shows it while the mouse rests on the folder; for a drive it is the name. An empty one takes it away; the icon stays as it is.</summary>
        public Outcome Note(string folder, string text)
        {
            text = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).TrimStart('@', ' ');
            var drive = Drives.Is(folder);
            var most = drive ? LongestName : LongestNote;
            if (text.Length > most) text = text.Substring(0, most).TrimEnd();
            return Run(drive ? OperationKind.Name : OperationKind.Note, "", "Document", new[] { folder }, null, default, (_, old) =>
            {
                var ini = Parse(folder, old);
                if (text == "" && (ini.Note == null || ini.Note[0] == '@')) return null; // a text of Windows itself stays
                ini = ini.WithNote(text == "" ? null : text);
                return new Change(ini.IsEmpty ? null : ini.ToBytes(), null) { OnlyText = true };
            });
        }

        /// <summary>Back to the icon Windows gives the folder.</summary>
        public Outcome Reset(IReadOnlyList<string> folders, IProgress<int>? progress = null, CancellationToken stop = default)
        {
            var windowsIcons = WindowsIconsFromHistory();
            return Run(OperationKind.Reset, "", "", folders, progress, stop, (folder, old) =>
            {
                var ini = Parse(folder, old);
                // Documents, Music and the like have an icon of Windows itself in the file: that one is the right one
                if (ini.Icon == null || IsWindowsIcon(ini.Icon)) return null;
                windowsIcons.TryGetValue(folder, out var original);
                ini = ini.WithIcon(original);
                return new Change(ini.IsEmpty ? null : ini.ToBytes(), null);
            });
        }

        /// <summary>
        /// A folder that was copied or came back from a backup may have all of its look and still not show it: Windows reads
        /// desktop.ini only in a folder that is marked for it. Whoever made the look. Nothing is changed here.
        /// </summary>
        public LookState StateOf(string folder)
        {
            try { return Mend(folder, out _); }
            catch (Exception e) when (Expected(e)) { return LookState.Fine; }
        }

        /// <summary>Shows the look that is in the folder already.</summary>
        public Outcome Repair(IReadOnlyList<string> folders, IProgress<int>? progress = null, CancellationToken stop = default) =>
            Run(OperationKind.Repair, "", "Tools", folders, progress, stop, (folder, _) => Mend(folder, out var ini) == LookState.Repairable ? new Change(ini, null) { OnlyText = true, Repair = true } : null);

        private LookState Mend(string folder, out byte[]? right)
        {
            right = null;
            if (Drives.Is(folder) || IsProtected(folder) || Read(IniOf(folder)) is not { } bytes) return LookState.Fine;
            var ini = DesktopIni.Parse(bytes);
            if (ini.Icon is not { } icon) return LookState.Fine;
            right = bytes;
            if (!Exists(folder, icon))
            {
                // The folder has another place or letter now, or the user another name, and the icon came along
                var name = NameIn(icon);
                if (name != "" && File.Exists(Path.Combine(folder, name))) right = ini.WithIcon(name + "," + ini.IconNumber).ToBytes();
                else if (name.StartsWith("CrystalFolders-", StringComparison.OrdinalIgnoreCase) && File.Exists(StoredIcon(name))) right = ini.WithIcon(StoredIcon(name) + ",0").ToBytes();
                else return IsWindowsIcon(icon) ? LookState.Fine : LookState.Lost;
            }
            else if (bytes.Length > 2 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) right = ini.ToBytes(); // Windows does not read it so
            var shown = (File.GetAttributes(folder) & (FileAttributes.ReadOnly | FileAttributes.System)) != 0 && (File.GetAttributes(IniOf(folder)) & FileAttributes.Hidden) != 0;
            return shown && Equal(right, bytes) ? LookState.Fine : LookState.Repairable;
        }

        /// <summary>The look shows, but its icon lies elsewhere: in Windows, in a program, or in another folder. It would be lost with that file, or change with it.</summary>
        public bool CanPin(string folder)
        {
            try
            {
                if (Drives.Is(folder) || IniNow(folder).Icon is not { } icon || StateOf(folder) != LookState.Fine || !Exists(folder, icon)) return false;
                var path = Path.Combine(folder, Environment.ExpandEnvironmentVariables(icon));
                return !(File.Exists(path) && Under(Path.GetFullPath(path), Path.GetFullPath(folder)));
            }
            catch (Exception e) when (Expected(e)) { return false; }
        }

        /// <summary>Keeps in each folder the icon it has now, the same picture in all its sizes.</summary>
        public Outcome Pin(IReadOnlyList<string> folders, string symbol = "", IProgress<int>? progress = null, CancellationToken stop = default)
        {
            Directory.CreateDirectory(_icons);
            return Run(OperationKind.Pin, "", symbol, folders, progress, stop, (folder, old) =>
            {
                if (!CanPin(folder)) return null;
                if (FolderIcon.Read(folder) is not { Length: > 4 } icon || icon[0] != 0 || icon[1] != 0 || icon[2] != 1 || icon[3] != 0) throw new IOException("The icon cannot be read.");
                var name = NameOf(icon);
                if (!File.Exists(StoredIcon(name))) WriteWhole(StoredIcon(name), icon, FileAttributes.Normal);
                return WithIcon(folder, old, name, true);
            });
        }

        private static string NameIn(string icon) => icon.Substring(icon.LastIndexOfAny(new[] { '\\', '/' }) + 1);

        // Only a name: in the folder itself, or in the folder of Windows
        private static bool Exists(string folder, string icon)
        {
            icon = Environment.ExpandEnvironmentVariables(icon);
            if (icon.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
            return File.Exists(Path.Combine(folder, icon)) || (NameIn(icon) == icon && File.Exists(Path.Combine(Environment.SystemDirectory, icon)));
        }

        // The icon file of the look, if it lies in the folder. Only an .ico: a program that lends its icon must stay in sight
        private static StoredFile? InSight(string folder, byte[]? ini)
        {
            if (Parse(folder, ini).Icon is not { } icon || NameIn(icon) is var name && !name.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) return null;
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !File.Exists(Path.Combine(folder, name))) return null;
            if (Exists(folder, icon) && !Path.GetFullPath(Path.Combine(folder, Environment.ExpandEnvironmentVariables(icon))).Equals(Path.GetFullPath(Path.Combine(folder, name)), StringComparison.OrdinalIgnoreCase)) return null;
            var attributes = File.GetAttributes(Path.Combine(folder, name));
            return (attributes & FileAttributes.Hidden) != 0 ? null : new StoredFile { Name = name, Attributes = (int)attributes };
        }

        public Outcome Undo(Operation operation, IProgress<int>? progress = null, CancellationToken stop = default)
        {
            var outcome = new Outcome { Operation = operation };
            var entries = Journal.Entries(operation);
            entries.Reverse();
            var changed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            var done = 0;
            foreach (var entry in entries)
            {
                if (stop.IsCancellationRequested) { outcome.Stopped = true; break; }
                try
                {
                    if (!Directory.Exists(entry.Path)) outcome.Failures.Add(new Failure(entry.Path, Problem.Missing));
                    else
                    {
                        var now = ReadIni(entry.Path);
                        var same = Equal(now, entry.OldIni == null ? null : Convert.FromBase64String(entry.OldIni));
                        // Changed by someone else, or by a later step that has to be undone first
                        if (!same && (now == null ? null : Hash(now)) != entry.NewIniHash) outcome.Failures.Add(new Failure(entry.Path, Problem.ChangedSince));
                        else
                        {
                            var date = Directory.GetLastWriteTimeUtc(entry.Path);
                            PutBack(entry);
                            changed[entry.Path] = date;
                            outcome.Changed++;
                        }
                    }
                }
                catch (Exception e) when (Expected(e)) { outcome.Failures.Add(new Failure(entry.Path, ProblemOf(e), e.Message)); }
                progress?.Report(++done);
            }
            ShellRefresh.Tell(changed, _data);
            if (!outcome.Stopped && outcome.Failures.Count == 0) Journal.MarkUndone(operation);
            return outcome;
        }

        // ---- One folder after the other ----

        private class Change
        {
            public Change(byte[]? ini, string? icon) { Ini = ini; Icon = icon; }
            public byte[]? Ini { get; }     // null: remove the file
            public string? Icon { get; }    // the stored icon that belongs in the folder
            public bool OnlyText { get; set; } // the icon files stay
            public bool Repair { get; set; }   // also if the text is right already
        }

        private Outcome Run(OperationKind kind, string color, string symbol, IReadOnlyList<string> folders, IProgress<int>? progress, CancellationToken stop, Func<string, byte[]?, Change?> plan)
        {
            var operation = Journal.Begin(kind, color, symbol);
            var outcome = new Outcome();
            var changed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            var done = 0;
            foreach (var folder in folders)
            {
                if (stop.IsCancellationRequested) { outcome.Stopped = true; break; }
                try
                {
                    var date = Directory.GetLastWriteTimeUtc(folder);
                    if (!Directory.Exists(folder)) outcome.Failures.Add(new Failure(folder, Problem.Missing));
                    else if (IsProtected(folder)) outcome.Failures.Add(new Failure(folder, Problem.Protected));
                    else if (One(operation, folder, plan)) { changed[folder] = date; outcome.Changed++; }
                    else outcome.AlreadyRight++;
                }
                catch (Exception e) when (Expected(e)) { outcome.Failures.Add(new Failure(folder, ProblemOf(e), e.Message)); }
                progress?.Report(++done);
            }
            ShellRefresh.Tell(changed, _data);
            if (outcome.Changed > 0) outcome.Operation = operation;
            return outcome;
        }

        private bool One(Operation operation, string folder, Func<string, byte[]?, Change?> plan)
        {
            var ini = IniOf(folder);
            var kept = IsKept(folder); // by Windows, and not on the drive
            var old = ReadIni(folder);
            if (plan(folder, old) is not { } change) return false;
            if (kept) change = new Change(Drives.AsRead(change.Ini), null) { OnlyText = true };

            var iconName = change.Icon == null ? null : NameInside(change.Icon);
            var iconPath = iconName == null ? null : Path.Combine(folder, iconName);
            var iconMissing = iconPath != null && !File.Exists(iconPath);
            if (Equal(old, change.Ini) && !iconMissing && !change.Repair) return false;

            var entry = new Entry
            {
                Path = folder,
                OldIni = old == null ? null : Convert.ToBase64String(old),
                OldIniAttributes = old == null || kept ? 0 : (int)File.GetAttributes(ini),
                OldFolderAttributes = (int)File.GetAttributes(folder),
                NewIniHash = change.Ini == null ? null : Hash(change.Ini),
                AddedIcon = iconMissing ? iconName : null,
                Removed = change.OnlyText ? new List<StoredFile>() : OwnIcons(folder, Parse(folder, old).Icon).Where(n => !n.Equals(iconName, StringComparison.OrdinalIgnoreCase)).Select(n => Keep(folder, n)).ToList(),
            };
            // The icon of another program would be left lying about. It may be a file of the user, so it is hidden and not deleted
            if (!Drives.Is(folder) && (!change.OnlyText || change.Repair) && InSight(folder, old) is { } seen && !seen.Name.Equals(iconName, StringComparison.OrdinalIgnoreCase) && !entry.Removed.Any(r => r.Name.Equals(seen.Name, StringComparison.OrdinalIgnoreCase))) entry.Hidden = seen;
            Journal.Add(operation, entry);
            try
            {
                if (iconMissing) WriteWhole(iconPath!, File.ReadAllBytes(Path.Combine(_icons, change.Icon!)), Hidden);
                WriteIni(folder, change.Ini, Hidden);
                if (entry.Hidden != null) File.SetAttributes(Path.Combine(folder, entry.Hidden.Name), (FileAttributes)entry.Hidden.Attributes | (change.Repair ? Hidden : FileAttributes.Hidden));
                if (Drives.Is(folder)) { foreach (var file in entry.Removed) Delete(Path.Combine(folder, file.Name)); return true; }
                // Windows reads desktop.ini only in a folder marked read-only or system. The files inside are not affected.
                var attributes = File.GetAttributes(folder);
                File.SetAttributes(folder, change.Ini == null ? attributes & ~FileAttributes.ReadOnly : attributes | FileAttributes.ReadOnly);
                foreach (var file in entry.Removed) Delete(Path.Combine(folder, file.Name));
                return true;
            }
            catch (Exception e) when (Expected(e))
            {
                try { PutBack(entry); } catch (Exception again) when (Expected(again)) { }
                throw;
            }
        }

        private void PutBack(Entry entry)
        {
            foreach (var file in entry.Removed)
            {
                var path = Path.Combine(entry.Path, file.Name);
                if (!File.Exists(path)) WriteWhole(path, File.ReadAllBytes(Path.Combine(_icons, file.Stored)), (FileAttributes)file.Attributes);
            }
            var old = entry.OldIni == null ? null : Convert.FromBase64String(entry.OldIni);
            // Not written if it is right already: it may be in use, and the rest still has to be put back
            if (!Equal(ReadIni(entry.Path), old)) WriteIni(entry.Path, old, (FileAttributes)entry.OldIniAttributes);
            else if (old != null && entry.OldIniAttributes != 0 && (int)File.GetAttributes(IniOf(entry.Path)) != entry.OldIniAttributes) File.SetAttributes(IniOf(entry.Path), (FileAttributes)entry.OldIniAttributes);
            if (entry.Hidden != null && File.Exists(Path.Combine(entry.Path, entry.Hidden.Name))) File.SetAttributes(Path.Combine(entry.Path, entry.Hidden.Name), (FileAttributes)entry.Hidden.Attributes);
            if (entry.AddedIcon != null) Delete(Path.Combine(entry.Path, entry.AddedIcon));
            if (Drives.Is(entry.Path)) return;
            // Only the mark this program sets: the others may have been changed since
            var attributes = File.GetAttributes(entry.Path) & ~FileAttributes.ReadOnly;
            File.SetAttributes(entry.Path, attributes | ((FileAttributes)entry.OldFolderAttributes & FileAttributes.ReadOnly));
        }

        // ---- Icons ----

        // Icon files this program put into the folder, now or in an old version
        private static IEnumerable<string> OwnIcons(string folder, string? used)
        {
            foreach (var path in Directory.GetFiles(folder, "CrystalFolders-*.ico"))
                if (System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), "^CrystalFolders-[0-9A-F]{10}\\.ico$")) yield return Path.GetFileName(path); // 1.0
            // Others may use such a name too: ours is made from what is in the file
            foreach (var path in Directory.GetFiles(folder, "icon-*.ico"))
                if (System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), "^icon-[0-9A-F]{10}\\.ico$") && Path.GetFileName(path) == NameInside(NameOf(File.ReadAllBytes(path)))) yield return Path.GetFileName(path);
            if (OldAppIcon.Equals(used, StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(folder, OldAppIcon))) yield return OldAppIcon;
        }

        private StoredFile Keep(string folder, string name)
        {
            var path = Path.Combine(folder, name);
            var bytes = File.ReadAllBytes(path);
            var stored = NameOf(bytes);
            Directory.CreateDirectory(_icons);
            if (!File.Exists(Path.Combine(_icons, stored))) WriteWhole(Path.Combine(_icons, stored), bytes, FileAttributes.Normal);
            return new StoredFile { Name = name, Stored = stored, Attributes = (int)File.GetAttributes(path) };
        }

        private Dictionary<string, string> WindowsIconsFromHistory()
        {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in Journal.List().SelectMany(Journal.Entries).Where(e => e.OldIni != null && !Drives.Is(e.Path)))
                if (DesktopIni.Parse(Convert.FromBase64String(entry.OldIni!)) is { IconResource: { } resource, Icon: { } icon } && IsWindowsIcon(icon)) found[entry.Path] = resource;
            return found;
        }

        private static bool IsWindowsIcon(string icon) => Under(Environment.ExpandEnvironmentVariables(icon), Environment.GetFolderPath(Environment.SpecialFolder.Windows));

        // ---- Files ----

        private static bool IsProtected(string folder) =>
            Drives.Is(folder) ? !Drives.CanChange(folder) : Path.GetPathRoot(folder)!.TrimEnd('\\').Equals(folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || Under(folder, Environment.GetFolderPath(Environment.SpecialFolder.Windows));

        private static bool Under(string path, string parent) => (path.TrimEnd('\\') + "\\").StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        private static string IniOf(string folder) => Path.Combine(folder, Drives.Is(folder) ? "autorun.inf" : "desktop.ini");
        private static bool IsKept(string folder) => Drives.Is(folder) && !Drives.Travels(folder);
        private static DesktopIni Parse(string folder, byte[]? ini) => DesktopIni.Parse(ini, Drives.Is(folder));
        private static byte[]? ReadIni(string folder) => IsKept(folder) ? Drives.Read(folder) : Read(IniOf(folder));
        /// <summary>What is written about the icon of this folder or drive now.</summary>
        internal static DesktopIni IniNow(string folder) => Parse(folder, ReadIni(folder));

        private static void WriteIni(string folder, byte[]? ini, FileAttributes attributes)
        {
            if (IsKept(folder)) Drives.Write(folder, ini);
            else if (ini == null) Delete(IniOf(folder));
            else WriteWhole(IniOf(folder), ini, attributes);
        }
        private static byte[]? Read(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;
        private static bool Equal(byte[]? a, byte[]? b) => a == null || b == null ? a == b : a.SequenceEqual(b);

        private static string Hash(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }

        // Written beside the file and then put in its place, so there is never half a file
        private static void WriteWhole(string path, byte[] bytes, FileAttributes attributes)
        {
            var part = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".cfpart"; // two copies of the program may run
            try
            {
                File.WriteAllBytes(part, bytes);
                File.SetAttributes(part, attributes);
                if (File.Exists(path)) File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
                if (!MoveFileEx(part, path, 1)) Marshal.ThrowExceptionForHR(Marshal.GetHRForLastWin32Error());
            }
            catch
            {
                try { Delete(part); } catch (Exception e) when (Expected(e)) { }
                throw;
            }
        }

        private static void Delete(string path)
        {
            if (!File.Exists(path)) return;
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }

        private static bool Expected(Exception e) => e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is COMException || e is NotSupportedException || e is ArgumentException;

        private static Problem ProblemOf(Exception e) => e is UnauthorizedAccessException || e is System.Security.SecurityException ? Problem.Denied : (e.HResult & 0xFFFF) switch
        {
            5 or 19 => Problem.Denied,
            32 or 33 => Problem.InUse,
            39 or 112 => Problem.NoSpace,
            2 or 3 => Problem.Missing,
            _ => Problem.Other,
        };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool MoveFileEx(string from, string to, uint flags);
    }
}
