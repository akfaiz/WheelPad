using System.Text.Json;
using System.Text.Json.Serialization;

namespace WheelPad;

/// <summary>The first 16 bits are the XInput buttons. The Look and Walk ones are not buttons in the game: they push the right and left stick.</summary>
public enum PadButton : uint
{
    DpadUp = 0x0001, DpadDown = 0x0002, DpadLeft = 0x0004, DpadRight = 0x0008,
    Start = 0x0010, Back = 0x0020, L3 = 0x0040, R3 = 0x0080, LB = 0x0100, RB = 0x0200, Guide = 0x0400,
    A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000,
    LookUp = 0x10000, LookDown = 0x20000, LookLeft = 0x40000, LookRight = 0x80000,
    WalkUp = 0x100000, WalkDown = 0x200000, WalkLeft = 0x400000, WalkRight = 0x800000,
}

/// <summary>Holding the combination key Key and pressing Input sends Button. Never changed, so the engine can read it any time.</summary>
public sealed record ButtonCombo(int Key, int Input, PadButton Button)
{
    public bool HeldIn(IReadOnlySet<int> pressed) => pressed.Contains(Key) && pressed.Contains(Input);
}

/// <summary>The stick direction a pedal or handbrake pushes, gradually. An Xbox controller has no clutch or handbrake axis.</summary>
public enum StickPush { None, RightStickUp, RightStickDown, LeftStickUp, LeftStickDown }

public sealed class PedalSettings
{
    /// <summary>Pedal travel (0..1) that counts as not pressed / fully pressed.</summary>
    public double Min { get; set; } = 0.02;
    public double Max { get; set; } = 0.98;
    public double Curve { get; set; } = 1;
    /// <summary>Where the output starts once pressed, 0..0.5, to get past the game's own dead zone.</summary>
    public double DeadZone { get; set; }
}

public sealed class Profile
{
    public string Name { get; set; } = "Default";
    /// <summary>Program name without .exe. Switch to this profile when that program is in front.</summary>
    public string Game { get; set; } = "";
    public double SteeringRange { get; set; } = 270;
    public double DeadZone { get; set; }
    public double SteeringCurve { get; set; } = 1;
    public bool InvertSteering { get; set; }
    /// <summary>0..1, off by default. See ForceController for the hard limit.</summary>
    public double CenterStrength { get; set; }
    /// <summary>How far from the middle the center pull is at full strength, as a part of the way to the wheel's stop.</summary>
    public double CenterReach { get; set; } = 0.3;
    public double ShakeStrength { get; set; }
    /// <summary>How much of ShakeStrength the light motor gets, 0..1.</summary>
    public double LightShake { get; set; } = 1;
    public double Smoothness { get; set; }
    public PedalSettings Gas { get; set; } = new();
    public PedalSettings Brake { get; set; } = new();
    public PedalSettings Clutch { get; set; } = new();
    public StickPush ClutchUse { get; set; }
    public PedalSettings Handbrake { get; set; } = new();
    public StickPush HandbrakeUse { get; set; }
    /// <summary>Wheel input for each controller button.</summary>
    public Dictionary<PadButton, int> Buttons { get; set; } = new()
    {
        [PadButton.A] = Inputs.Handbrake,
        [PadButton.DpadUp] = Inputs.DpadUp, [PadButton.DpadRight] = Inputs.DpadRight, [PadButton.DpadDown] = Inputs.DpadDown, [PadButton.DpadLeft] = Inputs.DpadLeft,
    };
    public const int MaxKeys = 4;
    /// <summary>Wheel inputs that send nothing by themselves. Hold one and press another input for a combination. Replace the list, never change it.</summary>
    public IReadOnlyList<int> ComboKeys { get; set; } = [];
    /// <summary>Controller buttons set as a combination. A button is in Buttons or here, not both. Replace the list, never change it.</summary>
    public IReadOnlyList<ButtonCombo> Combos { get; set; } = [];

    /// <summary>Screen readers use this for the profile list.</summary>
    public override string ToString() => Name;

