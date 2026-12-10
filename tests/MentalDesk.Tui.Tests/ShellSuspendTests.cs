using MentalDesk.Tui.Shell;
using Terminal.Gui.Drivers;

namespace MentalDesk.Tui.Tests;

public class ShellSuspendTests : StaticConfigurationTest
{
    private const string Stopped = "stopped";
    private const string TitlePush = "\x1b[22;0t";
    private const string TitlePop = "\x1b[23;0t";

    private static readonly string KittyOff = EscSeqUtils.CSI_DisableKittyKeyboardFlags;
    private static readonly string KittyOn = EscSeqUtils.CSI_EnableKittyKeyboardFlags(EscSeqUtils.KittyKeyboardRequestedFlags);

    private readonly Host _host = new();

    public override void Dispose()
    {
        _host.Dispose();
        base.Dispose();
    }

    private void UseFakeSuspend(bool jobControl) =>
        _host.Shell.Suspension = new ShellSuspend(() => jobControl, () => EscSeqUtils.KittyKeyboardRequestedFlags, () => _host.Written.Add(Stopped));

    [Fact]
    public void Ctrl_Z_hands_the_shell_its_keyboard_and_title_while_stopped_and_takes_them_back_after()
    {
        if (OperatingSystem.IsWindows()) return;
        UseFakeSuspend(jobControl: true);
        using var window = new AppWindow(_host.Shell);
        var before = 0;

        _host.Run(window,
            () => { before = _host.Written.Count; },
            () => _host.App.InjectKey(Key.Z.WithCtrl),
            () => _host.Written.Contains(Stopped));

        var suspend = _host.Written.Skip(before).ToList();
        var stopped = suspend.IndexOf(Stopped);
        Assert.Equal(KittyOff, suspend[stopped - 1]);
        Assert.Equal(KittyOn, suspend[stopped + 1]);
        Assert.Contains(TitlePop, suspend[..stopped]);
        Assert.Contains(TitlePush, suspend[stopped..]);
        Assert.Equal(1, suspend.Count(sequence => sequence == KittyOff));
    }

    [Fact]
    public void Without_job_control_Ctrl_Z_says_why_and_nothing_stops()
    {
        if (OperatingSystem.IsWindows()) return;
        UseFakeSuspend(jobControl: false);
        using var window = new AppWindow(_host.Shell);

        _host.Run(window,
            () => _host.App.InjectKey(Key.Z.WithCtrl),
            () => _host.Shell.StatusBar.Current?.Text == ShellSuspend.NoJobControl);

        Assert.DoesNotContain(Stopped, _host.Written);
    }

    [Fact]
    public void Ctrl_Z_in_a_text_field_is_still_undo()
    {
        if (OperatingSystem.IsWindows()) return;
        UseFakeSuspend(jobControl: true);
        using var window = new AppWindow(_host.Shell);
        var field = new TextField { Width = 20 };
        window.Body.Add(field);

        _host.Run(window,
            () => { field.SetFocus(); },
            () => field.HasFocus,
            () => _host.App.InjectKey(Key.X),
            () => field.Text == "x",
            () => _host.App.InjectKey(Key.Z.WithCtrl),
            () => field.Text == "");

        Assert.DoesNotContain(Stopped, _host.Written);
    }

    // Once Terminal.Gui pops the flags itself, ShellSuspend would push them twice and must go.
    [Fact]
    public void Terminal_Gui_has_not_moved_past_the_version_tui_cs_Terminal_Gui_5866_was_found_in()
    {
        var version = typeof(IApplication).Assembly.GetName().Version!;
        Assert.True(version is { Major: 2, Minor: 5 },
            $"Terminal.Gui is {version}. If it fixes tui-cs/Terminal.Gui#5866, remove ShellSuspend's kitty flags; then update this test.");
    }
}
