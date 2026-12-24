using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using I = iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons;

namespace CrystalFolders
{
    /// <summary>A colour or a symbol to choose. Its name follows the language.</summary>
    public class Choice : INotifyPropertyChanged
    {
        private readonly string _key;
        public Choice(string key, string color) { Key = key; _key = "Color_" + key; Color = (Color)ColorConverter.ConvertFromString(color); }
        /// <summary>A colour that is not in the list; its code is its name.</summary>
        public Choice(Color color) { Key = _key = ColorPick.Write(color); Color = color; }
        /// <summary>Two colours that run into each other.</summary>
        public Choice(Color first, Color second) { Key = _key = ColorPick.Write(first) + Between + ColorPick.Write(second); (Color, Second) = (first, second); }
        public const string Between = ">"; // in the key of such a pair
        private Choice(string text) { (Key, _key, Words, Glyph, Font) = (TextMark + text, "", text, text, Lettering.Font); }
        /// <summary>Letters, numbers or an emoji of the user.</summary>
        public static Choice OfText(string text) => new(text);
        public const string TextMark = "text:"; // in the key, before the text
        public Choice(string key, FontIconData icon, bool draws = true)
        {
            Key = key;
            _key = "Symbol_" + key;
            Tile = icon.Glyph;
            Glyph = draws ? icon.Glyph : "";
            Font = icon.FontFamily;
        }
        public string Key { get; }
        public Color Color { get; }
        /// <summary>The colour at the other end, or null.</summary>
        public Color? Second { get; }
        /// <summary>Where the symbol stands.</summary>
        public Color Middle => FolderArt.Middle(Color, Second);
        public Brush Fill => Second is { } second ? new LinearGradientBrush(Color, second, 45) : new SolidColorBrush(Color);
        /// <summary>What can be read on the colour.</summary>
        public Color Ink => FolderArt.Ink(Middle);
        /// <summary>The text of the user; empty for a symbol.</summary>
        public string Words { get; } = "";
        /// <summary>What the folder shows: nothing for "None", which still has a tile.</summary>
        public string Glyph { get; } = "";
        public string Tile { get; } = "";
        public FontFamily? Font { get; }
        public string Name => Words != "" ? Words : App.Text(_key);
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
    }

    public class SymbolGroup
    {
        private readonly string _key;
        public SymbolGroup(string key, Choice[] first, Choice[] more) { _key = "Symbols_" + key; Symbols = first.Concat(more).ToArray(); }
        public string Name => App.Text(_key);
        public Choice[] Symbols { get; }
    }

    /// <summary>The colours and symbols of the program.</summary>
    public static class Looks
    {
        public static readonly Choice[] Colors =
        {
            new("Amber", "#FFC83D"), new("Orange", "#F9812A"), new("Red", "#E5484D"), new("Pink", "#E5569B"), new("Purple", "#9B5DE0"), new("Indigo", "#5B6CE0"), new("Blue", "#1787E0"),
            new("Cyan", "#22B8D6"), new("Teal", "#12A594"), new("Green", "#3FAE55"), new("Lime", "#9BC53D"), new("Brown", "#A47551"), new("Grey", "#7C8794"), new("Black", "#3B4350"),
        };

        /// <summary>Always in sight.</summary>
        public static readonly Choice[] Symbols =
        {
            new("None", I.Prohibited_24_Regular, draws: false), new("Star", I.Star_24_Filled), new("Heart", I.Heart_24_Filled), new("Image", I.Image_24_Filled),
            new("Video", I.Video_24_Filled), new("Music", I.MusicNote2_24_Filled), new("Document", I.Document_24_Filled),
            new("Work", I.Briefcase_24_Filled), new("Code", I.Code_24_Filled), new("Games", I.Games_24_Filled), new("Book", I.BookOpen_24_Filled),
            new("Download", I.ArrowDownload_24_Filled), new("Cloud", I.Cloud_24_Filled), new("Travel", I.Airplane_24_Filled),
        };

        private static readonly Choice[] MoreSymbols =
        {
            new("Home", I.Home_24_Filled), new("People", I.People_24_Filled), new("Person", I.Person_24_Filled), new("Camera", I.Camera_24_Filled), new("Calendar", I.Calendar_24_Filled), new("Mail", I.Mail_24_Filled), new("Phone", I.Phone_24_Filled),
            new("Key", I.Key_24_Filled), new("Shield", I.Shield_24_Filled), new("Money", I.Money_24_Filled), new("Cart", I.Cart_24_Filled), new("Gift", I.Gift_24_Filled), new("Food", I.Food_24_Filled), new("Coffee", I.DrinkCoffee_24_Filled),
            new("Car", I.VehicleCar_24_Filled), new("Building", I.Building_24_Filled), new("Study", I.HatGraduation_24_Filled), new("Science", I.Beaker_24_Filled), new("Tools", I.Wrench_24_Filled), new("Settings", I.Settings_24_Filled), new("Data", I.Database_24_Filled),
            new("Computer", I.Desktop_24_Filled), new("Archive", I.Archive_24_Filled), new("Tag", I.Tag_24_Filled), new("Trophy", I.Trophy_24_Filled), new("Sport", I.Dumbbell_24_Filled), new("Plant", I.LeafOne_24_Filled), new("Animals", I.AnimalDog_24_Filled),
            new("Fire", I.Fire_24_Filled), new("Idea", I.Lightbulb_24_Filled), new("Rocket", I.Rocket_24_Filled), new("Paint", I.PaintBrush_24_Filled), new("Headphones", I.Headphones_24_Filled), new("Globe", I.Globe_24_Filled), new("Health", I.HeartPulse_24_Filled),
        };

