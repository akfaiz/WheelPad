using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace WheelPad;

/// <summary>Shared by the drawn controls. Colors come from App.axaml.</summary>
public abstract class Drawn : Control
{
    protected Drawn()
    {
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw); // the same facts are always beside it as text
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    protected IBrush Paint(string key) => this.TryFindResource(key, ActualThemeVariant, out var b) && b is IBrush brush ? brush : Brushes.Gray;

    protected static FormattedText Words(string s, double size, IBrush color) =>
        new(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold), size, color);
}

/// <summary>A bar for one live value: 0..1, or -1..1 from the middle.</summary>
public sealed class LiveBar : Drawn
{
    double _value;
    public bool FromMiddle { get; set; }
    public double Value { get => _value; set { if (_value != value) { _value = value; InvalidateVisual(); } } }

    public override void Render(DrawingContext dc)
    {
        var r = new Rect(Bounds.Size);
        dc.DrawRectangle(Paint("PadHollow"), new Pen(Paint("PadLine")), r.Deflate(.5), 3, 3);
        var inner = r.Deflate(2);
        double v = Math.Clamp(_value, -1, 1), w = inner.Width;
        if (FromMiddle)
        {
            double mid = inner.X + w / 2, len = Math.Abs(v) * w / 2;
            dc.FillRectangle(Paint("ActiveBrush"), new Rect(v < 0 ? mid - len : mid, inner.Y, len, inner.Height));
            dc.FillRectangle(Paint("PadLine"), new Rect(mid - 1, 0, 2, r.Height));
        }
        else if (v > 0) dc.FillRectangle(Paint("ActiveBrush"), new Rect(inner.X, inner.Y, v * w, inner.Height));
    }
}

/// <summary>Shows how the game sees a wheel or pedal movement. The dot is where it is now.</summary>
public sealed class CurveView : Drawn
{
    const double Edge = 8;
    Func<double, double>? _map;
    double _min, _now;

    public void Show(Func<double, double> map, double min, double now) { _map = map; _min = min; _now = Math.Clamp(now, min, 1); InvalidateVisual(); }

    public override void Render(DrawingContext dc)
    {
        var r = new Rect(Bounds.Size).Deflate(Edge);
        dc.DrawRectangle(Paint("PadHollow"), new Pen(Paint("PadLine")), r);
        if (_map is null) return;
        Point At(double x) => new(r.X + (x - _min) / (1 - _min) * r.Width, r.Bottom - (_map(x) - _min) / (1 - _min) * r.Height);
        if (_min < 0)
        {
            var thin = new Pen(Paint("PadLine"), 1, DashStyle.Dash);
            dc.DrawLine(thin, new(r.Center.X, r.Y), new(r.Center.X, r.Bottom)); dc.DrawLine(thin, new(r.X, r.Center.Y), new(r.Right, r.Center.Y));
        }
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(At(_min), false);
            for (int i = 1; i <= 100; i++) g.LineTo(At(_min + (1 - _min) * i / 100));
            g.EndFigure(false);
        }
        dc.DrawGeometry(null, new Pen(Paint("PadText"), 2), line);
        dc.DrawEllipse(Paint("ActiveBrush"), new Pen(Paint("PadText")), At(_now), 6, 6);
    }
}

/// <summary>The last few seconds of up to two values, newest on the right. The first is a solid line, the second a dashed one.</summary>
public sealed class TraceView : Drawn
{
    const int Length = 100; // 5 seconds of window updates
    const double Edge = 1;
    readonly double[][] _lines = [new double[Length], new double[Length]];
    int _next, _count, _used;

    /// <summary>Values go from -1 to 1, with 0 in the middle. Otherwise from 0 to 1.</summary>
    public bool FromMiddle { get; set; }

    public void Add(double first, double second = double.NaN)
    {
        _used = double.IsNaN(second) ? 1 : 2;
        _lines[0][_next] = first; _lines[1][_next] = second;
        _next = (_next + 1) % Length; _count = Math.Min(_count + 1, Length);
        if (IsEffectivelyVisible) InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        var r = new Rect(Bounds.Size).Deflate(Edge);
        dc.DrawRectangle(Paint("PadHollow"), new Pen(Paint("PadLine")), r);
        double lo = FromMiddle ? -1 : 0;
        if (FromMiddle) dc.DrawLine(new Pen(Paint("PadLine"), 1, DashStyle.Dash), new(r.X, r.Center.Y), new(r.Right, r.Center.Y));
        for (int line = _used - 1; line >= 0; line--) // the first one on top
        {
            if (_count < 2) break;
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                for (int i = 0; i < _count; i++)
                {
                    double v = _lines[line][(_next - _count + i + Length) % Length];
                    var at = new Point(r.Right - (_count - 1 - i) * r.Width / (Length - 1), r.Bottom - (Math.Clamp(double.IsFinite(v) ? v : 0, lo, 1) - lo) / (1 - lo) * r.Height);
                    if (i == 0) g.BeginFigure(at, false); else g.LineTo(at);
                }
                g.EndFigure(false);
            }
            dc.DrawGeometry(null, line == 0 ? new Pen(Paint("ActiveBrush"), 2) : new Pen(Paint("PadText"), 2, DashStyle.Dash), geo);
        }
    }
}

