using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace RyzenPboStudio;

/// <summary>Runs y-cruncher stress tests, maps error cores, and adjusts CO in automatic mode.</summary>
internal static partial class YCruncher
{
    /// <summary>Finds the external y-cruncher under tools/y-cruncher or supported fallback paths.
    /// The open-source repository does not include its binaries.</summary>
    public static string FindExe()
    {
        string appDir = AppContext.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(appDir, "tools", "y-cruncher", "y-cruncher.exe"),
            Path.Combine(appDir, "tools", "y-cruncher v0.8.7.9547b", "y-cruncher.exe"),
            Path.Combine(appDir, "tools", "y-cruncher.exe"),
            Path.Combine(appDir, "y-cruncher", "y-cruncher.exe"),
            Path.Combine(appDir, "y-cruncher v0.8.7.9547b", "y-cruncher.exe"),
        };
        foreach (var c in candidates)
            if (File.Exists(c)) return c;

        string exe = Path.Combine(appDir, "tools", "y-cruncher", "y-cruncher.exe");
        throw new FileNotFoundException(
            L.F("y-cruncher not found, so the stress test cannot run.\n\n" +
                "y-cruncher is not bundled with this program. Download it from:\n" +
                "  https://www.numberworld.org/y-cruncher/\n\n" +
                "Extract it into the tools folder next to the program so that this file exists:\n" +
                "  {0}\n\n" +
                "Then click Start again.", exe));
    }

    /// <summary>
    /// Writes a core-limited stress config with all fields required by y-cruncher v0.8.7.
    /// Scales memory by selected logical cores to keep memory per thread constant.
    /// </summary>
    private static string WriteStressConfig(
        IReadOnlyList<string> algorithms, int durationSeconds, int iterations, IReadOnlyList<int> logicalCores)
    {
        long totalRam = 0;
        try { totalRam = (long)SystemInfo.TotalPhysicalBytes(); } catch { }
        if (totalRam <= 0) totalRam = 8L * 1024 * 1024 * 1024;

        int allLogical = Math.Max(1, Environment.ProcessorCount);
        // Match y-cruncher’s default memory-use ratio.
        long mem = (long)(totalRam * 0.72 * logicalCores.Count / allLogical);
        long minMem = 256L * 1024 * 1024 * logicalCores.Count; // At least 256 MB per selected thread.
        if (mem < minMem) mem = minMem;

        // stdout iteration counts control rounds; allow enough time to avoid premature self-termination.
        long secondsTotal = (long)durationSeconds * Math.Max(1, iterations) * algorithms.Count + 3600;

        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("    Action : \"StressTest\"");
        sb.AppendLine("    StressTest : {");
        sb.AppendLine("        AllocateLocally : false");
        sb.AppendLine($"        TotalMemory : {mem}");
        sb.AppendLine($"        SecondsPerTest : {durationSeconds}");
        sb.AppendLine($"        SecondsTotal : {secondsTotal}");
        sb.AppendLine("        StopOnError : true");
        sb.AppendLine($"        LogicalCores : [{string.Join(' ', logicalCores)}]");
        sb.AppendLine($"        Tests : [{string.Join(' ', algorithms.Select(a => $"\"{a}\""))}]");
        sb.AppendLine("    }");
        sb.AppendLine("}");

        Directory.CreateDirectory(Workspace.ProfilesDir);
        string path = Path.Combine(Workspace.ProfilesDir, "yc-stress.cfg");
        File.WriteAllText(path, sb.ToString(), Encoding.ASCII);
        return path;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateJobObject(IntPtr hJob, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryInformationJobObject(IntPtr hJob, int infoClass, out JobBasicAccounting info, int size, IntPtr retLen);

    [StructLayout(LayoutKind.Sequential)]
    private struct JobBasicAccounting
    {
        public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetInformationJobObject(IntPtr hJob, int infoClass, ref JobExtendedLimit info, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct JobExtendedLimit
    {
        // JOBOBJECT_BASIC_LIMIT_INFORMATION
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
        // IO_COUNTERS
        public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    private const int JobObjectBasicAccountingInformation = 1;
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

    // The job contains only y-cruncher processes launched here, including architecture children.
    // Closing the job kills them without affecting a user-launched y-cruncher.
    // KILL_ON_JOB_CLOSE also handles forced application termination.
    private static readonly object JobLock = new();
    private static IntPtr _job;

    // A terminated job rejects new processes (ERROR_ACCESS_DENIED) for a while,
    // so Kill() closes it and the next launch gets a fresh one.
    private static IntPtr GetJob()
    {
        lock (JobLock)
        {
            if (_job == IntPtr.Zero) _job = CreateJob();
            return _job;
        }
    }

    private static IntPtr CreateJob()
    {
        IntPtr job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero) return job;
        var limit = new JobExtendedLimit { LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE };
        if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref limit, Marshal.SizeOf<JobExtendedLimit>()))
            Log.Write(L.F("Failed to tie y-cruncher to the program's lifetime (error {0})", Marshal.GetLastWin32Error()), "WARN");
        return job;
    }

    /// <summary>Stops this application’s y-cruncher and its child processes.</summary>
    public static void Kill()
    {
        IntPtr job;
        lock (JobLock) { job = _job; _job = IntPtr.Zero; }
        if (job == IntPtr.Zero) return;

        TerminateJobObject(job, 1);

        // Wait for asynchronous termination and memory release before the next stage.
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 3000
               && QueryInformationJobObject(job, JobObjectBasicAccountingInformation, out var info,
                                            Marshal.SizeOf<JobBasicAccounting>(), IntPtr.Zero)
               && info.ActiveProcesses > 0)
            Thread.Sleep(50);

        CloseHandle(job);
    }

    public const int MaxSilentExits = 3;

    /// <summary>True when the last stress run stopped because y-cruncher crashed on launch every time.</summary>
    public static bool LaunchFailed { get; private set; }

    /// <summary>Receives progress and errors of the running test.</summary>
    public static TestReport? Report { get; set; }

    /// <summary>Both redirected streams contribute to the outcome, including lines buffered at process exit.</summary>
    internal sealed class StressOutput(int target)
    {
        public int Iteration { get; private set; }
        public bool Finished { get; private set; }
        public bool Crashed { get; private set; }
        public SortedSet<int> Failed { get; } = new();
        public bool HasError => Crashed || Failed.Count > 0;
        public bool ReachedTarget => Iteration >= target;

        public void Add(string line)
        {
            if (line.Contains("Test Finished", StringComparison.OrdinalIgnoreCase)) Finished = true;
            if (line.Contains("has crashed", StringComparison.OrdinalIgnoreCase)) Crashed = true;
            foreach (Match error in Regex.Matches(line, @"logical\s+core\s+(\d+)", RegexOptions.IgnoreCase))
                Failed.Add(int.Parse(error.Groups[1].Value));
            var iteration = Regex.Match(line, @"Iteration:\s*(\d+)", RegexOptions.IgnoreCase);
            if (iteration.Success) Iteration = int.Parse(iteration.Groups[1].Value);
        }

        // A nonzero exit is expected only when we terminated the process at the requested round.
        public bool Passed(int exitCode, bool stoppedAtTarget) =>
            ReachedTarget && !HasError && (stoppedAtTarget || (Finished && exitCode == 0));
    }

    /// <summary>
    /// Runs the requested algorithms for the requested iterations.
    /// Automatic errors back off the mapped physical core and restart the round;
    /// manual mode reports and stops without changing CO. Returns pass status and offsets.
    /// logicalCores restricts the stress config; scopeCores restricts crash backoff
    /// to participating SMU slots.
    /// </summary>
    public static (bool ok, List<int> offsets) RunStressTest(
        IReadOnlyList<string> algorithms, int iterations, List<int> offsets,
        int durationSeconds, string mode, CancellationToken token,
        bool autoAdjust = true, Action<List<int>>? onManualError = null,
        IReadOnlyList<int>? logicalCores = null, IReadOnlyList<int>? scopeCores = null,
        string? scopeLabel = null)
    {
        string yc = FindExe();
        string ycDir = Path.GetDirectoryName(yc)!;
        var current = new List<int>(offsets);
        string algoLabel = string.Join("+", algorithms); // Used in durable history and logs.
        LaunchFailed = false;
        int silentExits = 0;   // consecutive abnormal exits with no output: y-cruncher crashes on launch

        while (true)
        {
            if (token.IsCancellationRequested)
                return (false, current);

            string scope = scopeLabel ?? L.T("all cores");
            List<string> args;
            if (logicalCores is { Count: > 0 })
            {
                // A core-limited stress run requires a config file, not command-line arguments.
                // stdout iteration counts control rounds; allow enough runtime.
                string cfgPath = WriteStressConfig(algorithms, durationSeconds, iterations, logicalCores);
                args = new List<string> { "skip-warnings", "config", cfgPath };
            }
            else
            {
                args = new List<string> { "skip-warnings", "stress", $"-D:{durationSeconds}" };
                args.AddRange(algorithms);
            }
            Log.Write(L.F("=== Starting {0} rounds of {1} · {2} s per round · Scope {3} ===", iterations, algoLabel, durationSeconds, scope)
                      + "\n" + L.T("Run: ") + $"{yc} {string.Join(' ', args)}");

            var ycLog = new StringBuilder();
            var output = new StressOutput(iterations);
            bool stoppedAtTarget = false;
            int returncode = -1;
            Report?.SetProgress(algoLabel, 0, iterations);
            Report?.BeginStats(algoLabel, scopeCores);

            void Handle(string line)
            {
                if (string.IsNullOrEmpty(line)) return;
                ycLog.AppendLine(line);
                int previous = output.Iteration;
                output.Add(line);
                if (output.Iteration != previous)
                {
                    if (previous == 0) Log.Write(L.T("=== Stress test started ==="));
                    Report?.SetProgress(algoLabel, output.Iteration, iterations);
                }
                if (output.Iteration > 0 || output.HasError) Log.Write($"[yc] {line}");
            }

            try
            {
                using var proc = new Process();
                proc.StartInfo.FileName = yc;
                foreach (var a in args) proc.StartInfo.ArgumentList.Add(a);
                proc.StartInfo.WorkingDirectory = ycDir;
                proc.StartInfo.UseShellExecute = false;
                proc.StartInfo.CreateNoWindow = true;
                proc.StartInfo.RedirectStandardOutput = true;
                proc.StartInfo.RedirectStandardError = true;
                proc.StartInfo.StandardOutputEncoding = Encoding.UTF8;
                proc.StartInfo.StandardErrorEncoding = Encoding.UTF8;

                var lines = new BlockingCollection<string>();
                proc.OutputDataReceived += (_, e) => { if (e.Data != null) lines.Add(e.Data); };
                proc.ErrorDataReceived += (_, e) => { if (e.Data != null) lines.Add(e.Data); };

                proc.Start();
                IntPtr job = GetJob();
                if (job == IntPtr.Zero || !AssignProcessToJobObject(job, proc.Handle))
                    Log.Write(L.F("Failed to add y-cruncher to the job object (error {0}); its child processes may survive the test", Marshal.GetLastWin32Error()), "WARN");
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                while (true)
                {
                    if (token.IsCancellationRequested)
                    {
                        TryKill(proc);
                        break;
                    }

                    if (!lines.TryTake(out var line, 100))
                    {
                        if (proc.HasExited && lines.Count == 0) break;
                        continue;
                    }
                    Handle(line);
                    if (output.HasError)
                    {
                        TryKill(proc);
                        break;
                    }
                    if (output.ReachedTarget && !output.Finished)
                    {
                        stoppedAtTarget = TryKill(proc);
                        if (stoppedAtTarget) Log.Write(L.F("Reached {0} rounds, stopping the test", iterations));
                        break;
                    }
                }

                proc.WaitForExit();
                while (lines.TryTake(out var rest)) Handle(rest);
                returncode = proc.HasExited ? proc.ExitCode : -1;

                try { File.WriteAllText(Workspace.NewLogPath("y-cruncher", "log"), ycLog.ToString(), Encoding.UTF8); }
                catch (Exception e) { Log.Write(L.F("Failed to save the y-cruncher log: {0}", e.Message), "WARN"); }
            }
            catch (Exception e)
            {
                Log.Write(L.F("Failed to run y-cruncher: {0}", e.Message), "ERROR");
                return (false, current);
            }

            if (token.IsCancellationRequested)
            {
                Log.Write(L.T("Test stopped by the user"));
                return (false, current);
            }

            if (output.Failed.Count > 0)
            {
                if (!BackoffFailedCores(output.Failed, current, mode, algoLabel, autoAdjust, onManualError, scopeCores))
                    return (false, current);

                Log.Write(L.F("CO adjusted, restarting {0} rounds in 3 s...", iterations));
                if (token.WaitHandle.WaitOne(3000))
                    return (false, current); // Cancelled while waiting.
                continue;
            }

            if (output.Crashed)
            {
                if (!BackoffAfterCrash(current, scopeCores, mode, algoLabel, autoAdjust, onManualError))
                    return (false, current);

                Log.Write(L.F("CO adjusted, restarting {0} rounds in 3 s...", iterations));
                if (token.WaitHandle.WaitOne(3000))
                    return (false, current);
                continue;
            }

            if (output.Passed(returncode, stoppedAtTarget))
            {
                Report?.RoundPassed();
                Log.Write(L.F("✓ All {0} rounds passed", iterations));
                return (true, current);
            }

            if (returncode != 0 && !output.Finished && !output.ReachedTarget)
            {
                Log.Write(L.F("y-cruncher exited abnormally (code={0}) without reporting a failing core", returncode), "WARN");
                string full = ycLog.ToString();
                string tail = full.Length > 500 ? full[^500..] : full;
                Log.Write($"yc_log: {tail}");
                silentExits = full.Length == 0 ? silentExits + 1 : 0;
                if (silentExits >= MaxSilentExits)
                {
                    LaunchFailed = true;
                    Report?.Fail(TestOutcome.LaunchFailed);
                    Log.Write(L.F("y-cruncher crashed on launch {0} times in a row; test stopped. Check that the Visual C++ runtime is fully installed", MaxSilentExits), "ERROR");
                    return (false, current);
                }
                Log.Write(L.F("Restarting {0} rounds in 3 s...", iterations));
                if (token.WaitHandle.WaitOne(3000))
                    return (false, current);
                continue;
            }

            Log.Write(L.T("Test not completed"));
            return (false, current);
        }
    }

    /// <summary>Returns only changed slots. Reject an invalid named core, or stop the whole step if one is at the cap.</summary>
    internal static List<int>? RaiseCo(List<int> current, IReadOnlyList<int>? scope, IReadOnlyList<int>? failed,
                                      Func<int, bool> disabled)
    {
        bool Included(int i) => i >= 0 && i < current.Count && (scope == null || scope.Contains(i)) && !disabled(i);
        if (failed != null && !failed.All(Included)) return null;
        if (failed != null && failed.Any(i => current[i] >= Config.CoMax)) return [];

        var changed = new List<int>();
        for (int i = 0; i < current.Count; i++)
        {
            if (!(failed?.Contains(i) ?? Included(i)) || current[i] >= Config.CoMax) continue;
            current[i] = Math.Min(Config.CoMax, current[i] + Config.StepOnError);
            changed.Add(i);
        }
        return changed;
    }

    /// <summary>Error on specific logical cores: in auto mode back off their physical cores by StepOnError and apply,
    /// returning true so the caller reruns. Returns false (caller stops) in manual mode or if applying fails.</summary>
    private static bool BackoffFailedCores(
        SortedSet<int> failedLogical, List<int> current, string mode, string phase,
        bool autoAdjust, Action<List<int>>? onManualError, IReadOnlyList<int>? scopeCores = null)
    {
        var crashedLogical = failedLogical.ToList();
        // Map logical core to OS core and then SMU slot before indexing CO offsets.
        var crashedSlots = crashedLogical
            .Select(CoreTopology.PhysicalOf)
            .Select(RyzenSmu.OsCoreToSlot)
            .Distinct().OrderBy(x => x).ToList();

        Log.Write(L.F("Failing logical cores: [{0}]", string.Join(", ", crashedLogical)) + "  "
                  + L.F("Physical cores: [{0}]", string.Join(", ", crashedSlots)), "WARN");

        if (!autoAdjust)
        {
            // Manual mode reports an error without changing offsets.
            Log.Write(L.T("Manual mode: failing core detected, CO not changed, test stopped"), "WARN");
            Report?.AddEvent("core_error", phase, crashedLogical, crashedSlots);
            Report?.Fail(TestOutcome.CoreError);
            onManualError?.Invoke(crashedSlots);
            return false;
        }

        if (!RefreshBaselineFromCpu(current))
        {
            Report?.AddEvent("core_error", phase, crashedLogical, crashedSlots);
            Report?.Fail(TestOutcome.Error);
            return false;
        }

        var before = new List<int>(current);
        var changed = RaiseCo(current, scopeCores, crashedSlots, RyzenSmu.IsSlotDisabled);
        if (changed == null)
        {
            Log.Write(L.T("The failing core is outside the test scope, CO not changed"), "ERROR");
            Report?.AddEvent("core_error", phase, crashedLogical, crashedSlots);
            Report?.Fail(TestOutcome.CoreError);
            return false;
        }
        if (changed.Count == 0)
        {
            var atMax = crashedSlots.Where(s => current[s] >= Config.CoMax);
            Log.Write(L.F("CO of failing cores [{0}] is already at the +{1} limit (no room to back off); the cause is most likely not CO, stopping this stage", string.Join(", ", atMax), Config.CoMax), "ERROR");
            Report?.AddEvent("core_error", phase, crashedLogical, crashedSlots);
            Report?.Fail(TestOutcome.CoLimit);
            return false;
        }

        Log.WriteCo(L.F("Failing cores CO +{0}:", Config.StepOnError), current, before);
        return ApplyBackoff(mode, phase, before, current, changed, crashedLogical, crashedSlots);
    }

    /// <summary>
    /// A y-cruncher crash without a named core backs off every participating core below the CO ceiling.
    /// Stop if another crash occurs with every participating core already at the ceiling.
    /// Manual mode only notifies and returns false.
    /// </summary>
    private static bool BackoffAfterCrash(
        List<int> current, IReadOnlyList<int>? scopeCores, string mode, string phase,
        bool autoAdjust, Action<List<int>>? onManualError)
    {
        if (!autoAdjust)
        {
            // A process crash in manual mode also leaves CO unchanged.
            Log.Write(L.T("Manual mode: y-cruncher crashed (treated as CO instability), CO not changed, test stopped"), "WARN");
            Report?.AddEvent("crash", phase, [], []);
            Report?.Fail(TestOutcome.CoreError);
            onManualError?.Invoke(new List<int>());
            return false;
        }

        if (!RefreshBaselineFromCpu(current))
        {
            Report?.AddEvent("crash", phase, [], []);
            Report?.Fail(TestOutcome.Error);
            return false;
        }
        var before = new List<int>(current);
        var changed = RaiseCo(current, scopeCores, null, RyzenSmu.IsSlotDisabled);
        if (changed is not { Count: > 0 })
        {
            Log.Write(scopeCores is { Count: > 0 }
                ? L.F("y-cruncher crashed, but every core in the test scope is already at the +{0} CO limit (no room to back off); the cause is most likely not CO, stopping this stage", Config.CoMax)
                : L.F("y-cruncher crashed, but every core is already at the +{0} CO limit (no room to back off); the cause is most likely not CO, stopping this stage", Config.CoMax), "ERROR");
            Report?.AddEvent("crash", phase, [], []);
            Report?.Fail(TestOutcome.CoLimit);
            return false;
        }

        Log.WriteCo(L.F("y-cruncher crashed, affected cores CO +{0}:", Config.StepOnError), current, before, "WARN");
        return ApplyBackoff(mode, phase, before, current, changed, [], []);
    }

    private static bool ApplyBackoff(string mode, string phase, List<int> before, List<int> current, List<int> changed,
                                     List<int> logical, List<int> failed)
    {
        bool named = failed.Count > 0;
        // Tuning persists the intent before writing. Only confirmed changes count in the UI.
        var time = DateTime.Now;
        bool ok = Tuning.Apply(current, mode, phase, named ? "backoff" : "yc-crash-backoff", changed, out var observed);
        Report?.AddEvent(named ? "core_error" : "crash", phase, logical, failed, before, current, time, observed);
        if (!ok)
        {
            for (int i = 0; i < current.Count; i++)
                current[i] = observed != null && i < observed.Count && observed[i] is int actual ? actual : before[i];
            Log.Write(L.T("Failed to apply CO"), "ERROR");
            Report?.Fail(TestOutcome.WriteFailed);
            return false;
        }
        if (Report != null && Workspace.LoadState() is { } state)
        {
            state.Offsets = current;
            state.CoreHistory = Report.CoreSnapshot().History;
            Workspace.SaveState(state);
        }
        return true;
    }

    /// <summary>Refreshes offsets from CPU before backoff to include manual changes during the test.
    /// Rejects an all-zero readback against nonzero cached offsets, unless all zeros were applied on purpose,
    /// and leaves fused-off slots alone.</summary>
    public static bool RefreshBaselineFromCpu(List<int> current, bool log = true)
    {
        var live = RyzenSmu.ReadCompleteOffsets(current.Count, out var readings);
        if (live == null || (live.All(v => v == 0) && current.Any(v => v != 0) && !LastWriteWasAppliedZero()))
        {
            Report?.CoUnavailable(live == null ? readings : null);
            if (log) Log.Write(L.T("Cannot read CO on every active core, test stopped"), "ERROR");
            return false;
        }

        bool changed = false;
        for (int i = 0; i < current.Count; i++)
        {
            if (RyzenSmu.IsSlotDisabled(i)) continue;
            if (current[i] != live[i]) { current[i] = live[i]; changed = true; }
        }
        if (changed && log)
            Log.WriteCo(L.T("Current CPU CO:"), current, level: "WARN");
        return true;
    }

    private static bool LastWriteWasAppliedZero() =>
        Journal.ReadLastEntry() is { Reason: Journal.ManualInTest or Journal.ManualTakeover or Journal.AiApply } last
        && last.Offsets.All(v => v == 0);

    private static bool TryKill(Process proc)
    {
        try
        {
            if (proc.HasExited) return false;
            proc.Kill(entireProcessTree: true);
            return true;
        }
        catch { return false; }
    }
}
