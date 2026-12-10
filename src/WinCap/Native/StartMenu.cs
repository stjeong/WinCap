using System.Runtime.InteropServices;
using System.Text;

namespace WinCap.Native;

/// <summary>Looks up programs registered in the Windows Start menu.</summary>
internal static class StartMenu
{
    /// <summary>The shortcut <c>&lt;name&gt;.lnk</c> in the user's or the common Start menu (any subfolder), if any.</summary>
    public static string? FindShortcut(string name)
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
                string? match = Directory.EnumerateFiles(root, name + ".lnk", options).FirstOrDefault();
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

    /// <summary>The target path of a .lnk file, or null when it has none (e.g. an advertised shortcut).</summary>
    public static string? ResolveShortcut(string lnkPath)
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
