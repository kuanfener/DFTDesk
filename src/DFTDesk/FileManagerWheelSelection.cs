using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DFTDesk;

/// <summary>Read file selections from non-Shell file managers via their standard Copy command.
/// Only called on the STA UI thread following an explicit, scoped wheel gesture.</summary>
internal static class FileManagerWheelSelection
{
    private const uint GA_ROOT = 2;
    private const ushort VK_CONTROL = 0x11, VK_C = 0x43;
    private const uint INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 2;

    public static nint WindowAt(int x, int y) => Root(WindowFromPoint(new POINT { X = x, Y = y }));
    public static nint Foreground => Root(GetForegroundWindow());

    private static nint Root(nint window)
    {
        if (window == 0) return 0;
        var root = GetAncestor(window, GA_ROOT);
        return root == 0 ? window : root;
    }

    private static uint OwnerProcess(nint window)
    {
        if (window == 0) return 0;
        GetWindowThreadProcessId(window, out var pid);
        return pid;
    }

    public static async Task<IReadOnlyList<string>> ReadAsync(nint window)
    {
        // Never send synthetic keystrokes to a newly focused application.
        if (window == 0 || Foreground != window) return [];
        var pid = OwnerProcess(window);
        if (pid == 0) return [];
        IDataObject? previous = null;
        uint before = 0, capturedSequence = 0;
        try
        {
            before = GetClipboardSequenceNumber();
            previous = Clipboard.GetDataObject();
            // If clipboard changed while acquiring the old data object, abort.
            if (GetClipboardSequenceNumber() != before || Foreground != window) return [];
            if (Pressed(0x10) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C))
                return [];
            if (!SendCopy()) return [];
            // GPUI and other asynchronous file managers may publish CF_HDROP
            // after their key handler returns. Poll without blocking the UI.
            for (var i = 0; i < 30; i++)
            {
                await Task.Delay(35);
                if (Foreground != window) return [];
                var sequence = GetClipboardSequenceNumber();
                var owner = OwnerProcess(GetClipboardOwner());
                if (!WheelGestureRules.IsFreshSelection(before, sequence, true, owner == 0 || owner == pid))
                    continue;
                try
                {
                    // Use only native file-drop data, never arbitrary clipboard text.
                    // Some OLE owners delay rendering this format until first accessed.
                    if (!Clipboard.ContainsFileDropList())
                    {
                        capturedSequence = sequence;
                        continue;
                    }
                    var paths = Clipboard.GetFileDropList().Cast<string>()
                        .Where(path => Path.IsPathFullyQualified(path) && File.Exists(path) &&
                                       CrystalFiles.Detect(path) is not null)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    var after = GetClipboardSequenceNumber();
                    var afterOwner = OwnerProcess(GetClipboardOwner());
                    if (Foreground != window || (afterOwner != 0 && afterOwner != pid))
                        return [];
                    capturedSequence = after;
                    return paths;
                }
                catch (ExternalException) { /* Clipboard temporarily locked; retry. */ }
            }
            return [];
        }
        catch (ExternalException) { return []; }
        catch (InvalidOperationException) { return []; }
        finally
        {
            // Best-effort restoration of the previous OLE data object.
            // Do not overwrite a more recent clipboard operation from the user.
            if (capturedSequence != 0 && GetClipboardSequenceNumber() == capturedSequence &&
                Foreground == window)
            {
                try
                {
                    if (previous is not null) Clipboard.SetDataObject(previous, false, 1, 10);
                    else Clipboard.Clear();
                }
                catch (ExternalException) { }
                catch (InvalidOperationException) { }
            }
        }
    }

    private static bool Pressed(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private static bool SendCopy()
    {
        // Do not release the user's physically held Ctrl key.
        bool held = Pressed(VK_CONTROL);
        var keys = new List<INPUT>();
        if (!held) keys.Add(Key(VK_CONTROL, false));
        keys.Add(Key(VK_C, false));
        keys.Add(Key(VK_C, true));
        if (!held) keys.Add(Key(VK_CONTROL, true));
        var input = keys.ToArray();
        var sent = SendInput((uint)input.Length, input, Marshal.SizeOf<INPUT>());
        if (sent == (uint)input.Length) return true;
        // Release only the keys we injected if a partial input was accepted.
        if (sent > 0)
        {
            var release = held ? new[] { Key(VK_C, true) }
                               : new[] { Key(VK_C, true), Key(VK_CONTROL, true) };
            SendInput((uint)release.Length, release, Marshal.SizeOf<INPUT>());
        }
        return false;
    }

    private static INPUT Key(ushort key, bool up) => new()
    {
        Type = INPUT_KEYBOARD,
        Data = new InputUnion { Keyboard = new KEYBDINPUT { Vk = key, Flags = up ? KEYEVENTF_KEYUP : 0 } }
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint Type; public InputUnion Data; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT Keyboard;
        [FieldOffset(0)] public MOUSEINPUT Mouse; // Correct INPUT union size on x64/ARM64.
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort Vk, Scan;
        public uint Flags, Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int X, Y;
        public uint MouseData, Flags, Time;
        public nuint ExtraInfo;
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(POINT point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] private static extern nint GetClipboardOwner();
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, INPUT[] inputs, int size);
}
