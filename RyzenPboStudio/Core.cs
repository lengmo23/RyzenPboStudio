using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace RyzenPboStudio;

/// <summary>User-adjustable tuning settings.</summary>
internal static class Config
{
    public const int DefaultDuration = 120;
    public const int DefaultVt3 = 20;
    public const int DefaultBkt = 10;
    public const int DefaultSvt = 10;
    public const int DefaultStepOnError = 2;
    public const int MaxStepOnError = 5;
    // Auto-mode CO backoff per reported error; loaded from profiles\setting.json.
    public static int StepOnError { get; set; } = DefaultStepOnError;
    public const int CoMin = -50;
    public const int CoMax = 30;      // highest CO the SMU accepts; backoff stops here.
}

/// <summary>Writes each session's log to a separate file and streams lines to the UI.</summary>
internal static class Log
{
    private static readonly object FileLock = new();
    private static readonly string RunFile = Path.Combine(Workspace.LogsDir,
        $"run_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Environment.ProcessId}.log");
    private static StreamWriter? _writer;
    private static bool _writeFailureReported;
    private static DateTime _lastDay;

    public static event Action<string>? OnLine;

    /// <summary>
    /// Writes one entry stamped with the time, and the date on the first entry of each day. INFO carries no level tag.
    /// Further lines of a multi-line message are indented under the first; a leading newline adds a blank line before it.
    /// </summary>
    public static void Write(string msg, string level = "INFO")
    {
        msg = msg.Replace("\r\n", "\n");
        bool gap = msg.StartsWith('\n');
        var now = DateTime.Now;
        lock (FileLock)
        {
            string stamp = now.Date != _lastDay ? $"{now:yyyy-MM-dd HH:mm:ss}" : $"{now:HH:mm:ss}";
            _lastDay = now.Date;
            string line = (gap ? "\r\n" : "") + $"[{stamp}] " + (level == "INFO" ? "" : $"[{level}] ")
                          + string.Join("\r\n  ", msg.TrimStart('\n').Split('\n'));
            try
            {
                if (_writer == null)
                {
                    Directory.CreateDirectory(Workspace.LogsDir);
                    _writer = new StreamWriter(
                        new FileStream(RunFile, FileMode.CreateNew, FileAccess.Write, FileShare.Read),
                        new UTF8Encoding(false)) { AutoFlush = true };
                }
                _writer.WriteLine(line);
            }
            catch (Exception e)
            {
                if (!_writeFailureReported)
                {
                    _writeFailureReported = true;
                    OnLine?.Invoke($"[{now:HH:mm:ss}] [WARN] " + L.F("Failed to save the run log: {0}", e.Message));
                }
            }
            OnLine?.Invoke(line);
        }
    }

    private const int EarlierLogCount = 2;

    /// <summary>Saves <paramref name="header"/>, this session's full log and the latest earlier ones as one file. The
    /// displayed text is used when the log file could not be written.</summary>
    public static void Export(string path, string displayed, string header)
    {
        string current;
        lock (FileLock)
            current = _writer == null || _writeFailureReported ? displayed : ReadShared(RunFile);
        File.WriteAllText(path, Compose(header, current, Workspace.LogsDir, RunFile), new UTF8Encoding(false));
    }

