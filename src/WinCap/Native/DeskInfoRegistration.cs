using System.Diagnostics;
using Microsoft.Win32;

namespace WinCap.Native;

/// <summary>
/// Lists WinCap under DeskInfo's "Programs" while it runs, when DeskInfo is one of the Windows startup programs:
/// <c>DeskInfo.exe --add-program WinCap PID</c> on start and <c>DeskInfo.exe --del-program PID</c> on exit.
/// DeskInfo.exe is the one the startup entry runs. Without such an entry, or on any failure, nothing happens.
/// </summary>
internal static class DeskInfoRegistration
{
    private const string ExeName = "DeskInfo.exe";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    private static string? _exe; // set once the add command was started

    /// <summary>Runs in the background so a slow registry or shortcut lookup doesn't delay the start.</summary>
    public static void Add() => Task.Run(() =>
    {
        string? exe = FindStartupExe();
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
    /// The DeskInfo.exe of an enabled startup entry: a Run value (current user or machine)
    /// or a shortcut in a Startup folder. Entries turned off in Task Manager's Startup apps are skipped.
    /// </summary>
    internal static string? FindStartupExe()
    {
        try
        {
            foreach (var (hive, view) in new[]
            {
                (RegistryHive.CurrentUser, RegistryView.Default),
                (RegistryHive.LocalMachine, RegistryView.Registry64),
                (RegistryHive.LocalMachine, RegistryView.Registry32),
            })
            {
                using RegistryKey root = RegistryKey.OpenBaseKey(hive, view);
                using RegistryKey? run = root.OpenSubKey(RunKey);
                if (run == null) continue;
                foreach (string name in run.GetValueNames())
                {
                    string? exe = ExeOf(run.GetValue(name) as string);
                    if (exe != null && IsEnabled(root, view == RegistryView.Registry32 ? "Run32" : "Run", name)) return exe;
                }
            }

            foreach (var (folder, hive) in new[]
            {
                (Environment.SpecialFolder.Startup, RegistryHive.CurrentUser),
                (Environment.SpecialFolder.CommonStartup, RegistryHive.LocalMachine),
            })
            {
                string dir = Environment.GetFolderPath(folder);
                if (dir.Length == 0 || !Directory.Exists(dir)) continue;
                using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    string? exe = Path.GetExtension(file).Equals(".lnk", StringComparison.OrdinalIgnoreCase)
                        ? ExeOf(ShortcutTarget(file))
                        : ExeOf(file);
                    if (exe != null && IsEnabled(root, "StartupFolder", Path.GetFileName(file))) return exe;
                }
            }
        }
        catch
        {
            // no access or a broken entry: treat as not registered
        }
        return null;
    }

    /// <summary>The DeskInfo.exe path at the start of a command line, if the file exists.</summary>
    internal static string? ExeOf(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        command = Environment.ExpandEnvironmentVariables(command.Trim());
        string path;
        if (command.StartsWith('"'))
        {
            int end = command.IndexOf('"', 1);
            path = end > 0 ? command[1..end] : command[1..];
        }
        else
        {
            int end = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            path = end >= 0 ? command[..(end + 4)] : command;
        }
        return Path.GetFileName(path).Equals(ExeName, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
    }

    /// <summary>
    /// Task Manager keeps the on/off state in StartupApproved: an odd first byte means turned off.
    /// No value means on.
    /// </summary>
    private static bool IsEnabled(RegistryKey root, string approvedSubKey, string name)
    {
        using RegistryKey? key = root.OpenSubKey(ApprovedKey + approvedSubKey);
        return key?.GetValue(name) is not byte[] { Length: > 0 } state || (state[0] & 1) == 0;
    }

    private static string? ShortcutTarget(string lnk)
    {
        Type? type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null) return null;
        dynamic? shell = Activator.CreateInstance(type);
        if (shell == null) return null;
        try
        {
            dynamic link = shell.CreateShortcut(lnk);
            return (string)link.TargetPath;
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }
}
