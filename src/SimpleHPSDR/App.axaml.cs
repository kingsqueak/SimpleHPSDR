using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using SimpleHPSDR.Controls;
using SimpleHPSDR.Platform;
using SimpleHPSDR.ViewModels;
using SimpleHPSDR.Views;

namespace SimpleHPSDR;

public partial class App : Application
{
    private PosixSignalRegistration[] _signals = [];

    /// <summary>The program's version, without the build hash.</summary>
    public static string Version { get; } =
        (typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "")
        .Split('+')[0];

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        // The name in the macOS menu bar.
        Name = $"SimpleHPSDR {Version}";
    }

    private void OnAbout(object? sender, EventArgs e) =>
        ((ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow)?.ShowAbout();

    /// <summary>System, Dark or Light. System follows the OS as it changes.</summary>
    public static void ApplyTheme(string theme)
    {
        if (Current is { } app)
            app.RequestedThemeVariant = theme switch
            {
                "Dark" => ThemeVariant.Dark,
                "Light" => ThemeVariant.Light,
                _ => ThemeVariant.Default,
            };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Development aid: the guide alone, with no engine or radio.
            if (Environment.GetEnvironmentVariable("SIMPLEHPSDR_GUIDE_ONLY") != null)
            {
                var guide = new StationGuideViewModel(Settings.Load(), _ => { });
                guide.Start();
                desktop.MainWindow = new StationGuideWindow { DataContext = guide };
                base.OnFrameworkInitializationCompleted();
                return;
            }
            MacActivity.Begin("Live radio audio and display");
            SliderWheel.Enable();
            PopupTimeout.Enable();
            ScreenFit.Enable();
            LongPress.Enable();
            TouchWindows.Enable();
            var vm = new MainViewModel();
            ApplyTheme(vm.Theme);
            var main = new MainWindow { DataContext = vm };
            LayoutMode.Watch(main, vm.AppSettings);
            desktop.MainWindow = main;
            SingleInstance.Listen(main);
            desktop.Exit += (_, _) => vm.Dispose();
            // Release the radio and stop the engine on kill/Ctrl-C too. The normal
            // shutdown runs on the UI thread: disposing from the signal thread
            // pulled the engine client out from under the still-running UI, which
            // threw and aborted the app before the engine was stopped.
            _signals =
            [
                PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx => ShutdownOnSignal(ctx, desktop, vm)),
                PosixSignalRegistration.Create(PosixSignal.SIGINT, ctx => ShutdownOnSignal(ctx, desktop, vm)),
            ];
            // Registered only once the main window exists, so a failed start still
            // ends the app as before. After that, one throwing async void handler
            // is logged instead of ending the session.
            Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) => OnUiUnhandledException(vm, e);
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static string? _lastUiError;
    private static long _lastUiErrorAt;

    private static void OnUiUnhandledException(MainViewModel vm, Avalonia.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        // A crash used to drop the radio and with it the key. Now that the app
        // carries on, a handler that threw part-way through may have left it keyed.
        try { vm.UnkeyAfterUiError(); } catch (Exception) { }
        System.Diagnostics.Trace.WriteLine($"Unhandled UI exception: {e.Exception}");
        try
        {
            // One that repeats on every timer tick would otherwise fill the disk.
            string text = e.Exception.ToString();
            long now = Environment.TickCount64;
            if (text == _lastUiError && now - _lastUiErrorAt < 10_000) return;
            (_lastUiError, _lastUiErrorAt) = (text, now);
            string path = Path.Combine(Engine.EngineHost.DataDir, "ui-errors.log");
            if (new FileInfo(path) is { Exists: true, Length: > 1_000_000 }) return;
            File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
        }
        catch (Exception) { }
    }

    private static int _signalled;

    /// <summary>Close the app the normal way (its Exit runs vm.Dispose on the UI
    /// thread). If the UI doesn't get there in time, release the radio from here.</summary>
    private static void ShutdownOnSignal(PosixSignalContext ctx, IClassicDesktopStyleApplicationLifetime desktop,
        MainViewModel vm)
    {
        ctx.Cancel = true;   // we exit ourselves, once the radio is released
        if (Interlocked.Exchange(ref _signalled, 1) == 1) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => desktop.Shutdown());
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(20));   // the engine may take up to 12 s to stop
            try { vm.Dispose(); } catch (Exception) { }
            Environment.Exit(0);
        });
    }
}
