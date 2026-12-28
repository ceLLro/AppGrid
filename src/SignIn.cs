using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

static class SignIn
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "App Grid";
    public const string Argument = "--startup";
    static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    public static readonly string Helper = Path.Combine(Folder, "Grid Shortcut.exe");
    static readonly string Command = StartupCommand(Path.Combine(Folder, "App Grid.exe"));

    internal static string StartupCommand(string path)
    {
        return "\"" + path + "\" " + Argument;
    }

    public static bool Enabled
    {
        get
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Run))
                return key != null && string.Equals(key.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Set(bool enabled)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(Run))
        {
            object existing = key.GetValue(Name);
            if (existing != null && !string.Equals(existing as string, Command, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Another copy of App Grid already has a startup entry.");
            if (enabled)
            {
                if (Command.Length > 260) throw new IOException("The App Grid path is too long for Windows startup.");
                key.SetValue(Name, Command, RegistryValueKind.String);
            }
            else if (existing != null) key.DeleteValue(Name, false);
        }
    }

    public static void RestoreShortcut()
    {
        if (!ShortcutBinding.Read().Enabled || !File.Exists(Helper)) return;
        EventWaitHandle running;
        if (EventWaitHandle.TryOpenExisting(ShortcutBinding.Prefix + "Stop", out running))
        {
            running.Dispose();
            return;
        }
        using (Process.Start(new ProcessStartInfo(Helper, "--restore")
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Folder
        })) { }
    }
}
