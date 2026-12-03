using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using WheelPad;
using Xunit;

// The language is shared by the whole program, so these run alone.
[CollectionDefinition("Language", DisableParallelization = true)] public class LanguageCollection;

[Collection("Language")]
public class LangTests : IDisposable
{
    static readonly CultureInfo En = new("en-US"), Id = new("id-ID");
    static readonly IReadOnlyDictionary<string, string> Texts = (IReadOnlyDictionary<string, string>)typeof(Lang).Assembly.GetType("WheelPad.IndonesianTexts")!.GetField("All", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

    public void Dispose() => Lang.Use("English", En);

    [Theory]
    [InlineData("English", "id-ID", "Save")] [InlineData("Indonesian", "en-US", "Simpan")]
    [InlineData("System", "en-US", "Save")] [InlineData("System", "id-ID", "Simpan")] [InlineData("System", "id", "Simpan")] [InlineData("System", "de-DE", "Save")]
    public void Uses_the_chosen_language(string language, string windows, string want) { Lang.Use(language, new(windows)); Assert.Equal(want, Lang.T($"Save")); Assert.Equal(want, Lang.Find("Save")); }

    [Fact]
    public void Fills_in_values()
    {
        int n = 9; string english = Lang.T($"Button {n}");
        Lang.Use("Indonesian", En);
        Assert.Equal(("Button 9", "Tombol 9", "Tombol 9"), (english, Lang.T($"Button {n}"), Inputs.Name(n)));
    }

    [Fact] public void Braces_in_a_value_are_kept() { Lang.Use("Indonesian", En); string n = "{0} {x"; Assert.Equal("{0} {x salinan", Lang.T($"{n} copy")); }
    [Fact] public void An_unknown_text_stays_English() { Lang.Use("Indonesian", Id); Assert.Equal("Qwerty", Lang.Find("Qwerty")); }

    [Fact]
    public void Tells_about_a_change_after_it_is_made()
    {
        string seen = ""; void See() => seen = Lang.Find("Save");
        Lang.Changed += See;
        try { Lang.Use("Indonesian", En); } finally { Lang.Changed -= See; }
        Assert.Equal("Simpan", seen);
    }

    [Fact]
    public void A_limit_message_follows_the_language()
    {
        var k = new LimitKeeper(new NoLimit(), Path.Combine(Directory.CreateTempSubdirectory("wp").FullName, "l.json"), _ => { });
        k.Step(false, 0, 270); Assert.Equal("Waiting for the wheel.", k.Status);
        Lang.Use("Indonesian", En); Assert.Equal("Menunggu setir.", k.Status);
    }

    sealed class NoLimit : IWheelLimit { public (int Limit, int Game)? Get() => null; public bool Set(int limit, int game) => false; }

    // ---- every text in the code ----
    static string Src([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src"));
    static IEnumerable<string> Read(string kind) => Directory.GetFiles(Src(), kind, SearchOption.AllDirectories).Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]")).Select(File.ReadAllText);

    static HashSet<string> Used()
    {
        var found = new HashSet<string>();
        foreach (var code in Read("*.cs"))
            foreach (Match m in Regex.Matches(code, @"\bT\(\$""((?:[^""\\]|\\.)*)"""))
            {
                int n = 0;
                found.Add(Regex.Replace(m.Groups[1].Value, @"\{[^}:]*(:[^}]*)?\}", h => $"{{{n++}{h.Groups[1].Value}}}").Replace(@"\n", "\n").Replace(@"\""", "\""));
            }
        foreach (var xaml in Read("*.axaml"))
            foreach (Match m in Regex.Matches(xaml, @"\{w:Tr '((?:[^'\\]|\\.)*)'\}")) found.Add(m.Groups[1].Value.Replace(@"\'", "'"));
        return found;
    }

    [Fact] public void The_code_has_texts() => Assert.True(Used().Count > 150);
    [Fact] public void Every_text_is_in_Indonesian() => Assert.Empty(Used().Except(Texts.Keys));
    [Fact] public void Every_Indonesian_text_is_used() => Assert.Empty(Texts.Keys.Except(Used()));

    [Fact]
    public void Both_languages_fill_in_the_same_values()
    {
        static string[] Holes(string s) => [.. Regex.Matches(s, @"\{[^}]*\}").Select(m => m.Value).Order()];
        foreach (var (en, id) in Texts) Assert.Equal(Holes(en), Holes(id));
    }

    [Fact]
    public void The_window_has_no_text_that_cannot_change()
    {
        var plain = Read("*.axaml").SelectMany(x => Regex.Matches(x, @"\s(?:Text|Content|Header|ToolTip\.Tip|AutomationProperties\.Name)=""([^""{]+)""").Select(m => m.Groups[1].Value));
        Assert.Equal(["English", "Bahasa Indonesia"], plain);
    }
}
