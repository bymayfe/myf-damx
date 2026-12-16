using System;
using System.IO;

namespace DivAcerManagerMax;

/// <summary>Starts the app in the system tray when the user signs in</summary>
public static class Autostart
{
    private static readonly string EntryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "autostart", "damx.desktop");

    public static bool IsEnabled => File.Exists(EntryPath);

    public static void Set(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(EntryPath);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(EntryPath)!);
        File.WriteAllText(EntryPath,
            $"""
             [Desktop Entry]
             Type=Application
             Name=DAMX
             Exec=damx {App.TrayArgument}
             Icon=damx

             """);
    }
}