    internal static string Compose(string header, string current, string logsDir, string runFile)
    {
        var sb = new StringBuilder(header);
        sb.AppendLine(Section(L.T("Log of this session"))).AppendLine(current.TrimEnd());
        int left = EarlierLogCount;
        // File names start with the time, so the name order is the session order.
        string[] files = Directory.Exists(logsDir) ? Directory.GetFiles(logsDir, "run_*.log") : [];
        foreach (string file in files.OrderByDescending(Path.GetFileName, StringComparer.Ordinal))
        {
            if (left == 0) break;
            if (Path.GetFileName(file) == Path.GetFileName(runFile)) continue;
            string text;
            try { text = ReadShared(file).TrimEnd(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            // A session that only started has one line and would push out the one that crashed.
            if (!text.Contains('\n')) continue;
            sb.AppendLine().AppendLine(Section(L.F("Earlier log: {0}", Path.GetFileName(file)))).AppendLine(text);
            left--;
        }
        // Paths can contain the Windows user name.
        return Regex.Replace(sb.ToString(), @"\b[A-Z]:\\Users\\[^\\\r\n]+", "%USERPROFILE%", RegexOptions.IgnoreCase);
    }

    internal static string Section(string title) => $"===== {title} =====";

    private static string ReadShared(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Per-core CO as one entry: the title, then one aligned line per core; fused-off slots are skipped. A full list on
    /// a two-CCD CPU puts CCD1 beside CCD0. With <paramref name="before"/> only the changed cores are listed, one per
    /// line, as "Core n  a → b".
    /// </summary>
    public static void WriteCo(string title, IReadOnlyList<int> co, IReadOnlyList<int>? before = null, string level = "INFO")
    {
        var slots = Enumerable.Range(0, co.Count)
            .Where(i => !RyzenSmu.IsSlotDisabled(i) && (before == null || i >= before.Count || before[i] != co[i]))
            .ToList();
        if (before != null && slots.Count == 0)
        {
            Write(L.F("{0} unchanged", title), level);
            return;
        }
        var lines = new List<string> { title };
        if (before != null)
            lines.AddRange(slots.Select(i => i < before.Count ? $"Core {i:D2}  {before[i],3} → {co[i],3}" : $"Core {i:D2}  {co[i],3}"));
        else lines.AddRange(CoRows(co));
        Write(string.Join("\n", lines), level);
    }

    /// <summary>One aligned line per core, with CCD1 beside CCD0; fused-off slots are skipped.</summary>
    internal static List<string> CoRows(IReadOnlyList<int> co)
    {
        var slots = Enumerable.Range(0, co.Count).Where(i => !RyzenSmu.IsSlotDisabled(i)).ToList();
        // The SMU numbers CCD1's slots after CCD0's.
        int half = CoreTopology.CcdCount == 2 ? co.Count / 2 : co.Count;
        var left = slots.Where(i => i < half).Select(i => $"Core {i:D2}  {co[i],3}").ToList();
        var right = slots.Where(i => i >= half).Select(i => $"Core {i:D2}  {co[i],3}").ToList();
        var rows = new List<string>();
        for (int r = 0; r < Math.Max(left.Count, right.Count); r++)
            rows.Add(r >= right.Count ? left[r] : (r < left.Count ? left[r] : "").PadRight(16) + right[r]);
        return rows;
    }
}

/// <summary>Persisted test state; JSON property names must remain compatible across versions.</summary>
internal sealed class TestState
{
    [JsonPropertyName("offsets")] public List<int> Offsets { get; set; } = new();
    [JsonPropertyName("test_round")] public int TestRound { get; set; }
    [JsonPropertyName("test_mode")] public string TestMode { get; set; } = "VT3";
    [JsonPropertyName("seq_phase")] public string? SeqPhase { get; set; }
    [JsonPropertyName("duration_seconds")] public int? DurationSeconds { get; set; }
    [JsonPropertyName("single_rounds")] public int? SingleRounds { get; set; }
    [JsonPropertyName("auto_adjust")] public bool? AutoAdjust { get; set; }
    [JsonPropertyName("core_history"), JsonConverter(typeof(HistoryConverter))]
    public CoreHistory? CoreHistory { get; set; }

    // Optional chart data must never invalidate the test mode, scope or recovery offsets.
    private sealed class HistoryConverter : JsonConverter<CoreHistory>
    {
        public override CoreHistory? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            using var value = JsonDocument.ParseValue(ref reader);
            try { return value.Deserialize<CoreHistory>(options); }
            catch (JsonException) { return null; }
        }

        public override void Write(Utf8JsonWriter writer, CoreHistory value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value, options);
    }
    [JsonPropertyName("iterations_map")] public Dictionary<string, int>? IterationsMap { get; set; }
    // Sequential / combined plan of the interrupted run; older state files only have IterationsMap.
    [JsonPropertyName("multi_test")] public MultiTestSettings? MultiTest { get; set; }
    // Scope values: ALL, one CCD, each CCD in turn, or custom cores.
    // EACH stores the current CCD so crash recovery can resume there.
    [JsonPropertyName("test_scope")] public string? TestScope { get; set; }
    [JsonPropertyName("scope_ccd")] public int? ScopeCcd { get; set; }
    [JsonPropertyName("scope_cores")] public List<int>? ScopeCores { get; set; }
    [JsonPropertyName("timestamp")] public double Timestamp { get; set; }

    // Older state files omit both fields. Keep the current selections in that case.
    public (bool AutoAdjust, int SingleRounds) ResumeSettings(bool autoAdjust, int singleRounds) =>
        (AutoAdjust ?? autoAdjust, SingleRounds is > 0 ? SingleRounds.Value : singleRounds);
}

/// <summary>One applied_pbo.ndjson record of the PBO limits in effect; null marks a value that is not known.</summary>
internal sealed class PboSnapshot
{
    [JsonPropertyName("ts")] public string? Ts { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("fmax")] public uint? Fmax { get; set; }
    [JsonPropertyName("ppt")] public int? Ppt { get; set; }
    [JsonPropertyName("edc")] public int? Edc { get; set; }
    [JsonPropertyName("tdc")] public int? Tdc { get; set; }
    [JsonIgnore] public bool HasValues => Fmax != null || Ppt != null || Edc != null || Tdc != null;
}

/// <summary>One applied_cs.ndjson record of the Curve Shaper margins in effect, flattened as tier * 3 + column like
/// cs_state.json; null margins mark values that could not be read back.</summary>
internal sealed class CsSnapshot
{
    [JsonPropertyName("ts")] public string? Ts { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("margins")] public List<int>? Margins { get; set; }
}

/// <summary>Runs a child process with captured output and a timeout.</summary>
internal static class ProcUtil
{
    public static (int code, string output) Capture(
        string exe, IEnumerable<string> args, string? workingDir, int timeoutMs)
    {
        using var p = new Process();
        p.StartInfo.FileName = exe;
        foreach (var a in args) p.StartInfo.ArgumentList.Add(a);
        if (workingDir != null) p.StartInfo.WorkingDirectory = workingDir;
        p.StartInfo.UseShellExecute = false;
        p.StartInfo.CreateNoWindow = true;
        p.StartInfo.RedirectStandardOutput = true;
        p.StartInfo.RedirectStandardError = true;
        p.StartInfo.StandardOutputEncoding = Encoding.UTF8;
        p.StartInfo.StandardErrorEncoding = Encoding.UTF8;

        var sb = new StringBuilder();
        p.OutputDataReceived += (_, e) => { if (e.Data != null) sb.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) sb.AppendLine(e.Data); };

        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        if (!p.WaitForExit(timeoutMs))
        {
            try { p.Kill(entireProcessTree: true); } catch { /* ignore */ }
        }
        p.WaitForExit();

        return (p.HasExited ? p.ExitCode : -1, sb.ToString());
    }
}

/// <summary>Application paths and runtime state files.</summary>
internal static class Workspace
{
    /// <summary>Executable directory used to locate external tools.</summary>
    public static readonly string BaseDir =
        AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

