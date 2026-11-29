using System.Runtime.InteropServices;
using static PadFlow.NativeMethods;

namespace PadFlow;

/// <summary>
/// Uses the cursor destination computed by Windows, then replaces that move
/// with an amplified move before Windows applies the original one.
/// </summary>
internal sealed class CursorMovement : IDisposable
{
    private const int WhMouseLl = 14, WmMouseMove = 0x0200;
    private const uint MoveAbsoluteVirtual = 0x0001 | 0x8000 | 0x4000;
    private static readonly IntPtr Marker = new(0x5041464C);
    private delegate IntPtr HookCallback(int code, IntPtr message, IntPtr data);
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseEvent { public POINT Point; public uint MouseData, Flags, Time; public IntPtr ExtraInfo; }
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int id, HookCallback callback, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);

    private readonly HookCallback _callback;
    private readonly Func<double> _gain;
    private IntPtr _hook;
    private bool _active;

    internal CursorMovement(Func<double> gain)
    {
        _gain = gain;
        _callback = OnMouse;
        _hook = SetWindowsHookEx(WhMouseLl, _callback, IntPtr.Zero, 0);
        if (_hook == IntPtr.Zero)
            throw new InvalidOperationException($"Mouse hook failed: {Marshal.GetLastWin32Error()}");
    }

    internal void SetActive(bool active) => _active = active;

    private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
    {
        if (code < 0 || message != new IntPtr(WmMouseMove) || !_active)
            return CallNextHookEx(_hook, code, message, data);

        var movement = Marshal.PtrToStructure<MouseEvent>(data);
        if (movement.ExtraInfo == Marker || !GetCursorPos(out var current))
            return CallNextHookEx(_hook, code, message, data);

        int dx = movement.Point.X - current.X, dy = movement.Point.Y - current.Y;
        double gain = Math.Clamp(_gain(), 1, 5);
        if ((dx == 0 && dy == 0) || (Math.Abs(dx) > 180 || Math.Abs(dy) > 180) || gain <= 1)
            return CallNextHookEx(_hook, code, message, data);

        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(current.X, current.Y)).Bounds;
        int targetX = Math.Clamp(current.X + (int)Math.Round(dx * gain), screen.Left, screen.Right - 1);
        int targetY = Math.Clamp(current.Y + (int)Math.Round(dy * gain), screen.Top, screen.Bottom - 1);
        var virtualScreen = System.Windows.Forms.SystemInformation.VirtualScreen;
        var replacement = new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT
            {
                dx = (int)Math.Round((targetX - virtualScreen.Left) * 65535.0 / Math.Max(1, virtualScreen.Width - 1)),
                dy = (int)Math.Round((targetY - virtualScreen.Top) * 65535.0 / Math.Max(1, virtualScreen.Height - 1)),
                dwFlags = MoveAbsoluteVirtual,
                dwExtraInfo = Marker
            }
        };
        // If injection fails, keep the original move so the pointer never freezes.
        return SendInput(1, [replacement], Marshal.SizeOf<INPUT>()) == 1
            ? new IntPtr(1)
            : CallNextHookEx(_hook, code, message, data);
    }

    public void Dispose()
    {
        SetActive(false);
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        GC.KeepAlive(_callback);
    }
}
