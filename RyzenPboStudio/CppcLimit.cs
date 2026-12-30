using System.Text.Json;
using System.Text.Json.Serialization;
using OpenHardwareMonitor.Hardware;   // GroupAffinity
using ZenStates.Core;

namespace RyzenPboStudio;

/// <summary>Per-CCD frequency limit through the CPPC request MSR. Only MaxPerf (CPPC_REQ[7:0]) is written, on every
/// SMT thread of a core; the limit is volatile and Windows restores the default after a restart, so the saved limit
/// can be written again by the logon autostart.
/// Calibration measures the CCD with processor idle disabled, respecting each thread's prior ceiling.</summary>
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
    private static readonly DateTime BootUtc = DateTime.UtcNow.AddMilliseconds(-Environment.TickCount64);

    /// <summary>One CPU thread's CPPC fields.</summary>
    public readonly record struct ThreadPerf(int Logical, int Highest, int Nominal, int Lowest, int MinPerf, int MaxPerf);

    /// <summary>Result of one core: final MaxPerf and the frequency measured with it (NaN when not measured).</summary>
    public readonly record struct CoreResult(int Slot, int Perf, int Highest, double MHz);

    internal sealed class Entry
    {
        [JsonPropertyName("ccd")] public int Ccd { get; set; }
        [JsonPropertyName("target_mhz")] public int TargetMHz { get; set; }
        [JsonPropertyName("measured_mhz"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool MeasuredMHz { get; set; }
        /// <summary>Logical CPU → MaxPerf written by the limit.</summary>
        [JsonPropertyName("applied")] public Dictionary<int, int> Applied { get; set; } = new();
        /// <summary>MaxPerf before our first change. Older manual profiles have no baseline.</summary>
        [JsonPropertyName("before"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int, int>? Before { get; set; }
        [JsonPropertyName("applied_utc")] public DateTime? AppliedUtc { get; set; }
        /// <summary>AI limits only: written again at startup like the user's.</summary>
        [JsonPropertyName("startup"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Startup { get; set; }
        /// <summary>AI limits on single cores only: slot → measured MHz of every core; target_mhz is then the highest of them.</summary>
        [JsonPropertyName("core_mhz"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int, int>? CoreMHz { get; set; }

        // CPPC requests are volatile. Keep the target for startup, never carry ownership across a reboot.
        internal void CheckBoot(DateTime boot)
        {
            if (AppliedUtc < boot) Before = null;
        }

        internal bool Owns(int lp, int current) =>
            Applied.TryGetValue(lp, out int set) && set == current && Before?.GetValueOrDefault(lp) > set;

        internal bool Matches(Func<int, ThreadPerf?> read) =>
            Applied.Count > 0 && Applied.Keys.All(lp => read(lp) is { } t && t.MaxPerf < t.Highest && Owns(lp, t.MaxPerf));

        // A later firmware/power-policy change supersedes our write. Never undo someone else's value.
        internal int Original(ThreadPerf t) => Owns(t.Logical, t.MaxPerf)
            ? Math.Min(Before![t.Logical], t.Highest) : t.MaxPerf;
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
    private static bool WriteThread(int lp, int perf, int? expected = null)
    {
        lock (RyzenSmu.IoLock)
        {
            if (Read(lp, EnableMsr) is not { } en || (en & 1) == 0) return false;
            if (Read(lp, CapMsr) is not { } cap || Read(lp, ReqMsr) is not { } req) return false;
            int highest = (int)(cap >> 24) & 0xFF, minPerf = (int)(req >> 8) & 0xFF;
            if (perf <= 0 || perf < minPerf || perf > highest) return false;
            int current = (int)(req & 0xFF);
            if (expected.HasValue && current != expected) return false;
            if (current == perf) return true;

            ulong v = (req & ~0xFFUL) | (uint)perf;
            try
            {
                if (!RyzenSmu.SharedCpu.WriteMsrTx(ReqMsr, (uint)v, (uint)(v >> 32), GroupAffinity.Single(0, lp))) return false;
            }
            catch { return false; }
            return Read(lp, ReqMsr) is { } back && (int)(back & 0xFF) == perf;
        }
    }

    // ---------- persisted state ----------

    private static List<Entry> LoadEntries(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) is { } entries)
            {
                foreach (var e in entries) e.CheckBoot(BootUtc);
                return entries;
            }
        }
        catch { /* An unreadable profile cannot establish ownership. */ }
        return new List<Entry>();
    }

    private static bool SaveEntries(string path, List<Entry> list)
    {
        try
        {
            if (list.Count == 0) { File.Delete(path); return true; }
            Directory.CreateDirectory(Workspace.ProfilesDir);
            DurableIO.WriteAllText(path, JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to save the frequency limit state: {0}", e.Message), "WARN");
            return false;
        }
    }

    public static bool HasProfiles => File.Exists(FilePath) || File.Exists(AiFilePath);

    private static Entry? Saved(string path, int ccd) => LoadEntries(path).FirstOrDefault(e => e.Ccd == ccd);
    public static bool HasSavedLimit(int ccd) => Saved(FilePath, ccd) != null || HasAiLimit(ccd);

    /// <summary>Limits the startup apply writes: the user's, and AI's marked for startup on other CCDs.</summary>
    private static List<(string Path, Entry Limit)> StartupEntries()
    {
        var user = LoadEntries(FilePath);
        var ai = LoadEntries(AiFilePath).Where(e => e.Startup && user.All(u => u.Ccd != e.Ccd));
        return user.Select(e => (Path: FilePath, Limit: e)).Concat(ai.Select(e => (Path: AiFilePath, Limit: e)))
                   .Where(x => x.Limit.Applied.Count > 0).OrderBy(x => x.Limit.Ccd).ToList();
    }

    /// <summary>A core of the CCD has MaxPerf below its Highest.</summary>
    public static bool IsLimited(int ccd) =>
        Slots(ccd).SelectMany(LogicalOf).Any(lp => ReadThread(lp) is { } t && t.MaxPerf < t.Highest);

    // Match saved limits against the same per-thread reading used to detect external caps.
    internal static LimitReading? ReadForDisplay(int ccd)
    {
        var threads = new Dictionary<int, ThreadPerf>();
        var limited = new List<int>();
        var cores = new List<int>();
        foreach (int slot in Slots(ccd))
        {
            var lps = LogicalOf(slot);
            if (lps.Count == 0) return null;
            bool capped = false;
            foreach (int lp in lps)
            {
                if (ReadThread(lp) is not { } t || t.Highest <= 0 || t.MaxPerf <= 0) return null;
                threads[lp] = t;
                capped |= t.MaxPerf < t.Highest;
            }
            cores.Add(threads[lps[0]].MaxPerf);
            if (capped) limited.Add(slot);
        }
        if (threads.Count == 0) return null;
        var user = Saved(FilePath, ccd);
        var ai = Saved(AiFilePath, ccd);
        ThreadPerf? FromSample(int lp) => threads.TryGetValue(lp, out var t) ? t : null;
        var active = user?.Matches(FromSample) == true ? user : ai?.Matches(FromSample) == true ? ai : null;
        return new(threads.Values.Select(t => t.MaxPerf).ToArray(), limited.ToArray(), active, user != null || ai != null, cores.ToArray());
    }

    /// <summary>Target MHz saved for the limit in effect on a CCD, or null when the saved MaxPerf values no longer
    /// match the MSRs (restart, or Windows rewrote them). The record is kept for the startup apply.</summary>
    public static int? ActiveTarget(int ccd) => UserTarget(ccd) ?? AiTarget(ccd);
    public static int? UserTarget(int ccd) => LiveTarget(FilePath, ccd);
    public static int? AiTarget(int ccd) => LiveTarget(AiFilePath, ccd);

    /// <summary>Measured MHz per core after AI limited single cores of the CCD, or null.</summary>
    public static Dictionary<int, int>? AiCoreMHz(int ccd) => LoadEntries(AiFilePath).FirstOrDefault(e => e.Ccd == ccd)?.CoreMHz;

    private static int? LiveTarget(string path, int ccd)
    {
        var e = Saved(path, ccd);
        if (e == null) return null;
        var lps = Slots(ccd).SelectMany(LogicalOf).ToHashSet();
        return e.Applied.Keys.All(lps.Contains) && e.Matches(ReadThread) ? e.TargetMHz : null;
    }

    /// <summary>"CCD1 5000 MHz"; slower cores follow when single cores are limited: "CCD1 5450 MHz (Core 08 4800 MHz)".</summary>
    private static string Describe(Entry e)
    {
        if (e.TargetMHz <= 0) return $"CCD{e.Ccd} MaxPerf {e.Applied.Values.Max()}";
        var slow = e.CoreMHz?.Where(c => c.Value < e.TargetMHz - ToleranceMHz).OrderBy(c => c.Key)
                             .Select(c => $"Core {c.Key:D2} {c.Value} MHz").ToList();
        return $"CCD{e.Ccd} {e.TargetMHz} MHz" + (slow is { Count: > 0 } ? $" ({string.Join(", ", slow)})" : "");
    }

    /// <summary>Saved limits as "CCD0 5000 MHz, CCD1 4800 MHz", or null when none is saved.</summary>
    public static string? SavedSummary()
    {
        var list = StartupEntries();
        return list.Count == 0 ? null : string.Join(", ", list.Select(x => Describe(x.Limit)));
    }

    /// <summary>Limits in effect for the log: this program's by their MHz, any other cap by its MaxPerf. Null without CPPC.</summary>
    public static string? ActiveSummary()
    {
        if (!IsSupported) return null;
        var parts = new List<string>();
        for (int ccd = 0; ccd < RyzenSmu.SharedCpu.info.topology.ccds; ccd++)
        {
            if (Slots(ccd).Count == 0) continue;
            if (ReadForDisplay(ccd) is not { } r) parts.Add($"CCD{ccd} {L.T("not read")}");
            else if (r.Active is { } e) parts.Add(Describe(e));
            else if (r.LimitedSlots.Length > 0) parts.Add($"CCD{ccd} MaxPerf {r.Requests.Min()} ({L.T("External limit detected")})");
        }
        return parts.Count > 0 ? string.Join(", ", parts) : L.T("No limit in effect");
    }

    /// <summary>True when applied, null when a platform cap took priority, false on an error.</summary>
    public static bool? ApplySaved()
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
        bool? ok = true;
        foreach (var (path, e) in list)
        {
            bool? done = Reapply(path, e, true, out _);
            if (done == null) Log.Write($"CCD{e.Ccd} · " + L.T("Saved limit inactive"), "WARN");
            else if (!done.Value) Log.Write(L.F("Startup Per-Core Limit CCD{0}: write failed", e.Ccd), "ERROR");
            else Log.Write(e.TargetMHz > 0 ? L.F("Startup Per-Core Limit CCD{0}: {1} MHz", e.Ccd, e.TargetMHz)
                                           : L.T("Startup Per-Core Limit") + " · " + Describe(e));
            ok &= done;
        }
        return ok;
    }

    // CheckBoot discards last boot's baseline. Within this boot keep the tighter ceiling even on re-login.
    internal static int? ReapplyCeiling(int current, int target, int? original)
    {
        if (current <= target) return null;
        return Math.Min(current, original ?? current);
    }

    private static bool? Reapply(string path, Entry e, bool startup, out bool changed)
    {
        changed = false;
        var lps = Slots(e.Ccd).SelectMany(LogicalOf).ToHashSet();
        if (!e.Applied.Keys.All(lps.Contains)) return false;
        var writes = new Dictionary<int, int>();
        bool updated = false, matched = true;
        foreach (var (lp, target) in e.Applied)
        {
            if (ReadThread(lp) is not { } t) return false;
            int? prior = e.Before != null && e.Before.TryGetValue(lp, out int cap) ? cap : null;
            if (ReapplyCeiling(t.MaxPerf, target, prior) is not int ceiling)
            {
                matched &= e.Owns(lp, t.MaxPerf);
                continue;
            }
            writes[lp] = t.MaxPerf;
            if (ceiling == prior) continue;
            (e.Before ??= new())[lp] = ceiling;
            updated = true;
        }
        if (writes.Count == 0) return matched ? true : null;
        if (!startup && GuardPaused) return false;
        if (updated && !Store(path, e)) return false;
        foreach (var (lp, current) in writes)
        {
            if ((!startup && GuardPaused) || !WriteThread(lp, e.Applied[lp], current)) return false;
            changed = true;
        }
        return matched ? e.Matches(ReadThread) : null;
    }

    private static bool Store(string path, Entry e)
    {
        e.AppliedUtc = DateTime.UtcNow;
        var list = LoadEntries(path);
        list.RemoveAll(x => x.Ccd == e.Ccd);
        if (e.Applied.Count > 0) list.Add(e);
        return SaveEntries(path, list);
    }

    public static bool Remove(int ccd) => Remove(ccd, FilePath) && Remove(ccd, AiFilePath);

    private static bool Remove(int ccd, string path)
    {
        var e = Saved(path, ccd);
        if (e == null) return true;
        var lps = Slots(ccd).SelectMany(LogicalOf).ToHashSet();
        bool ok = e.Applied.Keys.All(lps.Contains) && RestoreOwned(e, ReadThread, WriteThread);
        if (ok) ok = Drop(path, ccd);
        Log.Write(ok ? L.F("CCD{0} frequency limit removed", ccd) : L.F("CCD{0}: failed to remove the frequency limit", ccd),
                  ok ? "INFO" : "ERROR");
        return ok;
    }

    internal static bool RestoreOwned(Entry e, Func<int, ThreadPerf?> read, Func<int, int, int?, bool> write)
    {
        bool ok = true;
        foreach (int lp in e.Applied.Keys)
        {
            if (read(lp) is not { } t) { ok = false; continue; }
            int original = e.Original(t);
            if (original != t.MaxPerf) ok &= write(lp, original, t.MaxPerf);
        }
        return ok;
    }

    private static bool Drop(string path, int ccd)
    {
        var list = LoadEntries(path);
        return list.RemoveAll(x => x.Ccd == ccd) == 0 || SaveEntries(path, list);
    }

    // ---------- limits set by AI ----------

    /// <summary>AI's limits a restart has cleared, as "CCD1 5000 MHz", or null when there are none.</summary>
    public static string? LostAiLimits()
    {
        var lost = LoadEntries(AiFilePath).Where(e => ActiveTarget(e.Ccd) == null).OrderBy(e => e.Ccd).ToList();
        return lost.Count == 0 ? null : string.Join(", ", lost.Select(Describe));
    }

    public static bool HasAiLimit(int ccd) => LoadEntries(AiFilePath).Any(e => e.Ccd == ccd);

    public static bool UndoAiLimit(int ccd) => Remove(ccd, AiFilePath);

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

    public static bool CompleteSnapshot(Dictionary<int, (int MaxPerf, int Highest)>? snapshot) =>
        snapshot == null || snapshot.Count > 0 && AllThreads().All(snapshot.ContainsKey);

    /// <summary>Reinstate caps lost during a PBO write without raising a newer, tighter platform limit.</summary>
    public static bool RestoreSnapshot(Dictionary<int, (int MaxPerf, int Highest)> before, string context)
        => RestoreSnapshot(before, context, ReadThread, WriteThread);

    internal static bool RestoreSnapshot(Dictionary<int, (int MaxPerf, int Highest)> before, string context,
                                         Func<int, ThreadPerf?> read, Func<int, int, int?, bool> write)
    {
        int rewritten = 0;
        bool ok = true;
        foreach (var (lp, (maxPerf, highest)) in before)
        {
            if (read(lp) is not { } now) { ok = false; continue; }
            int want = maxPerf < highest ? Math.Min(maxPerf, now.Highest) : now.Highest;
            if (now.MaxPerf <= want) continue;
            if (write(lp, want, now.MaxPerf)) rewritten++;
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

    /// <summary>Reapply saved caps only where the current request is higher.</summary>
    public static void ReapplyIfChanged()
    {
        if (GuardPaused || !IsSupported) return;
        foreach (var (path, e) in StartupEntries())
        {
            if (GuardPaused) break;
            bool? ok = Reapply(path, e, false, out bool changed);
            if (ok != false)
            {
                GuardFailed.Remove(e.Ccd);
                if (ok == true && changed) Log.Write(L.F("CCD{0}: CPPC MaxPerf was changed by the system, limit written again", e.Ccd));
            }
            else if (GuardFailed.Add(e.Ccd))
            {
                Log.Write(L.F("CCD{0}: failed to write the limit again", e.Ccd), "ERROR");
            }
        }
    }

    // ---------- calibration ----------

    private sealed record CoreRange(int Slot, List<int> Lps, int Highest, int Lo, int Hi, int Nominal)
    {
        public int Clamp(int perf) => Math.Clamp(perf, Lo, Hi);
    }

    /// <summary>Hi is the editable ceiling. Highest is the hardware capability shown in the table.</summary>
    public readonly record struct CorePerf(int Slot, int Lo, int Hi, int Highest, int Current);

    // Before belongs to this operation (cancel/rollback), Original to the first takeover (Restore default).
    private sealed record CcdState(List<CoreRange> Cores, Dictionary<int, int> Before, Dictionary<int, int> Original,
                                   int Lo, int Hi, int Nominal)
    {
        public Dictionary<int, int> Last { get; } = new(Before);
    }

    internal static int EditableMax(ThreadPerf t, Entry? user, Entry? ai, Dictionary<int, int>? opening)
    {
        int lp = t.Logical;
        int cap = user?.Owns(lp, t.MaxPerf) == true ? user.Original(t) : ai?.Original(t) ?? t.MaxPerf;
        // Disabling processor idle on dialog open can reapply the power plan.
        opening?.TryAdd(lp, cap);
        return opening == null ? cap : Math.Min(cap, opening[lp]);
    }

    private static CcdState? ReadCcd(int ccd, Dictionary<int, int>? opening, bool fromAi = false)
    {
        var user = fromAi ? null : Saved(FilePath, ccd);
        var ai = Saved(AiFilePath, ccd);
        var before = new Dictionary<int, int>();
        var original = new Dictionary<int, int>();
        var cores = new List<CoreRange>();
        foreach (int slot in Slots(ccd))
        {
            var lps = LogicalOf(slot);
            var ts = lps.Select(ReadThread).OfType<ThreadPerf>().ToList();
            if (lps.Count == 0 || ts.Count != lps.Count)
            {
                Log.Write(L.F("CCD{0}: cannot read the CPPC registers", ccd), "ERROR");
                return null;
            }
            foreach (var t in ts)
            {
                int lp = t.Logical;
                before[lp] = t.MaxPerf;
                original[lp] = EditableMax(t, user, ai, opening);
            }
            int lo = ts.Max(t => Math.Max(1, Math.Max(t.MinPerf, t.Lowest)));
            int hi = ts.Min(t => Math.Min(original[t.Logical], t.Highest));
            if (hi < lo)
            {
                Log.Write(L.F("CCD{0}: invalid CPPC range", ccd), "ERROR");
                return null;
            }
            cores.Add(new CoreRange(slot, lps, ts.Min(t => t.Highest), lo, hi, ts[0].Nominal));
        }
        if (cores.Count == 0) return null;
        return new CcdState(cores, before, original, cores.Max(c => c.Lo), cores.Max(c => c.Hi), cores[0].Nominal);
    }

    public static List<CorePerf>? CorePerfs(int ccd, Dictionary<int, int> opening)
    {
        if (ReadCcd(ccd, opening) is not { } st) return null;
        return st.Cores.Select(c => new CorePerf(c.Slot, c.Lo, c.Hi, c.Highest, st.Before[c.Lps[0]])).ToList();
    }

    /// <summary>Searches within the original limits. Only selected slots participate in writes and comparison.</summary>
    public static List<CoreResult>? Calibrate(MonitorView? monitor, int ccd, int targetMHz,
                                              Action<int[], double[]>? onStep, CancellationToken ct,
                                              Dictionary<int, int>? opening = null, bool ai = false, IReadOnlySet<int>? only = null)
    {
        if (ReadCcd(ccd, opening, ai) is not { } st) return null;
        string name = only == null ? $"{ccd}" : $"{ccd} Core {string.Join("/", only.Order().Select(s => $"{s:D2}"))}";
        Log.Write(L.F("CCD{0} frequency limit: calibrating for {1} MHz", name, targetMHz));
        bool Chosen(CoreRange c) => only == null || only.Contains(c.Slot);
        int[] Uniform(int p) => st.Cores.Select(c => Chosen(c) ? c.Clamp(p) : st.Before[c.Lps[0]]).ToArray();
        return Measured(monitor, ccd, name, st, targetMHz, ai, only, ct, measure =>
        {
            double baseMHz = SystemInfo.GetBaseFrequencyMHz();
            double k = st.Nominal > 0 && baseMHz > 0 ? baseMHz / st.Nominal : 25;   // MHz per perf step, refined by each measurement
            double limit = targetMHz + ToleranceMHz;
            var measured = new Dictionary<int, double[]>();
            int? final = SearchPerf(st.Lo, st.Hi, k, limit, p =>
            {
                var perfs = Uniform(p);
                if (measure(perfs) is not { } freqs) return null;
                onStep?.Invoke(perfs, freqs);
                measured[p] = freqs;
                double f = freqs.Where((_, i) => Chosen(st.Cores[i])).Max();
                if (f > 0) return f;
                Log.Write(L.T("Cannot read per-core frequency from the PM table"), "ERROR");
                return null;
            });
            return final is { } perf ? (Uniform(perf), measured.GetValueOrDefault(perf)) : null;
        });
    }

    /// <summary>Highest MaxPerf in [lo, hi] whose measured clock stays within the limit, or null when a measurement fails.</summary>
    internal static int? SearchPerf(int lo, int hi, double k, double limit, Func<int, double?> measure)
    {
        int good = -1, bad = hi + 1;
        double goodMHz = 0;
        int p = Math.Clamp((int)Math.Floor(limit / k), lo, hi);
        for (int step = 0; step < MaxSteps; step++)
        {
            if (measure(p) is not { } f) return null;
            k = f / p;

            if (f <= limit)
            {
                bool flat = good >= 0 && f <= goodMHz + ToleranceMHz;
                good = p;
                goodMHz = f;
                if (p >= hi || p + 1 >= bad) break;
                // A clock that ignores MaxPerf is held by another cap. Test the ceiling next, so no useless limit is kept.
                p = flat && bad > hi ? hi : Math.Clamp((int)Math.Floor(limit / k), p + 1, Math.Min(hi, bad - 1));
            }
            else
            {
                bad = p;
                int floor = good >= 0 ? good + 1 : lo;
                if (p - 1 < floor) break;
                p = Math.Clamp((int)Math.Floor(limit / k), floor, p - 1);
            }
        }
        // Target below the range: the lowest allowed MaxPerf is the closest.
        return good >= 0 ? good : lo;
    }

    /// <summary>Writes MaxPerf on the given slots right away (clamped to each core's range); other cores keep theirs.
    /// No measurement: the caller shows live clocks. False (logged) when a write fails.</summary>
    public static bool SetPerfs(int ccd, IReadOnlyDictionary<int, int> perfBySlot, Dictionary<int, int> opening)
    {
        if (ReadCcd(ccd, opening) is not { } st) return false;
        bool ok = false;
        try
        {
            foreach (var c in st.Cores)
                if (perfBySlot.TryGetValue(c.Slot, out int v) && !WriteCore(st, c, c.Clamp(v))) return false;
            return ok = SaveLimit(ccd, st, 0, false, null);
        }
        finally { if (!ok) Rollback(st); }
    }

    /// <summary>Live clock of each core of the CCD (slot order) from one PM table read, read like the monitor's FREQ;
    /// null when the table or its per-core frequency segment is unavailable.</summary>
    public static double[]? ReadFreqs(int ccd, RyzenSmu.CoreTableReader reader)
    {
        if (reader.Read() is not { } t || reader.Layout is not { PerCoreFreqIdx: >= 0 } lay) return null;
        return Slots(ccd).Select(slot => t[lay.PerCoreFreqIdx + slot] * reader.GhzToMhz).ToArray();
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

    internal static Entry MakeLimit(int ccd, int mhz, Dictionary<int, int> original, Dictionary<int, int> last)
    {
        var applied = last.Where(kv => kv.Value < original[kv.Key]).ToDictionary();
        return new Entry
        {
            Ccd = ccd, TargetMHz = mhz, Applied = applied,
            Before = applied.Keys.ToDictionary(lp => lp, lp => original[lp]),
        };
    }

    private static bool SaveLimit(int ccd, CcdState st, int mhz, bool ai, List<CoreResult>? cores)
    {
        if (!Verify(ccd, st)) return false;
        var e = MakeLimit(ccd, mhz, st.Original, st.Last);
        if (!ai) return Store(FilePath, e) && Drop(AiFilePath, ccd);

        e.Startup = Saved(AiFilePath, ccd)?.Startup == true;
        var measured = cores?.Where(c => c.MHz > 0).ToDictionary(c => c.Slot, c => (int)Math.Round(c.MHz));
        if (measured is { Count: > 0 })
        {
            e.CoreMHz = measured;
            e.TargetMHz = measured.Values.Max();
        }
        return Store(AiFilePath, e);
    }

    // Manual changes are already recoverable. The live reader supplies just the MHz label on close.
    public static void RecordManualMHz(int ccd, int mhz)
    {
        if (mhz > 0 && Saved(FilePath, ccd) is { } e && e.Matches(ReadThread))
        {
            e.TargetMHz = mhz;
            e.MeasuredMHz = true;
            Store(FilePath, e);
        }
    }

    private static List<CoreResult>? Measured(MonitorView? monitor, int ccd, string name, CcdState st, int target,
                                              bool ai, IReadOnlySet<int>? only, CancellationToken ct,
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
            var reader = new RyzenSmu.CoreTableReader(bclk);
            if (!ProbeLayout(reader, ct))
            {
                if (!ct.IsCancellationRequested) Log.Write(L.T("Cannot read per-core frequency from the PM table"), "ERROR");
                return null;
            }
            var found = search(perfs => Step(ccd, st, reader, perfs, only, ct));
            if (found == null) return null;
            var (final, freqs) = found.Value;
            if (ct.IsCancellationRequested || !WriteCcd(st, final, only)) return null;

            var results = st.Cores.Select((c, i) => new CoreResult(c.Slot, final[i], c.Highest,
                                                                   freqs != null ? freqs[i] : double.NaN)).ToList();
            string perfText = final.Min() == final.Max() ? $"{final[0]}" : $"{final.Min()}–{final.Max()}";
            Log.Write(freqs != null ? L.F("CCD{0}: MaxPerf {1}, {2:F0}–{3:F0} MHz", ccd, perfText, freqs.Min(), freqs.Max())
                                    : L.F("CCD{0}: MaxPerf {1}", ccd, perfText));

            if (!SaveLimit(ccd, st, target, ai, only == null ? null : results)) return null;
            if (st.Last.Any(kv => kv.Value < st.Original[kv.Key]))
                Log.Write(L.F("CCD{0} frequency limit applied: {1} MHz", name, target));
            ok = true;
            return results;
        }
        finally
        {
            ProcessorIdle.Release();
            if (!ok) Rollback(st);
        }
    }

    /// <summary>Writes per-core MaxPerf to the CCD and measures every core; null (logged) on cancel or failure.</summary>
    private static double[]? Step(int ccd, CcdState st, RyzenSmu.CoreTableReader reader, int[] perfs,
                                  IReadOnlySet<int>? only, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || !WriteCcd(st, perfs, only)) return null;
        var freqs = MeasureCcd(st.Cores, reader, ct);
        if (freqs == null || !Verify(ccd, st)) return null;
        if (freqs.Max() <= 0)
        {
            Log.Write(L.T("Cannot read per-core frequency from the PM table"), "ERROR");
            return null;
        }
        return freqs;
    }

    private static bool Verify(int ccd, CcdState st)
    {
        foreach (var (lp, expected) in st.Last)
        {
            if (ReadThread(lp) is not { } t)
            {
                Log.Write(L.F("CCD{0}: cannot read the CPPC registers", ccd) + $" (CPU {lp})", "ERROR");
                return false;
            }
            if (t.MaxPerf == expected) continue;
            Log.Write(L.F("CCD{0}: CPPC MaxPerf was changed by the system", ccd) + $" (CPU {lp}, {expected} → {t.MaxPerf})", "ERROR");
            return false;
        }
        return true;
    }

    private static bool WriteCcd(CcdState st, int[] perfs, IReadOnlySet<int>? only)
    {
        for (int i = 0; i < st.Cores.Count; i++)
        {
            var c = st.Cores[i];
            if ((only == null || only.Contains(c.Slot)) && !WriteCore(st, c, perfs[i])) return false;
        }
        return true;
    }

    private static bool WriteCore(CcdState st, CoreRange core, int perf)
    {
        foreach (int lp in core.Lps)
        {
            int prev = st.Last[lp];
            if (prev == perf) continue;
            if (WriteThread(lp, perf, prev))
            {
                st.Last[lp] = perf;
                continue;
            }
            if (ReadThread(lp)?.MaxPerf == perf) st.Last[lp] = perf;
            Log.Write(L.F("Core {0}: failed to write CPPC MaxPerf {1}", $"{core.Slot:D2}", perf), "ERROR");
            return false;
        }
        return true;
    }

    private static void Rollback(CcdState st)
    {
        foreach (var (lp, before) in st.Before)
            if (st.Last[lp] != before) WriteThread(lp, Math.Min(before, st.Original[lp]), st.Last[lp]);
    }

    /// <summary>PM table layout with the per-core frequency segment; retried because a sleeping core can hide it.</summary>
    private static bool ProbeLayout(RyzenSmu.CoreTableReader reader, CancellationToken ct)
    {
        for (int k = 0; k < 5 && !ct.IsCancellationRequested; k++)
        {
            if (reader.Read() != null && reader.Layout is { PerCoreFreqIdx: >= 0 }) return true;
            ct.WaitHandle.WaitOne(300);
        }
        return false;
    }

    /// <summary>Median clock per core over the sample window, read like the monitor's FREQ: PM table CORE_FREQ, which
    /// the SMU reports against a 100 MHz reference, scaled by BCLK. Null on cancel; 0 for a core without readings.</summary>
    private static double[]? MeasureCcd(List<CoreRange> cores, RyzenSmu.CoreTableReader reader, CancellationToken ct)
    {
        if (ct.WaitHandle.WaitOne(SettleMs)) return null;
        var samples = cores.Select(_ => new List<double>()).ToArray();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < SampleMs)
        {
            if (reader.Read() is { } t && reader.Layout is { PerCoreFreqIdx: >= 0 } lay)
                for (int i = 0; i < cores.Count; i++)
                {
                    double f = t[lay.PerCoreFreqIdx + cores[i].Slot] * reader.GhzToMhz;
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
