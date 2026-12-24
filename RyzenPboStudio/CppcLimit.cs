using System.Text.Json;
using System.Text.Json.Serialization;
using OpenHardwareMonitor.Hardware;   // GroupAffinity
using ZenStates.Core;

namespace RyzenPboStudio;

/// <summary>Per-CCD frequency limit through the CPPC request MSR. Only MaxPerf (CPPC_REQ[7:0]) is written, on every
/// SMT thread of a core; the limit is volatile and Windows restores the default after a restart, so the saved limit
/// can be written again by the logon autostart.
/// One MaxPerf gives the same clock on every core of a CCD; it is found by measuring the CCD with processor idle
/// disabled, so every core runs at its allowed clock without a synthetic load.</summary>
internal static class CppcLimit
{
    private const uint CapMsr = 0xC00102B0;      // CPPC_CAP1: [7:0] Lowest, [23:16] Nominal, [31:24] Highest
    private const uint EnableMsr = 0xC00102B1;   // CPPC_ENABLE: bit 0
    private const uint ReqMsr = 0xC00102B3;      // CPPC_REQ: [7:0] MaxPerf, [15:8] MinPerf

    public const int MinTargetMHz = 1000, MaxTargetMHz = 7000;
    private const double ToleranceMHz = 10;      // measurement noise allowed above the target
    private const int MaxSteps = 6;              // measurements per calibration
    private const int SettleMs = 800, SampleMs = 1500, FrameMs = 100;

    private static bool? _supported;

    /// <summary>One CPU thread's CPPC fields.</summary>
    public readonly record struct ThreadPerf(int Logical, int Highest, int Nominal, int Lowest, int MinPerf, int MaxPerf);

    /// <summary>Result of one core: final MaxPerf and the frequency measured with it (NaN when not measured).</summary>
    public readonly record struct CoreResult(int Slot, int Perf, int Highest, double MHz);

