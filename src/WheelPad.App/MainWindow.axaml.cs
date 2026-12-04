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
using static WheelPad.Lang;

namespace WheelPad;

public partial class MainWindow : Window
{
    readonly nint _hwnd;
    readonly Engine _engine;
    readonly PadClient _pad = new();
    readonly PadSession _session;
    readonly IWheelForce _motor;
    readonly bool _realWheel, _brokenWheel;
    readonly ForceController _force;
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly ProfileStore _store = new(ProfileStore.DefaultDir);
    readonly DispatcherTimer _ui = new() { Interval = TimeSpan.FromMilliseconds(50) };
    readonly DispatcherTimer _autoTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly List<Action<Profile>> _refresh = [];
    readonly List<Action> _texts = []; // run again when the language changes
    readonly Dictionary<PadButton, MapRow> _rows = [];
    readonly AppSettings _settings = AppSettings.Load(AppSettings.DefaultFile);
    readonly ProfileList _profiles;
    Profile _cur = new();
    bool _loading, _pauseKeys;
    string _autoGame = "";
    byte _vibL, _vibR;

    public MainWindow(IWheelInput wheel, bool sim, string? shot, bool start)
    {
        _profiles = new(_store);
        InitializeComponent();
        _hwnd = TryGetPlatformHandle()!.Handle;
        if (sim) Text(() => Title = T($"WheelPad (simulated wheel)"));
        _engine = new Engine(wheel);
        _session = new(_pad, p => _engine.Pad = p);
        _session.Message += m => Message.Text = m;
        _session.Gone += () => _vibL = _vibR = 0;
        _motor = wheel is MozaWheelInput ? new DirectInputForce(_hwnd) : new NoForce();
        _force = new ForceController(_motor);
        _realWheel = wheel is MozaWheelInput; _brokenWheel = wheel is BrokenWheel;
        _hider = new(HidHide.Open, MozaModel.InstanceIds, HidHide.Running, HidHide.OwnPath);
        ShowSettings();

        AddSlider(SteerPanel, () => T($"Range"), 90, 900, 10, "0°", p => p.SteeringRange, (p, v) => p.SteeringRange = v, () => T($"How far you turn the wheel for full steering, from one end to the other. Smaller is faster."));
        AddSlider(SteerPanel, () => T($"Skip game dead zone"), 0, .4, .01, "0%", p => p.DeadZone, (p, v) => p.DeadZone = v, () => T($"Raise this if small turns do nothing in the game. Lower it if the car twitches."));
        AddSlider(SteerPanel, () => T($"Curve"), .5, 2.5, .1, "0.0", p => p.SteeringCurve, (p, v) => p.SteeringCurve = v, () => T($"1 is a straight line. Higher is calmer near the center."));
        foreach (var (pedal, panel, get) in new (int, Panel, Func<Profile, PedalSettings>)[] { (0, GasPanel, p => p.Gas), (1, BrakePanel, p => p.Brake), (2, ClutchPanel, p => p.Clutch), (3, HandbrakePanel, p => p.Handbrake) })
        {
            AddSlider(panel, () => pedal switch { 0 => T($"Gas starts at"), 1 => T($"Brake starts at"), 2 => T($"Clutch starts at"), _ => T($"Handbrake starts at") }, 0, .4, .01, "0%", p => get(p).Min, (p, v) => get(p).Min = v, () => T($"Pedal travel ignored at the top."));
            AddSlider(panel, () => pedal switch { 0 => T($"Gas full at"), 1 => T($"Brake full at"), 2 => T($"Clutch full at"), _ => T($"Handbrake full at") }, .5, 1, .01, "0%", p => get(p).Max, (p, v) => get(p).Max = v, () => T($"Pedal travel that counts as fully pressed."));
            AddSlider(panel, () => pedal switch { 0 => T($"Gas skips dead zone"), 1 => T($"Brake skips dead zone"), 2 => T($"Clutch skips dead zone"), _ => T($"Handbrake skips dead zone") }, 0, .4, .01, "0%", p => get(p).DeadZone, (p, v) => get(p).DeadZone = v, () => T($"Raise this if the first part of the pedal does nothing in the game. Lower it if a light touch does too much."));
            AddSlider(panel, () => pedal switch { 0 => T($"Gas curve"), 1 => T($"Brake curve"), 2 => T($"Clutch curve"), _ => T($"Handbrake curve") }, .5, 2.5, .1, "0.0", p => get(p).Curve, (p, v) => get(p).Curve = v, () => T($"1 is a straight line. Higher is gentler at first."));
        }
        AddSlider(ForcePanel, () => T($"Center pull"), 0, 1, .05, "0%", p => p.CenterStrength, (p, v) => p.CenterStrength = v, () => T($"Pulls the wheel back to the middle. Start at 5%."));
        AddSlider(ForcePanel, () => T($"Center pull full at"), .05, .6, .05, "0%", p => p.CenterReach, (p, v) => p.CenterReach = v, () => T($"How far you turn, as a part of the way to the wheel's stop, before the pull reaches its strength. Smaller feels firmer near the middle, but the wheel may swing."));
        AddSlider(ForcePanel, () => T($"Smoothness"), 0, 1, .05, "0%", p => p.Smoothness, (p, v) => p.Smoothness = v, () => T($"Adds resistance, so the wheel does not swing past the middle. Start at 5%."));
        AddSlider(ForcePanel, () => T($"Game shaking"), 0, 1, .05, "0%", p => p.ShakeStrength, (p, v) => p.ShakeStrength = v, () => T($"Shakes the wheel when the game vibrates the controller. Start at 5%."));
        AddSlider(ForcePanel, () => T($"Light shaking"), 0, 1, .05, "0%", p => p.LightShake, (p, v) => p.LightShake = v, () => T($"How much of the game shaking the light buzz gets. Lower it if the buzz feels wrong on a wheel."));
        Text(ShowClutchUses); _refresh.Add(p => { ClutchBox.SelectedIndex = (int)p.ClutchUse; HandbrakeBox.SelectedIndex = (int)p.HandbrakeUse; ShowPushes(); });
        BuildButtons();
        ShowList(_profiles.Load());
        string unread = string.Join(", ", _store.Problems);
        if (unread.Length > 0) Message.Text = T($"Could not read: {unread}");

        _pad.Vibration += (l, r) => { _vibL = l; _vibR = r; };
        _engine.Pressed += i => Dispatcher.UIThread.Post(() => OnPressed(i));
        _engine.Start();
        _ui.Tick += (_, _) => UpdateLive(); _ui.Start();
        _autoTimer.Tick += (_, _) => AutoSwitch(); _autoTimer.Start();
        _wheelTimer.Tick += (_, _) => { HandsTick(); ModelTick(); HideTick(); }; if (shot is null) _wheelTimer.Start();
        Win32Properties.AddWndProcHookCallback(this, (nint h, uint msg, nint w, nint l, ref bool handled) => { if (msg == 0x0312 && w == PauseKeyId) { handled = true; TogglePause(); } return 0; });
        _pauseKeys = RegisterHotKey(_hwnd, PauseKeyId, 0x4000 | 0x0002 | 0x0001, 'P'); // false if another program uses the keys
        Text(ShowPauseKeys); Text(ShowHands); Text(ShowHide);
        UpdateLive(); // the texts are there when the window opens
        Closed += (_, _) => UnregisterHotKey(_hwnd, PauseKeyId);
        // Not TextChanged: it comes later, when _loading is already false.
        foreach (var box in new[] { NameBox, GameBox }) box.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty && !_loading) MarkUnsaved(); };
        Deactivated += (_, _) => StopMap(); // a press meant for a game must not be set here
        Closing += (_, e) =>
        {
            StopForces(T($"Forces are off.")); // while the window still exists, and never left on behind a question
            if (_profiles.AllSaved || shot is not null) return;
            var r = Ask.OrCancel(_hwnd, T($"Not saved: {_profiles.UnsavedNames}.\n\nSave before closing?"));
            e.Cancel = r is not (Answer.Yes or Answer.No) || (r == Answer.Yes && !SaveAll()); // stay open if saving failed
        };
        Closed += (_, _) => { _session.Cancel(); _ui.Stop(); _autoTimer.Stop(); _wheelTimer.Stop(); _force.Disable(); _motor.Dispose(); _engine.Dispose(); _pad.Dispose(); };
        if (start) Opened += async (_, _) => await StartAsync();
        if (shot is not null) Opened += async (_, _) => { await Task.Delay(start ? 15000 : 1500); Shot(shot); Close(); };
    }

    /// <summary>Shows a text now, and again when the language changes.</summary>
    void Text(Action show) { _texts.Add(show); show(); }

    // ---- sliders ----
    void AddSlider(Panel panel, Func<string> name, double min, double max, double step, string fmt, Func<Profile, double> get, Action<Profile, double> set, Func<string> tip)
    {
        var g = new Grid { Margin = new(0, 2, 0, 8), RowDefinitions = new("Auto,Auto"), ColumnDefinitions = new("150,*,Auto") };
        var s = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 5, VerticalAlignment = VerticalAlignment.Center };
        var v = new TextBlock { Classes = { "v" } };
        TextBlock label = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 8, 0) }, help = new() { Classes = { "quiet" } };
        Grid.SetColumn(s, 1); Grid.SetColumn(v, 2); Grid.SetColumn(help, 1); Grid.SetRow(help, 1); Grid.SetColumnSpan(help, 2);
        g.Children.Add(label); g.Children.Add(s); g.Children.Add(v); g.Children.Add(help);
        Text(() => { label.Text = name(); help.Text = tip(); AutomationProperties.SetName(s, label.Text); AutomationProperties.SetHelpText(s, help.Text); });
        s.ValueChanged += (_, e) => { v.Text = e.NewValue.ToString(fmt); if (!_loading) Edit(p => set(p, e.NewValue)); };
        _refresh.Add(p => { s.Value = get(p); v.Text = s.Value.ToString(fmt); });
        panel.Children.Add(g);
    }

    // ---- clutch and handbrake ----
    // In the order of StickPush.
    void ShowClutchUses()
    {
        bool was = _loading; _loading = true;
        foreach (var box in new[] { ClutchBox, HandbrakeBox }) box.ItemsSource = new[] { T($"Off"), T($"Right stick up"), T($"Right stick down"), T($"Left stick up"), T($"Left stick down") };
        ClutchBox.SelectedIndex = (int)_cur.ClutchUse; HandbrakeBox.SelectedIndex = (int)_cur.HandbrakeUse;
        _loading = was;
    }

    void Clutch_Changed(object s, SelectionChangedEventArgs e)
    {
        if (_loading || ClutchBox.SelectedIndex < 0) return;
        Edit(p => p.ClutchUse = (StickPush)ClutchBox.SelectedIndex); ShowPushes();
    }

    void Handbrake_Changed(object s, SelectionChangedEventArgs e)
    {
        if (_loading || HandbrakeBox.SelectedIndex < 0) return;
        Edit(p => p.HandbrakeUse = (StickPush)HandbrakeBox.SelectedIndex); ShowPushes();
    }

    void ShowPushes() { ClutchPanel.IsEnabled = _cur.ClutchUse != StickPush.None; HandbrakePanel.IsEnabled = _cur.HandbrakeUse != StickPush.None; }

    // ---- buttons ----
    sealed record MapRow(TextBlock Label, Button Set, Button Clear);

    readonly ButtonSetup _setup = new();

    static string Label(PadButton b) => b switch { PadButton.DpadUp => T($"D-pad up"), PadButton.DpadDown => T($"D-pad down"), PadButton.DpadLeft => T($"D-pad left"), PadButton.DpadRight => T($"D-pad right"),
        PadButton.LookUp => T($"Look up"), PadButton.LookDown => T($"Look down"), PadButton.LookLeft => T($"Look left"), PadButton.LookRight => T($"Look right"),
        PadButton.WalkUp => T($"Walk forward"), PadButton.WalkDown => T($"Walk back"), PadButton.WalkLeft => T($"Walk left"), PadButton.WalkRight => T($"Walk right"), _ => b.ToString() };

    void BuildButtons()
    {
        AddFixedRow(LeftRows, true, () => "LT", () => T($"Brake pedal")); AddFixedRow(RightRows, false, () => "RT", () => T($"Gas pedal"));
        AddRow(LeftRows, true, PadButton.LB); AddRow(LeftRows, true, PadButton.Back); AddRow(LeftRows, true, PadButton.Guide); AddFixedRow(LeftRows, true, () => T($"Left stick"), () => T($"Steering wheel")); AddRow(LeftRows, true, PadButton.L3);
        foreach (var b in new[] { PadButton.WalkUp, PadButton.WalkLeft, PadButton.WalkRight, PadButton.WalkDown }) AddRow(LeftRows, true, b);
        foreach (var b in new[] { PadButton.DpadUp, PadButton.DpadLeft, PadButton.DpadRight, PadButton.DpadDown }) AddRow(LeftRows, true, b);
        foreach (var b in new[] { PadButton.RB, PadButton.Start, PadButton.Y, PadButton.X, PadButton.B, PadButton.A, PadButton.R3, PadButton.LookUp, PadButton.LookLeft, PadButton.LookRight, PadButton.LookDown }) AddRow(RightRows, false, b);
        BuildKeys();
        PadPicture.PartClicked += StartMap;
        PadPicture.PartPointed += PointAt;
        _refresh.Add(_ => RefreshButtons());
    }

    // The labels are beside the picture: on the right in the left list, and on the left in the right list.
    static Grid Row(Panel panel, bool left) { var g = new Grid { Height = 33, ColumnDefinitions = new(left ? "*,38,88" : "88,*,38") }; panel.Children.Add(g); return g; }
    static void Put(Grid g, Control c, int column) { c.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(c, column); g.Children.Add(c); }
    static TextBlock RowLabel(bool left) => new() { TextAlignment = left ? TextAlignment.Right : TextAlignment.Left };

    void AddFixedRow(Panel panel, bool left, Func<string> label, Func<string> what)
    {
        var g = Row(panel, left);
        var name = RowLabel(left);
        Put(g, name, left ? 2 : 0);
        var t = new TextBlock { Classes = { "quiet" }, Margin = new(9, 0) };
        Grid.SetColumnSpan(t, 2); Put(g, t, left ? 0 : 1);
        Text(() => { name.Text = label(); t.Text = what(); });
    }

    void AddRow(Panel panel, bool left, PadButton b)
    {
        var g = Row(panel, left);
        var row = new MapRow(RowLabel(left), new Button { Classes = { "map" } }, new Button { Content = "✕", Padding = new(8, 5), Margin = new(4, 0, 0, 0) });
        Text(() => { row.Label.Text = Label(b); AutomationProperties.SetName(row.Clear, T($"Clear {Label(b)}")); ToolTip.SetTip(row.Clear, T($"Clear")); });
        row.Set.Click += (_, _) => StartMap(b);
        row.Clear.Click += (_, _) => { StopMap(); Edit(p => ButtonSetup.Clear(p, b)); RefreshButtons(); };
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
            var combo = _cur.Combos.FirstOrDefault(c => c.Button == b);
            bool set = _cur.Buttons.TryGetValue(b, out int i) || combo is not null;
            string text = combo is not null ? ComboName(combo.Key, combo.Input) : set ? Inputs.Name(i) : T($"Not set");
            r.Set.Content = new TextBlock { Text = _setup.Waiting == b ? T($"Press now...") : text, TextTrimming = TextTrimming.CharacterEllipsis };
            ToolTip.SetTip(r.Set, combo is null ? null : $"{text} ({Inputs.Name(combo.Key)})");
            r.Set.Classes.Set("waiting", _setup.Waiting == b);
            r.Clear.IsEnabled = set;
            AutomationProperties.SetName(r.Set, T($"Set {Label(b)}. Now: {text}"));
        }
        MapAllButton.IsVisible = !_setup.Busy; CancelMapButton.IsVisible = _setup.Busy; SkipButton.IsVisible = _setup.SettingAll;
        MapHint.Text = _setup.Waiting is not { } w ? T($"Or click a button on the picture or in a list, then press the wheel button you want.")
            : (_setup.SettingAll ? T($"Press the wheel button for {Label(w)} ({_setup.Step} of {ButtonSetup.Order.Count}).") : T($"Press the wheel button for {Label(w)}."))
            + (_cur.ComboKeys.Count > 0 ? " " + T($"For a combination, hold a combination key first.") : "");
        RefreshKeys();
    }

    // ---- combination keys ----
    sealed record KeyRow(Panel Row, TextBlock Label, Button Set, Button Clear);
    readonly List<KeyRow> _keyRows = [];

    /// <summary>Names the key by its number, so the text stays right when the key changes.</summary>
    string ComboName(int key, int input) => T($"Key {_cur.ComboKeys.ToList().IndexOf(key) + 1} + {Inputs.Name(input)}");

    void BuildKeys()
    {
        for (int i = 0; i < Profile.MaxKeys; i++)
        {
            int slot = i;
            var row = new KeyRow(new StackPanel { Orientation = Orientation.Horizontal }, new TextBlock { Width = 80, VerticalAlignment = VerticalAlignment.Center }, new Button { Classes = { "map" }, Width = 160 }, new Button { Content = "✕", Padding = new(8, 5), Margin = new(4, 0, 0, 0) });
            Text(() => { row.Label.Text = T($"Key {slot + 1}"); ToolTip.SetTip(row.Clear, T($"Clear")); });
            row.Set.Click += (_, _) => StartKey(slot);
            row.Clear.Click += (_, _) => ClearKey(slot);
            row.Row.Children.AddRange([row.Label, row.Set, row.Clear]);
            KeyRows.Children.Add(row.Row); _keyRows.Add(row);
        }
        AddKeyButton.Click += (_, _) => StartKey(_cur.ComboKeys.Count);
    }

    void RefreshKeys()
    {
        var keys = _cur.ComboKeys;
        for (int i = 0; i < _keyRows.Count; i++)
        {
            var r = _keyRows[i]; bool waiting = _setup.WaitingKey == i;
            r.Row.IsVisible = i < keys.Count;
            string text = i < keys.Count ? Inputs.Name(keys[i]) : "";
            r.Set.Content = waiting ? T($"Press now...") : text; r.Set.Classes.Set("waiting", waiting);
            AutomationProperties.SetName(r.Set, T($"Set {r.Label.Text}. Now: {text}")); AutomationProperties.SetName(r.Clear, T($"Clear {r.Label.Text}"));
        }
        bool adding = _setup.WaitingKey == keys.Count;
        AddKeyButton.IsVisible = keys.Count < Profile.MaxKeys;
        AddKeyButton.Content = adding ? T($"Press now...") : T($"Add combination key"); AddKeyButton.Classes.Set("waiting", adding);
        KeyHint.Text = _setup.WaitingKey is { } k ? T($"Press the wheel button for key {k + 1}. It will send nothing by itself.") : "";
    }

    void StartKey(int slot)
    {
        bool again = _setup.WaitingKey == slot;
        StopMap();
        if (again || !CanMap()) return;
        _setup.StartKey(slot); Message.Text = ""; RefreshButtons();
    }

    void SetKey(int slot, int input)
    {
        if (_cur.ComboKeys.Contains(input)) { Message.Text = T($"{Inputs.Name(input)} is already a combination key."); return; } // keep waiting for another one
        string cleared = "";
        Edit(p => cleared = string.Join(", ", (ButtonSetup.SetKey(p, slot, input) ?? []).Select(Label)));
        StopMap();
        int n = _cur.ComboKeys.ToList().IndexOf(input) + 1;
        Message.Text = cleared.Length > 0 ? T($"{Inputs.Name(input)} is combination key {n}. It is no longer set for {cleared}. Click Save to keep it.") : T($"{Inputs.Name(input)} is combination key {n}. Click Save to keep it.");
    }

    void ClearKey(int slot)
    {
        StopMap();
        string cleared = "";
        Edit(p => cleared = string.Join(", ", ButtonSetup.ClearKey(p, slot).Select(Label)));
        if (cleared.Length > 0) Message.Text = T($"Its combinations were cleared too: {cleared}. Click Save to keep it.");
        RefreshButtons();
        if (_keyRows.Any(r => r.Clear.IsFocused && !r.Row.IsVisible)) AddKeyButton.Focus(); // its row is now hidden
    }

    bool CanMap()
    {
        if (_engine.Snapshot().Wheel.Connected) return true;
        Message.Text = T($"The wheel is not connected, so there is no button to press."); return false;
    }

    void StartMap(PadButton b)
    {
        bool again = _setup.Waiting == b;
        StopMap();
        if (again || !CanMap()) return;
        _setup.Start(b); Message.Text = ""; RefreshButtons();
    }

    void MapAll_Click(object s, RoutedEventArgs e)
    {
        StopMap();
        if (!CanMap()) return;
        _setup.StartAll(); Message.Text = ""; RefreshButtons();
        CancelMapButton.Focus(); // the button that was clicked is now hidden
    }

    void Skip_Click(object s, RoutedEventArgs e) => NextMap();
    void CancelMap_Click(object s, RoutedEventArgs e) => StopMap();

    void NextMap()
    {
        if (_setup.Next()) { RefreshButtons(); return; }
        bool all = _setup.SettingAll;
        StopMap();
        if (all) Message.Text = _profiles.IsUnsaved(_cur) ? T($"Done. Click Save to keep the buttons.") : T($"Done. Nothing changed.");
    }

    void StopMap()
    {
        if (!_setup.Busy) return;
        bool focus = CancelMapButton.IsFocused || SkipButton.IsFocused;
        _setup.Stop(); RefreshButtons();
        if (focus) MapAllButton.Focus(); // the other two are now hidden
    }

    void OnPressed(int input)
    {
        double now = _clock.Elapsed.TotalMilliseconds;
        if (_setup.PressKey(now) is { } slot) { SetKey(slot, input); return; }
        if (_setup.Press(now, input, _engine.Snapshot().Wheel.Pressed, _cur.ComboKeys) is not { } hit) return;
        var (b, key) = hit;
        string name = key is { } k ? ComboName(k, input) : Inputs.Name(input), also = "";
        Edit(p => also = string.Join(", ", ButtonSetup.Set(p, b, input, key).Select(Label)));
        Message.Text = also.Length > 0 ? T($"{name} is set for {Label(b)}. It is also set for {also}. Click Save to keep it.") : T($"{name} is set for {Label(b)}. Click Save to keep it.");
        NextMap();
    }

    void Tab_Changed(object s, SelectionChangedEventArgs e) { if (e.Source == Tabs) StopMap(); }

    // ---- app settings ----
    void ShowSettings()
    {
        _loading = true;
        ThemeSystem.IsChecked = _settings.Theme == "System"; ThemeLight.IsChecked = _settings.Theme == "Light"; ThemeDark.IsChecked = _settings.Theme == "Dark";
        LanguageSystem.IsChecked = _settings.Language == "System"; LanguageEnglish.IsChecked = _settings.Language == "English"; LanguageIndonesian.IsChecked = _settings.Language == "Indonesian";
        _loading = false;
        ApplyTheme();
        _loading = true; HideBox.IsChecked = _settings.HideWheel; _loading = false;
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

    void Language_Changed(object s, RoutedEventArgs e)
    {
        if (_loading || s is not RadioButton { IsChecked: true }) return;
        _settings.Language = s == LanguageEnglish ? "English" : s == LanguageIndonesian ? "Indonesian" : "System";
        Use(_settings.Language);
        foreach (var show in _texts) show();
        RefreshButtons(); UpdateLive();
        Message.Text = WithUnsaved("");
        Try(() => _settings.Save(AppSettings.DefaultFile));
    }

    void ShowPauseKeys()
    {
        string no = T($"Another program uses Ctrl+Alt+P, so you can only pause with the button in this window. Close that program and open WheelPad again.");
        PauseKeyText.Text = _pauseKeys ? T($"Ctrl+Alt+P pauses and resumes, even while a game is in front.") : no;
        WarnText.Text = no; WarnText.IsVisible = !_pauseKeys;
        ToolTip.SetTip(PauseButton, _pauseKeys ? T($"Releases every input and turns forces off. The keys also work while a game is in front.") : T($"Releases every input and turns forces off."));
    }

    void OpenProfiles_Click(object s, RoutedEventArgs e) => OpenFolder(ProfileStore.DefaultDir);
    void OpenLogs_Click(object s, RoutedEventArgs e) => OpenFolder(PadClient.LogDir);

    void OpenFolder(string dir)
    {
        try { Directory.CreateDirectory(dir); Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { Message.Text = T($"Could not open {dir}. {e.Message}"); }
    }

    // ---- profiles ----
    void MarkUnsaved() => _profiles.MarkUnsaved(_cur, NameBox.Text ?? "", GameBox.Text ?? "");
    /// <summary>"Saved.", and which profiles still are not.</summary>
    string WithUnsaved(string done) => _profiles.AllSaved ? done : (done + " " + T($"Not saved yet: {_profiles.UnsavedNames}.")).TrimStart();

    void Edit(Action<Profile> change) { change(_cur); MarkUnsaved(); Message.Text = T($"Changes are active now. Click Save to keep them."); }

    void ShowList(Profile select)
    {
        _loading = true;
        ProfileBox.ItemsSource = null; ProfileBox.ItemsSource = _profiles.All; // null first, or a new name is not shown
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
        (NameBox.Text, GameBox.Text) = _profiles.Typed(p);
        InvertBox.IsChecked = p.InvertSteering;
        foreach (var r in _refresh) r(p);
        _loading = false; Message.Text = WithUnsaved("");
    }

    void Save_Click(object s, RoutedEventArgs e)
    {
        if (_profiles.Save(_cur) is { } problem) { ShowProblem(problem); return; }
        ShowList(_cur); Message.Text = WithUnsaved(T($"Saved."));
    }

    /// <summary>False if one could not be saved. That one is then shown.</summary>
    bool SaveAll()
    {
        if (_profiles.SaveAll() is not { } bad) return true;
        ShowList(bad.Profile); ShowProblem(bad.Problem); return false;
    }

    // Show the page where the name can be changed.
    void ShowProblem(string problem)
    {
        if (problem == ProfileList.NoName || problem == ProfileList.NameUsed) { Tabs.SelectedItem = ProfileTab; Dispatcher.UIThread.Post(() => NameBox.Focus()); }
        Message.Text = problem;
    }

    async void Browse_Click(object s, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = T($"Pick the game (not its launcher)"), FileTypeFilter = [new(T($"Programs (*.exe)")) { Patterns = ["*.exe"] }] });
        if (files.Count == 0) return;
        GameBox.Text = Path.GetFileNameWithoutExtension(files[0].Name);
        Message.Text = T($"{GameBox.Text} chosen. Click Save to keep it.");
    }

    void Copy_Click(object s, RoutedEventArgs e) => Try(() => { ShowList(_profiles.Copy(_cur)); Message.Text = WithUnsaved(T($"Copied.")); });

    static readonly FilePickerFileType ProfileFiles = new("WheelPad (*.json)") { Patterns = ["*.json"] };

    async void Export_Click(object s, RoutedEventArgs e)
    {
        var p = _cur; string json = ProfileStore.ToJson(p); // as it is now, before the picker opens
        string suggested = string.Concat(p.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = T($"Export the profile"), SuggestedFileName = suggested, DefaultExtension = "json", FileTypeChoices = [ProfileFiles] });
        if (file is null) return;
        try
        {
            await using (var st = await file.OpenWriteAsync()) { if (st.CanSeek) st.SetLength(0); await using var wr = new StreamWriter(st); await wr.WriteAsync(json); }
            Message.Text = T($"Exported {p.Name} to {file.Name}.");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Message.Text = T($"Could not export: {x.Message}"); }
    }

    async void Import_Click(object s, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = T($"Import a profile"), FileTypeFilter = [ProfileFiles] });
        if (files.Count == 0) return;
        string name = files[0].Name, json;
        try
        {
            await using var st = await files[0].OpenReadAsync();
            if (st.CanSeek && st.Length > ProfileStore.MaxBytes) { Message.Text = T($"{name} is not a WheelPad profile."); return; }
            using var rd = new StreamReader(st); json = await rd.ReadToEndAsync();
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Message.Text = T($"Could not read {name}: {x.Message}"); return; }
        try
        {
            var (p, owner) = _profiles.Import(json);
            ShowList(p);
            Message.Text = WithUnsaved(owner is null ? T($"Imported {p.Name}.") : T($"Imported {p.Name}. Its game was left out, because {owner.Name} already uses it."));
        }
        catch (System.Text.Json.JsonException) { Message.Text = T($"{name} is not a WheelPad profile."); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Message.Text = T($"Could not save: {x.Message}"); }
    }

    void Delete_Click(object s, RoutedEventArgs e)
    {
        if (!Ask.Question(_hwnd, T($"Delete the profile \"{_cur.Name}\"?"))) return;
        Try(() => { ShowList(_profiles.Delete(_cur)); Message.Text = WithUnsaved(T($"Deleted.")); });
    }

    void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Message.Text = T($"Could not save: {e.Message}"); } }
    // The boxes do not use Click, because a screen reader can change a box without a click.
    void Invert_Changed(object s, RoutedEventArgs e) { if (!_loading) Edit(p => p.InvertSteering = InvertBox.IsChecked == true); }

    void AutoSwitch()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
        string name; try { using var pr = Process.GetProcessById((int)pid); name = pr.ProcessName; } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return; }
        if (name == _autoGame) return; // switch once, when a game comes to the front
        _autoGame = name;
        if (_profiles.ForGame(name) is { } m && m != _cur) { ProfileBox.SelectedItem = m; Message.Text = T($"Switched to {m.Name}, because its game is in front."); }
    }

    // ---- forces ----
    bool _asking; // a question is open, so the box is ticked before forces are on

    void Force_Changed(object s, RoutedEventArgs e)
    {
        if (ForceBox.IsChecked != true) { if (_force.Enabled) StopForces(T($"Forces are off.")); return; }
        if (_asking) return;
        _asking = true;
        Dispatcher.UIThread.Post(AskForces); // later, so a screen reader is not held up by the question
    }

    void AskForces()
    {
        try
        {
            if (_engine.Paused) { ForceBox.IsChecked = false; Message.Text = T($"WheelPad is paused. Resume first."); return; }
            string warnings = _realWheel ? string.Concat(_motorCheck.Warnings().Select(x => "\n\n" + x)) : ""; // a pretend wheel has no motor settings
            bool yes = Ask.Careful(_hwnd, T($"The wheel can move by itself. Keep fingers out of the spokes and hold the rim lightly.{warnings}\n\nTurn on wheel forces?"));
            // Pausing while the question is open clears the box. Then Yes must not turn forces on.
            if (yes && !_engine.Paused && ForceBox.IsChecked == true) { _force.Enable(); Message.Text = _cur.CenterStrength + _cur.Smoothness + _cur.ShakeStrength > 0 ? T($"Forces are on.") : T($"Forces are on, but every strength is 0%. Raise one to feel it."); }
            else ForceBox.IsChecked = false;
        }
        finally { _asking = false; }
    }

    void StopForce_Click(object s, RoutedEventArgs e) => StopForces(T($"Forces stopped."));
    void StopForces(string msg) { _force.Disable(); ForceBox.IsChecked = false; Message.Text = msg; }

    // ---- pause ----
    const int PauseKeyId = 1;
    void Pause_Click(object s, RoutedEventArgs e) => TogglePause();

    void TogglePause()
    {
        _engine.Paused = !_engine.Paused;
        // Forces never come back by themselves.
        if (_engine.Paused) StopForces(T($"Paused. Every input is released and forces are off."));
        else Message.Text = T($"Resumed. Forces stay off until you turn them on.");
    }

    // ---- wheel settings ----
    readonly DispatcherTimer _wheelTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    MotorCheck _motorCheck = MotorCheck.Unknown;
    bool _handsBusy;
    double _handsNext;

    // Wheel settings can be slow, so they are never read on the window's thread.
    async void HandsTick()
    {
        if (_handsBusy) return;
        double now = _clock.Elapsed.TotalMilliseconds;
        if (!_realWheel || !_engine.Snapshot().Wheel.Connected || now < _handsNext) return;
        _handsBusy = true;
        try
        {
            var check = await Task.Run(MozaSettings.Check);
            _motorCheck = check; _handsNext = now + (check.HandsOff is null ? 3000 : 10000); ShowHands();
        }
        finally { _handsBusy = false; }
    }

    void ShowHands()
    {
        string hands = _motorCheck.HandsOff switch { true => T($"Hands-off protection: on"), false => T($"Hands-off protection: OFF. Turn it on in Pit House before using forces."), _ => T($"Hands-off protection: unknown") };
        string strength = _motorCheck.Strength is { } s ? T($"Force feedback strength in Pit House: {s}%") : T($"Force feedback strength in Pit House: unknown");
        HandsText.Text = string.Join("\n", [hands, strength, .. (_motorCheck with { HandsOff = true }).Warnings()]); // the first line already tells about hands-off
    }

    // ---- wheel model ----
    const int ModelTries = 3; // for each time the wheel connects, so it does not go on during a game
    string? _model;
    bool _modelBusy;
    int _modelTries;
    double _modelNext;

    async void ModelTick()
    {
        if (!_realWheel || _modelBusy) return;
        if (!_engine.Snapshot().Wheel.Connected) { _model = null; _modelTries = 0; _modelNext = 0; return; }
        double now = _clock.Elapsed.TotalMilliseconds;
        if (_model is not null || _modelTries >= ModelTries || now < _modelNext) return;
        _modelBusy = true; _modelTries++; _modelNext = now + 3000;
        try { _model = await Task.Run(MozaModel.Name); }
        finally { _modelBusy = false; }
    }

    // ---- hiding the real wheel ----
    const int HideRetryMs = 5000;
    readonly WheelHider _hider;
    bool _hideBusy, _hideAsking, _hideConnected;
    double _hideNext;

    void Hide_Changed(object s, RoutedEventArgs e)
    {
        if (_loading || _hideAsking || (HideBox.IsChecked == true) == _settings.HideWheel) return;
        if (HideBox.IsChecked != true) { SetHide(false); return; }
        _hideAsking = true;
        Dispatcher.UIThread.Post(AskHide); // later, so a screen reader is not held up by the question
    }

    void AskHide()
    {
        try
        {
            if (Ask.Question(_hwnd, T($"While WheelPad is open, other programs will not see your wheel. WheelPad and Pit House are added to HidHide's allowed programs.\n\nHide the real wheel?")) && HideBox.IsChecked == true) SetHide(true);
            else HideBox.IsChecked = false;
        }
        finally { _hideAsking = false; }
    }

    void SetHide(bool hide)
    {
        _settings.HideWheel = hide; _hideNext = 0;
        Try(() => _settings.Save(AppSettings.DefaultFile));
        ShowHide();
    }

    // Tries again until it works, and again after the wheel reconnects. Slow, so never on the window's thread.
    async void HideTick()
    {
        if (!_realWheel || _hideBusy) return;
        bool connected = _engine.Snapshot().Wheel.Connected;
        if (connected != _hideConnected) { _hideConnected = connected; _hideNext = 0; }
        double now = _clock.Elapsed.TotalMilliseconds;
        bool want = _settings.HideWheel;
        if (now < _hideNext || (!want && _hider.State == HideState.Off)) return;
        _hideBusy = true;
        _hideNext = double.MaxValue; // done, unless it did not work
        try
        {
            await Task.Run(want ? _hider.Hide : _hider.Show);
            if (_hider.State is not (HideState.Hidden or HideState.Off or HideState.NotInstalled) && _hideNext == double.MaxValue) _hideNext = _clock.Elapsed.TotalMilliseconds + HideRetryMs;
            if (_settings.HideWheel != want) _hideNext = 0; // changed while working
            ShowHide();
        }
        finally { _hideBusy = false; }
    }

    void ShowHide() => HideText.Text = _settings.HideWheel && !_realWheel ? T($"Nothing is hidden without a real wheel.") : _settings.HideWheel || _hider.State == HideState.Failed ? _hider.Message() : "";

    // ---- controller ----
    async void StartStop_Click(object s, RoutedEventArgs e) { if (_session.Running) _session.Stop(T($"Controller stopped.")); else await StartAsync(); }

    async Task StartAsync()
    {
        if (_session.State == PadState.Starting) return;
        StartButton.IsEnabled = false;
        try { await _session.StartAsync(); }
        finally { StartButton.IsEnabled = true; }
    }

    void UpdateLive()
    {
        _ = _session.CheckAsync();
        var (w, f) = _engine.Snapshot();
        if (_force.Enabled) _force.Tick(w.Connected, _cur, _vibL, _vibR, _clock.Elapsed.TotalMilliseconds);
        if (!_force.Enabled && !_asking && ForceBox.IsChecked == true) StopForces(_force.Error ?? T($"Forces are off."));
        StopForceButton.IsEnabled = _force.Enabled;

        WheelText.Text = w.Connected && _model is not null ? T($"Wheel: {w.Status} ({_model})") : T($"Wheel: {w.Status}");
        PadText.Text = _session.State switch { PadState.Starting => T($"Controller: starting"), PadState.Restarting => T($"Controller: restarting"), PadState.On => T($"Controller: on, {_engine.Rate:0} updates per second"), _ => T($"Controller: off") } + (_engine.Paused ? T($" (paused)") : "");
        ForceText.Text = _force.Enabled ? T($"Forces: on") : T($"Forces: off"); ForceText.Classes.Set("on", _force.Enabled);
        NextText.Text = Next(w); NextText.Classes.Set("on", _engine.Paused);
        PauseButton.Content = (_engine.Paused ? T($"Resume") : T($"Pause")) + (_pauseKeys ? " (Ctrl+Alt+P)" : "");
        StartButton.Content = _session.Running ? T($"Stop controller") : T($"Start controller"); StartButton.Classes.Set("primary", !_session.Running);
        UnsavedText.IsVisible = _profiles.IsUnsaved(_cur);

        // The bars show the wheel. The picture and the curves show what the game gets.
        double steer = double.IsFinite(w.Angle) ? Math.Clamp(w.Angle / (_cur.SteeringRange / 2), -1, 1) : 0;
        SteerBar.Value = steer; SteerText.Text = $"{w.Angle:0.0}°";
        GasBar.Value = w.Gas; GasText.Text = $"{w.Gas:0%}";
        BrakeBar.Value = w.Brake; BrakeText.Text = $"{w.Brake:0%}";
        SteerTrace.Add(f.Lx / 32767.0); PedalTrace.Add(f.Rt / 255.0, f.Lt / 255.0); // always, so the last seconds are there when the page opens
        switch (Tabs.SelectedIndex)
        {
            case 0:
                PadPicture.Show(f, _cur, _setup.Waiting);
                uint held = _engine.Paused ? 0 : Mapper.Held(w, _cur);
                foreach (var (b, r) in _rows) r.Label.Classes.Set("on", Mapper.Sends(f, held, b));
                var keys = _cur.ComboKeys;
                for (int i = 0; i < _keyRows.Count; i++) _keyRows[i].Label.Classes.Set("on", i < keys.Count && w.Connected && !_engine.Paused && w.Pressed.Contains(keys[i]));
                PressedText.Text = w.Pressed.Count == 0 ? T($"Nothing") : string.Join(", ", w.Pressed.Order().Select(Inputs.Name));
                string sent = string.Join(", ", ButtonSetup.Order.Where(b => Mapper.Sends(f, held, b)).Select(Label));
                OutText.Text = sent.Length == 0 ? T($"No buttons") : sent;
                break;
            case 1:
                var p = _cur; SteerCurve.Show(x => Mapper.Steer(x * p.SteeringRange / 2, p) / 32767.0, -1, steer);
                break;
            case 2:
                PedalSettings gas = _cur.Gas, brake = _cur.Brake, clutch = _cur.Clutch, hand = _cur.Handbrake;
                GasCurve.Show(x => Mapper.Pedal(x, gas) / 255.0, 0, w.Gas); BrakeCurve.Show(x => Mapper.Pedal(x, brake) / 255.0, 0, w.Brake);
                bool clutchOn = _cur.ClutchUse != StickPush.None;
                ClutchCurve.Show(x => clutchOn ? Mapper.Output(x, clutch) : 0, 0, w.Clutch);
                bool handOn = _cur.HandbrakeUse != StickPush.None;
                HandbrakeCurve.Show(x => handOn ? Mapper.Output(x, hand) : 0, 0, w.Handbrake);
                break;
            case 3:
                VibText.Text = _vibL + _vibR == 0 ? T($"Game vibration: none") : T($"Game vibration: {_vibL / 255.0:0%} heavy, {_vibR / 255.0:0%} light");
                break;
        }
    }

    /// <summary>What to do now, in one line.</summary>
    string Next(WheelState w) =>
        _engine.Paused ? T($"Paused. Every input is released and forces are off. Let go of the gas, then click Resume.") :
        _session.State == PadState.Starting ? T($"Starting the controller. If Windows asks, choose Yes.") :
        _session.State == PadState.Restarting ? T($"Wait while the controller restarts.") :
        _brokenWheel ? T($"Next: fix the wheel problem shown above.") :
        !w.Connected ? T($"Next: turn on the wheel and open Pit House.") :
        _cur.Buttons.Count == 0 && _cur.Combos.Count == 0 ? T($"Next: set your buttons.") :
        !_session.Running ? T($"Next: start your game and wait until it has loaded. Then click Start controller.") :
        T($"Ready. Go back to your game.");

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