    /// <summary>Directory for session logs and y-cruncher output.</summary>
    public static string LogsDir => Path.Combine(BaseDir, "logs");

    /// <summary>Directory for CO history, recovery state, CS settings, and calibration.</summary>
    public static string ProfilesDir => Path.Combine(BaseDir, "profiles");

    /// <summary>Directory for bundled and user DRAM OC configurations (import/export default).</summary>
    public static string DramDir => Path.Combine(BaseDir, "dram");

    public static string StateFile => Path.Combine(ProfilesDir, "test_state.json");
    public static string InProgressFlag => Path.Combine(ProfilesDir, "test_in_progress");
    public static string FinalOffsets => Path.Combine(ProfilesDir, "final_offsets.txt");

    /// <summary>Creates a timestamped path under logs.</summary>
    public static string NewLogPath(string prefix, string ext) =>
        Path.Combine(LogsDir, $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}.{ext}");

    /// <summary>Legacy runtime files were stored beside the executable.</summary>
    private static readonly string[] LegacyProfileFiles =
    {
        "undervolt_state.json", "test_in_progress", "final_offsets.txt",
        "applied_offsets.ndjson", "cs_state.json", "co_profile.json", "tel_calib.json",
    };

    private static readonly string[] LegacyLogFiles = { "y-cruncher.log", "undervolt_log.txt" };