    private sealed class Entry
    {
        [JsonPropertyName("ccd")] public int Ccd { get; set; }
        [JsonPropertyName("target_mhz")] public int TargetMHz { get; set; }
        /// <summary>Logical CPU → MaxPerf written by the limit.</summary>
        [JsonPropertyName("applied")] public Dictionary<int, int> Applied { get; set; } = new();
        /// <summary>AI limits only: MaxPerf of the threads that were limited before; the others go back to Highest.</summary>
        [JsonPropertyName("before"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int, int>? Before { get; set; }
        /// <summary>AI limits only: written again at startup like the user's.</summary>
        [JsonPropertyName("startup"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Startup { get; set; }
        /// <summary>AI limits on single cores only: slot → measured MHz of every core; target_mhz is then the highest of them.</summary>
        [JsonPropertyName("core_mhz"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int, int>? CoreMHz { get; set; }
    }

    private static string FilePath => Path.Combine(Workspace.ProfilesDir, "cppc_limit.json");
    /// <summary>Limits set by AI, kept apart so they never replace the user's.</summary>
    private static string AiFilePath => Path.Combine(Workspace.ProfilesDir, "cppc_limit_ai.json");

    /// <summary>Zen4 / Zen5 with CPPC enabled in the BIOS and its MSRs readable.</summary>
    public static bool IsSupported
    {
        get
        {
            if (_supported is { } s) return s;
            int lp = Slots(0).Select(LogicalOf).FirstOrDefault(l => l.Count > 0)?[0] ?? -1;
            _supported = IsZen4OrLater() && lp >= 0
                && Read(lp, EnableMsr) is { } en && (en & 1) != 0
                && Read(lp, CapMsr) is { } cap && ((cap >> 24) & 0xFF) > 0;
            return _supported.Value;
        }
    }

    public static bool IsZen4OrLater()
    {
        lock (RyzenSmu.IoLock)
        {
            var info = RyzenSmu.SharedCpu.info;
            return info.family >= Cpu.Family.FAMILY_1AH
                || info.family == Cpu.Family.FAMILY_19H
                   && info.codeName is not (Cpu.CodeName.Vermeer or Cpu.CodeName.Chagall or Cpu.CodeName.Milan
                                            or Cpu.CodeName.Cezanne or Cpu.CodeName.Rembrandt);
        }
    }

    public static int CoresPerCcd
    {
        get
        {
            var topo = RyzenSmu.SharedCpu.info.topology;
            uint per = topo.physicalCores > 0 && topo.ccds > 0 ? topo.physicalCores / topo.ccds : Math.Max(1u, topo.coresPerCcx);
            return per > 0 ? (int)per : 8;
        }
    }

    /// <summary>Enabled SMU slots of a CCD.</summary>
    public static List<int> Slots(int ccd)
    {
        int per = CoresPerCcd;
        return Enumerable.Range(ccd * per, per)
            .Where(s => s < RyzenSmu.SlotCount && !RyzenSmu.IsSlotDisabled(s) && RyzenSmu.SlotToOsCore(s) >= 0)
            .ToList();
    }

    /// <summary>Logical CPUs (group 0) of a slot.</summary>
    public static List<int> LogicalOf(int slot)
    {
        int os = RyzenSmu.SlotToOsCore(slot);
        return os < 0 ? new List<int>()
            : CoreTopology.LogicalCoresOfPhysical(new[] { os }).Where(l => l is >= 0 and < 64).OrderBy(l => l).ToList();
    }

    private static ulong? Read(int lp, uint msr)
    {
        lock (RyzenSmu.IoLock)
        {
            try
            {
                uint eax = 0, edx = 0;
                return RyzenSmu.SharedCpu.ReadMsrTx(msr, ref eax, ref edx, GroupAffinity.Single(0, lp))
                    ? ((ulong)edx << 32) | eax : null;
            }
            catch { return null; }
        }
    }

    public static ThreadPerf? ReadThread(int lp)
    {
        if (Read(lp, CapMsr) is not { } cap || Read(lp, ReqMsr) is not { } req) return null;
        return new ThreadPerf(lp, (int)(cap >> 24) & 0xFF, (int)(cap >> 16) & 0xFF, (int)cap & 0xFF,
                              (int)(req >> 8) & 0xFF, (int)req & 0xFF);
    }

    /// <summary>Writes MaxPerf on one thread, keeping the other CPPC_REQ fields, and verifies the readback.
    /// Refused when CPPC is off or perf is outside [MinPerf, Highest].</summary>
    private static bool WriteThread(int lp, int perf)
    {
        lock (RyzenSmu.IoLock)
        {
            if (Read(lp, EnableMsr) is not { } en || (en & 1) == 0) return false;
            if (Read(lp, CapMsr) is not { } cap || Read(lp, ReqMsr) is not { } req) return false;
            int highest = (int)(cap >> 24) & 0xFF, minPerf = (int)(req >> 8) & 0xFF;
            if (perf <= 0 || perf < minPerf || perf > highest) return false;
            if ((int)(req & 0xFF) == perf) return true;

            ulong v = (req & ~0xFFUL) | (uint)perf;
            try
            {
                if (!RyzenSmu.SharedCpu.WriteMsrTx(ReqMsr, (uint)v, (uint)(v >> 32), GroupAffinity.Single(0, lp))) return false;
            }
            catch { return false; }
            return Read(lp, ReqMsr) is { } back && (int)(back & 0xFF) == perf;
        }
    }

    /// <summary>Writes MaxPerf on every thread of the given logical CPUs; false at the first failure.</summary>
    private static bool WriteAll(IEnumerable<int> lps, int perf) => lps.All(lp => WriteThread(lp, perf));

    // ---------- persisted state ----------

    private static List<Entry> LoadEntries(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? new List<Entry>();
        }
        catch { /* The file only names the target MHz; whether a limit is in effect is read from the MSRs. */ }
        return new List<Entry>();
    }

    private static void SaveEntries(string path, List<Entry> list)
    {
        try
        {
            if (list.Count == 0) { File.Delete(path); return; }
            DurableIO.WriteAllText(path, JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to save the frequency limit state: {0}", e.Message), "WARN");
        }
    }

    /// <summary>Limits the startup apply writes: the user's, and AI's marked for startup on other CCDs.</summary>
    private static List<Entry> StartupEntries()
    {
        var user = LoadEntries(FilePath);
        return user.Concat(LoadEntries(AiFilePath).Where(e => e.Startup && user.All(u => u.Ccd != e.Ccd)))
                   .Where(e => e.Applied.Count > 0).OrderBy(e => e.Ccd).ToList();
    }

    /// <summary>A core of the CCD has MaxPerf below its Highest.</summary>
    public static bool IsLimited(int ccd) =>
        Slots(ccd).SelectMany(LogicalOf).Any(lp => ReadThread(lp) is { } t && t.MaxPerf < t.Highest);

    /// <summary>Target MHz saved for the limit in effect on a CCD, or null when the saved MaxPerf values no longer
    /// match the MSRs (restart, or Windows rewrote them). The record is kept for the startup apply.</summary>
    public static int? ActiveTarget(int ccd) => UserTarget(ccd) ?? AiTarget(ccd);
    public static int? UserTarget(int ccd) => LiveTarget(FilePath, ccd);
    public static int? AiTarget(int ccd) => LiveTarget(AiFilePath, ccd);

    /// <summary>Measured MHz per core after AI limited single cores of the CCD, or null.</summary>
    public static Dictionary<int, int>? AiCoreMHz(int ccd) => LoadEntries(AiFilePath).FirstOrDefault(e => e.Ccd == ccd)?.CoreMHz;

    private static int? LiveTarget(string path, int ccd)
    {
        var e = LoadEntries(path).FirstOrDefault(x => x.Ccd == ccd);
        if (e == null) return null;
        bool live = e.Applied.Count > 0 && e.Applied.All(kv => ReadThread(kv.Key) is { } t && t.MaxPerf == kv.Value);
        return live ? e.TargetMHz : null;
    }

    /// <summary>"CCD1 5000 MHz"; slower cores follow when single cores are limited: "CCD1 5450 MHz (Core 08 4800 MHz)".</summary>
    private static string Describe(Entry e)
    {
        var slow = e.CoreMHz?.Where(c => c.Value < e.TargetMHz - ToleranceMHz).OrderBy(c => c.Key)
                             .Select(c => $"Core {c.Key:D2} {c.Value} MHz").ToList();
        return $"CCD{e.Ccd} {e.TargetMHz} MHz" + (slow is { Count: > 0 } ? $" ({string.Join(", ", slow)})" : "");
    }

    /// <summary>Saved limits as "CCD0 5000 MHz, CCD1 4800 MHz", or null when none is saved.</summary>
    public static string? SavedSummary()
    {
        var list = StartupEntries();
        return list.Count == 0 ? null : string.Join(", ", list.Select(Describe));
    }

    /// <summary>Writes every saved limit again (logon autostart). A record whose logical CPUs no longer belong to its
    /// CCD is skipped. False when anything failed (logged).</summary>
    public static bool ApplySaved()
    {
        var list = StartupEntries();
        if (list.Count == 0)
        {
            Log.Write(L.T("Startup Per-Core Limit: no saved limit, skipped"), "WARN");
            return true;
        }
        if (!IsSupported)
        {
            Log.Write(L.T("Startup Per-Core Limit: CPPC is not available, skipped"), "WARN");
            return false;
        }
        bool ok = true;
        foreach (var e in list)
        {
            var lps = Slots(e.Ccd).SelectMany(LogicalOf).ToHashSet();
            bool done = e.Applied.Keys.All(lps.Contains) && e.Applied.All(kv => WriteThread(kv.Key, kv.Value));
            Log.Write(done ? L.F("Startup Per-Core Limit CCD{0}: {1} MHz", e.Ccd, e.TargetMHz)
                           : L.F("Startup Per-Core Limit CCD{0}: write failed", e.Ccd), done ? "INFO" : "ERROR");
            ok &= done;
        }
        return ok;
    }

    /// <summary>Sets every thread of the CCD back to MaxPerf = Highest.</summary>
    public static bool Remove(int ccd)
    {
        bool ok = true;
        foreach (int lp in Slots(ccd).SelectMany(LogicalOf))
            ok &= ReadThread(lp) is { } t && WriteThread(lp, t.Highest);
        Drop(FilePath, ccd);
        Drop(AiFilePath, ccd);
        Log.Write(ok ? L.F("CCD{0} frequency limit removed", ccd) : L.F("CCD{0}: failed to remove the frequency limit", ccd),
                  ok ? "INFO" : "ERROR");
        return ok;
    }

    private static void Drop(string path, int ccd)
    {
        var list = LoadEntries(path);
        if (list.RemoveAll(x => x.Ccd == ccd) > 0) SaveEntries(path, list);
    }

    // ---------- limits set by AI ----------

    /// <summary>AI's limits a restart has cleared, as "CCD1 5000 MHz", or null when there are none.</summary>
    public static string? LostAiLimits()
    {
        var lost = LoadEntries(AiFilePath).Where(e => ActiveTarget(e.Ccd) == null).OrderBy(e => e.Ccd).ToList();
        return lost.Count == 0 ? null : string.Join(", ", lost.Select(Describe));
    }

    public static bool HasAiLimit(int ccd) => LoadEntries(AiFilePath).Any(e => e.Ccd == ccd);

    /// <summary>What the CCD returns to when AI's limit is undone: the state AI found, or the current one before its first limit.</summary>
    public static Dictionary<int, (int MaxPerf, int Highest)>? BeforeAiLimit(int ccd)
    {
        var lps = Slots(ccd).SelectMany(LogicalOf).ToHashSet();
        var now = Snapshot()?.Where(t => lps.Contains(t.Key)).ToDictionary(t => t.Key, t => t.Value);
        if (now == null || now.Count != lps.Count) return null;
        if (LoadEntries(AiFilePath).FirstOrDefault(e => e.Ccd == ccd) is not { } own) return now;
        return now.ToDictionary(t => t.Key, t => (own.Before?.GetValueOrDefault(t.Key, t.Value.Highest) ?? t.Value.Highest, t.Value.Highest));
    }

    /// <summary>Records the limit now in the MSRs as AI's. One marked for startup stays marked.
    /// With <paramref name="cores"/>, the result of a run on single cores, their measured clocks are kept too.</summary>
    public static void SaveAiLimit(int ccd, int mhz, Dictionary<int, (int MaxPerf, int Highest)> before, List<CoreResult>? cores = null)
    {
        var measured = cores?.Where(c => c.MHz > 0).ToDictionary(c => c.Slot, c => (int)Math.Round(c.MHz));
        if (measured is { Count: 0 }) measured = null;
        if (measured != null) mhz = measured.Values.Max();
        var list = LoadEntries(AiFilePath);
        bool startup = list.Any(x => x.Ccd == ccd && x.Startup);
        list.RemoveAll(x => x.Ccd == ccd);
        list.Add(new Entry
        {
            Ccd = ccd, TargetMHz = mhz, Startup = startup, CoreMHz = measured,
            Applied = before.Keys.Select(ReadThread).OfType<ThreadPerf>().ToDictionary(t => t.Logical, t => t.MaxPerf),
            Before = before.Where(t => t.Value.MaxPerf < t.Value.Highest).ToDictionary(t => t.Key, t => t.Value.MaxPerf),
        });
        SaveEntries(AiFilePath, list);
    }

    public static bool UndoAiLimit(int ccd)
    {
        bool ok = BeforeAiLimit(ccd) is { } before && RestoreSnapshot(before, L.F("CCD{0} Per-Core Limit", ccd));
        if (ok) Drop(AiFilePath, ccd);
        return ok;
    }

    /// <summary>Includes AI's limits now in effect in the startup apply, or leaves all of them out.</summary>
    public static void SetAiStartup(bool on)
    {
        var list = LoadEntries(AiFilePath);
        foreach (var e in list) e.Startup = on && AiTarget(e.Ccd) != null;
        SaveEntries(AiFilePath, list);
    }

    /// <summary>MaxPerf and Highest of every enabled CPU thread, keyed by logical CPU; null without CPPC.</summary>
    public static Dictionary<int, (int MaxPerf, int Highest)>? Snapshot()
    {
        if (!IsSupported) return null;
        var map = new Dictionary<int, (int MaxPerf, int Highest)>();
        foreach (int lp in AllThreads())
            if (ReadThread(lp) is { } t) map[lp] = (t.MaxPerf, t.Highest);
        return map;
    }

    /// <summary>Writes back the MaxPerf values from <paramref name="before"/> that changed since, so a board-set limit
    /// (e.g. ASUS) survives an FMax / PPT write: a limited thread gets its exact MaxPerf again, an unlimited one its
    /// current Highest. Logs under <paramref name="context"/>; false when a write failed.</summary>
    public static bool RestoreSnapshot(Dictionary<int, (int MaxPerf, int Highest)> before, string context)
    {
        int rewritten = 0;
        bool ok = true;
        foreach (var (lp, (maxPerf, highest)) in before)
        {
            if (ReadThread(lp) is not { } now) { ok = false; continue; }
            int want = maxPerf < highest ? maxPerf : now.Highest;
            if (now.MaxPerf == want) continue;
            if (WriteThread(lp, want)) rewritten++;
            else ok = false;
        }
        if (!ok) Log.Write(L.F("{0}: failed to restore CPPC MaxPerf to the values before the PBO write", context), "ERROR");
        else if (rewritten > 0) Log.Write(L.F("{0}: CPPC MaxPerf restored to the values before the PBO write ({1} threads)", context, rewritten));
        return ok;
    }

    private static IEnumerable<int> AllThreads() =>
        Enumerable.Range(0, RyzenSmu.SlotCount)
            .Where(s => !RyzenSmu.IsSlotDisabled(s) && RyzenSmu.SlotToOsCore(s) >= 0)
            .SelectMany(LogicalOf);

    /// <summary>Set while the limit window is open, so the guard does not undo changes not saved yet.</summary>
    public static volatile bool GuardPaused;

    private static readonly HashSet<int> GuardFailed = new();   // CCDs whose rewrite failed, logged once

    /// <summary>Writes a saved limit again on the threads where Windows replaced its MaxPerf (power plan switch,
    /// AC/DC, resume). True when anything was rewritten.</summary>
    public static bool ReapplyIfChanged()
    {
        if (GuardPaused || !IsSupported) return false;
        bool any = false;
        foreach (var e in StartupEntries())
        {
            var changed = e.Applied.Where(kv => ReadThread(kv.Key) is { } t && t.MaxPerf != kv.Value).ToList();
            if (changed.Count == 0 || GuardPaused) continue;
            bool ok = changed.All(kv => WriteThread(kv.Key, kv.Value));
            if (ok)
            {
                GuardFailed.Remove(e.Ccd);
                Log.Write(L.F("CCD{0}: CPPC MaxPerf was changed by the system, limit written again", e.Ccd));
                any = true;
            }
            else if (GuardFailed.Add(e.Ccd))
            {
                Log.Write(L.F("CCD{0}: failed to write the limit again", e.Ccd), "ERROR");
            }
        }
        return any;
    }

    // ---------- calibration ----------

    /// <summary>One core's CPPC range over all its threads.</summary>
    private sealed record CoreRange(int Slot, List<int> Lps, int Highest, int MinPerf, int Lowest, int Nominal)
    {
        public int Lo => Math.Min(Highest, Math.Max(1, Math.Max(MinPerf, Lowest)));
        public int Clamp(int perf) => Math.Clamp(perf, Lo, Highest);
    }

    /// <summary>One core's MaxPerf range and the value now on its first thread.</summary>
    public readonly record struct CorePerf(int Slot, int Lo, int Hi, int Current);

    /// <summary>A CCD's cores, their MaxPerf before the run, and the MaxPerf range shared by the CCD.</summary>
    private sealed record CcdState(List<CoreRange> Cores, Dictionary<int, int> Before, int Lo, int Hi, int Nominal);

    private static CcdState? ReadCcd(int ccd)
    {
        var cores = new List<CoreRange>();
        foreach (int slot in Slots(ccd))
        {
            var lps = LogicalOf(slot);
            var ts = lps.Select(ReadThread).ToList();
            if (lps.Count == 0 || ts.Any(t => t == null))
            {
                Log.Write(L.F("CCD{0}: cannot read the CPPC registers", ccd), "ERROR");
                return null;
            }
            cores.Add(new CoreRange(slot, lps, ts.Min(t => t!.Value.Highest), ts.Max(t => t!.Value.MinPerf),
                                    ts.Max(t => t!.Value.Lowest), ts[0]!.Value.Nominal));
        }
        if (cores.Count == 0) return null;
        int lo = cores.Max(c => Math.Max(1, Math.Max(c.MinPerf, c.Lowest)));
        int hi = cores.Max(c => c.Highest);
        if (hi < lo)
        {
            Log.Write(L.F("CCD{0}: invalid CPPC range", ccd), "ERROR");
            return null;
        }
        var before = cores.SelectMany(c => c.Lps).ToDictionary(lp => lp, lp => ReadThread(lp)!.Value.MaxPerf);
        return new CcdState(cores, before, lo, hi, cores[0].Nominal);
    }

    /// <summary>Per-core MaxPerf ranges and current values of a CCD, in slot order, or null.</summary>
    public static List<CorePerf>? CorePerfs(int ccd)
    {
        if (ReadCcd(ccd) is not { } st) return null;
        return st.Cores.Select(c => new CorePerf(c.Slot, c.Lo, c.Highest, st.Before[c.Lps[0]])).ToList();
    }

    /// <summary>Disables processor idle, then searches the highest MaxPerf (written to every core of the CCD) whose
    /// measured clock stays within the target, and leaves it applied. Idle is restored afterwards; on cancel or failure
    /// the CCD also returns to its MaxPerf values from before the run. Returns one result per core, or null.
    /// With <paramref name="ceiling"/>, a Snapshot, no core goes above a limit it held there, and the new limit is not saved.
    /// With <paramref name="only"/>, just these slots are changed and compared with the target; the others keep their MaxPerf.</summary>
    public static List<CoreResult>? Calibrate(MonitorView? monitor, int ccd, int targetMHz,
                                              Action<int[], double[]>? onStep, CancellationToken ct,
                                              Dictionary<int, (int MaxPerf, int Highest)>? ceiling = null,
                                              IReadOnlySet<int>? only = null)
    {
        if (ReadCcd(ccd) is not { } st) return null;
        string name = only == null ? $"{ccd}" : $"{ccd} Core {string.Join("/", only.Order().Select(s => $"{s:D2}"))}";
        Log.Write(L.F("CCD{0} frequency limit: calibrating for {1} MHz", name, targetMHz));
        bool Chosen(CoreRange c) => only == null || only.Contains(c.Slot);
        int Cap(CoreRange c) => ceiling != null && ceiling.TryGetValue(c.Lps[0], out var t) && t.MaxPerf < t.Highest ? t.MaxPerf : c.Highest;
        int[] Uniform(int p) => st.Cores.Select(c => Chosen(c) ? Math.Min(c.Clamp(p), Cap(c)) : st.Before[c.Lps[0]]).ToArray();
        return Measured(monitor, ccd, name, st, targetMHz, ceiling == null, ct, measure =>
        {
            double baseMHz = SystemInfo.GetBaseFrequencyMHz();
            double k = st.Nominal > 0 && baseMHz > 0 ? baseMHz / st.Nominal : 25;   // MHz per perf step, refined by each measurement
            double limit = targetMHz + ToleranceMHz;
            int good = -1, bad = st.Hi + 1;
            var measured = new Dictionary<int, double[]>();
            int p = Math.Clamp((int)Math.Floor(limit / k), st.Lo, st.Hi);

            for (int step = 0; step < MaxSteps; step++)
            {
                var perfs = Uniform(p);
                if (measure(perfs) is not { } freqs) return null;
                onStep?.Invoke(perfs, freqs);
                measured[p] = freqs;
                double f = freqs.Where((_, i) => Chosen(st.Cores[i])).Max();
                if (f <= 0)
                {
                    Log.Write(L.T("Cannot read per-core frequency from the PM table"), "ERROR");
                    return null;
                }
                k = f / p;

                int next;
                if (f <= limit)
                {
                    good = p;
                    if (p >= st.Hi || p + 1 >= bad) break;
                    next = Math.Clamp((int)Math.Floor(limit / k), p + 1, Math.Min(st.Hi, bad - 1));
                }
                else
                {
                    bad = p;
                    int floor = good >= 0 ? good + 1 : st.Lo;
                    if (p - 1 < floor) break;
                    next = Math.Clamp((int)Math.Floor(limit / k), floor, p - 1);
                }
                p = next;
            }

            // Target below the range: the lowest allowed MaxPerf is the closest.
            int final = good >= 0 ? good : st.Lo;
            return (Uniform(final), measured.GetValueOrDefault(final));
        });
    }

    /// <summary>Writes MaxPerf on the given slots right away (clamped to each core's range); other cores keep theirs.
    /// No measurement: the caller shows live clocks. False (logged) when a write fails.</summary>
    public static bool SetPerfs(int ccd, IReadOnlyDictionary<int, int> perfBySlot)
    {
        if (ReadCcd(ccd) is not { } st) return false;
        foreach (var c in st.Cores)
        {
            if (!perfBySlot.TryGetValue(c.Slot, out int v)) continue;
            int perf = c.Clamp(v);
            if (WriteAll(c.Lps, perf)) continue;
            Log.Write(L.F("Core {0}: failed to write CPPC MaxPerf {1}", $"{c.Slot:D2}", perf), "ERROR");
            return false;
        }
        return true;
    }

    /// <summary>Live clock of each core of the CCD (slot order) from one PM table read, read like the monitor's FREQ;
    /// null when the table or its per-core frequency segment is unavailable. layout caches the probe between calls.</summary>
    public static double[]? ReadFreqs(int ccd, double bclk, ref RyzenSmu.PtLayout? layout)
    {
        if (ReadTable() is not { } t) return null;
        layout ??= RyzenSmu.ProbePtLayout(t, RyzenSmu.SlotCount, bclk) is { PerCoreFreqIdx: >= 0 } lay ? lay : null;
        if (layout == null || t.Length < layout.PerCoreFreqIdx + RyzenSmu.SlotCount) return null;
        int idx = layout.PerCoreFreqIdx;
        return Slots(ccd).Select(slot => t[idx + slot] * 1000.0 * bclk / 100.0).ToArray();
    }

    private static string MaxPath => Path.Combine(Workspace.ProfilesDir, "cppc_ccd_max.json");

    /// <summary>Highest clock last seen on the CCD while it was not limited, or null.</summary>
    public static int? KnownMaxMHz(int ccd)
    {
        try
        {
            if (File.Exists(MaxPath) && JsonSerializer.Deserialize<Dictionary<int, int>>(File.ReadAllText(MaxPath)) is { } d
                && d.TryGetValue(ccd, out int v) && v > 0)
                return v;
        }
        catch { /* Unknown until measured again. */ }
        return null;
    }

    /// <summary>Remembers the CCD's clock while not limited, the default target of the limit window.</summary>
    public static void RecordMaxMHz(int ccd, int mhz)
    {
        try
        {
            var d = File.Exists(MaxPath) ? JsonSerializer.Deserialize<Dictionary<int, int>>(File.ReadAllText(MaxPath)) ?? new() : new();
            if (d.TryGetValue(ccd, out int old) && old == mhz) return;
            d[ccd] = mhz;
            Directory.CreateDirectory(Workspace.ProfilesDir);
            DurableIO.WriteAllText(MaxPath, JsonSerializer.Serialize(d));
        }
        catch { /* Only the default target is lost. */ }
    }

    /// <summary>Records the limit now in the MSRs under mhz, or drops the record when the CCD is not limited.</summary>
    public static void SaveLimit(int ccd, int mhz)
    {
        Drop(AiFilePath, ccd);
        var list = LoadEntries(FilePath);
        list.RemoveAll(x => x.Ccd == ccd);
        if (mhz > 0 && IsLimited(ccd))
        {
            var e = new Entry { Ccd = ccd, TargetMHz = mhz };
            foreach (int lp in Slots(ccd).SelectMany(LogicalOf))
                if (ReadThread(lp) is { } t) e.Applied[lp] = t.MaxPerf;
            list.Add(e);
        }
        SaveEntries(FilePath, list);
    }

    /// <summary>Runs search with processor idle disabled (it measures per-core MaxPerf values through the given
    /// function), applies the values it returns and, with save, saves the limit under target (or the highest measured clock).
    /// Idle is always restored; on cancel or failure the CCD's MaxPerf too.</summary>
    private static List<CoreResult>? Measured(MonitorView? monitor, int ccd, string name, CcdState st, int? target, bool save, CancellationToken ct,
                                              Func<Func<int[], double[]?>, (int[] Perfs, double[]? Freqs)?> search)
    {
        double bclk = SingleCoreBoost.ResolveBclk(monitor);
        if (!ProcessorIdle.Disable())
        {
            Log.Write(L.T("Failed to disable processor idle"), "ERROR");
            return null;
        }

        bool ok = false;
        try
        {
            var layout = ProbeLayout(bclk, ct);
            if (layout == null)
            {
                if (!ct.IsCancellationRequested) Log.Write(L.T("Cannot read per-core frequency from the PM table"), "ERROR");
                return null;
            }
            var found = search(perfs => Step(ccd, st, layout, bclk, perfs, ct));
            if (found == null) return null;
            var (final, freqs) = found.Value;
            if (!WriteCcd(st.Cores, final)) return null;

            var results = st.Cores.Select((c, i) => new CoreResult(c.Slot, final[i], c.Highest,
                                                                   freqs != null ? freqs[i] : double.NaN)).ToList();
            string perfText = final.Min() == final.Max() ? $"{final[0]}" : $"{final.Min()}–{final.Max()}";
            Log.Write(freqs != null ? L.F("CCD{0}: MaxPerf {1}, {2:F0}–{3:F0} MHz", ccd, perfText, freqs.Min(), freqs.Max())
                                    : L.F("CCD{0}: MaxPerf {1}", ccd, perfText));

            int mhz = target ?? (int)Math.Round(freqs?.Max() ?? 0);
            if (save) SaveLimit(ccd, mhz);
            Log.Write(L.F("CCD{0} frequency limit applied: {1} MHz", name, mhz));
            ok = true;
            return results;
        }
        finally
        {
            ProcessorIdle.Release();
            if (!ok)
                foreach (var kv in st.Before) WriteThread(kv.Key, kv.Value);
        }
    }

    /// <summary>Writes per-core MaxPerf to the CCD and measures every core; null (logged) on cancel or failure.</summary>
    private static double[]? Step(int ccd, CcdState st, RyzenSmu.PtLayout lay, double bclk, int[] perfs, CancellationToken ct)
    {
        if (!WriteCcd(st.Cores, perfs)) return null;
        var freqs = MeasureCcd(st.Cores, lay, bclk, ct);
        if (freqs == null) return null;
        // Windows or a driver rewriting CPPC_REQ during the measurement makes the reading meaningless.
        if (st.Cores.Where((c, i) => c.Lps.Any(lp => ReadThread(lp) is not { } t || t.MaxPerf != perfs[i])).Any())
        {
            Log.Write(L.F("CCD{0}: CPPC MaxPerf was changed by the system", ccd), "ERROR");
            return null;
        }
        if (freqs.Max() <= 0)
        {
            Log.Write(L.T("Cannot read per-core frequency from the PM table"), "ERROR");
            return null;
        }
        return freqs;
    }

    /// <summary>Writes each core's MaxPerf (already clamped to its range), aligned with cores.</summary>
    private static bool WriteCcd(List<CoreRange> cores, int[] perfs)
    {
        for (int i = 0; i < cores.Count; i++)
        {
            if (WriteAll(cores[i].Lps, perfs[i])) continue;
            Log.Write(L.F("Core {0}: failed to write CPPC MaxPerf {1}", $"{cores[i].Slot:D2}", perfs[i]), "ERROR");
            return false;
        }
        return true;
    }

    private static float[]? ReadTable()
    {
        lock (RyzenSmu.IoLock)
        {
            try
            {
                var cpu = RyzenSmu.SharedCpu;
                if (cpu.RefreshPowerTable() != SMU.Status.OK) return null;
                var t = cpu.powerTable?.Table;
                return t is { Length: > 0 } && !Utils.AllZero(t) ? (float[])t.Clone() : null;
            }
            catch { return null; }
        }
    }

    /// <summary>PM table layout with the per-core frequency segment; retried because a sleeping core can hide it.</summary>
    private static RyzenSmu.PtLayout? ProbeLayout(double bclk, CancellationToken ct)
    {
        for (int k = 0; k < 5 && !ct.IsCancellationRequested; k++)
        {
            if (ReadTable() is { } t && RyzenSmu.ProbePtLayout(t, RyzenSmu.SlotCount, bclk) is { PerCoreFreqIdx: >= 0 } lay)
                return lay;
            ct.WaitHandle.WaitOne(300);
        }
        return null;
    }

    /// <summary>Median clock per core over the sample window, read like the monitor's FREQ: PM table CORE_FREQ, which
    /// the SMU reports against a 100 MHz reference, scaled by BCLK. Null on cancel; 0 for a core without readings.</summary>
    private static double[]? MeasureCcd(List<CoreRange> cores, RyzenSmu.PtLayout lay, double bclk, CancellationToken ct)
    {
        if (ct.WaitHandle.WaitOne(SettleMs)) return null;
        int n = RyzenSmu.SlotCount, freq = lay.PerCoreFreqIdx;
        double ghzToMhz = 1000.0 * bclk / 100.0;
        var samples = cores.Select(_ => new List<double>()).ToArray();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < SampleMs)
        {
            if (ReadTable() is { } t && t.Length >= freq + n)
                for (int i = 0; i < cores.Count; i++)
                {
                    double f = t[freq + cores[i].Slot] * ghzToMhz;
                    if (f > 0) samples[i].Add(f);
                }
            if (ct.WaitHandle.WaitOne(FrameMs)) return null;
        }
        return samples.Select(Median).ToArray();
    }

    private static double Median(List<double> v)
    {
        if (v.Count == 0) return 0;
        var a = v.ToArray();
        Array.Sort(a);
        return a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) / 2.0;
    }
}
