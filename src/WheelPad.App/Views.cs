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

/// <summary>A picture of the controller. It shows what the game gets now, and what is set.</summary>
public sealed class PadView : Drawn
{
    const double W = 440, H = 320, StickTravel = 9;
    sealed record Part(PadButton Button, string Label, Geometry Shape, Point Center, double Size = 12);

    static readonly Geometry Body = Geometry.Parse("M 120,72 C 150,66 180,76 220,76 C 260,76 290,66 320,72 C 372,80 394,134 414,216 C 426,270 414,306 384,306 C 352,306 336,260 308,244 C 290,236 150,236 132,244 C 104,260 88,306 56,306 C 26,306 14,270 26,216 C 46,134 68,80 120,72 Z");
    static readonly Rect LeftTrigger = new(92, 4, 56, 40), RightTrigger = new(292, 4, 56, 40);
    static readonly Point LeftStick = new(124, 134), RightStick = new(270, 198);
    static readonly Part[] Parts =
    [
        new(PadButton.LB, "LB", Box(74, 48, 92, 24, 10), new(120, 60)), new(PadButton.RB, "RB", Box(274, 48, 92, 24, 10), new(320, 60)),
        Round(PadButton.Y, "Y", 316, 106), Round(PadButton.B, "B", 344, 134), Round(PadButton.A, "A", 316, 162), Round(PadButton.X, "X", 288, 134),
        new(PadButton.Back, "Back", Box(172, 124, 36, 20, 10), new(190, 134), 10), new(PadButton.Start, "Start", Box(230, 124, 36, 20, 10), new(248, 134), 10),
        new(PadButton.Guide, "G", Disc(new(220, 102), 13), new(220, 102)),
        new(PadButton.L3, "L3", Disc(LeftStick, 20), LeftStick), new(PadButton.R3, "R3", Disc(RightStick, 20), RightStick),
        new(PadButton.DpadUp, "▲", Box(160, 168, 22, 22, 4), new(171, 179), 10), new(PadButton.DpadDown, "▼", Box(160, 210, 22, 22, 4), new(171, 221), 10),
        new(PadButton.DpadLeft, "◀", Box(139, 189, 22, 22, 4), new(150, 200), 10), new(PadButton.DpadRight, "▶", Box(181, 189, 22, 22, 4), new(192, 200), 10),
    ];
    static readonly Cursor Hand = new(StandardCursorType.Hand);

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
    static Part Round(PadButton b, string s, double x, double y) => new(b, s, Disc(new(x, y), 15), new(x, y), 13);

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
        return Parts.FirstOrDefault(x => x.Shape.FillContains(p));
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
        IBrush active = Paint("ActiveBrush"), onActive = Paint("OnActiveBrush"), body = Paint("PadBody"), part = Paint("PadPart"), hollow = Paint("PadHollow"), line = Paint("PadLine"), text = Paint("PadText");
        var pen = new Pen(line, 1.5);

        void Text(string s, Point c, double size, IBrush color) { var t = Words(s, size, color); dc.DrawText(t, new(c.X - t.Width / 2, c.Y - t.Height / 2)); }

        void Trigger(Rect r, double v, string s)
        {
            dc.DrawRectangle(part, pen, r, 12, 12);
            Text(s, r.Center, 12, text);
            var full = new Rect(r.X, r.Bottom - v * r.Height, r.Width, v * r.Height);
            using var round = dc.PushClip(new RoundedRect(r, 12));
            using var filled = dc.PushClip(full);
            dc.FillRectangle(active, full);
            Text(s, r.Center, 12, onActive); // the letters change color where the fill is
        }
        Trigger(LeftTrigger, _left, "LT"); Trigger(RightTrigger, _right, "RT");
        dc.DrawGeometry(body, pen, Body);
        Pen Waiting() => new(active, 3.5, new DashStyle([1.5, 1], 0));
        dc.DrawEllipse(hollow, pen, LeftStick, 32, 32);
        dc.DrawEllipse(hollow, IsLook(_waiting) ? Waiting() : IsLook(_pointed) ? new Pen(text, 3) : pen, RightStick, 32, 32);

        foreach (var p in Parts)
        {
            bool on = (_pressed & (uint)p.Button) != 0, set = (_set & (uint)p.Button) != 0;
            Point stick = p.Button == PadButton.L3 ? _leftStick : p.Button == PadButton.R3 ? _rightStick : default;
            using var moved = dc.PushTransform(Matrix.CreateTranslation(stick.X * StickTravel, stick.Y * StickTravel));
            var edge = _waiting == p.Button ? Waiting() : _pointed == p.Button ? new Pen(text, 3) : set ? pen : new Pen(line, 1.5, DashStyle.Dash);
            dc.DrawGeometry(on ? active : set ? part : hollow, edge, p.Shape);
            Text(p.Label, p.Center, p.Size, on ? onActive : text);
            if (stick != default) dc.DrawEllipse(null, new Pen(active, 3), p.Center, 23, 23);
        }
    }
}