/// <summary>A picture of the controller: its top edge above, its face below. It shows what the game gets now, and what is set. The light comes from the top.</summary>
public sealed class PadView : Drawn
{
    const double W = 440, H = 352, StickTravel = 12, Face = 52; // the face is drawn this much lower than its numbers
    sealed record Part(PadButton Button, string Label, Geometry Shape, Point Center, double Size = 12, bool Top = false);

    // ---- face ----
    static readonly Geometry Body = Geometry.Parse("M 220,72 C 262,72 304,60 346,64 C 384,68 402,90 410,122 C 420,162 430,212 426,248 C 422,280 400,294 378,288 C 358,284 348,266 328,254 C 304,240 264,238 220,240 C 176,238 136,240 112,254 C 92,266 82,284 62,288 C 40,294 18,280 14,248 C 10,212 20,162 30,122 C 38,90 56,68 94,64 C 136,60 178,72 220,72 Z");
    // The darker middle of the face: the body's outline, 12 inside it all around.
    static readonly Geometry Plate = Geometry.Parse("M 220,84 C 262,84 302,72 342,76 C 374,80 390,96 398,126 C 408,164 418,212 414,246 C 411,268 396,278 380,276 C 364,274 352,256 334,243 C 308,228 264,226 220,228 C 176,226 132,228 106,243 C 88,256 76,274 60,276 C 44,278 29,268 26,246 C 22,212 32,164 42,126 C 50,96 66,80 98,76 C 138,72 178,84 220,84 Z");
    static readonly Point LeftStick = new(110, 132), RightStick = new(280, 186), Dpad = new(160, 186), Guide = new(220, 124);

    // ---- top edge, seen from above: the triggers stand on it, the bumpers sit along its front ----
    static readonly Geometry Edge = Geometry.Parse("M 90,26 L 168,26 C 180,26 182,38 194,38 L 246,38 C 258,38 260,26 272,26 L 350,26 C 384,26 402,34 404,52 L 406,74 C 408,92 392,98 370,98 L 70,98 C 48,98 32,92 34,74 L 36,52 C 38,34 56,26 90,26 Z");
    static readonly Rect LeftTrigger = new(94, 4, 28, 62), RightTrigger = new(318, 4, 28, 62), PortBlock = new(194, 18, 52, 26), Port = new(206, 26, 28, 7);
    static readonly Point[] Grips = [new(100, 100), new(340, 100)]; // the ends of the grips, under the edge

