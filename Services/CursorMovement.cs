using System.Runtime.InteropServices;
using static PadFlow.NativeMethods;

namespace PadFlow;

/// <summary>Observes Windows' final cursor coordinates after touchpad pointer processing.</summary>
internal sealed class CursorMovement : IDisposable
{
    private const int WhMouseLl = 14, WmMouseMove = 0x0200;
    private delegate IntPtr HookCallback(int code, IntPtr message, IntPtr data);
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseEvent { public POINT Point; public uint MouseData, Flags, Time; public UIntPtr ExtraInfo; }
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int id, HookCallback callback, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);

    private readonly HookCallback _callback;
    private readonly Func<double> _gain;
    private IntPtr _hook;
    private POINT _previous;
    private POINT? _ownMove;
    private double _fractionX, _fractionY;
    private bool _active;

    internal CursorMovement(Func<double> gain)
    {
        _gain = gain;
        _callback = OnMouse;
        _hook = SetWindowsHookEx(WhMouseLl, _callback, IntPtr.Zero, 0);
        if (_hook == IntPtr.Zero)
            throw new InvalidOperationException($"Mouse hook failed: {Marshal.GetLastWin32Error()}");
    }

    internal void SetActive(bool active)
    {
        if (_active == active) return;
        _active = active;
        _ownMove = null;
        _fractionX = _fractionY = 0;
        if (active) GetCursorPos(out _previous);
    }

    private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && message == new IntPtr(WmMouseMove) && _active)
        {
            var point = Marshal.PtrToStructure<MouseEvent>(data).Point;
            if (_ownMove is POINT own && own.X == point.X && own.Y == point.Y)
            {
                _ownMove = null;
                return CallNextHookEx(_hook, code, message, data);
            }
            _ownMove = null;
            int dx = point.X - _previous.X, dy = point.Y - _previous.Y;
            _previous = point;
            if (Math.Abs(dx) <= 180 && Math.Abs(dy) <= 180 && (dx != 0 || dy != 0))
            {
                double gain = Math.Clamp(_gain() - 1, 0, 4);
                _fractionX += dx * gain;
                _fractionY += dy * gain;
                int extraX = (int)Math.Truncate(_fractionX), extraY = (int)Math.Truncate(_fractionY);
                _fractionX -= extraX;
                _fractionY -= extraY;
                if (extraX != 0 || extraY != 0)
                {
                    var area = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(point.X, point.Y)).Bounds;
                    int x = Math.Clamp(point.X + extraX, area.Left, area.Right - 1);
                    int y = Math.Clamp(point.Y + extraY, area.Top, area.Bottom - 1);
                    _ownMove = new POINT { X = x, Y = y };
                    _previous = _ownMove.Value;
                    if (!SetCursorPos(x, y)) _ownMove = null;
                }
            }
        }
        return CallNextHookEx(_hook, code, message, data);
    }

    public void Dispose()
    {
        SetActive(false);
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        GC.KeepAlive(_callback);
    }
}
