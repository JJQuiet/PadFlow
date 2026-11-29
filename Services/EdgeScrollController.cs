using System.Diagnostics;
using System.Runtime.InteropServices;
using static PadFlow.NativeMethods;

namespace PadFlow;

public sealed class EdgeScrollController : IDisposable
{
    private enum State { Idle, EdgeContact, Scrolling, Pointer, Pending, Gliding }

    private readonly AppSettings _settings;
    private State _state = State.Idle;
    private int _trackedContactId = -1;
    private bool _cursorLocked;
    private ScrollTarget? _target;
    private ScrollTarget? _inertiaTarget;
    private double _lastNormY;
    private double _lastNormX;
    private bool _nativeUntilLift;
    private double _glideRemainderX, _glideRemainderY;

    private double _accumulator;             // fractional scroll units carried between HID events

    // Inertia state — _velocity and _inertiaAccumulator are guarded by _inertiaLock.

    private readonly object _inertiaLock = new();
    private double _velocity;
    private double _inertiaAccumulator;

    private System.Timers.Timer? _inertiaTimer;
    private long _inertiaStartedAt; // Stopwatch.GetTimestamp() captured in BeginInertia

    // Velocity ring buffer — HID callback thread only, no lock needed.
    // Holds (timestamp, wheel-units) for the last 100 ms of gesture motion.
    private readonly Queue<(long Ts, double WheelUnits)> _velocityBuffer = new();
    private static readonly long VelocityWindowTicks = Stopwatch.Frequency / 10; // 100 ms

    private const double InertiaTickScale     = 2.0; // approx HID events per 16 ms timer tick
    private const double InertiaStopThreshold = 2.0; // |velocity| below which inertia stops

    // Strength 1–10 maps to per-tick decay factor:
    //   1 → 0.92  (~590 ms to 5% of launch velocity)
    //   5 → 0.951 (~1090 ms)
    //  10 → 0.99  (~4760 ms)
    private double InertiaDecay => 0.92 + (_settings.InertiaStrength - 1) / 9.0 * 0.07;

    // Milliseconds elapsed since inertia last started. HID callback thread only.
    private double InertiaGraceElapsedMs() =>
        (double)(Stopwatch.GetTimestamp() - _inertiaStartedAt) / Stopwatch.Frequency * 1000.0;

    public EdgeScrollController(AppSettings settings)
    {
        settings.EnsureZoneMap();
        _settings = settings;
    }

    public void OnContacts(List<TouchContact> contacts, int reportedCount, string device = "", bool supportsShape = false)
    {
        if (_settings.EditingMap)
        {
            if (_state != State.Idle) ExitScroll();
            StopInertia();
            return;
        }

        var activeContacts = contacts.Where(c => c.TipDown).ToList();
        int fingerCount = reportedCount > 0 ? reportedCount : activeContacts.Count;



        if (fingerCount > 1 || activeContacts.Count > 1)
        {
            _nativeUntilLift = true;
            if (_state != State.Idle) ExitScroll();
            // Touchpads emit phantom multi-touch reports within ~20 ms of a finger lifting.
            // Skip StopInertia for 50 ms so these artifacts don't cancel freshly-started inertia.
            if (InertiaGraceElapsedMs() >= 50) StopInertia();
            return;
        }

        if (activeContacts.Count == 0)
        {
            if (reportedCount <= 0) _nativeUntilLift = false;
            if (_state != State.Idle) ExitScroll();
            return;
        }

        if (_nativeUntilLift) return;
        var contact = activeContacts.FirstOrDefault();
        if (contact == default) { if (_state != State.Idle) ExitScroll(); return; }

        switch (_state)
        {
            case State.Idle:
                BeginStroke(contact);
                break;

            case State.EdgeContact:
            case State.Pointer:
            case State.Scrolling:
            case State.Pending:
            case State.Gliding:
                if (contact.ContactId != _trackedContactId)
                {
                    ExitScroll();
                    BeginStroke(contact);
                    return;
                }
                if (_state == State.Pending) ChooseGesture(contact);
                else if (_state == State.Gliding) ContinueGlide(contact);
                else if (_state != State.Pointer) ContinueScroll(contact);
                break;
        }
    }