    /// <summary>
    /// Creates runtime directories and migrates files from the old executable directory.
    /// Call before reading the crash marker or CO history so upgrades preserve recovery.
    /// </summary>
    public static void EnsureLayout()
    {
        try { Directory.CreateDirectory(LogsDir); } catch { /* Report directory errors when writing. */ }
        try { Directory.CreateDirectory(ProfilesDir); } catch { /* Report directory errors when writing. */ }
        try { Directory.CreateDirectory(DramDir); } catch { /* Report directory errors when writing. */ }

        foreach (string name in LegacyProfileFiles)
            MoveLegacy(Path.Combine(BaseDir, name), Path.Combine(ProfilesDir, name));
        foreach (string name in LegacyLogFiles)
            MoveLegacy(Path.Combine(BaseDir, name), Path.Combine(LogsDir, name));
        // The recovery state was named undervolt_state.json before 3.0.1.
        MoveLegacy(Path.Combine(ProfilesDir, "undervolt_state.json"), StateFile);
    }

    /// <summary>Migrates a legacy file without replacing newer data at the destination.</summary>
    private static void MoveLegacy(string from, string to)
    {
        try
        {
            if (File.Exists(from) && !File.Exists(to))
                File.Move(from, to);
        }
        catch
        {
            // Keep the legacy file if migration fails; startup can continue.
        }
    }

    public static void ClearState()
    {
        try { if (File.Exists(StateFile)) File.Delete(StateFile); } catch { }
    }

    private const string AiMark = "ai ";

    /// <summary>Marks a test active and whether AI started it; an uncleared marker indicates an interrupted run.</summary>
    public static void MarkInProgress(bool byAi)
    {
        try { DurableIO.WriteAllText(InProgressFlag, $"{(byAi ? AiMark : "")}start {DateTime.Now:O}"); } catch { }
    }

    public static void ClearInProgress()
    {
        try { if (File.Exists(InProgressFlag)) File.Delete(InProgressFlag); } catch { }
    }

    public static bool WasInterrupted() => File.Exists(InProgressFlag);

    /// <summary>The interrupted test was started by AI.</summary>
    public static bool InterruptedByAi()
    {
        try { return File.Exists(InProgressFlag) && File.ReadAllText(InProgressFlag).StartsWith(AiMark, StringComparison.Ordinal); }
        catch { return false; }
    }

    public static void SaveState(TestState state)
    {
        try
        {
            string json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            DurableIO.WriteAllText(StateFile, json); // Flush and replace atomically.
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to save the state: {0}", e.Message), "WARN");
        }
    }

    public static TestState? LoadState()
    {
        try
        {
            if (File.Exists(StateFile))
            {
                return JsonSerializer.Deserialize<TestState>(
                    File.ReadAllText(StateFile),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to read the state: {0}", e.Message), "WARN");
        }
        return null;
    }

    /// <summary>Reads recent power or bug-check events for recovery logs, not crash detection.</summary>
    public static bool RecentKernelPowerEvent()
    {
        try
        {
            var (_, output) = ProcUtil.Capture(
                "wevtutil",
                new[]
                {
                    "qe", "System",
                    "/q:*[System[(EventID=41 or EventID=1001)]]",
                    "/c:1", "/f:text",
                },
                null, 15000);

            if (output.Contains("Event ID: 41") || output.Contains("Event ID: 1001"))
                return true;
        }
        catch
        {
            // Treat event-log query failure as no event.
        }
        return false;
    }
}

/// <summary>Flushes writes to disk before atomic replacement or append.</summary>
internal static class DurableIO
{
    public static void WriteAllText(string path, string text, string? backup = null)
    {
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None,
                                       4096, FileOptions.WriteThrough))
        using (var w = new StreamWriter(fs, new UTF8Encoding(false)))
        {
            w.Write(text);
            w.Flush();
            fs.Flush(flushToDisk: true); // Flush through the OS cache to disk.
        }
        if (backup != null) File.Replace(tmp, path, backup);
        else File.Move(tmp, path, overwrite: true); // Same-volume replacement prevents a partial state file.
    }