        /// <summary>All symbols, by what they are for.</summary>
        public static readonly SymbolGroup[] Groups =
        {
            new("Everyday", new[] { Old("Star"), Old("Heart"), Old("Home"), Old("People"), Old("Person"), Old("Calendar"), Old("Mail"), Old("Phone"), Old("Key"), Old("Tag"), Old("Gift"), Old("Idea"), Old("Fire"), Old("Globe") }, new Choice[]
            {
                new("Bookmark", I.Bookmark_24_Filled), new("Flag", I.Flag_24_Filled), new("Pin", I.Pin_24_Filled), new("Bell", I.Alert_24_Filled), new("Clock", I.Clock_24_Filled),
                new("Place", I.Location_24_Filled), new("Crown", I.Crown_24_Filled), new("Diamond", I.Premium_24_Filled), new("Sparkle", I.Sparkle_24_Filled), new("Umbrella", I.Umbrella_24_Filled),
                new("Search", I.Search_24_Filled), new("Like", I.ThumbLike_24_Filled), new("Smile", I.Emoji_24_Filled), new("Lightning", I.Flash_24_Filled),
            }),
            new("Business", new[] { Old("Work"), Old("Document"), Old("Archive"), Old("Money"), Old("Building"), Old("Cart"), Old("Shield") }, new Choice[]
            {
                new("Calculator", I.Calculator_24_Filled), new("Chart", I.ChartMultiple_24_Filled), new("Handshake", I.Handshake_24_Filled), new("Receipt", I.Receipt_24_Filled), new("Wallet", I.Wallet_24_Filled),
                new("Certificate", I.Certificate_24_Filled), new("Law", I.Gavel_24_Filled), new("Scales", I.Scales_24_Filled), new("Target", I.Target_24_Filled), new("Team", I.Organization_24_Filled),
                new("Megaphone", I.Megaphone_24_Filled), new("Savings", I.Savings_24_Filled), new("News", I.News_24_Filled), new("Box", I.Box_24_Filled), new("Shopping", I.ShoppingBag_24_Filled),
                new("Clipboard", I.ClipboardTaskListLtr_24_Filled),
            }),
            new("Learning", new[] { Old("Study"), Old("Book"), Old("Science"), Old("Trophy") }, new Choice[]
            {
                new("Backpack", I.Backpack_24_Filled), new("Bookshelf", I.Library_24_Filled), new("Ruler", I.Ruler_24_Filled), new("Pen", I.Pen_24_Filled), new("Question", I.Question_24_Filled),
                new("Formula", I.MathFormula_24_Filled), new("Molecule", I.Molecule_24_Filled), new("Whiteboard", I.Whiteboard_24_Filled), new("Languages", I.Translate_24_Filled), new("Glasses", I.Glasses_24_Filled),
                new("Brain", I.BrainCircuit_24_Filled), new("Award", I.Ribbon_24_Filled),
            }),
            new("Media", new[] { Old("Image"), Old("Video"), Old("Music"), Old("Camera"), Old("Paint"), Old("Headphones") }, new Choice[]
            {
                new("Film", I.Filmstrip_24_Filled), new("Movies", I.MoviesAndTv_24_Filled), new("Tv", I.Tv_24_Filled), new("Album", I.Album_24_Filled), new("Guitar", I.Guitar_24_Filled),
                new("Microphone", I.Mic_24_Filled), new("Speaker", I.Speaker2_24_Filled), new("Palette", I.Color_24_Filled), new("Wand", I.Wand_24_Filled), new("Live", I.Live_24_Filled),
                new("Play", I.Play_24_Filled), new("Layers", I.Layer_24_Filled),
            }),
            new("Tech", new[] { Old("Code"), Old("Computer"), Old("Data"), Old("Download"), Old("Cloud"), Old("Settings"), Old("Tools") }, new Choice[]
            {
                new("Laptop", I.Laptop_24_Filled), new("Server", I.Server_24_Filled), new("Drive", I.HardDrive_24_Filled), new("Usb", I.UsbStick_24_Filled), new("Robot", I.Bot_24_Filled),
                new("Bug", I.Bug_24_Filled), new("Braces", I.Braces_24_Filled), new("Router", I.Router_24_Filled), new("Password", I.Password_24_Filled), new("Fingerprint", I.Fingerprint_24_Filled),
                new("Lock", I.LockClosed_24_Filled), new("Upload", I.ArrowUpload_24_Filled), new("Sync", I.ArrowSync_24_Filled), new("Backup", I.History_24_Filled), new("Qr", I.QrCode_24_Filled),
                new("Plug", I.PlugConnected_24_Filled),
            }),
            new("Living", new[] { Old("Food"), Old("Coffee"), Old("Health"), Old("Sport"), Old("Games"), Old("Animals"), Old("Plant") }, new Choice[]
            {
                new("Cat", I.AnimalCat_24_Filled), new("Pizza", I.FoodPizza_24_Filled), new("Cake", I.FoodCake_24_Filled), new("Football", I.SportSoccer_24_Filled), new("Basketball", I.SportBasketball_24_Filled),
                new("Doctor", I.Stethoscope_24_Filled), new("Pills", I.Pill_24_Filled), new("Kids", I.Teddy_24_Filled), new("Sleep", I.Bed_24_Filled), new("Sofa", I.Couch_24_Filled),
                new("Puzzle", I.PuzzlePiece_24_Filled), new("Balloon", I.Balloon_24_Filled), new("Cube", I.Cube_24_Filled), new("Clean", I.Broom_24_Filled),
            }),
            new("Outside", new[] { Old("Travel"), Old("Car"), Old("Rocket") }, new Choice[]
            {
                new("Luggage", I.Luggage_24_Filled), new("Map", I.Map_24_Filled), new("Compass", I.CompassNorthwest_24_Filled), new("Bus", I.VehicleBus_24_Filled), new("Bicycle", I.VehicleBicycle_24_Filled),
                new("Ship", I.VehicleShip_24_Filled), new("Train", I.VehicleSubway_24_Filled), new("Truck", I.VehicleTruck_24_Filled), new("Beach", I.Beach_24_Filled), new("Mountain", I.MountainTrail_24_Filled),
                new("Tent", I.Tent_24_Filled), new("Tree", I.TreeDeciduous_24_Filled), new("Sun", I.WeatherSunny_24_Filled), new("Moon", I.WeatherMoon_24_Filled), new("Snow", I.WeatherSnowflake_24_Filled),
                new("Rain", I.WeatherRain_24_Filled), new("Water", I.Drop_24_Filled), new("City", I.City_24_Filled),
            }),
        };
        /// <summary>Marks for the corner.</summary>
        public static readonly Stamp[] Stamps =
        {
            Mark("Done", I.Checkmark_24_Filled, "#2E9E5B"), Mark("Important", I.Important_24_Filled, "#D63B3F"), Mark("Waiting", I.Clock_24_Filled, "#E58A17"), Mark("Progress", I.ArrowSync_24_Filled, "#1787E0"),
            Mark("Favorite", I.Star_24_Filled, "#E0A800"), Mark("New", I.Sparkle_24_Filled, "#9B5DE0"), Mark("Locked", I.LockClosed_24_Filled, "#4A5560"), Mark("Question", I.Question_24_Filled, "#12A594"), Mark("Stopped", I.Dismiss_24_Filled, "#7C8794"),
        };
        private static Stamp Mark(string key, FontIconData icon, string color) => new(key, icon.Glyph, icon.FontFamily, color);

