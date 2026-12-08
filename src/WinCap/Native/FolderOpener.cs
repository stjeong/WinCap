using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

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
        string? shortcut = FindStartMenuShortcut();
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
            string? exe = ResolveShortcut(shortcut);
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

    /// <summary>The TinyExplorer shortcut in the user's or the common Start menu, if any.</summary>
    private static string? FindStartMenuShortcut()
    {
        foreach (var root in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                     Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                 })
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                continue;
            try
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
                string? match = Directory.EnumerateFiles(root, TinyExplorerName + ".lnk", options).FirstOrDefault();
                if (match != null)
                    return match;
            }
            catch
            {
                // unreadable Start menu folder: try the next one
            }
        }
        return null;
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

    private static string? ResolveShortcut(string lnkPath)
    {
        object? link = null;
        try
        {
            link = new ShellLink();
            ((IPersistFile)link).Load(lnkPath, 0);
            var sb = new StringBuilder(1024);
            ((IShellLinkW)link).GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
            return sb.Length > 0 ? sb.ToString() : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (link != null)
                Marshal.ReleaseComObject(link);
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
    }
}
