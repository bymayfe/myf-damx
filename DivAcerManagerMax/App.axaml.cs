using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace DivAcerManagerMax;

public class App : Application
{
    public const string TrayArgument = "--tray";

    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private TrayIcon? _tray;
    private MainWindow? _window;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);

        var accentColor = Color.Parse("#1B89D8");
        Application.Current.Resources["SystemAccentColor"] = accentColor;
        Application.Current.Resources["SystemAccentBrush"] = new SolidColorBrush(accentColor);

    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.Exit += (_, _) => SingleInstance.Stop();
            SingleInstance.Listen(() => Dispatcher.UIThread.Post(ShowWindow));

            var startInTray = desktop.Args?.Contains(TrayArgument) == true;
            if (startInTray || Autostart.IsEnabled) ShowTrayIcon(true);
            if (!startInTray) ShowWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>While the tray icon is visible, closing the window leaves the app running</summary>
    public void ShowTrayIcon(bool visible)
    {
        if (_tray == null && visible)
        {
            var open = new NativeMenuItem("Open DAMX");
            open.Click += (_, _) => ShowWindow();
            var quit = new NativeMenuItem("Quit");
            quit.Click += (_, _) => _desktop?.Shutdown();
            _tray = new TrayIcon
            {
                Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://DivAcerManagerMax/iconTransparent.png"))),
                ToolTipText = "DAMX",
                Menu = new NativeMenu { Items = { open, quit } }
            };
            _tray.Clicked += (_, _) => ShowWindow();
            TrayIcon.SetIcons(this, [_tray]);
        }

        if (_tray != null) _tray.IsVisible = visible;
    }

    private void ShowWindow()
    {
        if (_window == null)
        {
            // Closed for real instead of hidden, so nothing is polled while the app sits in the tray
            _window = new MainWindow();
            _window.Closed += (_, _) =>
            {
                _window = null;
                if (_tray?.IsVisible != true) _desktop?.Shutdown();
            };
        }

        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }
}
