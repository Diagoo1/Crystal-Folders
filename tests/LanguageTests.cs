using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

public class LanguageTests
{
    internal static string Source([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "src");
    private static Dictionary<string, string> Load(string file) => XDocument.Load(file).Root!.Elements()
        .ToDictionary(e => e.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))!.Value, e => e.Value);

    [Fact]
    public void Every_language_has_every_text_with_the_same_places_for_numbers()
    {
        var english = Load(Path.Combine(Source(), "Lang", "en.xaml"));
        foreach (var file in Directory.GetFiles(Path.Combine(Source(), "Lang"), "*.xaml"))
        {
            var other = Load(file);
            Assert.Equal(english.Keys.OrderBy(k => k), other.Keys.OrderBy(k => k));
            foreach (var key in english.Keys)
            {
                Assert.NotEqual("", string.Format(other[key], 1, 2, 3).Trim());
                Assert.Equal(Places(english[key]), Places(other[key]));
            }
        }
    }

    [Fact]
    public void Every_text_the_program_asks_for_exists()
    {
        var english = Load(Path.Combine(Source(), "Lang", "en.xaml"));
        var asked = new[] { "", "Pages" }.SelectMany(d => new[] { "*.xaml", "*.cs" }.SelectMany(p => Directory.GetFiles(Path.Combine(Source(), d), p)))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "(?:DynamicResource |\")((?:Nav|Drives|Covers|Rules|Folders|Option|Look|Action|Work|Confirm|Dialog|Done|Why|History|Top|Library|Converter|Settings|About|Menu|Update|Compare|Ready|Symbols|Finish|Looks|Suggest|Backup)_[A-Za-z]+)[\"}]").Cast<Match>()).Select(m => m.Groups[1].Value)
            .Distinct();
        Assert.Empty(asked.Where(k => !english.ContainsKey(k) && !k.EndsWith("_Click") && !k.EndsWith("_Drag") && !k.EndsWith("_DragLeave") && !k.EndsWith("_Drop") && !k.EndsWith("Changed") && !k.EndsWith("_Submitted") && !k.EndsWith("_Toggled")));
    }

    [Fact]
    public void Every_text_is_used()
    {
        var code = string.Concat(new[] { "", "Pages" }.SelectMany(d => new[] { "*.xaml", "*.cs" }.SelectMany(p => Directory.GetFiles(Path.Combine(Source(), d), p))).Select(File.ReadAllText));
        Assert.Empty(Load(Path.Combine(Source(), "Lang", "en.xaml")).Keys.Where(k => k != "Flow" && !Regex.IsMatch(k, "^(Color|Symbol|Problem|Ready|Stamp|Form)_|^Symbols_(Everyday|Business|Learning|Media|Tech|Living|Outside)$") && !code.Contains(k)));
    }

    [Fact]
    public void Every_symbol_has_a_name_and_a_place_in_one_group()
    {
        var code = File.ReadAllText(Path.Combine(Source(), "Looks.cs"));
        var texts = Load(Path.Combine(Source(), "Lang", "en.xaml"));
        List<string> Keys(string pattern) => Regex.Matches(code, pattern).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        var symbols = Keys(@"new\(""(\w+)"", I\.");
        var old = Keys(@"Old\(""(\w+)""\)");
        Assert.True(symbols.Count > 130, symbols.Count.ToString());
        Assert.Equal(symbols.Count, symbols.Distinct().Count());
        Assert.Equal(old.Count, old.Distinct().Count());
        Assert.All(old, k => Assert.Contains(k, symbols));
        Assert.All(symbols, k => Assert.True(texts.ContainsKey("Symbol_" + k), k));
        Assert.All(Keys(@"new\(""(\w+)"", new\[\] \{ Old"), k => Assert.True(texts.ContainsKey("Symbols_" + k), k));
    }

    private static string Places(string text) => string.Concat(Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v));
}