    public static void AppendLine(string path, string line)
    {
        using var fs = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read,
                                      4096, FileOptions.WriteThrough);
        long start = fs.Length;
        try
        {
            // A torn last line must not swallow the first valid record after a power loss.
            if (start > 0)
            {
                fs.Seek(-1, SeekOrigin.End);
                if (fs.ReadByte() != '\n') fs.WriteByte((byte)'\n');
            }
            byte[] bytes = new UTF8Encoding(false).GetBytes(line + "\n");
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(flushToDisk: true);
        }
        catch
        {
            // Even a complete JSON line is uncommitted if the flush failed.
            fs.SetLength(start);
            fs.Flush(flushToDisk: true);
            throw;
        }
    }
}

/// <summary>One persisted CO application record.</summary>
internal sealed class AppliedEntry
{
    [JsonPropertyName("ts")] public string Ts { get; set; } = "";
    [JsonPropertyName("mode")] public string Mode { get; set; } = "";
    [JsonPropertyName("phase")] public string? Phase { get; set; }
    [JsonPropertyName("reason")] public string Reason { get; set; } = "";
    [JsonPropertyName("offsets")] public List<int> Offsets { get; set; } = new();
}

/// <summary>
/// Append and flush each CO group before writing the CPU.
/// A crash can damage only the final NDJSON line, which readers skip.
/// </summary>
internal static class Journal
{
    public static string FilePath => Path.Combine(Workspace.ProfilesDir, "applied_offsets.ndjson");

    /// <summary>Manual CO applied while idle takes ownership and skips recovery backoff.</summary>
    public const string ManualTakeover = "manual-takeover";

    /// <summary>Manual CO applied during a test still receives crash backoff.</summary>
    public const string ManualInTest = "manual-in-test";

    // A manual run without a readable baseline must not inherit an older test's CO on restart.
    public const string UnreadBaseline = "baseline-unreadable";

    /// <summary>CO applied by AI while idle; it takes no ownership, so crash recovery backs off.</summary>
    public const string AiApply = "ai-apply";

    public static void Record(IReadOnlyList<int> offsets, string mode, string? phase, string reason)
    {
        try
        {
            var entry = new AppliedEntry
            {
                Ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                Mode = mode,
                Phase = phase,
                Reason = reason,
                Offsets = new List<int>(offsets),
            };
            DurableIO.AppendLine(FilePath, JsonSerializer.Serialize(entry));
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to write the CO log: {0}", e.Message), "WARN");
        }
    }

    /// <summary>Reads the last valid record, skipping a damaged tail line.</summary>
    public static AppliedEntry? ReadLastEntry(string? path = null)
    {
        var entry = NdjsonJournal.ReadLast<AppliedEntry>(path ?? FilePath,
            e => e.Reason == UnreadBaseline || e.Offsets is { Count: > 0 });
        return entry?.Reason == UnreadBaseline ? null : entry;
    }

    public static List<int>? ReadLastOffsets() => ReadLastEntry()?.Offsets;
}

/// <summary>Append-only ndjson history shared by the PBO and CS journals.</summary>
internal static class NdjsonJournal
{
    public static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");

    /// <summary>Reads the last valid record that matches, skipping a damaged tail line.</summary>
    public static T? ReadLast<T>(string path, Func<T, bool> match) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            string[] lines = File.ReadAllLines(path);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                try
                {
                    if (JsonSerializer.Deserialize<T>(line) is { } rec && match(rec)) return rec;
                }
                catch
                {
                    // Skip a damaged record and continue backward.
                }
            }
        }
        catch
        {
            // Treat a read failure as no history.
        }
        return null;
    }
}

/// <summary>
/// PBO limit history: a record at each test start and after each PBO Apply, including mid-test changes.
/// Crash recovery uses the latest observation, including an explicit unreadable baseline.
/// Startup uses only a saved manual Apply or an explicit AI save.
/// </summary>
internal static class PboJournal
{
    internal const string FileName = "applied_pbo.ndjson";
    public static string FilePath => Path.Combine(Workspace.ProfilesDir, FileName);

