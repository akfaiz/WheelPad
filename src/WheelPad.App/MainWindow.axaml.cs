using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;

namespace WheelPad;

public partial class MainWindow : Window
{
    readonly nint _hwnd;
    readonly Engine _engine;
    readonly PadClient _pad = new();
    readonly IWheelForce _motor;
    readonly LimitKeeper _limit;
    readonly bool _realWheel, _brokenWheel;
    readonly ForceController _force;
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly ProfileStore _store = new(ProfileStore.DefaultDir);
    readonly DispatcherTimer _ui = new() { Interval = TimeSpan.FromMilliseconds(50) };
    readonly DispatcherTimer _autoTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly List<Action<Profile>> _refresh = [];
    readonly Dictionary<PadButton, MapRow> _rows = [];
    readonly AppSettings _settings = AppSettings.Load(AppSettings.DefaultFile);
    List<Profile> _profiles = [];
    Profile _cur = new();
    // Changed profiles, with the text typed for each one. Kept until saved, even after switching to another profile.
    readonly Dictionary<Profile, (string Name, string Game)> _unsaved = [];
    bool _loading, _busy, _running, _pauseKeys;
    string _autoGame = "";
    byte _vibL, _vibR;

    public MainWindow(IWheelInput wheel, bool sim, string? shot, bool start)
    {
        InitializeComponent();
        _hwnd = TryGetPlatformHandle()!.Handle;
        if (sim) Title = "WheelPad (simulated wheel)";
        _engine = new Engine(wheel);
        _motor = wheel is MozaWheelInput ? new DirectInputForce(_hwnd) : new NoForce();
        _force = new ForceController(_motor);
        _realWheel = wheel is MozaWheelInput; _brokenWheel = wheel is BrokenWheel;
        _limit = new LimitKeeper(_realWheel ? new MozaSettings() : new SimLimit(), _realWheel
            ? Path.Combine(Path.GetDirectoryName(PadClient.LogDir)!, "wheel-limit.json")
            : Path.Combine(Path.GetTempPath(), "wheelpad-sim-" + Environment.ProcessId, "wheel-limit.json"));
        ShowSettings();

        AddSlider(SteerPanel, "Range", 90, 900, 10, "0°", p => p.SteeringRange, (p, v) => p.SteeringRange = v, "How far you turn the wheel for full steering, from one end to the other. Smaller is faster.");
        AddSlider(SteerPanel, "Skip game dead zone", 0, .4, .01, "0%", p => p.DeadZone, (p, v) => p.DeadZone = v, "Raise this if small turns do nothing in the game. Lower it if the car twitches.");
        AddSlider(SteerPanel, "Curve", .5, 2.5, .1, "0.0", p => p.SteeringCurve, (p, v) => p.SteeringCurve = v, "1 is a straight line. Higher is calmer near the center.");
        foreach (var (n, panel, get) in new (string, Panel, Func<Profile, PedalSettings>)[] { ("Gas", GasPanel, p => p.Gas), ("Brake", BrakePanel, p => p.Brake) })
        {
            AddSlider(panel, n + " starts at", 0, .4, .01, "0%", p => get(p).Min, (p, v) => get(p).Min = v, "Pedal travel ignored at the top.");
            AddSlider(panel, n + " full at", .5, 1, .01, "0%", p => get(p).Max, (p, v) => get(p).Max = v, "Pedal travel that counts as fully pressed.");
            AddSlider(panel, n + " curve", .5, 2.5, .1, "0.0", p => get(p).Curve, (p, v) => get(p).Curve = v, "1 is a straight line. Higher is gentler at first.");
        }
        AddSlider(ForcePanel, "Center pull", 0, 1, .05, "0%", p => p.CenterStrength, (p, v) => p.CenterStrength = v, "Pulls the wheel back to the middle. Start at 5%.");
        AddSlider(ForcePanel, "Smoothness", 0, 1, .05, "0%", p => p.Smoothness, (p, v) => p.Smoothness = v, "Adds resistance, so the wheel does not swing past the middle. Start at 5%.");
        AddSlider(ForcePanel, "Game shaking", 0, 1, .05, "0%", p => p.ShakeStrength, (p, v) => p.ShakeStrength = v, "Shakes the wheel when the game vibrates the controller. Start at 5%.");
        BuildButtons();
        _profiles = _store.Load();
        ShowList(_profiles[0]);
        if (_store.Problems.Count > 0) Message.Text = "Could not read: " + string.Join(", ", _store.Problems);

        _pad.Vibration += (l, r) => { _vibL = l; _vibR = r; };
        _engine.Pressed += i => Dispatcher.UIThread.Post(() => OnPressed(i));
        _engine.Start();
        _ui.Tick += (_, _) => UpdateLive(); _ui.Start();
        _autoTimer.Tick += (_, _) => AutoSwitch(); _autoTimer.Start();
        _limitTimer.Tick += (_, _) => LimitTick(); if (shot is null) _limitTimer.Start();
        Win32Properties.AddWndProcHookCallback(this, (nint h, uint msg, nint w, nint l, ref bool handled) => { if (msg == 0x0312 && w == PauseKeyId) { handled = true; TogglePause(); } return 0; });
        _pauseKeys = RegisterHotKey(_hwnd, PauseKeyId, 0x4000 | 0x0002 | 0x0001, 'P'); // false if another program uses the keys
        ShowPauseKeys();
        Closed += (_, _) => UnregisterHotKey(_hwnd, PauseKeyId);
        // Not TextChanged: it comes later, when _loading is already false.
        foreach (var box in new[] { NameBox, GameBox }) box.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty && !_loading) MarkUnsaved(); };
        Deactivated += (_, _) => StopMap(); // a press meant for a game must not be set here
        Closing += (_, e) =>
        {
            StopForces("Forces are off."); // while the window still exists, and never left on behind a question
            if (_unsaved.Count == 0 || shot is not null) return;
            var r = Ask.OrCancel(_hwnd, $"Not saved: {UnsavedNames()}.\n\nSave before closing?");
            e.Cancel = r is not (Answer.Yes or Answer.No) || (r == Answer.Yes && !SaveAll()); // stay open if saving failed
        };
        Closed += (_, _) => { _reconnect?.Cancel(); _ui.Stop(); _autoTimer.Stop(); _limitTimer.Stop(); _force.Disable(); RestoreLimitNow(); _motor.Dispose(); _engine.Dispose(); _pad.Dispose(); };
        if (start) Opened += async (_, _) => await StartAsync();
        if (shot is not null) Opened += async (_, _) => { await Task.Delay(start ? 15000 : 1500); Shot(shot); Close(); };
    }

    // ---- sliders ----
    void AddSlider(Panel panel, string name, double min, double max, double step, string fmt, Func<Profile, double> get, Action<Profile, double> set, string tip)
    {
        var g = new Grid { Margin = new(0, 2, 0, 8), RowDefinitions = new("Auto,Auto"), ColumnDefinitions = new("150,*,Auto") };
        var s = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 5, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(s, name); AutomationProperties.SetHelpText(s, tip);
        var v = new TextBlock { Classes = { "v" } };
        var help = new TextBlock { Text = tip, Classes = { "quiet" } };
        Grid.SetColumn(s, 1); Grid.SetColumn(v, 2); Grid.SetColumn(help, 1); Grid.SetRow(help, 1); Grid.SetColumnSpan(help, 2);
        g.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center }); g.Children.Add(s); g.Children.Add(v); g.Children.Add(help);
        s.ValueChanged += (_, e) => { v.Text = e.NewValue.ToString(fmt); if (!_loading) Edit(p => set(p, e.NewValue)); };
        _refresh.Add(p => { s.Value = get(p); v.Text = s.Value.ToString(fmt); });
        panel.Children.Add(g);
    }

    // ---- buttons ----
    sealed record MapRow(TextBlock Label, Button Set, Button Clear);

    static readonly PadButton[] MapOrder = [PadButton.LB, PadButton.RB, PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.Back, PadButton.Start, PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight, PadButton.L3, PadButton.R3];
    PadButton? _waiting;                         // the next wheel button is set for this one
    readonly Queue<PadButton> _waitingNext = []; // the rest of "Set all buttons"
    bool _settingAll;
    double _mapAfter; // a button that bounces must not be set twice

    static string Label(PadButton b) => b switch { PadButton.DpadUp => "D-pad up", PadButton.DpadDown => "D-pad down", PadButton.DpadLeft => "D-pad left", PadButton.DpadRight => "D-pad right", _ => b.ToString() };

    void BuildButtons()
    {
        AddFixedRow(LeftRows, true, "LT", "Brake pedal"); AddFixedRow(RightRows, false, "RT", "Gas pedal");
        AddRow(LeftRows, true, PadButton.LB); AddRow(LeftRows, true, PadButton.Back); AddFixedRow(LeftRows, true, "Left stick", "Steering wheel"); AddRow(LeftRows, true, PadButton.L3);
        foreach (var b in new[] { PadButton.DpadUp, PadButton.DpadLeft, PadButton.DpadRight, PadButton.DpadDown }) AddRow(LeftRows, true, b);
        foreach (var b in new[] { PadButton.RB, PadButton.Start, PadButton.Y, PadButton.X, PadButton.B, PadButton.A, PadButton.R3 }) AddRow(RightRows, false, b);
        PadPicture.PartClicked += StartMap;
        PadPicture.PartPointed += PointAt;
        _refresh.Add(_ => RefreshButtons());
    }

    // The labels are beside the picture: on the right in the left list, and on the left in the right list.
    static Grid Row(Panel panel, bool left) { var g = new Grid { Height = 38, ColumnDefinitions = new(left ? "*,38,88" : "88,*,38") }; panel.Children.Add(g); return g; }
    static void Put(Grid g, Control c, int column) { c.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(c, column); g.Children.Add(c); }
    static TextBlock RowLabel(string text, bool left) => new() { Text = text, TextAlignment = left ? TextAlignment.Right : TextAlignment.Left };

    static void AddFixedRow(Panel panel, bool left, string label, string what)
    {
        var g = Row(panel, left);
        Put(g, RowLabel(label, left), left ? 2 : 0);
        var t = new TextBlock { Text = what, Classes = { "quiet" }, Margin = new(9, 0) };
        Grid.SetColumnSpan(t, 2); Put(g, t, left ? 0 : 1);
    }

    void AddRow(Panel panel, bool left, PadButton b)
    {
        var g = Row(panel, left);
        var row = new MapRow(RowLabel(Label(b), left), new Button { Classes = { "map" } }, new Button { Content = "✕", Padding = new(8, 5), Margin = new(4, 0, 0, 0) });
        AutomationProperties.SetName(row.Clear, "Clear " + Label(b)); ToolTip.SetTip(row.Clear, "Clear");
        row.Set.Click += (_, _) => StartMap(b);
        row.Clear.Click += (_, _) => { StopMap(); Edit(p => { var d = new Dictionary<PadButton, int>(p.Buttons); d.Remove(b); p.Buttons = d; }); RefreshButtons(); };
        row.Set.PointerEntered += (_, _) => PointAt(b); row.Set.PointerExited += (_, _) => PointAt(null);
        row.Set.GotFocus += (_, _) => PointAt(b); row.Set.LostFocus += (_, _) => PointAt(null);
        Put(g, row.Set, left ? 0 : 1); Put(g, row.Clear, left ? 1 : 2); Put(g, row.Label, left ? 2 : 0);
        _rows[b] = row;
    }

    void PointAt(PadButton? b)
    {
        PadPicture.PointTo(b);
        foreach (var (k, r) in _rows) r.Label.TextDecorations = k == b ? TextDecorations.Underline : null;
    }

    void RefreshButtons()
    {
        foreach (var (b, r) in _rows)
        {
            bool set = _cur.Buttons.TryGetValue(b, out int i);
            string text = set ? Inputs.Name(i) : "Not set";
            r.Set.Content = _waiting == b ? "Press now..." : text;
            r.Set.Classes.Set("waiting", _waiting == b);
            r.Clear.IsEnabled = set;
            AutomationProperties.SetName(r.Set, $"Set {Label(b)}. Now: {text}");
        }
        MapAllButton.IsVisible = _waiting is null; CancelMapButton.IsVisible = _waiting is not null; SkipButton.IsVisible = _settingAll;
        MapHint.Text = _waiting is not { } w ? "Or click a button on the picture or in a list, then press the wheel button you want."
            : _settingAll ? $"Press the wheel button for {Label(w)} ({MapOrder.Length - _waitingNext.Count} of {MapOrder.Length})." : $"Press the wheel button for {Label(w)}.";
    }

    bool CanMap()
    {
        if (_engine.Snapshot().Wheel.Connected) return true;
        Message.Text = "The wheel is not connected, so there is no button to press."; return false;
    }

    void StartMap(PadButton b)
    {
        bool again = _waiting == b;
        StopMap();
        if (again || !CanMap()) return;
        _waiting = b; Message.Text = ""; RefreshButtons();
    }

    void MapAll_Click(object s, RoutedEventArgs e)
    {
        StopMap();
        if (!CanMap()) return;
        foreach (var b in MapOrder) _waitingNext.Enqueue(b);
        _settingAll = true; Message.Text = ""; NextMap();
        CancelMapButton.Focus(); // the button that was clicked is now hidden
    }

    void Skip_Click(object s, RoutedEventArgs e) => NextMap();
    void CancelMap_Click(object s, RoutedEventArgs e) => StopMap();

    void NextMap()
    {
        if (_waitingNext.TryDequeue(out var b)) { _waiting = b; RefreshButtons(); return; }
        bool all = _settingAll;
        StopMap();
        if (all) Message.Text = _unsaved.ContainsKey(_cur) ? "Done. Click Save to keep the buttons." : "Done. Nothing changed.";
    }

    void StopMap()
    {
        if (_waiting is null) return;
        bool focus = CancelMapButton.IsFocused || SkipButton.IsFocused;
        _waiting = null; _settingAll = false; _waitingNext.Clear(); RefreshButtons();
        if (focus) MapAllButton.Focus(); // the other two are now hidden
    }

    void OnPressed(int input)
    {
        double now = _clock.Elapsed.TotalMilliseconds;
        if (_waiting is not { } b || now < _mapAfter) return;
        _mapAfter = now + 300;
        string also = string.Join(", ", _cur.Buttons.Where(x => x.Value == input && x.Key != b).Select(x => Label(x.Key)));
        // Replace the dictionary instead of changing it: the engine thread may be reading the old one.
        Edit(p => p.Buttons = new(p.Buttons) { [b] = input });
        Message.Text = $"{Inputs.Name(input)} is set for {Label(b)}." + (also.Length > 0 ? $" It is also set for {also}." : "") + " Click Save to keep it.";
        NextMap();
    }

    void Tab_Changed(object s, SelectionChangedEventArgs e) { if (e.Source == Tabs) StopMap(); }

    // ---- app settings ----
    void ShowSettings()
    {
        _loading = true;
        ThemeSystem.IsChecked = _settings.Theme == "System"; ThemeLight.IsChecked = _settings.Theme == "Light"; ThemeDark.IsChecked = _settings.Theme == "Dark";
        _loading = false;
        ApplyTheme();
        VersionText.Text = "WheelPad " + typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
    }

    void ApplyTheme() => Application.Current!.RequestedThemeVariant = _settings.Theme switch { "Light" => ThemeVariant.Light, "Dark" => ThemeVariant.Dark, _ => ThemeVariant.Default };

    void Theme_Changed(object s, RoutedEventArgs e)
    {
        if (_loading || s is not RadioButton { IsChecked: true }) return;
        _settings.Theme = s == ThemeLight ? "Light" : s == ThemeDark ? "Dark" : "System";
        ApplyTheme();
        Try(() => _settings.Save(AppSettings.DefaultFile));
    }

    void ShowPauseKeys()
    {
        string no = "Another program uses Ctrl+Alt+P, so you can only pause with the button in this window. Close that program and open WheelPad again.";
        PauseKeyText.Text = _pauseKeys ? "Ctrl+Alt+P pauses and resumes, even while a game is in front." : no;
        WarnText.Text = no; WarnText.IsVisible = !_pauseKeys;
        ToolTip.SetTip(PauseButton, "Releases every input and turns forces off." + (_pauseKeys ? " The keys also work while a game is in front." : ""));
    }

    void OpenProfiles_Click(object s, RoutedEventArgs e) => OpenFolder(ProfileStore.DefaultDir);
    void OpenLogs_Click(object s, RoutedEventArgs e) => OpenFolder(PadClient.LogDir);

    void OpenFolder(string dir)
    {
        try { Directory.CreateDirectory(dir); Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { Message.Text = $"Could not open {dir}. {e.Message}"; }
    }

    // ---- profiles ----
    void MarkUnsaved() => _unsaved[_cur] = (NameBox.Text ?? "", GameBox.Text ?? "");
    string UnsavedNames() => string.Join(", ", _unsaved.Keys.Select(p => p.Name));

    void Edit(Action<Profile> change) { change(_cur); MarkUnsaved(); Message.Text = "Changes are active now. Click Save to keep them."; }

    void ShowList(Profile select)
    {
        _loading = true;
        _profiles = [.. _profiles.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];
        ProfileBox.ItemsSource = null; ProfileBox.ItemsSource = _profiles; // null first, or a new name is not shown
        ProfileBox.SelectedItem = select;
        _loading = false;
        ShowProfile(select);
    }

    void Profile_Changed(object s, SelectionChangedEventArgs e)
    {
        if (!_loading && ProfileBox.SelectedItem is Profile p) ShowProfile(p);
    }

    void ShowProfile(Profile p)
    {
        StopMap(); _loading = true;
        _cur = p; _engine.Profile = p;
        (NameBox.Text, GameBox.Text) = _unsaved.TryGetValue(p, out var typed) ? typed : (p.Name, p.Game);
        InvertBox.IsChecked = p.InvertSteering;
        foreach (var r in _refresh) r(p);
        _loading = false; Message.Text = _unsaved.Count == 0 ? "" : $"Not saved yet: {UnsavedNames()}.";
    }

    void Save_Click(object s, RoutedEventArgs e)
    {
        if (SaveProfile(_cur) is { } problem) { ShowProblem(problem); return; }
        ShowList(_cur); Message.Text = _unsaved.Count == 0 ? "Saved." : $"Saved. Not saved yet: {UnsavedNames()}.";
    }

    /// <summary>False if one could not be saved. That one is then shown.</summary>
    bool SaveAll()
    {
        foreach (var p in _unsaved.Keys.ToList())
            if (SaveProfile(p) is { } problem) { ShowList(p); ShowProblem(problem); return false; }
        return true;
    }

    // Show the page where the name can be changed.
    void ShowProblem(string problem)
    {
        if (problem is NoName or NameUsed) { Tabs.SelectedItem = ProfileTab; Dispatcher.UIThread.Post(() => NameBox.Focus()); }
        Message.Text = problem;
    }

    const string NoName = "Give the profile a name first.", NameUsed = "Another profile already uses that name. Choose a different one.";

    /// <summary>Returns what went wrong, or null if it was saved.</summary>
    string? SaveProfile(Profile p)
    {
        string oldName = p.Name, oldGame = p.Game;
        var (name, game) = _unsaved.TryGetValue(p, out var typed) ? typed : (p.Name, p.Game);
        name = name.Trim(); game = game.Trim();
        if (name.Length == 0) return NoName;
        if (!name.Equals(oldName, StringComparison.OrdinalIgnoreCase) && NameTaken(name, p)) return NameUsed;
        if (game.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) game = game[..^4];
        try
        {
            p.Name = name; p.Game = game;
            _store.Save(p);
            if (!_store.SameFile(oldName, name)) _store.Delete(oldName);
            _unsaved.Remove(p);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { p.Name = oldName; p.Game = oldGame; return "Could not save: " + e.Message; }
    }

    bool NameTaken(string name, Profile? except) => _profiles.Any(p => p != except && _store.SameFile(p.Name, name));

    async void Browse_Click(object s, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Pick the game (not its launcher)", FileTypeFilter = [new("Programs (*.exe)") { Patterns = ["*.exe"] }] });
        if (files.Count == 0) return;
        GameBox.Text = Path.GetFileNameWithoutExtension(files[0].Name);
        Message.Text = $"{GameBox.Text} chosen. Click Save to keep it.";
    }

    void Copy_Click(object s, RoutedEventArgs e) => Try(() =>
    {
        string name = _cur.Name + " copy"; for (int i = 2; NameTaken(name, null); i++) name = $"{_cur.Name} copy {i}";
        var c = new Profile
        {
            Name = name, SteeringRange = _cur.SteeringRange, DeadZone = _cur.DeadZone, SteeringCurve = _cur.SteeringCurve, InvertSteering = _cur.InvertSteering,
            Gas = new() { Min = _cur.Gas.Min, Max = _cur.Gas.Max, Curve = _cur.Gas.Curve }, Brake = new() { Min = _cur.Brake.Min, Max = _cur.Brake.Max, Curve = _cur.Brake.Curve }, Buttons = new(_cur.Buttons), CenterStrength = _cur.CenterStrength, ShakeStrength = _cur.ShakeStrength, Smoothness = _cur.Smoothness,
        };
        _store.Save(c); _profiles.Add(c); ShowList(c); Message.Text = _unsaved.Count == 0 ? "Copied." : $"Copied. Not saved yet: {UnsavedNames()}.";
    });

    void Delete_Click(object s, RoutedEventArgs e)
    {
        if (!Ask.Question(_hwnd, $"Delete the profile \"{_cur.Name}\"?")) return;
        Try(() =>
        {
            _store.Delete(_cur.Name); _profiles.Remove(_cur); _unsaved.Remove(_cur);
            if (_profiles.Count == 0) _profiles.Add(new());
            ShowList(_profiles[0]); Message.Text = _unsaved.Count == 0 ? "Deleted." : $"Deleted. Not saved yet: {UnsavedNames()}.";
        });
    }

    void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Message.Text = "Could not save: " + e.Message; } }
    // The boxes do not use Click, because a screen reader can change a box without a click.
    void Invert_Changed(object s, RoutedEventArgs e) { if (!_loading) Edit(p => p.InvertSteering = InvertBox.IsChecked == true); }

    void AutoSwitch()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
        string name; try { using var pr = Process.GetProcessById((int)pid); name = pr.ProcessName; } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return; }
        if (name == _autoGame) return; // switch once, when a game comes to the front
        _autoGame = name;
        if (_profiles.FirstOrDefault(p => p.Game.Length > 0 && p.Game.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } m && m != _cur) { ProfileBox.SelectedItem = m; Message.Text = $"Switched to {m.Name}, because its game is in front."; }
    }

    // ---- forces ----
    bool _asking; // a question is open, so the box is ticked before forces are on

    void Force_Changed(object s, RoutedEventArgs e)
    {
        if (ForceBox.IsChecked != true) { if (_force.Enabled) StopForces("Forces are off."); return; }
        if (_asking) return;
        _asking = true;
        Dispatcher.UIThread.Post(AskForces); // later, so a screen reader is not held up by the question
    }

    void AskForces()
    {
        try
        {
            if (_engine.Paused) { ForceBox.IsChecked = false; Message.Text = "WheelPad is paused. Resume first."; return; }
            string hands = _hands == false ? "\n\nHands-off protection is OFF in Pit House." : "";
            bool yes = Ask.Careful(_hwnd, "The wheel can move by itself. Keep fingers out of the spokes and hold the rim lightly." + hands + "\n\nTurn on wheel forces?");
            // Pausing while the question is open clears the box. Then Yes must not turn forces on.
            if (yes && !_engine.Paused && ForceBox.IsChecked == true) { _force.Enable(); Message.Text = _cur.CenterStrength + _cur.Smoothness + _cur.ShakeStrength > 0 ? "Forces are on." : "Forces are on, but every strength is 0%. Raise one to feel it."; }
            else ForceBox.IsChecked = false;
        }
        finally { _asking = false; }
    }

    void StopForce_Click(object s, RoutedEventArgs e) => StopForces("Forces stopped.");
    void StopForces(string msg) { _force.Disable(); ForceBox.IsChecked = false; Message.Text = msg; }

    // ---- pause ----
    const int PauseKeyId = 1;
    void Pause_Click(object s, RoutedEventArgs e) => TogglePause();

    void TogglePause()
    {
        _engine.Paused = !_engine.Paused;
        // Forces never come back by themselves.
        if (_engine.Paused) StopForces("Paused. Every input is released and forces are off.");
        else Message.Text = "Resumed. Forces stay off until you turn them on.";
    }

    // ---- wheel settings ----
    readonly DispatcherTimer _limitTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    bool? _hands;
    bool _limitBusy, _limitOn; // _limitOn only after the user answers Yes
    double _handsNext, _rangeSince;
    int _rangeSeen;

    bool _limitAsking;

    void Limit_Changed(object s, RoutedEventArgs e)
    {
        if (LimitBox.IsChecked != true) { _limitOn = false; return; }
        if (_limitAsking) return;
        _limitAsking = true;
        Dispatcher.UIThread.Post(AskLimit);
    }

    void AskLimit()
    {
        try
        {
            bool yes = Ask.Careful(_hwnd, "This changes a setting on your wheel: how far it can turn.\n\nWheelPad puts the old setting back when you turn this off or close WheelPad. If WheelPad crashes, it does that the next time it starts.\n\nHold the wheel near the middle. Continue?");
            if (yes && LimitBox.IsChecked == true) { _limit.Reset(); _rangeSeen = 0; _limitOn = true; }
            else LimitBox.IsChecked = false;
        }
        finally { _limitAsking = false; }
    }

    // Wheel settings can be slow, so they are never read or changed on the window's thread.
    async void LimitTick()
    {
        if (_limitBusy) return;
        double now = _clock.Elapsed.TotalMilliseconds;
        var w = _engine.Snapshot().Wheel;
        int range = (int)Math.Round(_cur.SteeringRange);
        if (range != _rangeSeen) { _rangeSeen = range; _rangeSince = now; }
        bool on = _limitOn, settled = now - _rangeSince > 1000; // not while the slider moves
        bool readHands = _realWheel && w.Connected && now >= _handsNext;
        if (!readHands && !(on && settled) && !(!on && _limit.Pending)) { ShowLimit(); return; }
        _limitBusy = true;
        try
        {
            var hands = await Task.Run(() =>
            {
                if (on && settled) _limit.Step(w.Connected, w.Angle, range);
                else if (!on) _limit.Step(w.Connected, w.Angle, null);
                return readHands ? MozaSettings.HandsOffProtection() : null;
            });
            if (readHands) { _hands = hands; _handsNext = now + (hands is null ? 3000 : 10000); HandsText.Text = "Hands-off protection: " + (hands switch { true => "on", false => "OFF. Turn it on in Pit House before using forces.", _ => "unknown" }); }
        }
        finally { _limitBusy = false; }
        ShowLimit();
    }

    void ShowLimit()
    {
        if (_limit.Error is not null && _limitOn) { _limitOn = false; LimitBox.IsChecked = false; }
        string t = _limit.Error ?? _limit.Status;
        LimitText.Text = t; LimitText.IsVisible = t.Length > 0;
    }

    void RestoreLimitNow()
    {
        if (!_limit.Pending) return;
        var w = _engine.Snapshot().Wheel;
        // If this is too slow, the saved file lets the next start put it back.
        Task.Run(() => _limit.Step(w.Connected, w.Angle, null)).Wait(3000);
    }

    // ---- controller ----
    async void StartStop_Click(object s, RoutedEventArgs e) { if (_running) StopPad("Controller stopped."); else await StartAsync(); }

    async Task StartAsync()
    {
        if (_busy) return;
        _busy = true; StartButton.IsEnabled = false; Message.Text = "";
        try { await _pad.ConnectAsync(); _engine.Pad = _pad; _running = true; Message.Text = ""; }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException) { Message.Text = e.Message; }
        finally { _busy = false; StartButton.IsEnabled = true; }
    }

    CancellationTokenSource? _reconnect; // set while waiting for the controller to come back

    // The guard removes a failed controller and starts a new one. Nothing is sent until it is back.
    async Task ReconnectAsync()
    {
        var cts = _reconnect = new CancellationTokenSource();
        _engine.Pad = null; _vibL = _vibR = 0;
        Message.Text = "The controller stopped, and every input was released. Restarting it...";
        bool back = false;
        try { back = await _pad.ReconnectAsync(20000, cts.Token); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (cts.IsCancellationRequested) return; // the user stopped it, or the window closed
        _reconnect = null;
        if (back) { _engine.Pad = _pad; Message.Text = "The controller stopped once and was restarted."; }
        else StopPad("The controller did not come back. Every input was released. Click Start controller to try again.");
    }

    void StopPad(string msg) { _reconnect?.Cancel(); _reconnect = null; _engine.Pad = null; _pad.Stop(); _running = false; _vibL = _vibR = 0; Message.Text = msg; }

    void UpdateLive()
    {
        if (_running && _reconnect is null && !_pad.IsConnected) _ = ReconnectAsync();
        var (w, f) = _engine.Snapshot();
        if (_force.Enabled) _force.Tick(w.Connected, _cur, _vibL, _vibR, _clock.Elapsed.TotalMilliseconds);
        if (!_force.Enabled && !_asking && ForceBox.IsChecked == true) StopForces(_force.Error ?? "Forces are off.");
        StopForceButton.IsEnabled = _force.Enabled;

        WheelText.Text = "Wheel: " + w.Status;
        PadText.Text = "Controller: " + (_busy ? "starting" : _reconnect is not null ? "restarting" : _running ? $"on, {_engine.Rate:0} updates per second" : "off") + (_engine.Paused ? " (paused)" : "");
        ForceText.Text = _force.Enabled ? "Forces: on" : "Forces: off"; ForceText.Classes.Set("on", _force.Enabled);
        NextText.Text = Next(w); NextText.Classes.Set("on", _engine.Paused);
        PauseButton.Content = (_engine.Paused ? "Resume" : "Pause") + (_pauseKeys ? " (Ctrl+Alt+P)" : "");
        StartButton.Content = _running ? "Stop controller" : "Start controller"; StartButton.Classes.Set("primary", !_running);
        UnsavedText.IsVisible = _unsaved.ContainsKey(_cur);

        // The bars show the wheel. The picture and the curves show what the game gets.
        double steer = double.IsFinite(w.Angle) ? Math.Clamp(w.Angle / (_cur.SteeringRange / 2), -1, 1) : 0;
        SteerBar.Value = steer; SteerText.Text = $"{w.Angle:0.0}°";
        GasBar.Value = w.Gas; GasText.Text = $"{w.Gas:0%}";
        BrakeBar.Value = w.Brake; BrakeText.Text = $"{w.Brake:0%}";
        switch (Tabs.SelectedIndex)
        {
            case 0:
                PadPicture.Show(f, _cur, _waiting);
                foreach (var (b, r) in _rows) r.Label.Classes.Set("on", (f.Buttons & (ushort)b) != 0);
                PressedText.Text = w.Pressed.Count == 0 ? "Nothing" : string.Join(", ", w.Pressed.Order().Select(Inputs.Name));
                OutText.Text = f.Buttons == 0 ? "No buttons" : string.Join(", ", MapOrder.Where(b => (f.Buttons & (ushort)b) != 0).Select(Label));
                break;
            case 1:
                var p = _cur; SteerCurve.Show(x => Mapper.Steer(x * p.SteeringRange / 2, p) / 32767.0, -1, steer);
                break;
            case 2:
                PedalSettings gas = _cur.Gas, brake = _cur.Brake;
                GasCurve.Show(x => Mapper.Pedal(x, gas) / 255.0, 0, w.Gas); BrakeCurve.Show(x => Mapper.Pedal(x, brake) / 255.0, 0, w.Brake);
                break;
            case 3:
                VibText.Text = "Game vibration: " + (_vibL + _vibR == 0 ? "none" : $"{_vibL / 255.0:0%} heavy, {_vibR / 255.0:0%} light");
                break;
        }
    }

    /// <summary>What to do now, in one line.</summary>
    string Next(WheelState w) =>
        _engine.Paused ? "Paused. Every input is released and forces are off. Let go of the gas, then click Resume." :
        _busy ? "Starting the controller. If Windows asks, choose Yes." :
        _reconnect is not null ? "Wait while the controller restarts." :
        _brokenWheel ? "Next: fix the wheel problem shown above." :
        !w.Connected ? "Next: turn on the wheel and open Pit House." :
        _cur.Buttons.Count == 0 ? "Next: set your buttons." :
        !_running ? "Next: start your game and wait until it has loaded. Then click Start controller." :
        "Ready. Go back to your game.";

    void Shot(string path)
    {
        using var bmp = new RenderTargetBitmap(new PixelSize((int)Bounds.Width, (int)Bounds.Height));
        bmp.Render(this); bmp.Save(path, PngBitmapEncoderOptions.Default);
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
}