        /// <summary>From what the settings and the saved looks remember.</summary>
        public static Finish ReadFinish(int size, int place, string ink, string stamp, string form) =>
            new(size, place, ink, Stamps.FirstOrDefault(s => s.Key == stamp), System.Enum.TryParse<FolderForm>(form, out var shape) ? shape : FolderForm.Classic);

        private static Choice Old(string key) => Symbols.Concat(MoreSymbols).First(s => s.Key == key);

        public static IEnumerable<Choice> All => Colors.Concat(Symbols).Concat(Groups.SelectMany(g => g.Symbols));
        /// <summary>A colour of the list, a code such as "#1787E0", or two of them; null for anything else.</summary>
        public static Choice? FindColor(string key)
        {
            if (Colors.FirstOrDefault(c => c.Key == key) is { } known) return known;
            var ends = key.Split(Choice.Between[0]);
            if (ends.Length > 2 || !ColorPick.TryRead(ends[0], out var first)) return null;
            return ends.Length == 1 ? new Choice(first) : ColorPick.TryRead(ends[1], out var second) ? new Choice(first, second) : null;
        }

        public static Choice? FindSymbol(string key) => key.StartsWith(Choice.TextMark, System.StringComparison.Ordinal) ? (Lettering.Clean(key.Substring(Choice.TextMark.Length)) is { Length: > 0 } text ? Choice.OfText(text) : null) : Symbols.Concat(Groups.SelectMany(g => g.Symbols)).FirstOrDefault(s => s.Key == key);
    }
}
