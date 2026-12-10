using System.Diagnostics;

namespace WinCap.Native;

/// <summary>
/// Opens folders for the user. When TinyExplorer is registered in the Start menu the folder is
/// opened with it (<c>texp &lt;folder&gt;</c>); otherwise Windows Explorer is used.
/// </summary>
internal static class FolderOpener
{
    private const string TinyExplorerName = "TinyExplorer";
    private const string TinyExplorerCommand = "texp";

    /// <summary>Opens <paramref name="folder"/>.</summary>
    public static void OpenFolder(string folder)
    {
        if (TryOpenWithTinyExplorer(folder))
            return;
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    /// <summary>Shows <paramref name="filePath"/> in its folder (TinyExplorer opens the folder).</summary>
    public static void ShowFile(string filePath)
    {
        string? folder = Path.GetDirectoryName(filePath);
        if (folder != null && TryOpenWithTinyExplorer(folder))
            return;
        Process.Start("explorer.exe", $"/select,\"{filePath}\"");
    }

    private static bool TryOpenWithTinyExplorer(string folder)
    {
        string? shortcut = StartMenu.FindShortcut(TinyExplorerName);
        if (shortcut == null)
            return false;

        try
        {
            // Preferred: the "texp" command, as the user would type it.
            string? texp = FindOnPath(TinyExplorerCommand);
            if (texp != null)
            {
                bool isScript = texp.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)
                    || texp.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase);
                var psi = isScript
                    ? new ProcessStartInfo("cmd.exe", $"/c \"\"{texp}\" \"{folder}\"\"")
                    : new ProcessStartInfo(texp) { ArgumentList = { folder } };
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi)?.Dispose();
                return true;
            }

            // No "texp" on PATH: start the program the Start menu shortcut points to, the way texp does.
            string? exe = StartMenu.ResolveShortcut(shortcut);
            if (exe == null || !File.Exists(exe))
                return false;
            Process.Start(new ProcessStartInfo(exe) { ArgumentList = { "--add", folder }, UseShellExecute = false })?.Dispose();
            return true;
        }
        catch
        {
            return false; // fall back to Explorer
        }
    }

    private static string? FindOnPath(string command)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
            return null;
        string[] extensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD")
            .Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var dir in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var ext in extensions)
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim().Trim('"'), command + ext);
                    if (File.Exists(candidate))
                        return candidate;
                }
                catch
                {
                    // invalid PATH entry
                }
            }
        }
        return null;
    }
}
