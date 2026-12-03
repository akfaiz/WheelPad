using System.Text.Json;

namespace WheelPad;

/// <summary>Settings for the whole app. Profiles have their own files.</summary>
public sealed class AppSettings
{
    public static readonly string[] Themes = ["System", "Light", "Dark"];
    public static readonly string[] Languages = ["System", "English", "Indonesian"];
    public static string DefaultFile => Path.Combine(Path.GetDirectoryName(ProfileStore.DefaultDir)!, "settings.json");

    public string Theme { get; set; } = "System";
    public string Language { get; set; } = "System";

    /// <summary>Uses the normal settings if the file is missing or broken.</summary>
    public static AppSettings Load(string file)
    {
        AppSettings s = new();
        try { if (File.Exists(file)) s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file)) ?? s; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        if (!Themes.Contains(s.Theme)) s.Theme = "System";
        if (!Languages.Contains(s.Language)) s.Language = "System";
        return s;
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this));
        File.Move(file + ".tmp", file, overwrite: true);
    }
}
