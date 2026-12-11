using System.Diagnostics;
using System.Runtime.InteropServices;
using Trace = Terminal.Gui.Tracing.Trace;

namespace Terminal.Gui.Drivers;

internal static class UnixTerminalHelper
{
    // Use a raw buffer for termios save/restore since the struct layout differs between
    // macOS (72 bytes: ulong flags, NCCS=20, ulong speeds) and Linux (56 bytes: uint flags, NCCS=32, uint speeds).
    // We never interpret individual fields; we just save and restore the entire blob.
    private const int TermiosBufferSize = 128;
    private static nint _origTermios;
    private static bool _savedTermios;
    private static int _ttyFd = -1;

    public static void SaveTerminalState ()
    {
        if (_ttyFd == -1)
        {
            _ttyFd = open ("/dev/tty", O_RDWR);
        }

        if (_origTermios == nint.Zero)
        {
            _origTermios = Marshal.AllocHGlobal (TermiosBufferSize);
        }

        if (_ttyFd != -1 && tcgetattr (_ttyFd, _origTermios) == 0)
        {
            _savedTermios = true;
        }
        else
        {
            try
            {
                _ = close (_ttyFd);
            }
            catch
            {
                // Ignore any exceptions during close, as we're already in a cleanup phase
            }

            _ttyFd = -1;
        }
    }

    public static void RestoreTerminalState ()
    {
        if (_ttyFd != -1)
        {
            if (_savedTermios && _origTermios != nint.Zero)
            {
                if (tcsetattr (_ttyFd, TCSANOW, _origTermios) != 0)
                {
                    // fallback to stty sane
                    RunSttySane ();
                }
            }
            else
            {
                // fallback to stty sane
                RunSttySane ();
            }

            // close the fd we opened earlier
            try
            {
                _ = close (_ttyFd);
            }
            catch
            {
                // Ignore any exceptions during close, as we're already in a cleanup phase
            }
            _ttyFd = -1;
            _savedTermios = false;
        }
        else
        {
            // fallback to stty sane
            RunSttySane ();
        }
    }

    private static void RunSttySane ()
    {
        try
        {
            var psi = new ProcessStartInfo ("/bin/sh", "-c \"stty sane < /dev/tty\"")
            {
                RedirectStandardOutput = false, RedirectStandardError = false, UseShellExecute = false, CreateNoWindow = true
            };
            Process.Start (psi)?.WaitForExit ();
        }
        catch
        {
            // Ignore any exceptions, as this is a best-effort attempt to restore terminal state
        }
    }

    public static void Suspend (IOutput output)
    {
        if (OperatingSystem.IsWindows ())
        {
            return;
        }

        try
        {
            // Disable bracketed paste and mouse events while suspended.
            output.Write (EscSeqUtils.CSI_DisableBracketedPaste);
            output.Write (EscSeqUtils.CSI_DisableMouseEvents);

            // Check if we have a real console first
            if (!Driver.IsAttachedToTerminal (out bool inputAttached, out bool outputAttached))
            {
                Trace.Lifecycle (nameof (UnixTerminalHelper),
                                 "Suspend",
                                 $"Console redirected (Output: {outputAttached}, Input: {inputAttached}). Running in degraded mode.");

                return;
            }

            SuspendHelper.WithScreenSwitch (output, SuspendInCookedMode);
        }
        catch (Exception ex)
        {
            Trace.Lifecycle (nameof (UnixTerminalHelper), "Suspend", $"Error suspending terminal: {ex.Message}");
        }
        finally
        {
            // Restore mouse reporting and bracketed paste after resume.
            if (output is AnsiOutput ansiOutput)
            {
                ansiOutput.RestoreMouseReporting ();
            }
            else
            {
                output.Write (EscSeqUtils.CSI_EnableMouseEvents);
            }

            output.Write (EscSeqUtils.CSI_EnableBracketedPaste);
        }
    }

    private static void SuspendInCookedMode ()
    {
        SaveTerminalState ();

        try
        {
            RunSttySane ();

            if (!SuspendHelper.Suspend ())
            {
                Logging.Warning ("UnixTerminalHelper.Suspend: SuspendHelper.Suspend() returned false");
            }
        }
        finally
        {
            RestoreTerminalState ();
        }
    }

    // P/Invoke and types
    // ReSharper disable IdentifierTypo
    private const int O_RDWR = 2;
    private const int TCSANOW = 0;

    [DllImport ("libc", SetLastError = true)]
    private static extern int open (string path, int oflag);

    [DllImport ("libc", SetLastError = true)]
    private static extern int close (int fd);

    [DllImport ("libc", SetLastError = true)]
    private static extern int tcgetattr (int fd, nint termios_p);

    [DllImport ("libc", SetLastError = true)]
    private static extern int tcsetattr (int fd, int optional_actions, nint termios_p);
}
