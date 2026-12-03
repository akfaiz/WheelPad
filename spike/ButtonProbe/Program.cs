// Read-only. Logs buttons seen by the Moza SDK and, separately, by Windows HID.
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using mozaAPI;
using static mozaAPI.mozaAPI;

int seconds = int.Parse(args[0]);
using var log = new StreamWriter(args[1]) { AutoFlush = true };
void L(string s) { lock (log) log.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); }
var end = DateTime.UtcNow.AddSeconds(seconds);

new Thread(() => { try { Hid(); } catch (Exception e) { L("HID error " + e.Message); } }) { IsBackground = true }.Start();

installMozaSDK();
var prev = new (bool, int)[128]; string prevHat = "", prevKnob = ""; var err0 = (ERRORCODE)(-1);
while (DateTime.UtcNow < end)
{
    ERRORCODE err = ERRORCODE.NORMAL; var d = getHIDData(ref err);
    if (err != err0) { L($"SDK state={err}"); err0 = err; }
    if (err is ERRORCODE.NORMAL or ERRORCODE.COLLECTIONCYCLEDATALOSS)
    {
        for (int i = 0; i < d.buttons.Length && i < 128; i++)
        {
            var b = d.buttons[i]; var now = (b.startValue, b.changeNum);
            if (now != prev[i]) { L($"SDK button[{i}] start={b.startValue} change={b.changeNum} last={b.LastPressState()} isPressed={b.IsPressed()}"); prev[i] = now; }
        }
        string H(HIDRocker r) => r.rockerDatas is { Length: > 0 } x ? string.Join("/", x) : "-";
        string hat = $"{H(d.leftRocker5_8)} {H(d.rightRocker9_12)}"; if (hat != prevHat) { L("SDK hats " + hat); prevHat = hat; }
        string knob = $"{string.Join("/", d.knobL45_46.knobDatas ?? [])} {string.Join("/", d.knobR47_48.knobDatas ?? [])} shift={d.shift}"; if (knob != prevKnob) { L("SDK knobs " + knob); prevKnob = knob; }
    }
    Thread.Sleep(4);
}
removeMozaSDK();

unsafe void Hid()
{
    HidD_GetHidGuid(out var g);
    nint set = SetupDiGetClassDevsW(ref g, 0, 0, 0x12);
    for (uint i = 0; ; i++)
    {
        var ifd = new IFD { cb = sizeof(IFD) };
        if (!SetupDiEnumDeviceInterfaces(set, 0, ref g, i, ref ifd)) break;
        var det = new byte[1024]; BitConverter.GetBytes(8).CopyTo(det, 0);
        fixed (byte* pd = det) { if (!SetupDiGetDeviceInterfaceDetailW(set, ref ifd, pd, 1024, out _, 0)) continue; }
        string path = System.Text.Encoding.Unicode.GetString(det, 4, 1020); path = path[..path.IndexOf('\0')];
        if (!path.Contains("vid_346e", StringComparison.OrdinalIgnoreCase)) continue;
        var h = CreateFileW(path, 0x80000000, 3, 0, 3, 0, 0);
        if (h.IsInvalid) { L($"HID open failed {Marshal.GetLastWin32Error()} {path}"); continue; }
        if (!HidD_GetPreparsedData(h, out nint pp)) continue;
        var caps = new byte[64]; fixed (byte* pc = caps) HidP_GetCaps(pp, pc);
        int usage = BitConverter.ToUInt16(caps, 0), page = BitConverter.ToUInt16(caps, 2), len = BitConverter.ToUInt16(caps, 4);
        L($"HID device usage={page:X}/{usage:X} reportLen={len}");
        if (page != 1 || (usage != 4 && usage != 5 && usage != 8) || len == 0) continue;
        new Thread(() => Read(h, pp, len)) { IsBackground = true }.Start();
    }
}

unsafe void Read(SafeFileHandle h, nint pp, int len)
{
    using var fs = new FileStream(h, FileAccess.Read, 1);
    var buf = new byte[len]; var old = new HashSet<ushort>(); uint oldHat = 999; bool first = true; int n = 0;
    while (DateTime.UtcNow < end)
    {
        if (fs.Read(buf, 0, len) <= 0) continue;
        n++;
        var us = new ushort[256]; uint cnt = 256; int rc; uint hat = 999; int hrc;
        fixed (byte* pb = buf) fixed (ushort* pu = us)
        {
            rc = HidP_GetUsages(0, 9, 0, pu, ref cnt, pp, pb, (uint)len);
            hrc = HidP_GetUsageValue(0, 1, 0, 0x39, out hat, pp, pb, (uint)len); if (hrc != 0x110000) hat = 999;
        }
        if (first) { L($"HID first report id={buf[0]} rc={rc:X} hatrc={hrc:X}"); first = false; }
        if (rc == 0x110000)
        {
            var now = us.Take((int)cnt).ToHashSet();
            foreach (var x in now.Except(old)) L($"HID button {x} down"); foreach (var x in old.Except(now)) L($"HID button {x} up");
            old = now;
        }
        if (hat != oldHat) { L($"HID hat {hat}"); oldHat = hat; }
    }
    L($"HID reports={n}");
}

[DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
[DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out nint pp);
[DllImport("hid.dll")] static extern unsafe int HidP_GetCaps(nint pp, byte* caps);
[DllImport("hid.dll")] static extern unsafe int HidP_GetUsages(int type, ushort page, ushort coll, ushort* list, ref uint len, nint pp, byte* rep, uint replen);
[DllImport("hid.dll")] static extern unsafe int HidP_GetUsageValue(int type, ushort page, ushort coll, ushort usage, out uint v, nint pp, byte* rep, uint replen);
[DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern nint SetupDiGetClassDevsW(ref Guid g, nint e, nint w, uint f);
[DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(nint s, nint d, ref Guid g, uint i, ref IFD ifd);
[DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern unsafe bool SetupDiGetDeviceInterfaceDetailW(nint s, ref IFD ifd, byte* det, uint size, out uint need, nint info);
[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string p, uint acc, uint share, nint sec, uint disp, uint flags, nint t);
[StructLayout(LayoutKind.Sequential)] struct IFD { public int cb; public Guid g; public int flags; public nint r; }
