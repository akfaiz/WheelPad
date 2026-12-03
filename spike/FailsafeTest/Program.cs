// Runs as a normal user. Holds gas + Start through the pipe and logs what a game would see.
// Connection 1: stop sending after 3 s (app frozen). 2: drop the pipe after 3 s (app crashed).
// Connection 3: ask to stop after 2 s. Later connections: hold until the other side goes away.
using System.IO.Pipes;
using System.Runtime.InteropServices;
using WheelPad;

var log = new StreamWriter(new FileStream(args[0], FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
void L(string s) { lock (log) log.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); }
var end = DateTime.UtcNow.AddSeconds(int.Parse(args[1]));

new Thread(() =>
{
    int n = 0;
    var buf = new byte[PadFrame.Size];
    while (DateTime.UtcNow < end)
    {
        using var p = new NamedPipeClientStream(".", PadFrame.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { p.Connect(200); } catch { continue; }
        n++; L($"FEED connection {n}");
        _ = Task.Run(async () => { var r = new byte[2]; try { while (true) await p.ReadExactlyAsync(r); } catch { } });
        try
        {
            new PadFrame(0x0010, 0, 255, 0, 32767, 0, 0).Write(buf);
            var t0 = DateTime.UtcNow; double limit = n <= 2 ? 3 : n == 3 ? 2 : 1e9;
            while ((DateTime.UtcNow - t0).TotalSeconds < limit && DateTime.UtcNow < end) { p.Write(buf); Thread.Sleep(5); }
            if (n == 1) { L("FEED frozen (no more frames)"); Thread.Sleep(2000); L("FEED end of freeze"); }
            else if (n == 2) L("FEED dropping the pipe");
            else if (n == 3) { L("FEED asking to stop"); buf[0] = PadFrame.Stop; p.Write(buf); Thread.Sleep(300); }
        }
        catch (Exception e) { L($"FEED lost: {e.GetType().Name}"); }
        p.Dispose();
        Thread.Sleep(n <= 2 ? 1500 : 300);
    }
}) { IsBackground = true }.Start();

string last = ""; uint slot = 99;
while (DateTime.UtcNow < end)
{
    S s = default; uint rc = 1167;
    if (slot < 4) rc = Get(slot, out s);
    if (rc != 0) { slot = 99; for (uint i = 0; i < 4; i++) if (Get(i, out s) == 0) { slot = i; rc = 0; break; } }
    string now = rc != 0 ? "GONE" : s.rt == 0 && s.btn == 0 && Math.Abs((int)s.ly) < 300 ? "NEUTRAL" : $"HELD rt={s.rt} btn={s.btn:X4} ly={s.ly}";
    if (now != last) { L("GAME " + now); last = now; }
    Thread.Sleep(2);
}

[DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern uint Get(uint i, out S s);
[StructLayout(LayoutKind.Sequential)] struct S { public uint pkt; public ushort btn; public byte lt, rt; public short lx, ly, rx, ry; }
