using Microsoft.Win32;
using System.Diagnostics;

namespace DesktopIconKeeper;

internal static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DesktopIconKeeper";
    private const string DesktopBackgroundMenuKey = @"Software\Classes\Directory\Background\shell\DesktopIconKeeper";
    private const string DesktopMenuLabel = "Custom Arrange Desktop Icons";

    public static void EnsureRegistered()
    {
        string executablePath = Environment.ProcessPath ?? Application.ExecutablePath;
        string command = $"\"{executablePath}\"";

        using RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (!string.Equals(runKey.GetValue(ValueName) as string, command, StringComparison.OrdinalIgnoreCase))
        {
            runKey.SetValue(ValueName, command, RegistryValueKind.String);
        }

        RegisterDesktopContextMenu(executablePath);
    }

    private static void RegisterDesktopContextMenu(string executablePath)
    {
        using RegistryKey menuKey = Registry.CurrentUser.CreateSubKey(DesktopBackgroundMenuKey);
        menuKey.SetValue("MUIVerb", DesktopMenuLabel, RegistryValueKind.String);
        menuKey.SetValue("Icon", executablePath, RegistryValueKind.String);
        menuKey.SetValue("Position", "Top", RegistryValueKind.String);

        using RegistryKey commandKey = menuKey.CreateSubKey("command");
        commandKey.SetValue(null, $"\"{executablePath}\" --organize-once", RegistryValueKind.String);
    }

    public static string CurrentBootId()
    {
        using Process currentProcess = Process.GetCurrentProcess();
        TimeSpan uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        DateTime bootTime = DateTime.UtcNow - uptime;
        return new DateTime(bootTime.Year, bootTime.Month, bootTime.Day, bootTime.Hour, bootTime.Minute, 0, DateTimeKind.Utc)
            .ToString("O");
    }
}
