using System.Diagnostics;

namespace WinCap.Native;

/// <summary>
/// Lists WinCap under DeskInfo's "Programs" while it runs, when DeskInfo has a Start menu shortcut:
/// <c>DeskInfo.exe --add-program WinCap PID</c> on start and <c>DeskInfo.exe --del-program PID</c> on exit.
/// DeskInfo.exe is the shortcut's target. Without such a shortcut, or on any failure, nothing happens.
/// </summary>
internal static class DeskInfoRegistration
{
    private const string ExeName = "DeskInfo.exe";

    private static string? _exe; // set once the add command was started

    /// <summary>Runs in the background so the shortcut lookup doesn't delay the start.</summary>
    public static void Add() => Task.Run(() =>
    {
        string? exe = FindStartMenuExe();
        if (exe != null && Run(exe, false, "--add-program", "WinCap", Environment.ProcessId.ToString()))
            Volatile.Write(ref _exe, exe);
    });

    /// <summary>Called on exit; waits briefly so the command reaches DeskInfo before this process ends.</summary>
    public static void Remove()
    {
        string? exe = Interlocked.Exchange(ref _exe, null);
        if (exe != null) Run(exe, true, "--del-program", Environment.ProcessId.ToString());
    }

    private static bool Run(string exe, bool wait, params string[] arguments)
    {
        try
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
            foreach (string a in arguments) psi.ArgumentList.Add(a);
            using Process? p = Process.Start(psi);
            if (p == null) return false;
            if (wait) p.WaitForExit(3000);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// The DeskInfo.exe a Start menu shortcut points to, from the user's or the all-users Start menu, subfolders included.
    /// The Startup folder (programs run at sign-in) is not part of the Start menu here.
    /// Shortcuts named like DeskInfo are checked first, so usually only a few are resolved.
    /// </summary>
    internal static string? FindStartMenuExe()
    {
        try
        {
            var shortcuts = new List<string>();
            foreach (var (menu, startup) in new[]
            {
                (Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.Startup),
                (Environment.SpecialFolder.CommonStartMenu, Environment.SpecialFolder.CommonStartup),
            })
            {
                string dir = Environment.GetFolderPath(menu);
                if (dir.Length == 0 || !Directory.Exists(dir)) continue;
                string startupDir = Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(startup));
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
                shortcuts.AddRange(Directory.EnumerateFiles(dir, "*.lnk", options)
                    .Where(f => startupDir.Length == 0 ||
                                !Path.GetDirectoryName(f)!.StartsWith(startupDir, StringComparison.OrdinalIgnoreCase)));
            }

            Type? type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) return null;
            dynamic? shell = Activator.CreateInstance(type);
            if (shell == null) return null;
            try
            {
                var byName = shortcuts.Where(f => Path.GetFileName(f).Contains("DeskInfo", StringComparison.OrdinalIgnoreCase));
                foreach (string lnk in byName.Concat(shortcuts.Except(byName)))
                {
                    string? exe = ExeOf(Target(shell, lnk));
                    if (exe != null) return exe;
                }
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }
        }
        catch
        {
            // no access or a broken shortcut: treat as not registered
        }
        return null;
    }

    private static string? Target(dynamic shell, string lnk)
    {
        try
        {
            return (string)shell.CreateShortcut(lnk).TargetPath;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>The path if it is an existing DeskInfo.exe.</summary>
    internal static string? ExeOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        return Path.GetFileName(path).Equals(ExeName, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
    }
}
