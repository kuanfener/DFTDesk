using DFTDesk;

namespace DFTDesk.Tests;

public class GlobalTriggerHostTests
{
    [Fact]
    public void Only_ctrl_middle_click_activates_wheel()
    {
        Assert.True(WheelGestureRules.IsActivation(3, ctrl: true, alt: false, shift: false, meta: false));
        Assert.False(WheelGestureRules.IsActivation(2, ctrl: true, alt: false, shift: false, meta: false));
        Assert.False(WheelGestureRules.IsActivation(1, ctrl: true, alt: false, shift: false, meta: false));
        Assert.False(WheelGestureRules.IsActivation(3, ctrl: false, alt: false, shift: false, meta: false));
        Assert.False(WheelGestureRules.IsActivation(3, ctrl: true, alt: false, shift: true, meta: false));
        Assert.False(WheelGestureRules.IsActivation(3, ctrl: true, alt: true, shift: false, meta: false));
        Assert.False(WheelGestureRules.IsActivation(3, ctrl: true, alt: false, shift: false, meta: true));
    }

    [Fact]
    public void Click_must_not_be_a_drag()
    {
        Assert.True(WheelGestureRules.IsStationaryClick(100, 200, 100, 200));
        Assert.True(WheelGestureRules.IsStationaryClick(100, 200, 106, 194));
        Assert.False(WheelGestureRules.IsStationaryClick(100, 200, 107, 200));
        Assert.False(WheelGestureRules.IsStationaryClick(100, 200, 100, 207));
    }

    [Theory]
    [InlineData("RustyFiles.exe")]
    [InlineData("RUSTYFILES")]
    [InlineData("rustyfiles-desktop")]
    [InlineData("Files")]
    [InlineData("TOTALCMD64.exe")]
    [InlineData("Explorer++")]
    public void Recognizes_compatible_manager_processes(string process)
    {
        Assert.True(WheelGestureRules.IsCompatibleManager(process, Array.Empty<string>()));
    }

    [Fact]
    public void Additional_managers_accept_paths_and_exact_names()
    {
        var names = WheelGestureRules.ParseAdditionalManagers(
            "OtherManager.exe; C:\\Apps\\Another.exe, othermanager， third.EXE");
        Assert.Equal(new[] { "OtherManager", "Another", "third" }, names);
        Assert.True(WheelGestureRules.IsCompatibleManager("another.exe", names));
        Assert.False(WheelGestureRules.IsCompatibleManager("another-browser", names));
        Assert.False(WheelGestureRules.IsCompatibleManager("msedge", names));
        Assert.False(WheelGestureRules.IsCompatibleManager("notrustyfiles", names));
    }


    [Fact]
    public void Auto_detects_unknown_file_managers_without_process_name_configuration()
    {
        Assert.True(FileManagerAutoDetection.LooksLikeFileManager(
            "newmanager", "Acme File Manager", "Browse local folders",
            "Downloads", "AcmeMainWindow", new[] { "AcmeListView" }));
        Assert.True(FileManagerAutoDetection.LooksLikeFileManager(
            "newmanager", "Acme Tools", "Local file browser",
            "Downloads", "AcmeMainWindow", new[] { "AcmeListView" }));
        Assert.True(FileManagerAutoDetection.LooksLikeFileManager(
            "newmanager", "Acme Tools", "Acme",
            @"D:\Research\POSCARs - Acme", "QtMainWindow",
            new[] { "QWidget", "SysListView32" }));
    }

    [Fact]
    public void Auto_detection_does_not_claim_arbitrary_browser_or_list_windows()
    {
        Assert.False(FileManagerAutoDetection.LooksLikeFileManager(
            "msedge", "Microsoft Edge", "Browser",
            "Research - Microsoft Edge", "Chrome_WidgetWin_1",
            new[] { "Chrome_RenderWidgetHostHWND" }));
        Assert.False(FileManagerAutoDetection.LooksLikeFileManager(
            "notepad", "Notepad", "Text editor",
            "Untitled - Notepad", "Notepad",
            new[] { "SysListView32" }));
    }

    [Fact]
    public void Stale_or_unrelated_clipboard_data_is_not_a_selection()
    {
        Assert.False(WheelGestureRules.IsFreshSelection(123, 123, true, true));
        Assert.False(WheelGestureRules.IsFreshSelection(123, 124, false, true));
        Assert.False(WheelGestureRules.IsFreshSelection(123, 124, true, false));
        Assert.True(WheelGestureRules.IsFreshSelection(123, 124, true, true));
    }
}
