using System.Runtime.InteropServices;
using Terminal.Gui.Drivers;

namespace MentalDesk.Tui.Shell;

// Terminal.Gui's suspend leaves the kitty keyboard flags on, so the shell gets every key as an escape code (tui-cs/Terminal.Gui#5866).
internal sealed class ShellSuspend(Func<bool> hasJobControl, Func<KittyKeyboardFlags> kittyFlags, Action stop)
{
    public const string NoJobControl = "Can't suspend: this wasn't started from a shell with job control.";

    public static ShellSuspend For(IApplication app) => new(
        HasJobControl,
        () => app.Driver?.KittyKeyboardCapabilities is { IsSupported: true } ? EscSeqUtils.KittyKeyboardRequestedFlags : KittyKeyboardFlags.None,
        () => app.Driver?.Suspend());

    public bool CanSuspend => hasJobControl();

    public void Run(Action<string> write)
    {
        var flags = kittyFlags();
        if (flags != KittyKeyboardFlags.None) write(EscSeqUtils.CSI_DisableKittyKeyboardFlags);
        stop();
        if (flags != KittyKeyboardFlags.None) write(EscSeqUtils.CSI_EnableKittyKeyboardFlags(flags));
    }

    // Without a job-control shell nothing would send the SIGCONT that resumes the app.
    private static bool HasJobControl()
    {
        if (OperatingSystem.IsWindows()) return false;
        try
        {
            var group = getpgrp();
            return group > 0 && group != getsid(0);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("libc")]
    private static extern int getpgrp();

    [DllImport("libc")]
    private static extern int getsid(int pid);
}
