// Time from sending a gas change to XInput showing it. Then checks every button bit and axis end to end.
using System.Diagnostics; using System.IO.Pipes; using System.Runtime.InteropServices; using System.Security.Principal; using WheelPad;
string dir = args[1]; Directory.CreateDirectory(dir);
Process.Start(new ProcessStartInfo(args[0]) { UseShellExecute = true, Verb = "runas", Arguments = $"guard {WindowsIdentity.GetCurrent().User!.Value} \"{dir}\"" });
using var pipe = new NamedPipeClientStream(".", PadFrame.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous); pipe.Connect(60000);
var buf = new byte[PadFrame.Size]; void Send(PadFrame f) { f.Write(buf); pipe.Write(buf); }
_ = Task.Run(async () => { var r = new byte[2]; try { while (true) await pipe.ReadExactlyAsync(r); } catch { } });
using var timer = new PreciseTimer(); uint slot = 99; S s = default;
for (int k = 0; k < 2000 && slot == 99; k++) { Send(default); for (uint i = 0; i < 4; i++) if (Get(i, out s) == 0) { slot = i; break; } timer.Wait(5); }
for (int k = 0; k < 200; k++) { Send(default); timer.Wait(5); }
var ms = new List<double>(); var rnd = new Random(1); int lost = 0;
for (int k = 0; k < 500; k++)
{
    byte g = (byte)(k % 2 == 0 ? 255 : 0); var sw = Stopwatch.StartNew(); Send(new PadFrame(0, 0, g, 0, 0, 0, 0));
    while (true) { if (Get(slot, out s) == 0 && s.rt == g) { ms.Add(sw.Elapsed.TotalMilliseconds); break; } if (sw.ElapsedMilliseconds > 150) { lost++; break; } }
    timer.Wait(5 + rnd.NextDouble() * 10);
}
ms.Sort(); Console.WriteLine($"latency n={ms.Count} lost={lost} median={ms[ms.Count / 2]:F2} p95={ms[(int)(ms.Count * .95)]:F2} p99={ms[(int)(ms.Count * .99)]:F2} max={ms[^1]:F2} ms");
int bad = 0;
foreach (var f in new PadFrame[] { new(0x1,0,0,0,0,0,0), new(0x2,0,0,0,0,0,0), new(0x4,0,0,0,0,0,0), new(0x8,0,0,0,0,0,0), new(0x9,0,0,0,0,0,0), new(0x10,0,0,0,0,0,0), new(0x20,0,0,0,0,0,0), new(0x40,0,0,0,0,0,0), new(0x80,0,0,0,0,0,0), new(0x100,0,0,0,0,0,0), new(0x200,0,0,0,0,0,0), new(0x1000,0,0,0,0,0,0), new(0x2000,0,0,0,0,0,0), new(0x4000,0,0,0,0,0,0), new(0x8000,0,0,0,0,0,0), new(0xF30C & ~4,10,200,12345,-20000,-12345,20000), new(0,255,255,32767,32767,32767,32767), new(0,0,0,-32767,-32767,-32767,-32767) })
{
    for (int k = 0; k < 20; k++) { Send(f); timer.Wait(5); }
    Get(slot, out s); bool ok = s.btn == f.Buttons && s.lt == f.Lt && s.rt == f.Rt && Near(s.lx, f.Lx) && Near(s.ly, f.Ly) && Near(s.rx, f.Rx) && Near(s.ry, f.Ry);
    if (!ok) { bad++; Console.WriteLine($"FAIL sent {f} got btn={s.btn:X} lt={s.lt} rt={s.rt} {s.lx} {s.ly} {s.rx} {s.ry}"); }
}
Console.WriteLine($"mapping failures={bad}");
new PadFrame().Write(buf, PadFrame.Stop); pipe.Write(buf); Thread.Sleep(1500);
Console.WriteLine($"after stop: XInput {(Enumerable.Range(0, 4).Any(i => Get((uint)i, out _) == 0) ? "still there" : "gone")}");
static bool Near(int a, int b) => Math.Abs(a - b) <= 3;
[DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern uint Get(uint i, out S s);
[StructLayout(LayoutKind.Sequential)] struct S { public uint pkt; public ushort btn; public byte lt, rt; public short lx, ly, rx, ry; }
