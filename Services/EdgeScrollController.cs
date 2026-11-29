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
    private bool _directionConfirmed;
    private string? _presetMap;
    private (int Scroll, int Glide)? _presetAngles;
    private string? _customStrokeMap;
    private bool _cursorLocked;
    // Raw input and this watchdog both run on the window dispatcher.
    private readonly System.Windows.Threading.DispatcherTimer _strokeWatchdog = new();
    private long _lastReport;
    private const int StrokeSilenceMs = 180;
    private ScrollTarget? _target;
    private ScrollTarget? _inertiaTarget;
    private double _lastNormY;
    private double _lastNormX;
    private readonly CursorMovement _cursorMovement;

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
        _strokeWatchdog.Interval = TimeSpan.FromMilliseconds(50);
        _strokeWatchdog.Tick += OnWatchdogTick;
        settings.EnsureZoneMap();
        _settings = settings;
        _cursorMovement = new CursorMovement(() => _settings.GlideGain);
    }

    private void OnWatchdogTick(object? sender, EventArgs e) => EndSilentStroke();

    private void EndSilentStroke()
    {
        if (_strokeWatchdog.IsEnabled && Stopwatch.GetElapsedTime(_lastReport).TotalMilliseconds >= StrokeSilenceMs)
            ExitScroll();
    }

    public void OnContacts(List<TouchContact> contacts, int reportedCount, string device = "", bool supportsShape = false)
    {
        // Check before updating the timestamp: a reused ID after a gap is a new stroke.
        EndSilentStroke();
        _lastReport = Stopwatch.GetTimestamp();
        if (_settings.EditingMap)
        {
            if (_state != State.Idle) ExitScroll();
            StopInertia();
            return;
        }

        var activeContacts = contacts.Where(c => c.TipDown).ToList();
        int fingerCount = reportedCount > 0 ? reportedCount : activeContacts.Count;



        if (_state == State.Pointer && activeContacts.Any(c => c.ContactId == _trackedContactId)) return;

        if (fingerCount > 1 || activeContacts.Count > 1)
        {
            if (_state != State.Idle) ExitScroll();
            // Touchpads emit phantom multi-touch reports within ~20 ms of a finger lifting.
            // Skip StopInertia for 50 ms so these artifacts don't cancel freshly-started inertia.
            if (InertiaGraceElapsedMs() >= 50) StopInertia();
            return;
        }

        if (activeContacts.Count == 0)
        {
            if (_state != State.Idle) ExitScroll();
            return;
        }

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
                if (_state == State.Pending) ContinueScroll(contact);
                else if (_state == State.Gliding) { } // Native mouse hook handles accelerated movement.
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
        _target = ScrollTarget.AtCursor(_settings.PointerTopHeight, _settings.PointerBottomHeight);
        _accumulator = 0;
        _velocityBuffer.Clear();
        _directionConfirmed = false;
        var angles = (_settings.AngleDegrees, _settings.GlideAngleDegrees);
        if (_presetAngles != angles)
        {
            _presetAngles = angles;
            _presetMap = GestureAngles.DefaultMap(angles.AngleDegrees, angles.GlideAngleDegrees);
        }
        _customStrokeMap = _settings.DirectionMap == _presetMap ? null : _settings.DirectionMap;
        _state = State.Pending;
    }

    private void ContinueScroll(TouchContact contact)
    {
        // Keep the touch-down position until direction is confirmed, as ScrollStrip did.
        if (!_directionConfirmed)
        {
            double dx = (contact.NormX - _lastNormX) * contact.WidthToHeight;
            double dy = contact.NormY - _lastNormY;
            var custom = _customStrokeMap;
            if (custom != null && _presetMap != null)
            {
                int sector = GestureAngles.Direction(dx, dy);
                if (custom[sector] == _presetMap[sector]) custom = null;
            }
            var action = GestureAngles.DecideStart(dx, dy, custom, _settings.AngleDegrees, _settings.GlideAngleDegrees);
            if (!action.HasValue) return;
            if (action != GestureAction.Scroll)
            {
                if (action == GestureAction.Glide)
                {
                    _state = State.Gliding;
                    _strokeWatchdog.Start();
                    _cursorMovement.SetActive(true);
                }
                else _state = State.Pointer;
                return;
            }
            _directionConfirmed = true;
            _state = State.EdgeContact;
        }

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

            _strokeWatchdog.Start();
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
        _strokeWatchdog.Stop();
        _cursorMovement.SetActive(false);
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
        _strokeWatchdog.Stop();
        _strokeWatchdog.Tick -= OnWatchdogTick;
        _cursorMovement.Dispose();
        if (_cursorLocked) UnlockCursor();
        StopInertia();
    }
}
