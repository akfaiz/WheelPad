using static WheelPad.Lang;

namespace WheelPad;

/// <summary>The open profiles, and which ones have changes that are not saved yet. No window code.</summary>
public sealed class ProfileList(ProfileStore store)
{
    public static string NoName => T($"Give the profile a name first.");
    public static string NameUsed => T($"Another profile already uses that name. Choose a different one.");

    // Changed profiles, with the text typed for each one. Kept until saved, even after switching to another profile.
    readonly Dictionary<Profile, (string Name, string Game)> _unsaved = [];
    List<Profile> _all = [];

    /// <summary>A new list every time, in name order.</summary>
    public List<Profile> All => [.. _all.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
    public bool AllSaved => _unsaved.Count == 0;
    public string UnsavedNames => string.Join(", ", _unsaved.Keys.Select(p => p.Name));
    public bool IsUnsaved(Profile p) => _unsaved.ContainsKey(p);

    /// <summary>Returns the profile to show first.</summary>
    public Profile Load() { _all = store.Load(); _unsaved.Clear(); return _all[0]; }

    public void MarkUnsaved(Profile p, string name, string game) => _unsaved[p] = (name, game);

    /// <summary>The text for the name and game boxes.</summary>
    public (string Name, string Game) Typed(Profile p) => _unsaved.TryGetValue(p, out var typed) ? typed : (p.Name, p.Game);

    public Profile? ForGame(string program) => All.FirstOrDefault(p => p.Game.Length > 0 && p.Game.Equals(program, StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns what went wrong, or null if it was saved.</summary>
    public string? Save(Profile p)
    {
        string oldName = p.Name, oldGame = p.Game;
        var (name, game) = Typed(p);
        name = name.Trim(); game = game.Trim();
        if (name.Length == 0) return NoName;
        if (!name.Equals(oldName, StringComparison.OrdinalIgnoreCase) && NameTaken(name, p)) return NameUsed;
        if (game.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) game = game[..^4];
        try
        {
            p.Name = name; p.Game = game;
            store.Save(p);
            if (!store.SameFile(oldName, name))
            {
                try { store.Delete(oldName); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Undo, so one profile never has two files.
                    try { store.Delete(name); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
                    throw;
                }
            }
            _unsaved.Remove(p);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { p.Name = oldName; p.Game = oldGame; return T($"Could not save: {e.Message}"); }
    }

    /// <summary>Stops at the first one that could not be saved and returns it. Null if all were saved.</summary>
    public (Profile Profile, string Problem)? SaveAll()
    {
        foreach (var p in _unsaved.Keys.ToList()) if (Save(p) is { } problem) return (p, problem);
        return null;
    }

    /// <summary>Saves a copy under a free name. The game is not copied.</summary>
    public Profile Copy(Profile p)
    {
        string name = T($"{p.Name} copy"); for (int i = 2; NameTaken(name, null); i++) name = T($"{p.Name} copy {i}");
        var c = new Profile
        {
            Name = name, SteeringRange = p.SteeringRange, DeadZone = p.DeadZone, SteeringCurve = p.SteeringCurve, InvertSteering = p.InvertSteering,
            Gas = new() { Min = p.Gas.Min, Max = p.Gas.Max, Curve = p.Gas.Curve, DeadZone = p.Gas.DeadZone }, Brake = new() { Min = p.Brake.Min, Max = p.Brake.Max, Curve = p.Brake.Curve, DeadZone = p.Brake.DeadZone },
            Clutch = new() { Min = p.Clutch.Min, Max = p.Clutch.Max, Curve = p.Clutch.Curve, DeadZone = p.Clutch.DeadZone }, ClutchUse = p.ClutchUse,
            Handbrake = new() { Min = p.Handbrake.Min, Max = p.Handbrake.Max, Curve = p.Handbrake.Curve, DeadZone = p.Handbrake.DeadZone }, HandbrakeUse = p.HandbrakeUse, Buttons = new(p.Buttons), ComboKeys = [.. p.ComboKeys], Combos = [.. p.Combos], CenterStrength = p.CenterStrength, CenterReach = p.CenterReach, ShakeStrength = p.ShakeStrength, LightShake = p.LightShake, Smoothness = p.Smoothness,
        };
        store.Save(c); _all.Add(c);
        return c;
    }

    /// <summary>
    /// Adds a profile from a file's text and saves it. A name in use gets a number. A game in use is left out, so one game never has two profiles.
    /// Throws JsonException if the text is not a profile. Owner is the profile that already has the game.
    /// </summary>
    public (Profile Profile, Profile? Owner) Import(string json)
    {
        var p = ProfileStore.Read(json);
        string name = p.Name.Trim(); p.Name = name;
        for (int i = 2; NameTaken(p.Name, null); i++) p.Name = $"{name} ({i})";
        p.Game = p.Game.Trim(); if (p.Game.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) p.Game = p.Game[..^4];
        var owner = p.Game.Length > 0 ? ForGame(p.Game) : null;
        if (owner is not null) p.Game = "";
        store.Save(p); _all.Add(p);
        return (p, owner);
    }

    /// <summary>Returns the profile to show next. There is always one.</summary>
    public Profile Delete(Profile p)
    {
        store.Delete(p.Name); _all.Remove(p); _unsaved.Remove(p);
        if (_all.Count == 0) _all.Add(new());
        return All[0];
    }

    bool NameTaken(string name, Profile? except) => _all.Any(p => p != except && store.SameFile(p.Name, name));
}
