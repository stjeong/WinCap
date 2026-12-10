using System.Runtime.InteropServices;

namespace WinCap.Capture;

/// <summary>
/// Global Esc detection through a WH_KEYBOARD_LL hook, for capture steps that may not have
/// keyboard focus (the countdown never has it; the selection overlay may not get it when the
/// capture was started by a time delay while another program was in the foreground).
/// </summary>
/// <remarks>
/// Create it on a UI thread: the hook is called on the installing thread while it pumps messages,
/// so <see cref="Pressed"/> is raised there. Esc is passed on to the other programs, not swallowed.
/// An Esc that is already held down when the hook is installed is ignored until it is released.
/// </remarks>
internal sealed class EscapeKeyHook : IDisposable
{
    private const int VK_ESCAPE = 0x1B;
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private readonly LowLevelKeyboardProc _proc; // keep the delegate alive while hooked
    private IntPtr _hook;
    private bool _heldAtStart;

    /// <summary>Raised on a new Esc key-down.</summary>
    public event EventHandler? Pressed;

    /// <summary>True once Esc has been pressed after the hook was installed.</summary>
    public bool WasPressed { get; private set; }

    public EscapeKeyHook()
    {
        _heldAtStart = (GetAsyncKeyState(VK_ESCAPE) & 0x8000) != 0;
        _proc = HookProc;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && Marshal.ReadInt32(lParam) == VK_ESCAPE) // KBDLLHOOKSTRUCT.vkCode
        {
            int msg = wParam.ToInt32();
            if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                if (!_heldAtStart && !WasPressed)
                {
                    WasPressed = true;
                    // Run the handler after the hook returns: hooks must return quickly.
                    var sync = SynchronizationContext.Current;
                    if (sync != null)
                        sync.Post(_ => Pressed?.Invoke(this, EventArgs.Empty), null);
                    else
                        Pressed?.Invoke(this, EventArgs.Empty);
                }
            }
            else if (msg is WM_KEYUP or WM_SYSKEYUP)
            {
                _heldAtStart = false;
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
