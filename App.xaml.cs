using System.Security.Principal;
using System.Windows;

namespace PadFlow;

public partial class App : System.Windows.Application
{
    private TrayIcon? _trayIcon;
    private TouchpadListener? _listener;
    private EdgeScrollController? _controller;
    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private EventWaitHandle? _settingsRequest;
    private RegisteredWaitHandle? _settingsRequestWait;

    private EventWaitHandle? _shutdownRequest;
    private RegisteredWaitHandle? _shutdownWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string userId = WindowsIdentity.GetCurrent().User!.Value;
        _instanceMutex = new Mutex(true, $@"Local\PadFlow.Instance.{userId}", out _ownsMutex);
        _settingsRequest = new EventWaitHandle(false, EventResetMode.AutoReset,
            $@"Local\PadFlow.Settings.{userId}");
        if (!_ownsMutex)
        {
            _settingsRequest.Set();
            Shutdown();
            return;
        }

        _shutdownRequest = new EventWaitHandle(false, EventResetMode.AutoReset,
            $@"Local\PadFlow.Shutdown.{userId}");
        _shutdownWait = ThreadPool.RegisterWaitForSingleObject(_shutdownRequest, (_, _) =>
        {
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(Shutdown));
        }, null, Timeout.Infinite, executeOnlyOnce: true);

        var settings = AppSettings.Load();
        _controller = new EdgeScrollController(settings);
        _listener = new TouchpadListener();
        _listener.ContactsReceived += (contacts, count, device, supportsShape) =>
        {
            _controller.OnContacts(contacts, count, device, supportsShape);
        };
        _listener.Start();
        _trayIcon = new TrayIcon(settings);

        _settingsRequestWait = ThreadPool.RegisterWaitForSingleObject(_settingsRequest, (_, _) =>
        {
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(() => _trayIcon?.OpenSettings()));
        }, null, Timeout.Infinite, executeOnlyOnce: false);

        if (e.Args.Contains("--settings", StringComparer.OrdinalIgnoreCase))
            _trayIcon.OpenSettings();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shutdownWait?.Unregister(null);
        _shutdownRequest?.Dispose();
        _settingsRequestWait?.Unregister(null);
        _settingsRequest?.Dispose();
        _trayIcon?.Dispose();
        _listener?.Dispose();
        _controller?.Dispose();
        if (_ownsMutex) _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
