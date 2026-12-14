using System.Diagnostics;

namespace RyzenPboStudio;

internal static class Program
{
    /// <summary>Broadcast by a second launch; the running main window comes to the front.</summary>
    public static readonly int ShowInstanceMessage = RegisterWindowMessage("RyzenPboStudio.ShowInstance");

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    private static bool TryOwn(Mutex mutex, TimeSpan timeout)
    {
        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            return true;   // previous instance died without releasing
        }
    }

    /// <summary>The pid after <see cref="Updater.AfterUpdateArg"/>, or 0.</summary>
    private static int AfterUpdatePid(string[] args)
    {
        int i = Array.FindIndex(args, a => string.Equals(a, Updater.AfterUpdateArg, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int pid) ? pid : 0;
    }

    private static void WaitForExit(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            process.WaitForExit(TimeSpan.FromSeconds(15));
        }
        catch (ArgumentException) { }   // already exited
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        bool autostart = args.Any(a => string.Equals(a, AutoStart.Arg, StringComparison.OrdinalIgnoreCase));
        bool eggUnlocked = args.Any(a => string.Equals(a, "--egg-unlocked", StringComparison.OrdinalIgnoreCase));
        bool inTray = args.Any(a => string.Equals(a, Updater.InTrayArg, StringComparison.OrdinalIgnoreCase));

        // Started by an update: the instance it replaces exits right after starting it; it saves
        // settings on the way out, so wait before reading them.
        int replacedPid = AfterUpdatePid(args);
        if (replacedPid > 0)
            WaitForExit(replacedPid);

        // Migrate runtime files before reading state so upgrades preserve crash recovery.
        Workspace.EnsureLayout();
        AppSettings.Load();

        // Reject unsupported Intel processors at startup.
        if (SystemInfo.IsIntel())
        {
            ThemedDialog.Show(null,
                L.T("Intel processors are not supported.\n\nThis tool supports AMD Ryzen processors only."),
                L.T("Unsupported processor"));
            return;
        }

        // Manifest requests elevation; verify it before hardware access.
        if (!SystemInfo.IsAdministrator())
        {
            ThemedDialog.Show(null,
                L.T("Please run this program as administrator."),
                L.T("Error"));
            return;
        }

        // Single instance: two processes driving the SMU would overwrite each other's CO writes.
        // Wait a few seconds so an instance still exiting after a self-update can release it.
        using var instanceMutex = new Mutex(false, @"Global\RyzenPboStudio.SingleInstance");
        bool ownsInstance = TryOwn(instanceMutex, TimeSpan.Zero);
        if (!ownsInstance)
        {
            // A user launch brings the running window to the front; autostart and updates stay silent.
            if (!autostart && replacedPid == 0)
            {
                AllowSetForegroundWindow(-1);   // ASFW_ANY: this launch holds the foreground right; pass it on
                PostMessage((IntPtr)0xFFFF, ShowInstanceMessage, IntPtr.Zero, IntPtr.Zero);   // HWND_BROADCAST
            }
            ownsInstance = TryOwn(instanceMutex, TimeSpan.FromSeconds(5));
        }
        if (!ownsInstance)
            return;
        Updater.RemoveLeftovers(afterUpdate: replacedPid > 0);

        try
        {
            using var current = Process.GetCurrentProcess();
            current.PriorityClass = ProcessPriorityClass.AboveNormal;
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to set the process priority: {0}", e.Message), "WARN");
        }

        try
        {
            ToolBundle.EnsureReady();
        }
        catch (Exception e)
        {
            ThemedDialog.Show(null,
                L.F("Failed to extract or verify the test components:\n\n{0}", e.Message),
                L.T("Component setup failed"));
            return;
        }

        // Curve Optimizer access requires PawnIO through ZenStates-Core.
        if (!RyzenSmu.IsPawnIoInstalled && !InstallPawnIo())
            return;

        try
        {
            Application.Run(new MainForm(autostart, eggUnlocked, inTray));
        }
        finally
        {
            instanceMutex.ReleaseMutex();
        }
    }

    /// <summary>Offers to silently install the bundled PawnIO; true once its device can be opened.</summary>
    private static bool InstallPawnIo()
    {
        if (!ThemedDialog.Ask(null,
                L.T("The PawnIO kernel-mode driver is required. Install it?"),
                L.T("Install PawnIO"), L.T("Agree"), L.T("Cancel")))
            return false;

        string setup = Path.Combine(AppContext.BaseDirectory, "tools", "PawnIO", "PawnIO_setup.exe");
        string failure;
        try
        {
            VerifyPawnIoSetup(setup);
            // Clear a stale or partial install first; its exit code is irrelevant.
            RunPawnIoSetup(setup, "-uninstall -silent");
            int exitCode = RunPawnIoSetup(setup, "-install -silent");
            if (ZenStates.Core.PawnIo.IsDeviceAvailable)
                return true;
            // 3010 = ERROR_SUCCESS_REBOOT_REQUIRED
            if (exitCode is 0 or 3010)
            {
                ThemedDialog.Show(null,
                    L.T("PawnIO is installed but its driver is not loaded yet. Restart Windows and run this program again."),
                    L.T("Install PawnIO"));
                return false;
            }
            failure = exitCode.ToString();
        }
        catch (Exception e)
        {
            failure = e.Message;
        }

        ThemedDialog.Show(null,
            L.F("PawnIO installation failed ({0}).\n\nInstall it manually from https://pawnio.eu and run this program again.", failure),
            L.T("Install PawnIO"));
        return false;
    }

    /// <summary>Throws unless the installer matches the SHA-256 recorded at build time.</summary>
    private static void VerifyPawnIoSetup(string setup)
    {
        string? expected = typeof(Program).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "PawnIoSetupSha256")?.Value;
        string? actual = null;
        if (File.Exists(setup))
        {
            using var stream = File.OpenRead(setup);
            actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
        }
        if (string.IsNullOrEmpty(expected) || !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(L.F("{0} is missing or damaged", @"tools\PawnIO\PawnIO_setup.exe"));
    }

    private static int RunPawnIoSetup(string setup, string args)
    {
        using var process = Process.Start(new ProcessStartInfo(setup, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(setup)!,
        }) ?? throw new InvalidOperationException("PawnIO_setup.exe");
        process.WaitForExit();
        return process.ExitCode;
    }
}
