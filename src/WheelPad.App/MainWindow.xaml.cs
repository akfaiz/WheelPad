using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WheelPad;

public partial class MainWindow : Window
{
    readonly Engine _engine;
    readonly PadClient _pad = new();
    readonly IWheelForce _motor;
    readonly LimitKeeper _limit;
    readonly bool _realWheel;
    readonly ForceController _force;
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly ProfileStore _store = new(ProfileStore.DefaultDir);
    readonly DispatcherTimer _ui = new() { Interval = TimeSpan.FromMilliseconds(50) };
    readonly DispatcherTimer _autoTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly List<Action<Profile>> _refresh = [];
    readonly Dictionary<PadButton, TextBlock> _mapText = [];
    readonly (ProgressBar Bar, TextBlock Text)[] _live;
    List<Profile> _profiles = [];
    Profile _cur = new();
    // Changed profiles, with the text typed for each one. Kept until saved, even after switching to another profile.
    readonly Dictionary<Profile, (string Name, string Game)> _unsaved = [];
    PadButton? _waiting;
    bool _loading, _busy, _running;
    string _autoGame = "";
    byte _vibL, _vibR;

    public MainWindow(IWheelInput wheel, bool sim, string? shot, bool start)
    {
        InitializeComponent();
        if (sim) Title = "WheelPad (simulated wheel)";
        _engine = new Engine(wheel);
        _motor = wheel is MozaWheelInput ? new DirectInputForce(new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle()) : new NoForce();
        _force = new ForceController(_motor);
        _realWheel = wheel is MozaWheelInput;
        _limit = new LimitKeeper(_realWheel ? new MozaSettings() : new SimLimit(), _realWheel
            ? Path.Combine(Path.GetDirectoryName(PadClient.LogDir)!, "wheel-limit.json")
            : Path.Combine(Path.GetTempPath(), "wheelpad-sim-" + Environment.ProcessId, "wheel-limit.json"));
        _live = new[] { "Steering", "Gas", "Brake" }.Select(AddLive).ToArray();
        _pressedText = AddInfo("Wheel inputs held"); _outText = AddInfo("Controller output"); _vibText = AddInfo("Game vibration");

        AddSlider(SteerPanel, "Range", 90, 900, 10, "0°", p => p.SteeringRange, (p, v) => p.SteeringRange = v, "How far you turn the wheel for full steering. Smaller is faster.");
        AddSlider(SteerPanel, "Skip game dead zone", 0, .4, .01, "0%", p => p.DeadZone, (p, v) => p.DeadZone = v, "Raise this if small turns do nothing in the game. Lower it if the car twitches.");
        AddSlider(SteerPanel, "Curve", .5, 2.5, .1, "0.0", p => p.SteeringCurve, (p, v) => p.SteeringCurve = v, "1 is a straight line. Higher is calmer near the center.");
        foreach (var (n, get) in new (string, Func<Profile, PedalSettings>)[] { ("Gas", p => p.Gas), ("Brake", p => p.Brake) })
        {
            AddSlider(PedalPanel, n + " starts at", 0, .4, .01, "0%", p => get(p).Min, (p, v) => get(p).Min = v, "Pedal travel ignored at the top.");
            AddSlider(PedalPanel, n + " full at", .5, 1, .01, "0%", p => get(p).Max, (p, v) => get(p).Max = v, "Pedal travel that counts as fully pressed.");
            AddSlider(PedalPanel, n + " curve", .5, 2.5, .1, "0.0", p => get(p).Curve, (p, v) => get(p).Curve = v, "1 is a straight line. Higher is gentler at first.");
        }
        AddSlider(ForcePanel, "Center pull", 0, 1, .05, "0%", p => p.CenterStrength, (p, v) => p.CenterStrength = v, "Pulls the wheel back to the middle. Start at 5%.");
        AddSlider(ForcePanel, "Smoothness", 0, 1, .05, "0%", p => p.Smoothness, (p, v) => p.Smoothness = v, "Adds resistance, so the wheel does not swing past the middle. Start at 5%.");
        AddSlider(ForcePanel, "Game shaking", 0, 1, .05, "0%", p => p.ShakeStrength, (p, v) => p.ShakeStrength = v, "Shakes the wheel when the game vibrates the controller. Start at 5%.");
        BuildButtons();
        _profiles = _store.Load();
        ShowList(_profiles[0]);
        if (_store.Problems.Count > 0) Message.Text = "Could not read: " + string.Join(", ", _store.Problems);

        _pad.Vibration += (l, r) => { _vibL = l; _vibR = r; };
        _engine.Pressed += i => Dispatcher.BeginInvoke(() => OnPressed(i));
        _engine.Start();
        _ui.Tick += (_, _) => UpdateLive(); _ui.Start();
        _autoTimer.Tick += (_, _) => AutoSwitch(); _autoTimer.Start();
        _limitTimer.Tick += (_, _) => LimitTick(); if (shot is null) _limitTimer.Start();
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
        System.Windows.Interop.HwndSource.FromHwnd(hwnd)!.AddHook((nint h, int msg, nint w, nint l, ref bool handled) => { if (msg == 0x0312 && w == PauseKeyId) { handled = true; TogglePause(); } return 0; });
        if (!RegisterHotKey(hwnd, PauseKeyId, 0x4000 | 0x0002 | 0x0001, 'P')) PauseButton.Content = "Pause"; // another program uses the keys
        Closed += (_, _) => UnregisterHotKey(hwnd, PauseKeyId);
        NameBox.TextChanged += (_, _) => { if (!_loading) MarkUnsaved(); };
        GameBox.TextChanged += (_, _) => { if (!_loading) MarkUnsaved(); };
        Closing += (_, e) =>
        {
            if (_unsaved.Count == 0 || shot is not null) return;
            StopForces("Forces are off."); // never leave the motor on behind a question
            var r = MessageBox.Show(this, $"Not saved: {UnsavedNames()}.\n\nSave before closing?", "WheelPad", MessageBoxButton.YesNoCancel);
            e.Cancel = r == MessageBoxResult.Cancel || (r == MessageBoxResult.Yes && !SaveAll()); // stay open if saving failed
        };
        Closed += (_, _) => { _reconnect?.Cancel(); _ui.Stop(); _autoTimer.Stop(); _limitTimer.Stop(); _force.Disable(); RestoreLimitNow(); _motor.Dispose(); _engine.Dispose(); _pad.Dispose(); };
        if (start) Loaded += async (_, _) => await StartAsync();
        if (shot is not null) Loaded += async (_, _) => { await Task.Delay(start ? 15000 : 1500); Shot(shot); Close(); };
    }

