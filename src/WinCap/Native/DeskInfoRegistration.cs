using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace WinCap.Native;

/// <summary>
/// Lists WinCap under DeskInfo's "Programs" while it runs, by sending WM_COPYDATA to the DeskInfo window
/// (D:\Tools\DeskInfo, MainForm.CopyData.cs). The window handle comes in the lParam of DeskInfo's
/// WM_USER_SET_CURRENT_THEME, its answer to the WM_USER_GET_CURRENT_THEME that WinCap broadcasts on start.
/// </summary>
internal static class DeskInfoRegistration
{
    // COPYDATASTRUCT.dwData values defined by DeskInfo; lpData is UTF-8 JSON.
    private const int CMD_ADD_PROGRAM = 1; // { "name": "WinCap", "pid": PID }
    private const int CMD_DEL_PROGRAM = 2; // { "pid": PID }

    private const int WM_COPYDATA = 0x004A;
    private const uint SMTO_ABORTIFHUNG = 0x0002;
    private const uint TimeoutMs = 2000;

    /// <summary>The DeskInfo window WinCap is listed in, or zero.</summary>
    private static IntPtr _addedTo;

    /// <summary>Lists WinCap in the DeskInfo window <paramref name="deskInfo"/>, unless it already is.</summary>
    public static void Add(IntPtr deskInfo, IntPtr sender)
    {
        if (deskInfo == IntPtr.Zero || deskInfo == _addedTo) return;
        if (Send(deskInfo, sender, CMD_ADD_PROGRAM, new { name = "WinCap", pid = Environment.ProcessId }))
            _addedTo = deskInfo;
    }

    /// <summary>Called on exit: removes WinCap from the DeskInfo window it was listed in.</summary>
    public static void Remove(IntPtr sender)
    {
        IntPtr deskInfo = _addedTo;
        _addedTo = IntPtr.Zero;
        if (deskInfo != IntPtr.Zero && IsWindow(deskInfo))
            Send(deskInfo, sender, CMD_DEL_PROGRAM, new { pid = Environment.ProcessId });
    }

    /// <summary>True when DeskInfo answered 1 (done).</summary>
    private static bool Send(IntPtr deskInfo, IntPtr sender, int command, object payload)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(payload);
        IntPtr buffer = Marshal.AllocHGlobal(json.Length);
        try
        {
            Marshal.Copy(json, 0, buffer, json.Length);
            var data = new COPYDATASTRUCT { dwData = command, cbData = json.Length, lpData = buffer };
            // Sent, not posted: the data is only valid during the call. The timeout keeps a hung DeskInfo from blocking WinCap.
            IntPtr ok = SendMessageTimeout(deskInfo, WM_COPYDATA, sender, ref data, SMTO_ABORTIFHUNG, TimeoutMs, out IntPtr result);
            return ok != IntPtr.Zero && result == 1;
        }
        catch
        {
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COPYDATASTRUCT
    {
        public IntPtr dwData;
        public int cbData;
        public IntPtr lpData;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, ref COPYDATASTRUCT lParam,
        uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);
}
