namespace DFTDesk;

/// <summary>Pure gesture rules shared by the Windows hook and its unit tests.</summary>
internal static class WheelGestureRules
{
    private const int ClickTolerancePixels = 6;
    // Exact process names, never a substring or a generic browser/terminal match.
    private static readonly HashSet<string> CompatibleManagers = new(StringComparer.OrdinalIgnoreCase)
    {
        "rustyfiles", "rustyfiles-desktop", "Files", "dopus", "TOTALCMD64", "TOTALCMD",
        "XYplorer", "OneCommander", "Q-Dir", "FreeCommander", "FreeCommander XE",
        "FPilot", "FilePilot", "Explorer++", "ExplorerPlusPlus", "doublecmd",
        "MultiCommander", "xplorer2", "xplorer2_64", "TablacusExplorer", "TE64", "TE32",
        "NexusFile", "AltapSalamander", "salamand", "salamand64", "muCommander",
        "fman", "WinFiles", "FileVoyager", "DirectoryOpus", "Clover", "CubicExplorer"
    };

    public static string NormalizeProcessName(string? value)
    {
        var name = (value ?? "").Trim().Trim('"');
        // Accept a pasted executable path, or just the Task Manager process name.
        var separator = Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/'));
        if (separator >= 0) name = name[(separator + 1)..];
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return name.Trim();
    }

    public static string[] ParseAdditionalManagers(string? value) =>
        (value ?? "").Split(new[] { ',', ';', '\r', '\n', '，', '；' },
                StringSplitOptions.RemoveEmptyEntries)
            .Select(NormalizeProcessName).Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static bool IsCompatibleManager(string? process, IEnumerable<string> additional)
    {
        var name = NormalizeProcessName(process);
        return name.Length > 0 && (CompatibleManagers.Contains(name) ||
            additional.Contains(name, StringComparer.OrdinalIgnoreCase));
    }

    // Only read clipboard data produced after the current shortcut, never stale files.
    public static bool IsFreshSelection(uint before, uint after, bool sameWindow,
        bool sameOwner) => before != after && sameWindow && sameOwner;

    public static bool IsActivation(int button, bool ctrl, bool alt, bool shift, bool meta) =>
        button == 3 && ctrl && !alt && !shift && !meta;

    public static bool IsStationaryClick(int downX, int downY, int upX, int upY) =>
        Math.Abs(upX - downX) <= ClickTolerancePixels &&
        Math.Abs(upY - downY) <= ClickTolerancePixels;
}