    // ---- layout helpers ----
    readonly TextBlock _pressedText, _outText, _vibText;

    (ProgressBar, TextBlock) AddLive(string name)
    {
        var bar = new ProgressBar { Height = 14, Minimum = name == "Steering" ? -1 : 0, Maximum = 1, BorderThickness = new(1) };
        // Not the accent color: it can look the same as the empty part.
        bar.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        bar.SetResourceReference(BackgroundProperty, "ControlFillColorDefaultBrush");
        bar.SetResourceReference(BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
        System.Windows.Automation.AutomationProperties.SetName(bar, name);
        var t = new TextBlock { Style = (Style)FindResource("V"), Width = 80 };
        AddLiveRow(name, bar, t);
        return (bar, t);
    }

    TextBlock AddInfo(string name) { var t = new TextBlock { Text = "-", TextWrapping = TextWrapping.Wrap }; AddLiveRow(name, t, null); return t; }

    void AddLiveRow(string name, UIElement mid, UIElement? right)
    {
        if (Live.ColumnDefinitions.Count == 0) { Live.ColumnDefinitions.Add(new() { Width = new(140) }); Live.ColumnDefinitions.Add(new()); Live.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); }
        int r = Live.RowDefinitions.Count; Live.RowDefinitions.Add(new() { MinHeight = 28 });
        void Put(UIElement e, int c) { Grid.SetRow(e, r); Grid.SetColumn(e, c); if (e is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Center; Live.Children.Add(e); }
        Put(new TextBlock { Text = name }, 0); Put(mid, 1); if (right is not null) Put(right, 2); else Grid.SetColumnSpan(mid, 2);
    }

    void AddSlider(Panel panel, string name, double min, double max, double step, string fmt, Func<Profile, double> get, Action<Profile, double> set, string tip)
    {
        var g = new Grid { Margin = new(0, 2, 0, 2), ToolTip = tip };
        g.ColumnDefinitions.Add(new() { Width = new(140) }); g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var s = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 5, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(s, name);
        var v = new TextBlock { Style = (Style)FindResource("V") };
        Grid.SetColumn(s, 1); Grid.SetColumn(v, 2);
        g.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center }); g.Children.Add(s); g.Children.Add(v);
        s.ValueChanged += (_, e) => { v.Text = e.NewValue.ToString(fmt); if (!_loading) Edit(p => set(p, e.NewValue)); };
        _refresh.Add(p => { s.Value = get(p); v.Text = s.Value.ToString(fmt); });
        panel.Children.Add(g);
    }

    void BuildButtons()
    {
        ButtonGrid.ColumnDefinitions.Add(new() { Width = new(90) }); ButtonGrid.ColumnDefinitions.Add(new());
        ButtonGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); ButtonGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        PadButton[] order = [PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.LB, PadButton.RB, PadButton.Start, PadButton.Back, PadButton.L3, PadButton.R3, PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight];
        foreach (var b in order)
        {
            int r = ButtonGrid.RowDefinitions.Count; ButtonGrid.RowDefinitions.Add(new() { Height = new(38) });
            string label = b.ToString().Replace("Dpad", "D-pad ");
            var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var setB = new Button { Content = "Set", VerticalAlignment = VerticalAlignment.Center };
            var clr = new Button { Content = "Clear", VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(setB, "Set " + label); System.Windows.Automation.AutomationProperties.SetName(clr, "Clear " + label);
            setB.Click += (_, _) => { _waiting = _waiting == b ? null : b; RefreshButtons(); Message.Text = _waiting is null ? "" : $"Press the wheel button you want for {label}. Click Set again to cancel."; };
            clr.Click += (_, _) => { _waiting = null; Edit(p => { var d = new Dictionary<PadButton, int>(p.Buttons); d.Remove(b); p.Buttons = d; }); RefreshButtons(); };
            UIElement[] row = [new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }, text, setB, clr];
            for (int c = 0; c < row.Length; c++) { Grid.SetRow(row[c], r); Grid.SetColumn(row[c], c); ButtonGrid.Children.Add(row[c]); }
            _mapText[b] = text;
        }
        _refresh.Add(_ => RefreshButtons());
    }

    void RefreshButtons()
    {
        foreach (var (b, t) in _mapText) t.Text = _waiting == b ? "Press a button..." : _cur.Buttons.TryGetValue(b, out int i) ? Inputs.Name(i) : "Not set";
    }

    void OnPressed(int input)
    {
        if (_waiting is not { } b) return;
        _waiting = null;
        // Replace the dictionary instead of changing it: the engine thread may be reading the old one.
        Edit(p => p.Buttons = new(p.Buttons) { [b] = input });
        RefreshButtons(); Message.Text = $"{Inputs.Name(input)} set. Click Save to keep it.";
    }

    // ---- profiles ----
    void MarkUnsaved() => _unsaved[_cur] = (NameBox.Text, GameBox.Text);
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
        _loading = true; _waiting = null;
        _cur = p; _engine.Profile = p;
        (NameBox.Text, GameBox.Text) = _unsaved.TryGetValue(p, out var typed) ? typed : (p.Name, p.Game);
        InvertBox.IsChecked = p.InvertSteering;
        foreach (var r in _refresh) r(p);
        _loading = false; Message.Text = _unsaved.Count == 0 ? "" : $"Not saved yet: {UnsavedNames()}.";
    }

    void Save_Click(object s, RoutedEventArgs e)
    {
        if (SaveProfile(_cur) is { } problem) { Message.Text = problem; return; }
        ShowList(_cur); Message.Text = _unsaved.Count == 0 ? "Saved." : $"Saved. Not saved yet: {UnsavedNames()}.";
    }

    /// <summary>False if one could not be saved. That one is then shown.</summary>
    bool SaveAll()
    {
        foreach (var p in _unsaved.Keys.ToList())
            if (SaveProfile(p) is { } problem) { ShowList(p); Message.Text = problem; return false; }
        return true;
    }

    /// <summary>Returns what went wrong, or null if it was saved.</summary>
    string? SaveProfile(Profile p)
    {
        string oldName = p.Name, oldGame = p.Game;
        var (name, game) = _unsaved.TryGetValue(p, out var typed) ? typed : (p.Name, p.Game);
        name = name.Trim(); game = game.Trim();
        if (name.Length == 0) return "Give the profile a name first.";
        if (!name.Equals(oldName, StringComparison.OrdinalIgnoreCase) && NameTaken(name, p)) return "Another profile already uses that name. Choose a different one.";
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

    void Browse_Click(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Pick the game (not its launcher)", Filter = "Programs (*.exe)|*.exe", CheckFileExists = true };
        if (d.ShowDialog(this) != true) return;
        GameBox.Text = Path.GetFileNameWithoutExtension(d.FileName);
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
        if (MessageBox.Show(this, $"Delete the profile \"{_cur.Name}\"?", "WheelPad", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        Try(() =>
        {
            _store.Delete(_cur.Name); _profiles.Remove(_cur); _unsaved.Remove(_cur);
            if (_profiles.Count == 0) _profiles.Add(new());
            ShowList(_profiles[0]); Message.Text = _unsaved.Count == 0 ? "Deleted." : $"Deleted. Not saved yet: {UnsavedNames()}.";
        });
    }

    void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Message.Text = "Could not save: " + e.Message; } }
    // The boxes use Checked and Unchecked, because a screen reader can change a box without a click.
    void Invert_Changed(object s, RoutedEventArgs e) { if (!_loading) Edit(p => p.InvertSteering = InvertBox.IsChecked == true); }

    void AutoSwitch()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
        string name; try { using var pr = Process.GetProcessById((int)pid); name = pr.ProcessName; } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return; }
        if (name == _autoGame) return; // switch once, when a game comes to the front
        _autoGame = name;
        if (_profiles.FirstOrDefault(p => p.Game.Length > 0 && p.Game.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } m && m != _cur) ProfileBox.SelectedItem = m;
    }

    // ---- forces ----
    bool _asking; // a question is open, so the box is ticked before forces are on

    void Force_Checked(object s, RoutedEventArgs e)
    {
        if (_asking) return;
        _asking = true;
        Dispatcher.BeginInvoke(AskForces); // later, so a screen reader is not held up by the question
    }

    void Force_Unchecked(object s, RoutedEventArgs e) { if (_force.Enabled) StopForces("Forces are off."); }

    void AskForces()
    {
        try
        {
            if (_engine.Paused) { ForceBox.IsChecked = false; Message.Text = "WheelPad is paused. Resume first."; return; }
            string hands = _hands == false ? "\n\nHands-off protection is OFF in Pit House." : "";
            bool yes = MessageBox.Show(this, "The wheel can move by itself. Keep fingers out of the spokes and hold the rim lightly." + hands + "\n\nTurn on wheel forces?", "WheelPad", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
            // Pausing while the question is open clears the box. Then Yes must not turn forces on.
            if (yes && !_engine.Paused && ForceBox.IsChecked == true) { _force.Enable(); Message.Text = "Forces are on."; }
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

    void Limit_Unchecked(object s, RoutedEventArgs e) => _limitOn = false;

    void Limit_Checked(object s, RoutedEventArgs e)
    {
        if (_limitAsking) return;
        _limitAsking = true;
        Dispatcher.BeginInvoke(AskLimit);
    }

    void AskLimit()
    {
        try
        {
            bool yes = MessageBox.Show(this, "This changes a setting on your wheel: how far it can turn.\n\nWheelPad puts the old setting back when you turn this off or close WheelPad. If WheelPad crashes, it does that the next time it starts.\n\nHold the wheel near the middle. Continue?", "WheelPad", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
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
        LimitText.Text = t; LimitText.Visibility = t.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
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
        _busy = true; StartButton.IsEnabled = false; Message.Text = "Click Yes on the admin prompt.";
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
        WheelText.Text = "Wheel: " + w.Status;
        PadText.Text = _reconnect is not null ? "Controller: restarting" : _running ? $"Controller: on, {_engine.Rate:0} updates per second" : "Controller: off";
        if (_force.Enabled) _force.Tick(w.Connected, _cur, _vibL, _vibR, _clock.Elapsed.TotalMilliseconds);
        if (!_force.Enabled && !_asking && ForceBox.IsChecked == true) StopForces(_force.Error ?? "Forces are off.");
        StopForceButton.IsEnabled = _force.Enabled;
        if (_engine.Paused) PadText.Text += " (paused)";
        string keys = PauseButton.Content is string c && c.Contains("Ctrl") ? " (Ctrl+Alt+P)" : "";
        PauseButton.Content = (_engine.Paused ? "Resume" : "Pause") + keys;
        StartButton.Content = _running ? "Stop controller" : "Start controller";
        _live[0].Bar.Value = f.Lx / 32767.0; _live[0].Text.Text = $"{w.Angle:0.0}°";
        _live[1].Bar.Value = f.Rt / 255.0; _live[1].Text.Text = $"{w.Gas:0%}";
        _live[2].Bar.Value = f.Lt / 255.0; _live[2].Text.Text = $"{w.Brake:0%}";
        _pressedText.Text = w.Pressed.Count == 0 ? "None" : string.Join(", ", w.Pressed.Order().Select(Inputs.Name));
        _outText.Text = f.Buttons == 0 ? "No buttons" : string.Join(", ", Enum.GetValues<PadButton>().Where(b => (f.Buttons & (ushort)b) != 0));
        _vibText.Text = _vibL + _vibR == 0 ? "None" : $"{_vibL / 255.0:0%} / {_vibR / 255.0:0%}";
    }

    void Shot(string path)
    {
        var bmp = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32); var bg = new DrawingVisual(); using (var dc = bg.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(32, 32, 32)), null, new Rect(0, 0, ActualWidth, ActualHeight)); bmp.Render(bg); bmp.Render(this);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp)); using var fs = File.Create(path); enc.Save(fs);
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
}
