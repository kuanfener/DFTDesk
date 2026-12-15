using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace DFTDesk;

/// <summary>
/// Conservative fallback detection for third-party file managers that are not
/// in the built-in process list. It inspects window metadata and child list-view
/// controls; it does not treat every application window as a file manager.
/// </summary>
internal static class FileManagerAutoDetection
{
    private static readonly string[] ManagerTerms =
    [
        "file manager", "file browser", "file explorer", "文件管理器", "文件浏览器",
        "dateimanager", "gestionnaire de fichiers", "gestor de archivos",
        "dateibrowser", "explorer de fichiers"
    ];

    private static readonly string[] FileListClasses =
    [
        "SysListView32", "DirectUIHWND", "SHELLDLL_DefView",
        "ListView", "FileView", "FolderView", "TListView", "TFileListBox",
        "TDirectoryListBox"
    ];

    public static bool IsLikelyFileManager(nint window, string? processName)
    {
        if (window == 0) return false;
        var title = WindowText(window);
        var rootClass = WindowClass(window);
        var childClasses = ChildWindowClasses(window);
        var product = "";
        var description = "";
        try
        {
            GetWindowThreadProcessId(window, out var pid);
            if (pid != 0)
            {
                using var process = Process.GetProcessById((int)pid);
                var path = process.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(path))
                {
                    var info = FileVersionInfo.GetVersionInfo(path);
                    product = info.ProductName ?? "";
                    description = info.FileDescription ?? "";
                }
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or
                                   System.ComponentModel.Win32Exception or
                                   UnauthorizedAccessException or NotSupportedException)
        {
            // Some packaged apps intentionally hide their executable metadata.
        }

        return LooksLikeFileManager(processName, product, description, title,
            rootClass, childClasses);
    }

    internal static bool LooksLikeFileManager(string? processName, string? productName,
        string? fileDescription, string? windowTitle, string? windowClass,
        IEnumerable<string>? childWindowClasses)
    {
        var metadata = string.Join(" ", processName, productName, fileDescription);
        if (ManagerTerms.Any(term => metadata.Contains(term, StringComparison.OrdinalIgnoreCase)))
            return true;

        var title = windowTitle?.Trim() ?? "";
        var titleIdentifiesManager = ManagerTerms.Any(term =>
            title.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
            title.Contains("commander", StringComparison.OrdinalIgnoreCase);
        var children = childWindowClasses ?? [];
        var hasFileList = children.Any(child => FileListClasses.Any(known =>
            child.Contains(known, StringComparison.OrdinalIgnoreCase)));
        var hasPathTitle = LooksLikeFolderPath(title);
        var classIdentifiesManager = (windowClass ?? "").Contains("FileManager",
            StringComparison.OrdinalIgnoreCase) ||
            (windowClass ?? "").Contains("FileBrowser", StringComparison.OrdinalIgnoreCase);

        return classIdentifiesManager || (hasFileList && (hasPathTitle || titleIdentifiesManager));
    }

    private static bool LooksLikeFolderPath(string title)
    {
        // Common Windows file-manager titles: C:\folder, C:\folder - App, or \\server\share.
        return Regex.IsMatch(title, @"(?:^|\s)(?:[A-Za-z]:\\|\\\\)[^\r\n]*",
            RegexOptions.CultureInvariant);
    }

    private static string WindowText(nint window)
    {
        var length = Math.Clamp(GetWindowTextLength(window), 0, 2048);
        if (length == 0) return "";
        var buffer = new System.Text.StringBuilder(length + 1);
        _ = GetWindowText(window, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private static string WindowClass(nint window)
    {
        var buffer = new System.Text.StringBuilder(256);
        _ = GetClassName(window, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private static string[] ChildWindowClasses(nint window)
    {
        var classes = new List<string>();
        EnumChildWindows(window, (child, _) =>
        {
            var name = WindowClass(child);
            if (name.Length > 0) classes.Add(name);
            return classes.Count < 512;
        }, 0);
        return classes.ToArray();
    }

    private delegate bool EnumWindowsProc(nint window, nint parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, System.Text.StringBuilder text, int maxCount);
    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, System.Text.StringBuilder className, int maxCount);
    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint parent, EnumWindowsProc callback, nint parameter);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
