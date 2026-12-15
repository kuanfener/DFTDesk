using Filee.Platform.Windows;
using SharpHook;
using SharpHook.Data;

namespace DFTDesk;

/// <summary>
/// Ctrl+middle click in Explorer or an automatically detected third-party file manager.
/// Never intercept Ctrl+left drag or send input on the global hook thread.
/// </summary>
internal sealed class GlobalTriggerHost : IDisposable
{
    private readonly WindowsPlatformServices _platform = new();
    private SimpleGlobalHook? _hook;
    private Thread? _thread;
    private (int X, int Y, nint Window, bool Native)? _middlePress;
    private string[] _additional = [];

    public event Action<int, int, nint, bool>? WheelRequested;
    public event Action<string>? Failure;

    public void SetAdditionalManagers(string? processes) =>
        Volatile.Write(ref _additional, WheelGestureRules.ParseAdditionalManagers(processes));

    public async Task<IReadOnlyList<string>> SelectedFilesAsync(nint window, bool native)
    {
        if (native) return _platform.GetFileManagerSelection();
        return await FileManagerWheelSelection.ReadAsync(window);
    }

    public void Start()
    {
        if (_hook is not null) return;
        try
        {
            _hook = new SimpleGlobalHook();
            _hook.MousePressed += (_, e) =>
            {
                if (!WheelGestureRules.IsActivation((int)e.Data.Button,
                        e.RawEvent.Mask.HasCtrl(), e.RawEvent.Mask.HasAlt(),
                        e.RawEvent.Mask.HasShift(), e.RawEvent.Mask.HasMeta())) return;
                var at = System.Windows.Forms.Cursor.Position;
                var window = FileManagerWheelSelection.WindowAt(at.X, at.Y);
                if (window == 0) return;
                var process = _platform.ProcessNameAt(at.X, at.Y);
                var native = string.Equals(process, "explorer", StringComparison.OrdinalIgnoreCase)
                             && _platform.IsFileManagerAt(at.X, at.Y);
                var compatible = _platform.IsFileManagerAt(at.X, at.Y) ||
                    WheelGestureRules.IsCompatibleManager(process, Volatile.Read(ref _additional)) ||
                    FileManagerAutoDetection.IsLikelyFileManager(window, process);
                if (!compatible) return;
                // Avoid copying from a different window than the one clicked.
                if (!native && FileManagerWheelSelection.Foreground != window) return;
                _middlePress = (at.X, at.Y, window, native);
                e.SuppressEvent = true;
            };
            _hook.MouseReleased += (_, e) =>
            {
                if (e.Data.Button != MouseButton.Button3 || _middlePress is not { } press) return;
                _middlePress = null;
                e.SuppressEvent = true;
                var at = System.Windows.Forms.Cursor.Position;
                if (WheelGestureRules.IsStationaryClick(press.X, press.Y, at.X, at.Y) &&
                    FileManagerWheelSelection.WindowAt(at.X, at.Y) == press.Window &&
                    (press.Native || FileManagerWheelSelection.Foreground == press.Window))
                    WheelRequested?.Invoke(at.X, at.Y, press.Window, press.Native);
            };
            var hook = _hook;
            _thread = new Thread(() =>
            {
                try { hook.Run(); }
                catch (Exception ex) { Failure?.Invoke(ex.GetBaseException().Message); }
            }) { IsBackground = true, Name = "DFTDesk file-manager wheel hook", Priority = ThreadPriority.Highest };
            _thread.Start();
        }
        catch (Exception ex) { Failure?.Invoke(ex.Message); }
    }

    public void Dispose()
    {
        try
        {
            if (_hook is { IsDisposed: false, IsRunning: true }) _hook.Stop();
            if (_thread is { IsAlive: true } thread && !thread.Join(TimeSpan.FromSeconds(5))) return;
            _hook?.Dispose();
        }
        catch (HookException) { }
    }
}
