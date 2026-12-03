using Avalonia;

namespace WheelPad;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        using var one = new Mutex(true, @"Local\WheelPad.App", out bool first);
        if (!first) { Ask.Tell("WheelPad is already open."); return 0; }
        return AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
}
