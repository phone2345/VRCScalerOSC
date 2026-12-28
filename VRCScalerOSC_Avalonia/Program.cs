using Avalonia;

namespace VRCScalerOSC_Avalonia
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            int exitCode = BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            // The OSCQuery/mDNS library may leave foreground threads behind.
            Environment.Exit(exitCode);
            return exitCode;
        }

        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont();
    }
}
