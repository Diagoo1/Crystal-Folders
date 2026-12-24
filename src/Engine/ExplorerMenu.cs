using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace CrystalFolders.Engine
{
    /// <summary>The entries in the right-click menu of folders and pictures. For this user only, so no administrator is needed.</summary>
    public class ExplorerMenu
    {
        // The names of version 0.3, so that its entries are replaced and not doubled
        private const string FolderKey = @"Directory\shell\CrystalFolders", DriveKey = @"Drive\shell\CrystalFolders", OldKey = @"Directory\Background\shell\CrystalFolders";
        private static string PictureKey(string type) => $@"SystemFileAssociations\{type}\shell\CrystalFoldersConvert";
        private static readonly string[] Types = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };
        private const string LooksKey = @"Directory\shell\CrystalFoldersLooks";
        private const int Most = 15; // Windows shows 16 entries in such a list
        private readonly string _classes;

        public ExplorerMenu(string classes = @"Software\Classes") { _classes = classes; }

        public bool IsOn { get { using var key = Open(FolderKey); return key != null; } }

        /// <summary>The program was moved since the entries were made.</summary>
        public bool IsFor(string program)
        {
            using var key = Open(FolderKey + @"\command");
            return key?.GetValue("") as string == Command(program);
        }

        /// <summary>An entry of the list of looks.</summary>
        public class Look
        {
            public Look(string id, string name, string icon) { Id = id; Name = name; Icon = icon; }
            public string Id { get; }
            public string Name { get; }
            public string Icon { get; }
        }

        /// <param name="arguments">For every start, such as another data folder.</param>
        public void TurnOn(string program, string folderText, string pictureText, IReadOnlyList<Look>? looks = null, string looksText = "", string resetText = "", string arguments = "")
        {
            Delete(LooksKey);
            if (looks is { Count: > 0 })
            {
                using (var key = Registry.CurrentUser.CreateSubKey(_classes + "\\" + LooksKey))
                {
                    key.SetValue("MUIVerb", looksText);
                    key.SetValue("Icon", $"\"{program}\",0");
                    key.SetValue("SubCommands", "");
                    key.SetValue("MultiSelectModel", "Player");
                }
                var start = $"\"{program}\"{(arguments == "" ? "" : " " + arguments)} --look ";
                var n = 0;
                foreach (var look in looks.Take(Most)) Entry($"{n++:00}", Shown(look.Name), look.Icon, start + look.Id + " \"%1\"", false);
                Entry("99", resetText, "", start + "reset \"%1\"", true);
            }

            Delete(OldKey);
            Write(FolderKey, program, folderText);
            Write(DriveKey, program, folderText);
            foreach (var type in Types) Write(PictureKey(type), program, pictureText);
        }

        public void TurnOff()
        {
            Delete(LooksKey);
            Delete(OldKey);
            Delete(FolderKey);
            Delete(DriveKey);
            foreach (var type in Types) Delete(PictureKey(type));
        }

        // "&" marks a letter in a menu, and "@" a text in another file
        private static string Shown(string name) => name.Replace("&", "&&") is var text && text.StartsWith("@", StringComparison.Ordinal) ? " " + text : text;

        private void Entry(string name, string text, string icon, string command, bool line)
        {
            using var key = Registry.CurrentUser.CreateSubKey(_classes + "\\" + LooksKey + @"\shell\" + name);
            key.SetValue("MUIVerb", text);
            if (icon != "") key.SetValue("Icon", icon);
            if (line) key.SetValue("CommandFlags", 0x20, RegistryValueKind.DWord); // a line above it
            key.SetValue("MultiSelectModel", "Player");
            using var start = key.CreateSubKey("command");
            start.SetValue("", command);
        }

        private static string Command(string program) => $"\"{program}\" \"%1\"";
        private RegistryKey? Open(string path) => Registry.CurrentUser.OpenSubKey(_classes + "\\" + path);
        private void Delete(string path) => Registry.CurrentUser.DeleteSubKeyTree(_classes + "\\" + path, false);

        private void Write(string path, string program, string text)
        {
            using var key = Registry.CurrentUser.CreateSubKey(_classes + "\\" + path);
            key.SetValue("", text);
            key.SetValue("Icon", $"\"{program}\",0");
            key.SetValue("MultiSelectModel", "Player"); // otherwise it is gone when more than 15 are selected
            using var command = key.CreateSubKey("command");
            command.SetValue("", Command(program));
        }
    }
}
