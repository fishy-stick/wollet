using Microsoft.Win32;
using System.Diagnostics;
using System.Windows.Threading;

namespace Wollet.Client;

internal sealed class DesktopPresentation : IDisposable, IAsyncDisposable
{
    private readonly Action _shutdown;
    private readonly DesktopPlanController _controller;
    private readonly DispatcherTimer _poll = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly string _stopMarker;
    private CountdownWindow? _window;
    private NativeConnectionWarning? _warning;
    private readonly uint? _sessionId;
    private bool _active = true;
    private long _lastCheck;
    private bool _disposed;

    public DesktopPresentation(UiApplication application)
        : this(new DesktopPlanController(DesktopPlanClient.SendAsync), Path.Combine(new WindowsPaths().InstallDirectory, "desktop.stop"), application.Shutdown)
    {
        using var process = Process.GetCurrentProcess();
        _sessionId = (uint)process.SessionId;
        SystemEvents.SessionSwitch += SessionSwitched;
    }

    internal DesktopPresentation(DesktopPlanController controller, string stopMarker, Action shutdown)
    {
        _shutdown = shutdown;
        _controller = controller;
        _stopMarker = stopMarker;
        _controller.Changed += Apply;
        _controller.ConnectionWarningChanged += ShowWarning;
        _poll.Tick += PollTick;
    }

    public Task StartAsync() { _poll.Start(); return PollAsync(true); }

    private void SessionSwitched(object sender, SessionSwitchEventArgs args) =>
        _poll.Dispatcher.InvokeAsync(() => PollAsync(true));

    private async void PollTick(object? sender, EventArgs args) => await PollAsync();
    private async Task PollAsync(bool sessionChanged = false)
    {
        if (_disposed) return;
        // Check independently of in-flight IPC so an update need not wait for its timeout.
        if (File.Exists(_stopMarker)) { await DisposeAsync(); _shutdown(); return; }
        // Periodically reconcile missed notifications and transitions in progress.
        if (_sessionId is uint id && (sessionChanged || Environment.TickCount64 - _lastCheck >= 2000))
        {
            _lastCheck = Environment.TickCount64;
            var active = DesktopSession.IsInteractive(id);
            if (sessionChanged || active != _active) _controller.ResetSession();
            _active = active;
        }
        if (_active) await _controller.PollAsync();
    }

    private void Apply()
    {
        if (_disposed) return;
        var state = _controller.State;
        if (!state.IsVisible)
        {
            _window?.Finish();
            return;
        }
        if (_window is null && state.Plan?.State == "scheduled")
        {
            var window = new CountdownWindow(state);
            _window = window;
            window.Closed += (_, _) => { if (ReferenceEquals(_window, window)) _window = null; };
            window.Requested += async action => await _controller.RequestActionAsync(action);
            window.Show();
        }
        _window?.RefreshState();
    }

    private void ShowWarning(string? message)
    {
        if (_disposed) return;
        if (message is null)
        {
            _warning?.Dispose();
            _warning = null;
            return;
        }
        _warning ??= new NativeConnectionWarning();
        _warning.Show(message);
        Trace.TraceWarning("Wollet desktop IPC: {0}", message);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_sessionId.HasValue) SystemEvents.SessionSwitch -= SessionSwitched;
        _poll.Stop();
        _poll.Tick -= PollTick;
        _controller.Dispose();
        _warning?.Dispose();
        _warning = null;
        _window?.Finish();
        _window = null;
    }

    public ValueTask DisposeAsync() { Dispose(); return _controller.DisposeAsync(); }
}