    public Profile Sanitize()
    {
        static double C(double v, double lo, double hi, double def) => double.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        if (string.IsNullOrWhiteSpace(Name)) Name = "Profile";
        Game ??= "";
        SteeringRange = C(SteeringRange, 40, 1080, 270);
        DeadZone = C(DeadZone, 0, 0.5, 0);
        SteeringCurve = C(SteeringCurve, 0.3, 3, 1);
        CenterStrength = C(CenterStrength, 0, 1, 0);
        ShakeStrength = C(ShakeStrength, 0, 1, 0);
        CenterReach = C(CenterReach, 0.05, 0.6, 0.3);
        LightShake = C(LightShake, 0, 1, 1);
        Smoothness = C(Smoothness, 0, 1, 0);
        if (!Enum.IsDefined(ClutchUse)) ClutchUse = StickPush.None;
        if (!Enum.IsDefined(HandbrakeUse)) HandbrakeUse = StickPush.None;
        Gas ??= new(); Brake ??= new(); Clutch ??= new(); Handbrake ??= new(); Buttons ??= [];
        if (!Buttons.Keys.All(Enum.IsDefined)) Buttons = Buttons.Where(b => Enum.IsDefined(b.Key)).ToDictionary(); // a file from someone else can have anything
        var keys = ComboKeys = [.. (ComboKeys ?? []).Distinct().Take(MaxKeys)];
        if (Buttons.Values.Any(keys.Contains)) Buttons = Buttons.Where(b => !keys.Contains(b.Value)).ToDictionary(); // a key sends nothing by itself
        Combos = [.. (Combos ?? []).Where(c => c is not null && keys.Contains(c.Key) && !keys.Contains(c.Input) && Enum.IsDefined(c.Button) && !Buttons.ContainsKey(c.Button)).DistinctBy(c => c.Button)];
        foreach (var p in new[] { Gas, Brake, Clutch, Handbrake })
        {
            p.Min = C(p.Min, 0, 0.9, 0.02);
            p.Max = C(p.Max, p.Min + 0.05, 1, 0.98);
            p.Curve = C(p.Curve, 0.3, 3, 1);
            p.DeadZone = C(p.DeadZone, 0, 0.5, 0);
        }
        return this;
    }
}

/// <summary>Made when building, so trimming the setup file cannot break it.</summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Profile))]
sealed partial class ProfileJson : JsonSerializerContext;

public sealed class ProfileStore(string dir)
{

    public static string DefaultDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WheelPad", "profiles");

    public List<string> Problems { get; } = [];

    /// <summary>A profile file is never this big.</summary>
    public const int MaxBytes = 1 << 20;

    public static string ToJson(Profile p) => JsonSerializer.Serialize(p, ProfileJson.Default.Profile);

    /// <summary>A profile from a file someone gave. Throws JsonException if the text is not a profile.</summary>
    public static Profile Read(string json)
    {
        using (var doc = JsonDocument.Parse(json))
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty(nameof(Profile.Name), out var n) || n.ValueKind != JsonValueKind.String)
                throw new JsonException("Not a profile");
        return (JsonSerializer.Deserialize(json, ProfileJson.Default.Profile) ?? throw new JsonException("Not a profile")).Sanitize();
    }

    public List<Profile> Load()
    {
        Directory.CreateDirectory(dir);
        Problems.Clear();
        var list = new List<Profile>();
        foreach (var f in Directory.GetFiles(dir, "*.json").Order())
        {
            try { if (JsonSerializer.Deserialize(File.ReadAllText(f), ProfileJson.Default.Profile) is { } p) list.Add(p.Sanitize()); }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { Problems.Add(Path.GetFileName(f)); }
        }
        if (list.Count == 0) list.Add(new Profile());
        return list;
    }

    public void Save(Profile p)
    {
        Directory.CreateDirectory(dir);
        // Write beside, then swap, so a crash never leaves half a file.
        string path = PathFor(p.Name), tmp = path + ".tmp";
        File.WriteAllText(tmp, ToJson(p.Sanitize()));
        File.Move(tmp, path, overwrite: true);
    }

    public void Delete(string name) { var f = PathFor(name); if (File.Exists(f)) File.Delete(f); }

    /// <summary>Different names can share one file, because some characters are not allowed in file names.</summary>
    public bool SameFile(string a, string b) => PathFor(a).Equals(PathFor(b), StringComparison.OrdinalIgnoreCase);

    string PathFor(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var s = new string(name.Select(c => bad.Contains(c) || c == '.' ? '_' : c).ToArray()).Trim();
        return Path.Combine(dir, (s.Length == 0 ? "profile" : s) + ".json");
    }
}
