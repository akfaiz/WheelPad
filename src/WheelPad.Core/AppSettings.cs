using System.Text.Json;
using System.Text.Json.Serialization;

namespace WheelPad;

/// <summary>Settings for the whole app. Profiles have their own files.</summary>
public sealed class AppSettings
{
    public static readonly string[] Themes = ["System", "Light", "Dark"];
    public static readonly string[] Languages = ["System", "English", "Indonesian"];
    public static string DefaultFile => Path.Combine(Path.GetDirectoryName(ProfileStore.DefaultDir)!, "settings.json");

    public string Theme { get; set; } = "System";
    public string Language { get; set; } = "System";
    /// <summary>Hide the real wheel from other programs with HidHide. Off until the user turns it on.</summary>
    public bool HideWheel { get; set; }

    /// <summary>Uses the normal settings if the file is missing or broken.</summary>
    public static AppSettings Load(string file)
    {
        AppSettings s = new();
        try { if (File.Exists(file)) s = JsonSerializer.Deserialize(File.ReadAllText(file), AppSettingsJson.Default.AppSettings) ?? s; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        if (!Themes.Contains(s.Theme)) s.Theme = "System";
        if (!Languages.Contains(s.Language)) s.Language = "System";
        return s;
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this, AppSettingsJson.Default.AppSettings));
        File.Move(file + ".tmp", file, overwrite: true);
    }
}

/// <summary>Made when building, so trimming the setup file cannot break it.</summary>
[JsonSerializable(typeof(AppSettings))]
sealed partial class AppSettingsJson : JsonSerializerContext;
