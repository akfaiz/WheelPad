// Draws the WheelPad icon: a steering wheel whose center is a game controller.
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

string dir = args[0];
Directory.CreateDirectory(dir);
int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
var pngs = new List<byte[]>();
var thread = new Thread(() =>
{
    foreach (int s in sizes) pngs.Add(Png(Draw(s)));
    File.WriteAllBytes(Path.Combine(dir, "wheelpad.png"), Png(Draw(512)));
    Preview(Path.Combine(dir, "preview.png"));
});
thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();

using var o = new BinaryWriter(File.Create(Path.Combine(dir, "wheelpad.ico")));
o.Write((short)0); o.Write((short)1); o.Write((short)sizes.Length);
int offset = 6 + 16 * sizes.Length;
for (int i = 0; i < sizes.Length; i++)
{
    o.Write((byte)(sizes[i] % 256)); o.Write((byte)(sizes[i] % 256)); o.Write((short)0);
    o.Write((short)1); o.Write((short)32); o.Write(pngs[i].Length); o.Write(offset); offset += pngs[i].Length;
}
foreach (var p in pngs) o.Write(p);

static Brush B(string c) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(c)!; b.Freeze(); return b; }

static RenderTargetBitmap Draw(int px)
{
    bool small = px <= 24, tiny = px <= 20;
    var v = new DrawingVisual();
    using (var d = v.RenderOpen())
    {
        d.PushTransform(new ScaleTransform(px / 256.0, px / 256.0)); // drawn on a 256 grid
        Brush ground = B("#14211F"), rim = B("#F3EFE4"), mark = B("#FF6B2C");
        d.DrawRoundedRectangle(ground, null, new Rect(0, 0, 256, 256), 52, 52);
        double t = small ? 30 : 24, r = 92; var c = new Point(128, 128);
        // rim
        d.DrawEllipse(null, new Pen(rim, t), c, r, r);
        // top marker, like the stripe on a racing wheel
        double a = small ? 24 : 15, rad = Math.PI / 180;
        Point At(double deg) => new(c.X + r * Math.Sin(deg * rad), c.Y - r * Math.Cos(deg * rad));
        var g = new StreamGeometry();
        using (var x = g.Open()) { x.BeginFigure(At(-a), false, false); x.ArcTo(At(a), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false); }
        d.DrawGeometry(null, new Pen(mark, t), g);
        // lower spoke, then the controller body across the middle
        d.DrawRectangle(rim, null, new Rect(128 - (small ? 15 : 13), 150, small ? 30 : 26, 66));
        double h = small ? 58 : 70;
        d.DrawRectangle(rim, null, new Rect(44, 128 - h / 2, 168, h));
        if (tiny) { d.DrawRectangle(ground, null, new Rect(80, 116, 96, 24)); }
        else
        {
            double arm = small ? 11 : 9, len = small ? 22 : 22; // D-pad
            d.DrawRectangle(ground, null, new Rect(86 - len, 128 - arm, len * 2, arm * 2));
            d.DrawRectangle(ground, null, new Rect(86 - arm, 128 - len, arm * 2, len * 2));
            if (small) d.DrawEllipse(mark, null, new Point(170, 128), 18, 18);
            else foreach (var (dx, dy) in new[] { (0, -18), (18, 0), (0, 18), (-18, 0) }) d.DrawEllipse(dy == 18 ? mark : ground, null, new Point(170 + dx, 128 + dy), 9, 9);
        }
        d.Pop();
    }
    var bmp = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); bmp.Render(v); return bmp;
}

static byte[] Png(BitmapSource b) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var m = new MemoryStream(); e.Save(m); return m.ToArray(); }

static void Preview(string path)
{
    var v = new DrawingVisual();
    using (var d = v.RenderOpen())
    {
        d.DrawRectangle(Brushes.White, null, new Rect(0, 0, 760, 150)); d.DrawRectangle(B("#202020"), null, new Rect(0, 150, 760, 150));
        foreach (int y in new[] { 10, 160 }) { double x = 10; foreach (int s in new[] { 128, 64, 48, 32, 24, 20, 16 }) { d.DrawImage(Draw(s), new Rect(x, y, s, s)); x += s + 16; } d.DrawImage(new CroppedBitmap(Draw(16), new Int32Rect(0, 0, 16, 16)), new Rect(520, y, 128, 128)); }
    }
    var b = new RenderTargetBitmap(760, 300, 96, 96, PixelFormats.Pbgra32); b.Render(v); File.WriteAllBytes(path, Png(b));
}