    public const string ManualApply = "manual-apply";
    public const string ManualReadback = "manual-readback"; // Partial apply: recovery only.
    public const string AiApply = "ai-apply"; // Restored after a crash but not at boot.
    public const string AiSave = "ai-save";   // Saved by AI for boot, like a manual Apply.
    public const string TestStart = "test-start";

    // An explicit unreadable recovery baseline blocks reuse of an earlier test's values.
    internal static bool Valid(PboSnapshot s, string? reason) =>
        (s.Fmax is null or >= 1000 and <= 7000) && (s.Ppt is null or >= 1 and <= 1000)
        && (s.Edc is null or >= 1 and <= 1000) && (s.Tdc is null or >= 1 and <= 1000)
        && (reason is TestStart or AiApply or ManualReadback || s.HasValues && (reason is null or ManualApply or AiSave));

    public static bool Record(PboSnapshot snap, string reason, string? path = null)
    {
        if (!Valid(snap, reason)) return false;
        try
        {
            snap.Ts = NdjsonJournal.Now();
            snap.Reason = reason;
            DurableIO.AppendLine(path ?? FilePath, JsonSerializer.Serialize(snap));
            return true;
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to write the PBO log: {0}", e.Message), "WARN");
            return false;
        }
    }

    public static PboSnapshot? ReadLast(string? path = null) =>
        NdjsonJournal.ReadLast<PboSnapshot>(path ?? FilePath, s => Valid(s, s.Reason));

    /// <summary>The last record the startup apply may write.</summary>
    public static PboSnapshot? ReadLastSaved(string? path = null) =>
        NdjsonJournal.ReadLast<PboSnapshot>(path ?? FilePath, s => (s.Reason is ManualApply or AiSave) && Valid(s, s.Reason));
}

/// <summary>
/// Curve Shaper history in applied_cs.ndjson: a record at each test start and after each CS Apply, including
/// mid-test changes. Crash recovery restores the last record.
/// </summary>
internal static class CsJournal
{
    public static string FilePath => Path.Combine(Workspace.ProfilesDir, "applied_cs.ndjson");

    public const string ManualApply = PboJournal.ManualApply;
    public const string AiApply = PboJournal.AiApply;
    public const string TestStart = PboJournal.TestStart;

    public static void Record(CsSnapshot snap, string reason)
    {
        try
        {
            snap.Ts = NdjsonJournal.Now();
            snap.Reason = reason;
            DurableIO.AppendLine(FilePath, JsonSerializer.Serialize(snap));
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to write the CS log: {0}", e.Message), "WARN");
        }
    }

    public static CsSnapshot? ReadLast() => NdjsonJournal.ReadLast<CsSnapshot>(FilePath, _ => true);
}

/// <summary>Persists CO history before applying offsets to the CPU.</summary>
internal static class Tuning
{
    public static bool Apply(IReadOnlyList<int> offsets, string mode, string? phase, string reason,
                             IReadOnlyCollection<int>? slots = null) =>
        Apply(offsets, mode, phase, reason, slots, out _);

    public static bool Apply(IReadOnlyList<int> offsets, string mode, string? phase, string reason,
                             IReadOnlyCollection<int>? slots, out List<int?>? observed)
    {
        observed = null;
        // An unverifiable request must not become a crash-recovery target.
        if (!RyzenSmu.HasCoReadback || offsets.Any(v => v is < Config.CoMin or > Config.CoMax))
        {
            observed = [];
            return false;
        }
        Journal.Record(offsets, mode, phase, reason); // Persist offsets first.
        bool ok = RyzenSmu.SetOffsets(offsets, slots); // Then apply and verify the selected cores.
        if (!ok)
        {
            // A failed write may leave some cores changed; preserve the observed state for crash recovery.
            if (RyzenSmu.ReadCompleteOffsets(offsets.Count, out observed) is { } complete)
            {
                Journal.Record(complete, mode, phase, "write-verification-failed");
                Log.WriteCo(L.T("Current CPU CO:"), complete, level: "WARN");
            }
            else Log.Write(L.T("Current CO: not read"), "WARN");
            observed ??= [];
        }
        return ok;
    }
}
