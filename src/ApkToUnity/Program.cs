using Avalonia;
using ApkToUnity.Services;
using System;

namespace ApkToUnity;

internal sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ErrorReporter.ReportFatal(e.ExceptionObject as Exception ?? new Exception("Unknown fatal exception."), "Unhandled application exception");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            ErrorReporter.ReportFatal(e.Exception, "Unobserved background task exception");
            e.SetObserved();
        };
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();
}