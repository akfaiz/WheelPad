// Step 2 spike: reads the wheel only. Never calls a motor, force or settings function.
// usage: WheelRead <seconds> [log]
using mozaAPI;
using static mozaAPI.mozaAPI;

int seconds = args.Length > 0 ? int.Parse(args[0]) : 60;
using var log = new StreamWriter(args.Length > 1 ? args[1] : "wheel.log") { AutoFlush = true };
void L(string s) { var t = $"{DateTime.Now:HH:mm:ss.fff} {s}"; Console.WriteLine(t); log.WriteLine(t); }

installMozaSDK();
L("SDK started");
try
{
    var min = new Dictionary<string, double>(); var max = new Dictionary<string, double>();
    var pressed = new bool[128]; var errors = new Dictionary<ERRORCODE, int>(); var used = new SortedSet<int>();
    int reads = 0, changes = 0; float lastAngle = float.NaN; var lastErr = (ERRORCODE)(-1); var nextPrint = DateTime.UtcNow;
    var end = DateTime.UtcNow.AddSeconds(seconds);
    while (DateTime.UtcNow < end)
    {
        ERRORCODE err = ERRORCODE.NORMAL;
        var d = getHIDData(ref err);
        reads++; errors[err] = errors.GetValueOrDefault(err) + 1;
        if (err != lastErr) { L($"state={err}"); lastErr = err; }
        if (err is ERRORCODE.NORMAL or ERRORCODE.COLLECTIONCYCLEDATALOSS)
        {
            void Track(string n, double v) { if (double.IsNaN(v)) return; min[n] = Math.Min(min.GetValueOrDefault(n, v), v); max[n] = Math.Max(max.GetValueOrDefault(n, v), v); }
            Track("angle", d.fSteeringWheelAngle); Track("axis", d.steeringWheelAxle); Track("gas", d.throttle); Track("brake", d.brake); Track("clutch", d.clutch); Track("handbrake", d.handbrake);
            if (d.fSteeringWheelAngle != lastAngle) { changes++; lastAngle = d.fSteeringWheelAngle; }
            for (int i = 0; i < d.buttons.Length && i < 128; i++)
            {
                bool p = d.buttons[i].LastPressState();
                if (p != pressed[i]) { L($"BUTTON {i} {(p ? "down" : "up")}"); pressed[i] = p; used.Add(i); }
            }
            if (DateTime.UtcNow >= nextPrint)
            {
                L($"angle={d.fSteeringWheelAngle:F1} axis={d.steeringWheelAxle} gas={d.throttle} brake={d.brake} clutch={d.clutch}");
                nextPrint = DateTime.UtcNow.AddMilliseconds(500);
            }
        }
        Thread.Sleep(4);
    }
    L($"reads={reads} angleChanges={changes} errors={string.Join(", ", errors.Select(e => $"{e.Key}:{e.Value}"))}");
    foreach (var k in min.Keys) L($"RANGE {k}: {min[k]:F1} .. {max[k]:F1}");
    L($"buttons used: {string.Join(",", used)}");
}
finally { removeMozaSDK(); }