    static readonly Part[] Parts =
    [
        new(PadButton.LB, "LB", Geometry.Parse("M 66,74 L 176,68 C 186,67 188,86 178,87 L 68,92 C 56,93 54,75 66,74 Z"), new(121, 80), Top: true),
        new(PadButton.RB, "RB", Geometry.Parse("M 374,74 L 264,68 C 254,67 252,86 262,87 L 372,92 C 384,93 386,75 374,74 Z"), new(319, 80), Top: true),
        Round(PadButton.Y, "Y", 336, 104), Round(PadButton.B, "B", 364, 132), Round(PadButton.A, "A", 336, 160), Round(PadButton.X, "X", 308, 132),
        new(PadButton.Back, "Back", Box(157, 119, 34, 18, 9), new(174, 128), 10), new(PadButton.Start, "Start", Box(249, 119, 34, 18, 9), new(266, 128), 10),
        new(PadButton.Guide, "G", Disc(Guide, 18), Guide, 14),
        new(PadButton.L3, "L3", Disc(LeftStick, 20), LeftStick), new(PadButton.R3, "R3", Disc(RightStick, 20), RightStick),
        new(PadButton.DpadUp, "▲", Box(150, 154, 20, 22, 4), new(160, 165), 10), new(PadButton.DpadDown, "▼", Box(150, 196, 20, 22, 4), new(160, 207), 10),
        new(PadButton.DpadLeft, "◀", Box(128, 176, 22, 20, 4), new(139, 186), 10), new(PadButton.DpadRight, "▶", Box(170, 176, 22, 20, 4), new(181, 186), 10),
    ];
    static readonly Cursor Hand = new(StandardCursorType.Hand);
    static readonly IBrush Shadow = new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0));

    uint _pressed, _set;
    double _left, _right;
    Point _leftStick, _rightStick; // up is below 0, as on the screen
    PadButton? _waiting, _pointed;

    public event Action<PadButton>? PartClicked;
    /// <summary>The part under the mouse, or null.</summary>
    public event Action<PadButton?>? PartPointed;

    static Geometry Box(double x, double y, double w, double h, double r) => new RectangleGeometry(new Rect(x, y, w, h), r, r);
    static Geometry Disc(Point c, double r) => new EllipseGeometry(new Rect(c.X - r, c.Y - r, 2 * r, 2 * r));
    static bool IsLook(PadButton? b) => b is PadButton.LookUp or PadButton.LookDown or PadButton.LookLeft or PadButton.LookRight;
    static bool IsWalk(PadButton? b) => b is PadButton.WalkUp or PadButton.WalkDown or PadButton.WalkLeft or PadButton.WalkRight;
    static Part Round(PadButton b, string s, double x, double y) => new(b, s, Disc(new(x, y), 15), new(x, y), 13);

    // ---- shading ----
    static Color Mix(Color a, Color b, double t) => Color.FromArgb(a.A, (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
    static IBrush TopToBottom(Color top, Color bottom) => new LinearGradientBrush
    {
        StartPoint = new(0.5, 0, RelativeUnit.Relative), EndPoint = new(0.5, 1, RelativeUnit.Relative), GradientStops = { new(top, 0), new(bottom, 1) },
    };
    /// <summary>Lighter on top, like a part that stands out.</summary>
    static IBrush Raised(Color c, double light = .3) => TopToBottom(Mix(c, Colors.White, light), Mix(c, Colors.Black, .12));
    /// <summary>Darker on top, like a part pressed in or a hollow.</summary>
    static IBrush Sunk(Color c) => TopToBottom(Mix(c, Colors.Black, .2), Mix(c, Colors.White, .08));
    Color Tone(string key) => Paint(key) is ISolidColorBrush b ? b.Color : Colors.Gray;

    static void DropShadow(DrawingContext dc, Geometry g, double depth)
    {
        for (double d = depth / 2; d <= depth; d += depth / 2) { using var _ = dc.PushTransform(Matrix.CreateTranslation(0, d)); dc.DrawGeometry(Shadow, null, g); }
    }

    public void Show(PadFrame f, Profile p, PadButton? waiting)
    {
        uint set = 0; foreach (var b in p.Buttons.Keys) set |= (uint)b;
        foreach (var c in p.Combos) set |= (uint)c.Button;
        var now = ((uint)f.Buttons, set, new Point(f.Lx / 32767.0, f.Ly / -32767.0), new Point(f.Rx / 32767.0, f.Ry / -32767.0), f.Lt / 255.0, f.Rt / 255.0, waiting);
        if (now == (_pressed, _set, _leftStick, _rightStick, _left, _right, _waiting)) return;
        (_pressed, _set, _leftStick, _rightStick, _left, _right, _waiting) = now;
        InvalidateVisual();
    }

    public void PointTo(PadButton? b) { if (_pointed != b) { _pointed = b; InvalidateVisual(); } }

    double Scale => Math.Min(Bounds.Width / W, Bounds.Height / H);
    Matrix Fit => Matrix.CreateScale(Scale, Scale) * Matrix.CreateTranslation((Bounds.Width - W * Scale) / 2, 0);

    protected override Size MeasureOverride(Size room)
    {
        double s = Math.Min(1.15, Math.Min(room.Width / W, room.Height / H));
        return new(W * s, H * s);
    }

    Part? At(PointerEventArgs e)
    {
        if (Scale <= 0) return null;
        var p = e.GetPosition(this).Transform(Fit.Invert());
        return Parts.FirstOrDefault(x => x.Shape.FillContains(x.Top ? p : p - new Vector(0, Face)));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var part = At(e)?.Button;
        Cursor = part is null ? null : Hand;
        if (part != _pointed) PartPointed?.Invoke(part);
    }

    protected override void OnPointerExited(PointerEventArgs e) => PartPointed?.Invoke(null);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && At(e) is { } p) PartClicked?.Invoke(p.Button);
    }

    public override void Render(DrawingContext dc)
    {
        dc.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); // so the mouse is seen everywhere
        using var _ = dc.PushTransform(Fit);
        Color active = Tone("ActiveBrush"), body = Tone("PadBody"), part = Tone("PadPart"), hollow = Tone("PadHollow");
        IBrush onActive = Paint("OnActiveBrush"), line = Paint("PadLine"), text = Paint("PadText");
        var pen = new Pen(line, 1.5);

        void Text(string s, Point c, double size, IBrush color) { var t = Words(s, size, color); dc.DrawText(t, new(c.X - t.Width / 2, c.Y - t.Height / 2)); }

        // ---- top edge ----
        IBrush grip = Raised(Mix(body, Colors.Black, .15), .1);
        foreach (var g in Grips) dc.DrawEllipse(grip, pen, g, 30, 9);
        DropShadow(dc, Edge, 4);
        dc.DrawGeometry(Raised(body, .16), pen, Edge);
        dc.DrawRectangle(Raised(body, .22), pen, PortBlock, 5, 5);
        dc.DrawRectangle(new SolidColorBrush(Mix(body, Colors.Black, .5)), null, Port, 2, 2);
        void Trigger(Rect r, double v, string s)
        {
            var shape = new RectangleGeometry(r, 13, 13);
            DropShadow(dc, shape, 3);
            dc.DrawGeometry(v > 0 ? Sunk(part) : Raised(part), pen, shape);
            var full = new Rect(r.X, r.Bottom - v * r.Height, r.Width, v * r.Height);
            Text(s, r.Center, 11, text);
            using var round = dc.PushClip(new RoundedRect(r, 13));
            using var filled = dc.PushClip(full);
            dc.FillRectangle(Raised(active, .18), full);
            Text(s, r.Center, 11, onActive); // the letters change color where the fill is
        }
        Trigger(LeftTrigger, _left, "LT"); Trigger(RightTrigger, _right, "RT");

        // ---- face ----
        Pen Waiting() => new(Paint("ActiveBrush"), 3.5, new DashStyle([1.5, 1], 0));
        using (dc.PushTransform(Matrix.CreateTranslation(0, Face)))
        {
            DropShadow(dc, Body, 6);
            dc.DrawGeometry(Raised(body, .2), pen, Body);
            dc.DrawGeometry(Raised(Mix(body, Colors.Black, .18), .06), null, Plate);
            IBrush stem = new SolidColorBrush(Mix(hollow, Colors.Black, .4));
            foreach (var (c, mine) in new (Point, Func<PadButton?, bool>)[] { (LeftStick, IsWalk), (RightStick, IsLook) })
            {
                var edge = mine(_waiting) ? Waiting() : mine(_pointed) ? new Pen(text, 3) : pen;
                dc.DrawEllipse(Sunk(hollow), edge, c, 32, 32);
                dc.DrawEllipse(stem, null, c, 14, 14); // the stick stays here, so the cap seems to lean when it moves
            }
            dc.DrawEllipse(Sunk(hollow), pen, Dpad, 33, 33); // the dish under the D-pad
            dc.DrawRectangle(Raised(part), null, new Rect(Dpad.X - 10, Dpad.Y - 10, 20, 20)); // the middle of the cross
            dc.DrawEllipse(Sunk(hollow), pen, Guide, 24, 24); // the ring around Guide
        }

        foreach (var p in Parts)
        {
            bool on = (_pressed & (uint)p.Button) != 0, set = (_set & (uint)p.Button) != 0;
            Point stick = p.Button == PadButton.L3 ? _leftStick : p.Button == PadButton.R3 ? _rightStick : default;
            double sink = on ? 1.5 : 0; // a pressed part goes in a little
            using var moved = dc.PushTransform(Matrix.CreateTranslation(stick.X * StickTravel, stick.Y * StickTravel + sink + (p.Top ? 0 : Face)));
            var edge = _waiting == p.Button ? Waiting() : _pointed == p.Button ? new Pen(text, 3) : set ? pen : new Pen(line, 1.5, DashStyle.Dash);
            if (set && !on) DropShadow(dc, p.Shape, 2.5);
            dc.DrawGeometry(on ? Sunk(active) : set ? Raised(part) : Sunk(hollow), edge, p.Shape);
            Text(p.Label, p.Center, p.Size, on ? onActive : text);
            if (stick != default) dc.DrawEllipse(null, new Pen(Paint("ActiveBrush"), 3), p.Center, 23, 23);
        }
    }
}