    private void BeginStroke(TouchContact contact)
    {
        StopInertia();
        _trackedContactId = contact.ContactId;
        _lastNormX = contact.NormX;
        _lastNormY = contact.NormY;
        _state = State.Pending;
    }

    private void ChooseGesture(TouchContact contact)
    {
        double dx = (contact.NormX - _lastNormX) * contact.WidthToHeight;
        double dy = contact.NormY - _lastNormY;
        if (dx * dx + dy * dy < 0.012 * 0.012) return;

        _lastNormX = contact.NormX;
        _lastNormY = contact.NormY;
        var action = GestureAngles.Classify(dx, dy, _settings.DirectionMap, _settings.AngleDegrees, _settings.GlideAngleDegrees);
        if (action == GestureAction.Scroll)
        {
            _target = ScrollTarget.AtCursor(_settings.PointerTopHeight, _settings.PointerBottomHeight);
            if (_target != null)
            {
                _accumulator = 0;
                _velocityBuffer.Clear();
                _state = State.EdgeContact;
                return;
            }
        }
        if (action == GestureAction.Glide)
        {
            _glideRemainderX = _glideRemainderY = 0;
            _state = State.Gliding;
            return;
        }
        _state = State.Pointer;
    }

    private void ContinueGlide(TouchContact contact)
    {
        double dx = contact.NormX - _lastNormX, dy = contact.NormY - _lastNormY;
        _lastNormX = contact.NormX;
        _lastNormY = contact.NormY;
        if (Math.Abs(dx) > 0.06 || Math.Abs(dy) > 0.06) return; // discontinuity
        if (!GetCursorPos(out var point)) return;
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(point.X, point.Y)).Bounds;
        // Scale both axes with screen width, as Windows touchpad coordinates use pad width.
        double distance = Math.Clamp(_settings.GlideGain - 1, 0, 7);
        _glideRemainderX += dx * screen.Width * distance;
        _glideRemainderY += dy * screen.Width * distance;
        int extraX = (int)Math.Truncate(_glideRemainderX), extraY = (int)Math.Truncate(_glideRemainderY);
        _glideRemainderX -= extraX;
        _glideRemainderY -= extraY;
        int x = Math.Clamp(point.X + extraX, screen.Left, screen.Right - 1);
        int y = Math.Clamp(point.Y + extraY, screen.Top, screen.Bottom - 1);
        if (x != point.X || y != point.Y) SetCursorPos(x, y);
    }

    private void ContinueScroll(TouchContact contact)
    {
        double delta = _lastNormY - contact.NormY;

        _lastNormY = contact.NormY;
        _lastNormX = contact.NormX;

        if (_target == null || !_target.ContainsCursor())
        {
            if (_cursorLocked) UnlockCursor();
            _cursorLocked = false;
            _state = State.Pointer;
            return;
        }

        long now = Stopwatch.GetTimestamp();
        // Stationary reports must age out movement and lower the release velocity.
        if (Math.Abs(delta) < 0.0005)
        {
            if (_state == State.Scrolling)
            {
                _velocityBuffer.Enqueue((now, 0));
                TrimVelocityBuffer(now);
            }
            return;
        }

        if (_state == State.EdgeContact)
        {

            if (_settings.LockCursorDuringScroll) _cursorLocked = LockCursor();
        }
        _state = State.Scrolling;

        double speed = _settings.VerticalScrollSpeedMultiplier;
        double scaled = delta * 2000.0 * speed;
        _accumulator += scaled;

        _velocityBuffer.Enqueue((now, scaled));
        TrimVelocityBuffer(now);

        int amount = (int)_accumulator;
        if (amount == 0) return;
        _accumulator -= amount;

        if (_settings.InvertVerticalScroll) amount = -amount;

        SendScrollEvent(amount);
    }

    private void TrimVelocityBuffer(long now)
    {
        while (_velocityBuffer.Count > 0 && now - _velocityBuffer.Peek().Ts > VelocityWindowTicks)
            _velocityBuffer.Dequeue();
    }

    private double CalculateLaunchVelocity(long now)
    {
        // Some touchpads send no reports while held still; also expire samples at lift.
        TrimVelocityBuffer(now);
        if (_velocityBuffer.Count == 0) return 0;
        double sum = 0;
        foreach (var (_, wheelUnits) in _velocityBuffer) sum += wheelUnits;
        return sum / _velocityBuffer.Count;
    }

    private void ExitScroll()
    {
        bool wasScrolling = _state == State.Scrolling;
        _state            = State.Idle;
        _trackedContactId = -1;
        _accumulator      = 0;
        if (_cursorLocked) UnlockCursor();
        _cursorLocked = false;

        double launchVelocity = CalculateLaunchVelocity(Stopwatch.GetTimestamp());

        if (wasScrolling && _target != null && _settings.InertiaEnabled && Math.Abs(launchVelocity) >= InertiaStopThreshold)
            BeginInertia(launchVelocity, _target);
        else
            lock (_inertiaLock) { _velocity = 0; _inertiaAccumulator = 0; }
        _target = null;
    }

    private void BeginInertia(double launchVelocity, ScrollTarget target)
    {
        _inertiaStartedAt = Stopwatch.GetTimestamp();
        lock (_inertiaLock)
        {
            _inertiaTimer?.Dispose();
            _velocity = launchVelocity;
            _inertiaAccumulator = 0;
            _inertiaTarget = target;
            _inertiaTimer = new System.Timers.Timer(16) { AutoReset = true };
            _inertiaTimer.Elapsed += OnInertiaTimerElapsed;
            _inertiaTimer.Start();
        }
    }

    private void StopInertia()
    {
        lock (_inertiaLock)
        {
            _inertiaTimer?.Dispose();
            _inertiaTimer = null;
            _inertiaTarget = null;
            _velocity = 0;
            _inertiaAccumulator = 0;
        }
        _velocityBuffer.Clear();
    }

    private void OnInertiaTimerElapsed(object? sender, System.Timers.ElapsedEventArgs e)
    {
        lock (_inertiaLock)
        {
            if (sender != _inertiaTimer || _inertiaTimer == null) return;
            _velocity *= InertiaDecay;
            if (Math.Abs(_velocity) < InertiaStopThreshold || _inertiaTarget?.ContainsCursor() != true)
            {
                _velocity = 0;
                _inertiaTimer.Dispose();
                _inertiaTimer = null;
                _inertiaTarget = null;
                return;
            }

            _inertiaAccumulator += _velocity * InertiaTickScale;
            int amount = (int)_inertiaAccumulator;
            if (amount == 0) return;
            _inertiaAccumulator -= amount;

            if (_settings.InvertVerticalScroll)
                amount = -amount;
            SendScrollEvent(amount);
        }
    }

    private static void SendScrollEvent(int wheelAmount)
    {
        var input = new INPUT
        {
            type = INPUT_MOUSE,
            mi   = new MOUSEINPUT
            {
                mouseData = (uint)wheelAmount,
                dwFlags   = MOUSEEVENTF_WHEEL,
            }
        };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    private static bool LockCursor()
    {
        if (!GetCursorPos(out var pt)) return false;
        var rect = new RECT { Left = pt.X, Top = pt.Y, Right = pt.X + 1, Bottom = pt.Y + 1 };
        return ClipCursor(ref rect);
    }

    private static void UnlockCursor() => ClipCursor(IntPtr.Zero);

    public void Dispose()
    {
        if (_cursorLocked) UnlockCursor();
        StopInertia();
    }
}
