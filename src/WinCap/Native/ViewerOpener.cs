using System.Diagnostics;

namespace WinCap.Native;

/// <summary>
/// Opens a captured file for viewing. When MyPlayer is registered in the Start menu the file is
/// opened with it; otherwise images open in MS Paint and other files (videos) in their default app.
/// </summary>
internal static class ViewerOpener
{
    private const string MyPlayerName = "MyPlayer";

    private static readonly string[] PaintExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff"];

    /// <summary>The viewer that <see cref="Open"/> uses for <paramref name="filePath"/>, for tooltips.</summary>
    public static string ViewerName(string? filePath)
    {
        if (StartMenu.FindShortcut(MyPlayerName) != null)
            return MyPlayerName;
        return filePath == null || IsImage(filePath) ? "Paint" : "the default app";
    }

    /// <summary>Opens <paramref name="filePath"/>. Throws when no program could be started.</summary>
    public static void Open(string filePath)
    {
        if (TryOpenWithMyPlayer(filePath))
            return;

        var psi = IsImage(filePath)
            ? new ProcessStartInfo("mspaint.exe") { ArgumentList = { filePath }, UseShellExecute = true }
            : new ProcessStartInfo(filePath) { UseShellExecute = true };
        Process.Start(psi)?.Dispose();
    }

    private static bool IsImage(string filePath) =>
        PaintExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase);

    private static bool TryOpenWithMyPlayer(string filePath)
    {
        string? shortcut = StartMenu.FindShortcut(MyPlayerName);
        if (shortcut == null)
            return false;

        try
        {
            string? exe = StartMenu.ResolveShortcut(shortcut);
            ProcessStartInfo psi = exe != null && File.Exists(exe)
                ? new ProcessStartInfo(exe) { ArgumentList = { filePath }, WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false }
                // No resolvable target: let the shell start the shortcut itself with the file as its argument.
                : new ProcessStartInfo(shortcut) { Arguments = $"\"{filePath}\"", UseShellExecute = true };
            Process.Start(psi)?.Dispose();
            return true;
        }
        catch
        {
            return false; // fall back to Paint / the default app
        }
    }
}
