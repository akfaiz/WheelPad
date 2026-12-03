// Needs administrator rights. Three modes:
//   guard <userSid> <logDir>  starts the host, and removes the controller if the host dies or hangs
//   host  <userSid> <logDir>  owns the virtual controller; started only by guard
//   sweep <logDir>            removes controllers left behind by dead processes
using System.Diagnostics;
using WheelPad;

return args switch
{
    ["guard", var sid, var dir] => Guard.Run(sid, dir),
    ["host", var sid, var dir] => Host.Run(sid, dir),
    ["sweep", var dir] => Guard.Sweep(new Log(Path.Combine(dir, "guard.log"))) ? 0 : 1,
    _ => 64,
};

sealed class Log
{
    readonly StreamWriter _w;
    public Log(string path) => _w = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
    public void Line(string s) { lock (_w) _w.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); }
}
