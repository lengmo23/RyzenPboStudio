using System.Runtime.InteropServices;
using System.Threading;
using ZenStates.Core;

namespace RyzenPboStudio;

/// <summary>Reads and writes per-core Curve Optimizer offsets through the SMU mailbox.</summary>
internal static class RyzenSmu
{
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDllDirectory(string? lpPathName);

    private static readonly object Sync = new();
    private static Cpu? _cpu;

    /// <summary>Whether the PawnIO driver required by ZenStates-Core is installed.</summary>
    public static bool IsPawnIoInstalled => PawnIo.IsInstalled;

    /// <summary>Serializes monitor and CO access to the shared CPU and SMU mailbox.</summary>
    public static object IoLock { get; } = new();

    /// <summary>Returns the shared CPU instance; callers must hold IoLock.</summary>
    public static Cpu SharedCpu => GetCpu();

    /// <summary>Creates one CPU instance because driver initialization is costly and IODriver is process-wide.</summary>
    private static Cpu GetCpu()
    {
        lock (Sync)
        {
            if (_cpu != null) return _cpu;

            if (!PawnIo.IsInstalled)
                throw new InvalidOperationException(L.T("PawnIO driver not found."));

            // IODriver loads inpoutx64.dll by bare name, so include the protected bundle directory
            // in the DLL search path while initializing ZenStates-Core.
            string dllDir = Path.Combine(ToolBundle.RootDirectory, "ryzen-smu-cli-0.1.3");
            SetDllDirectory(dllDir);
            try
            {
                _cpu = new Cpu();
            }
            finally
            {
                SetDllDirectory(null); // Restore the DLL search path.
            }
            return _cpu;
        }
    }

    /// <summary>Maps a linear physical-core index to its CCD and core index.</summary>
    private static (uint ccd, uint core) MapIndex(Cpu cpu, int index)
    {
        var topo = cpu.info.topology;
        uint coresPerCcd = topo.physicalCores > 0 && topo.ccds > 0
            ? topo.physicalCores / topo.ccds
            : Math.Max(1u, topo.coresPerCcx);
        if (coresPerCcd == 0) coresPerCcd = 8;
        return ((uint)index / coresPerCcd, (uint)index % coresPerCcd);
    }

    // SMU slots include fused-off and BIOS-disabled cores and follow CCD-major MakeCoreMask addressing.
    private static bool[]? _slotDisabled; // Fused-off or BIOS-disabled status by SMU slot.
    private static int[]? _slotOsCore; // SMU slot to OS core; -1 when disabled.

    /// <summary>Builds and caches SMU slots from coreDisableMap plus BIOS-disabled cores; caller holds IoLock.</summary>
    private static void EnsureSlotMap(Cpu cpu)
    {
        if (_slotDisabled != null) return;
        var topo = cpu.info.topology;
        int ccds = (int)Math.Max(1u, topo.ccds);
        int perCcd = topo.physicalCores > 0 ? (int)(topo.physicalCores / Math.Max(1u, topo.ccds)) : 8;
        if (perCcd <= 0) perCcd = 8;
        int n = ccds * perCcd;
        var dis = new bool[n];
        for (int s = 0; s < n; s++)
        {
            int ccd = s / perCcd;
            uint map = topo.coreDisableMap != null && ccd < topo.coreDisableMap.Length ? topo.coreDisableMap[ccd] : 0;
            dis[s] = ((map >> (s % perCcd)) & 1) != 0;
        }
        MaskBiosDisabled(cpu, dis);
        var os = new int[n];
        int next = 0;
        for (int s = 0; s < n; s++) os[s] = dis[s] ? -1 : next++;
        _slotDisabled = dis;
        _slotOsCore = os;
    }

    /// <summary>BIOS CCD Control powers cores off without changing the fuses, so the fused map still lists them and
    /// their CO reads fail. When the OS sees fewer cores than the fused map, the slots whose CO read fails are marked
    /// disabled, but only if their count equals the shortfall; a locked SMU interface fails every slot and is left alone.</summary>
    private static void MaskBiosDisabled(Cpu cpu, bool[] dis)
    {
        int missing = dis.Count(d => !d) - SystemInfo.GetPhysicalCoreCount();
        if (missing <= 0) return;
        var failed = Enumerable.Range(0, dis.Length).Where(s => !dis[s]).ToList();
        // Re-probe the failures: a busy mailbox can fail an active core, a powered-off core fails every time.
        for (int round = 0; round < 3 && failed.Count > missing; round++)
            failed = failed.Where(s =>
            {
                var (ccd, core) = MapIndex(cpu, s);
                return TryReadMargin(cpu, ccd, core) == null;
            }).ToList();
        if (failed.Count != missing) return;
        foreach (int s in failed) dis[s] = true;
    }

    /// <summary>Counts SMU slots including disabled cores; falls back to OS core count.</summary>
    public static int SlotCount
    {
        get
        {
            try { lock (IoLock) { EnsureSlotMap(GetCpu()); return _slotDisabled!.Length; } }
            catch { return Math.Max(2, SystemInfo.GetPhysicalCoreCount()); }
        }
    }

    /// <summary>Returns whether a slot is fused off; false when topology is unavailable.</summary>
    public static bool IsSlotDisabled(int slot)
    {
        try { lock (IoLock) { EnsureSlotMap(GetCpu()); return slot >= 0 && slot < _slotDisabled!.Length && _slotDisabled[slot]; } }
        catch { return false; }
    }

    /// <summary>Maps an SMU slot to an OS core; disabled slots return -1.</summary>
    public static int SlotToOsCore(int slot)
    {
        try { lock (IoLock) { EnsureSlotMap(GetCpu()); return slot >= 0 && slot < _slotOsCore!.Length ? _slotOsCore[slot] : slot; } }
        catch { return slot; }
    }

    /// <summary>Maps an OS core to its SMU slot; fused-off cores make these indices differ.
    /// Use this mapping before indexing CO arrays by OS core number.
    /// Falls back to the input index when topology is unavailable.</summary>
    public static int OsCoreToSlot(int osCore)
    {
        try
        {
            lock (IoLock)
            {
                EnsureSlotMap(GetCpu());
                for (int s = 0; s < _slotOsCore!.Length; s++)
                    if (_slotOsCore[s] == osCore) return s;
            }
        }
        catch { }
        return osCore;
    }

    private static bool IsSlotDisabledNoLock(Cpu cpu, int slot)
    {
        EnsureSlotMap(cpu);
        return slot >= 0 && slot < _slotDisabled!.Length && _slotDisabled[slot];
    }

    // CO is encoded as a signed 16-bit value in the SMU response.
    private static int DecodeMargin(uint raw) => (short)(raw & 0xffff);

    /// <summary>
    /// Reads one core’s CO offset, retrying transient mailbox failures; returns null on failure.
    /// Caller holds <see cref="IoLock"/>.
    /// </summary>
    public static int? TryReadMargin(Cpu cpu, uint ccd, uint core)
    {
        uint mask = cpu.MakeCoreMask(core, ccd, 0);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            uint? raw = cpu.GetPsmMarginSingleCore(mask);
            if (raw.HasValue) return DecodeMargin(raw.Value);
        }
        return null;
    }

    /// <summary>Logged when the board keeps the SMU CO / PBO interface locked (A620, B840, most laptops).</summary>
    public static string InterfaceLockedHint =>
        L.T("This board has not enabled the SMU interface (common on A620 / B840 boards and laptops); CO / PBO cannot be adjusted");

    /// <summary>Reads CO on the first active core; false when the CPU cannot be initialized or the SMU rejects the read.</summary>
    public static bool ProbeCoInterface()
    {
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                EnsureSlotMap(cpu);
                for (int i = 0; i < _slotDisabled!.Length; i++)
                {
                    if (_slotDisabled[i]) continue;
                    var (ccd, core) = MapIndex(cpu, i);
                    return TryReadMargin(cpu, ccd, core).HasValue;
                }
                return false;
            }
        }
        catch { return false; }
    }

    /// <summary>Reads all physical-core CO offsets; failed reads produce zero.</summary>
    public static List<int> ReadOffsets(int numCores)
    {
        try { return ReadMargins(numCores).Select(m => m ?? 0).ToList(); }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to read CO: {0}, using 0", e.Message), "WARN");
            return Enumerable.Repeat(0, numCores).ToList();
        }
    }

    /// <summary>Reads all physical-core CO offsets; fused-off cores and failed reads are null.</summary>
    public static List<int?> TryReadOffsets(int numCores)
    {
        try { return ReadMargins(numCores); }
        catch { return Enumerable.Repeat<int?>(null, numCores).ToList(); }
    }

    private static List<int?> ReadMargins(int numCores)
    {
        lock (IoLock)
        {
            var cpu = GetCpu();
            var result = new List<int?>(numCores);
            for (int i = 0; i < numCores; i++)
            {
                if (IsSlotDisabledNoLock(cpu, i)) { result.Add(null); continue; }
                var (ccd, core) = MapIndex(cpu, i);
                result.Add(TryReadMargin(cpu, ccd, core));
            }
            return result;
        }
    }

    /// <summary>Reads Fmax in MHz; returns zero on failure.</summary>
    public static uint ReadFmax(bool logFailure = true)
    {
        try
        {
            lock (IoLock)
                return GetCpu().GetFmax(out var mhz) == SMU.Status.OK && mhz is >= 1000 and <= 7000 ? mhz : 0;
        }
        catch (Exception e)
        {
            if (logFailure) Log.Write(L.F("Failed to read Fmax: {0}", e.Message), "WARN");
            return 0;
        }
    }

    /// <summary>Sets Fmax in MHz.</summary>
    public static bool SetFmax(uint frequency)
    {
        try { lock (IoLock) return GetCpu().SetFmax(frequency); }
        catch (Exception e)
        {
            Log.Write(L.F("Error setting Fmax: {0}", e.Message), "ERROR");
            return false;
        }
    }

    /// <summary>Reads PBO Scalar (1–10); zero means OC mode or an unavailable value.</summary>
    public static float ReadPboScalar()
    {
        try { lock (IoLock) return GetCpu().GetPBOScalar(); }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to read PBO Scalar: {0}", e.Message), "WARN");
            return 0;
        }
    }

    /// <summary>Sets PBO Scalar; Zen2/Zen3 first enable PBO through MP1 SetPBO_EN.</summary>
    public static bool SetPboScalar(uint scalar)
    {
        try
        {
            lock (IoLock)
            {
                var status = GetCpu().SetPBOScalar(scalar);
                if (status != SMU.Status.OK) Log.Write(L.F("Setting PBO Scalar returned {0}", status), "WARN");
                return status == SMU.Status.OK;
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Error setting PBO Scalar: {0}", e.Message), "ERROR");
            return false;
        }
    }

    /// <summary>Checks for a nonzero RSMU or MP1 Scalar write message before enabling the UI.</summary>
    public static bool IsPboScalarWriteSupported()
    {
        try
        {
            lock (IoLock)
            {
                var smu = GetCpu().smu;
                return smu.Rsmu.SMU_MSG_SetPBOScalar != 0 || smu.Mp1Smu.SMU_MSG_SetPBOScalar != 0;
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to check PBO Scalar write support: {0}", e.Message), "WARN");
            return false;
        }
    }

    // Cache manually applied TDC/EDC limits because the SMU has no readback command.
    public static int? LastTdcLimit { get; private set; }
    public static int? LastEdcLimit { get; private set; }

    /// <summary>PM Table offsets vary by generation and model.
    /// Probe EDC, per-core segments, and VDDCR_CPU telemetry at runtime.</summary>
    internal sealed class PtLayout
    {
        public int PptLimitIdx;
        public int PptCurrentIdx;
        public int TdcLimitIdx;
        public int TdcCurrentIdx;
        public int ThmLimitIdx;
        public int EdcLimitIdx;
        public int EdcCurrentIdx;
        public int CpuVidIdx; // Start of {VID, TEL, I, P} telemetry group.
        public int CpuTelIdx; // TEL is measured voltage and satisfies TEL * I = P.
        public int PerCoreVoltIdx = -1; // Per-core voltage segment; -1 when absent.
        public int PerCoreFreqIdx { get; set; } = -1; // Only valid for the current frame.
        public int FreqLimitIdx = -1; // Global frequency limit (HWiNFO "Frequency Limit - Global"); -1 when absent.

        private (int Volt, int Freq) _confirmed = (-1, -1), _pending = (-1, -1);
        private int _misses;

        internal float ReadTemperature(float[] t, uint version, float smn)
        {
            bool vermeer = IsVermeerTable(version);
            if (!vermeer && version != 0x400005) return smn;
            float pm = t[ThmLimitIdx + 1];
            if (vermeer)
            {
                float actual = t[17];
                if (IsPtTemp(pm) && IsPtTemp(actual))
                {
                    // The SMN sample is later. Only two agreeing PM readings may override a cold outlier.
                    if (Math.Abs(pm - actual) > 2) return IsPtTemp(smn) ? smn : 0;
                    if (smn + 10 < Math.Min(pm, actual)) return pm;
                }
                else if (!IsPtTemp(pm)) pm = actual;
            }
            return IsPtTemp(smn) ? smn : IsPtTemp(pm) ? pm : 0;
        }

        internal (float Raw, float? Estimate) ReadEdc(float[] t, uint version, bool[] disabled)
        {
            float raw = t[EdcCurrentIdx];
            bool vermeer = IsVermeerTable(version);
            if (!vermeer && version != 0x400005) return (raw, null);
            if (vermeer && raw is not (> 0 and < 1000.5f)) raw = t[21];
            if (raw is not (> 0 and < 1000.5f)) return (0, null);

            int averageIndex = VermeerFields(version, disabled.Length).AvgCoreCount;
            float tdc = t[TdcCurrentIdx];
            if (averageIndex < 0 || !(tdc > 0 && tdc <= raw)
                || PtLimit(t[EdcLimitIdx]) is not int limit || raw > limit + 0.5f) return (raw, null);

            int c0 = PerCoreFreqIdx + 2 * disabled.Length;
            bool validC0 = PerCoreFreqIdx >= 0 && c0 + disabled.Length <= t.Length;
            float total = 0;
            int active = 0;
            for (int i = 0; i < disabled.Length; i++)
            {
                if (disabled[i]) continue;
                active++;
                if (!validC0) continue;
                float busy = t[c0 + i];
                if (busy is >= 0 and <= 100) total += busy;
                else validC0 = false;
            }
            if (active == 0) return (raw, null);

            // Never mix partial C0 data with the average or count SMT siblings as physical cores.
            float activity;
            if (validC0 && total > 0) activity = total / (100 * active);
            else if (averageIndex < t.Length && t[averageIndex] > 0 && t[averageIndex] <= active)
                activity = t[averageIndex] / active;
            else return (raw, null);
            return (raw, Math.Max(tdc, raw * activity));
        }

        internal void UpdateCoreSegments(float[] t, int cores, double bclk, uint version, uint fmax, bool[]? disabled)
        {
            float scale = bclk is > 50 and < 200 ? (float)(bclk / 100.0) : 1f;
            // Fmax and CORE_FREQ both use a 100 MHz reference. FREQEFF includes the actual BCLK.
            var fields = VermeerFields(version, cores);
            float limit = fmax is >= 1000 and <= 7000 ? fmax * 0.001f : VermeerClockLimit(t, fields.ClockLimit, cores, disabled);
            float ceiling = limit > 0 ? Math.Min(7.5f, limit * 1.10f) : 7.5f;
            PerCoreVoltIdx = PerCoreFreqIdx = -1;
            if (_confirmed.Freq >= 0)
            {
                if (IsVoltageBlock(t, _confirmed.Volt, cores, disabled)) PerCoreVoltIdx = _confirmed.Volt;
                if (float.IsFinite(FrequencyError(t, _confirmed.Freq, cores, scale, ceiling, disabled)))
                {
                    _misses = 0;
                    PerCoreFreqIdx = _confirmed.Freq;
                    return;
                }
                // Suppress even the first bad frame, but keep the offset through one transient.
                if (++_misses < 2) return;
                _confirmed = (-1, -1);
                _misses = 0;
            }

            // Publish a new VID offset only after two frames agree on the same pair of blocks.
            var candidate = ProbeCoreSegments(t, cores, scale, ceiling, version, fields.IddMax, disabled);
            if (candidate == _pending)
            {
                _confirmed = candidate;
                (PerCoreVoltIdx, PerCoreFreqIdx) = candidate;
            }
            _pending = _confirmed.Freq < 0 ? candidate : (-1, -1);
        }
    }

    // Shared only under IoLock. Cache offsets, never the frame or its PBO values.
    private static readonly PtLayoutCache PtCache = new();

    internal sealed class PtLayoutCache
    {
        private (uint Version, long Address, int Length) _key;
        private PtLayout? _layout;
        private int _pendingRail = -1;

        public void Clear()
        {
            _layout = null;
            _pendingRail = -1;
        }

        public PtLayout? Resolve(float[] t, uint version, long address)
        {
            var key = (version, address, t.Length);
            if (_key != key)
            {
                Clear();
                _key = key;
            }
            if (_layout == null || !IsPtTemp(t[_layout.ThmLimitIdx])
                || (_layout.PptLimitIdx == 0 && t[10] is not (> 0.3f and < 2.0f)))
            {
                var candidate = ProbeHeader(t, version, out bool confirm);
                // A weaker match needs the same rail on two successive samples of this table.
                if (confirm && candidate != null && candidate.CpuVidIdx != _pendingRail)
                {
                    _pendingRail = candidate.CpuVidIdx;
                    _layout = null;
                    return null;
                }
                _pendingRail = -1;
                _layout = candidate;
            }
            else if (_layout.ThmLimitIdx == 10 && t[_layout.CpuVidIdx + 3] != t[20]
                     && ProbeZen4Header(t) is { } moved && moved.CpuVidIdx != _layout.CpuVidIdx)
            {
                // A new rail group moves EDC. A single missing mirror alone does not disprove the layout.
                _layout = moved;
            }
            return _layout;
        }

        // Each sampling loop owns its confirmation state. PBO reads only resolve the header.
        public PtLayout? ResolveCores(Cpu cpu, float[] t, int cores, double bclk, uint fmax)
        {
            uint version = cpu.smu.TableVersion;
            var layout = Resolve(t, version, cpu.powerTable.DramBaseAddress);
            layout?.UpdateCoreSegments(t, cores, bclk, version, fmax, _slotDisabled);
            return layout;
        }
    }

    /// <summary>Called with the freshly refreshed table under IoLock.</summary>
    internal static PtLayout? MonitorLayout(Cpu cpu, float[] t, int cores, double bclk, uint fmax)
    {
        var layout = PtCache.ResolveCores(cpu, t, cores, bclk, fmax);
        if (layout is { FreqLimitIdx: < 0 }) layout.FreqLimitIdx = ProbeFreqLimit(t);
        return layout;
    }

    // Failed MSR reads yield zero. Do not use a later absolute count as a frequency delta.
    internal static ulong CounterDelta(ulong start, ulong end) => start > 0 && end >= start ? end - start : 0;

    /// <summary>Independent sampling for Single Core Boost and CPPC calibration.</summary>
    internal sealed class CoreTableReader(double bclk)
    {
        private readonly PtLayoutCache _cache = new();
        private readonly int _cores = SlotCount;
        private uint _fmax;
        private long _retryFmaxAt;
        public PtLayout? Layout { get; private set; }
        public double GhzToMhz => 1000.0 * bclk / 100.0;

        public float[]? Read()
        {
            if (_fmax == 0 && Environment.TickCount64 >= _retryFmaxAt)
            {
                _fmax = ReadFmax(logFailure: false);
                _retryFmaxAt = Environment.TickCount64 + 2000;
            }
            lock (IoLock)
            {
                try
                {
                    var cpu = GetCpu();
                    if (cpu.RefreshPowerTable() != SMU.Status.OK || cpu.powerTable?.Table is not { Length: > 0 } t
                        || Utils.AllZero(t)) return null;
                    Layout = _cache.ResolveCores(cpu, t, _cores, bclk, _fmax);
                    return (float[])t.Clone();
                }
                catch { return null; }
            }
        }
    }

    /// <summary>Resolves the PM table version and address again, since another program using the SMU can corrupt the result
    /// read at startup. Logs the values when they changed.</summary>
    internal static void RelocatePowerTable()
    {
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                uint oldVersion = cpu.smu.TableVersion;
                long oldAddress = cpu.powerTable?.DramBaseAddress ?? 0;
                PtCache.Clear();
                cpu.RelocatePowerTable();
                uint version = cpu.smu.TableVersion;
                long address = cpu.powerTable?.DramBaseAddress ?? 0;
                if (version != oldVersion || address != oldAddress)
                    Log.Write(L.F("PM table located again: version {0} → {1}, address {2} → {3}",
                        $"0x{oldVersion:X6}", $"0x{version:X6}", $"0x{oldAddress:X}", $"0x{address:X}"));
            }
        }
        catch (Exception e) { Log.Write(L.F("Failed to locate the PM table: {0}", e.Message), "WARN"); }
    }

    /// <summary>Logs the PM table version, address, size and header values for diagnosing an unrecognized table.</summary>
    internal static void LogPowerTableInfo()
    {
        const int headerCount = 48, perLine = 8;
        lock (IoLock)
        {
            var cpu = GetCpu();
            var table = cpu.powerTable?.Table ?? Array.Empty<float>();
            string text = L.F("PM table version {0}, address {1}, size {2}",
                $"0x{cpu.smu.TableVersion:X6}", $"0x{cpu.powerTable?.DramBaseAddress ?? 0:X}", $"0x{table.Length * 4:X}");
            for (int i = 0; i < Math.Min(headerCount, table.Length); i += perLine)
                text += $"\n[{i:D2}] " + string.Join("  ", table.Skip(i).Take(perLine)
                    .Select(v => v.ToString("G5", System.Globalization.CultureInfo.InvariantCulture)));
            Log.Write(text);
        }
    }

    private static bool IsPtVolt(float v) => v is >= 0.20f and <= 1.60f;
    private static bool IsPtTemp(float v) => v is >= 15f and <= 115f;
    // Use the extended THM range floor for layout detection only, never for thermal limits or protection.
    private static bool IsPtSensorTemp(float v) => v is >= -49f and <= 115f;

    private static bool IsVermeerTable(uint version) => version is 0x380804 or 0x380805 or 0x380904 or 0x380905;

    // Float indices for AVG_CORE_COUNT, CORE_IDDMAX and CORE_FREQ_LIM_MAX. Keep clock discovery dynamic.
    private static (int AvgCoreCount, int IddMax, int ClockLimit) VermeerFields(uint version, int slots) =>
        (version, slots) switch
        {
            (0x380804, 16) => (143, 233, 393),
            (0x380805, 16) => (146, 236, 396),
            (0x380904, 8) => (143, 201, 281),
            (0x380905, 8) => (146, 204, 284),
            _ => (-1, -1, -1)
        };

    private static float VermeerClockLimit(float[] t, int start, int slots, bool[]? disabled)
    {
        if (start < 0 || start + slots > t.Length || (disabled != null && disabled.Length != slots)) return 0;
        float highest = 0;
        for (int i = 0; i < slots; i++)
        {
            if (disabled?[i] == true) continue;
            float cap = t[start + i];
            if (cap is not (>= 1f and <= 7f)) return 0;
            highest = Math.Max(highest, cap);
        }
        return highest;
    }

    /// <summary>Skips fused-off slots, whose PM Table per-core entries are zero.
    /// Treats all slots as valid until the slot map exists.</summary>
    private static bool IsSlotMaskedNoLock(int slot) =>
        _slotDisabled is { } d && slot >= 0 && slot < d.Length && d[slot];

    /// <summary>Probes Zen4/Zen5 and then Zen3 PM Table layouts; returns null on failure.
    /// An incomplete per-core layout retains a negative index so callers can retry.
    /// <paramref name="bclk"/> is the CPU-domain BCLK in MHz, used to match CORE_FREQ against FREQEFF.
    /// </summary>
    internal static PtLayout? ProbePtLayout(float[]? t, int cores, double bclk = 100)
    {
        if (t == null || cores <= 0 || t.Length < 70) return null;

        var lay = ProbeHeader(t, 0, out _);
        if (lay == null) return null;

        float scale = bclk is > 50 and < 200 ? (float)(bclk / 100.0) : 1f;
        lay.PerCoreVoltIdx = ProbePerCoreVolt(t, cores, scale);
        lay.PerCoreFreqIdx = ProbePerCoreFreq(t, lay.PerCoreVoltIdx, cores, scale);
        return lay;
    }

    private static PtLayout? ProbeHeader(float[] t, uint version, out bool confirm)
    {
        confirm = false;
        if (t.Length < 70) return null;
        if (version == 0x400005)
        {
            confirm = true;
            return ProbeCezanneHeader(t);
        }
        bool vermeer = IsVermeerTable(version);
        if (!vermeer && ProbeZen4Header(t) is { } modern) return modern;
        return ProbeZen3Header(t, vermeer, out confirm);
    }

    /// <summary>Finds Zen4/Zen5 telemetry by matching header mirrors for VID and power.
    /// PPT, TDC, and THM use fixed header indices; EDC varies by model.</summary>
    private static PtLayout? ProbeZen4Header(float[] t)
    {
        float vidRef = t[19], pwrRef = t[20];
        if (!IsPtTemp(t[10]) || !float.IsFinite(pwrRef) || !(pwrRef > 0)) return null;

        int baseIdx = -1;
        for (int i = 24; i + 16 < t.Length && i < 200; i++)
        {
            if (t[i + 3] != pwrRef || !(t[i + 2] > 0) || t[i] is not (> 0.3f and < 2.0f)) continue;
            // VID can diverge at idle. Require all three CPU/SoC/MISC power mirrors in that case.
            if (t[i] == vidRef || (t[21] > 0 && t[22] > 0 && t[i + 8] == t[21] && t[i + 13] == t[22]))
            {
                baseIdx = i;
                break;
            }
        }
        if (baseIdx < 0) return null;

        return new PtLayout
        {
            PptLimitIdx   = 2,
            PptCurrentIdx = 3,
            TdcLimitIdx   = 8,
            TdcCurrentIdx = 9,
            ThmLimitIdx   = 10,
            EdcLimitIdx   = baseIdx + 15,
            EdcCurrentIdx = baseIdx + 16,
            CpuVidIdx     = baseIdx,
            CpuTelIdx     = baseIdx + 1,
            FreqLimitIdx  = ProbeFreqLimit(t),
        };
    }

    private static bool IsPtFreq(float v) => v is >= 0.2f and <= 7.5f;

    /// <summary>Finds the Zen4/Zen5 global frequency limit (GHz at 100 MHz BCLK): [274] on desktop parts, [275] on
    /// Dragon Range, whose table has one more cap. Matches the group {temperature, voltage, frequency, active cores,
    /// limit, voltage, ~0.01}. [27..38] holds the per-limiter caps (unused slots are 0); the limit never exceeds them,
    /// but can sit below them at idle. Returns -1 when absent.</summary>
    internal static int ProbeFreqLimit(float[] t)
    {
        const int first = 260, last = 300;
        if (t.Length <= last + 2) return -1;
        float capMax = 0;
        for (int i = 27; i <= 38; i++) capMax = Math.Max(capMax, t[i]);
        if (!IsPtFreq(capMax)) return -1;
        for (int i = first; i <= last; i++)
            if (IsPtTemp(t[i - 4]) && IsPtVolt(t[i - 3]) && IsPtFreq(t[i - 2])
                && IsPtFreq(t[i]) && t[i] <= capMax * 1.01f
                && IsPtVolt(t[i + 1]) && t[i + 2] is >= 0.005f and <= 0.05f)
                return i;
        return -1;
    }

    /// <summary>Index of the HTF (high-temperature Fmax) cap inside [27..38], the cap the global limit follows
    /// as temperature rises; -1 for other table versions.</summary>
    internal static int HtfCapIdx(uint tableVersion, int freqLimitIdx) => (tableVersion >> 16) switch
    {
        0x62 => 33, // Zen5 Granite Ridge
        0x54 => freqLimitIdx == 275 ? 36 : 37, // Zen4 Dragon Range : Raphael
        _ => -1,
    };

    /// <summary>True when the HTF cap sits at least 25 MHz below every other cap and the global limit follows it.
    /// An idle-time global drop below all caps is not HTF.</summary>
    // Another cap ([36] on 0x620205) also falls with temperature but the global limit does not follow it,
    // so HTF is judged by the global limit tracking the HTF cap below the Fmax level, not by the cap being the minimum.
    internal static bool IsHtfLimiting(float[] t, int globalIdx, int htfIdx)
    {
        if (globalIdx < 0 || htfIdx < 0 || t.Length <= globalIdx) return false;
        float htf = t[htfIdx], level = 0;
        for (int i = 27; i <= 38; i++)
            if (i != htfIdx && t[i] is >= 0.2f and <= 7.5f) level = Math.Max(level, t[i]);
        return htf is >= 0.2f and <= 7.5f && level > 0
            && htf < level - 0.025f && Math.Abs(t[globalIdx] - htf) <= 0.010f;
    }

    /// <summary>Validates the Zen3 header before locating its telemetry mirror.
    /// Confirms the group with TEL * current = power to avoid matching another layout.</summary>
    private static PtLayout? ProbeZen3Header(float[] t, bool vermeer, out bool confirm)
    {
        confirm = false;
        if (!IsPtTemp(t[4])) return null;
        if (!IsPtTemp(t[5]) && !(vermeer && IsPtTemp(t[17])))
        {
            // Cold Vermeer headers need both package readings to agree and the rail to repeat.
            if (!vermeer || !IsPtSensorTemp(t[5]) || !IsPtSensorTemp(t[17])
                || t[5] == 0 || t[17] == 0 || Math.Abs(t[5] - t[17]) > 2) return null;
            confirm = true;
        }
        if (t[10] is not (> 0.3f and < 2.0f) || t[11] is not (> 0.3f and < 2.0f)) return null; // Validate VID limit and value.

        float vidRef = t[11];
        int baseIdx = -1;
        for (int i = 12; i + 3 < t.Length && i < 200; i++)
        {
            if (t[i] != vidRef) continue;
            float tel = t[i + 1], cur = t[i + 2], pwr = t[i + 3];
            if (tel is not (> 0.3f and < 2.0f) || !float.IsFinite(cur) || !float.IsFinite(pwr) || cur <= 0 || pwr <= 0) continue;
            if (Math.Abs(tel * cur - pwr) <= pwr * 0.005f) { baseIdx = i; break; }
        }
        // At idle VID can differ from its mirror and averages of V and I need not multiply to average power.
        // Vermeer repeats CPU and SoC rail powers independently of the VID/current sampling windows.
        if (baseIdx < 0 && vermeer && t[24] is > 0 and < 2000 && t[25] is > 0 and < 2000
            && t[24] == t[43] && t[25] == t[47] && t[13] is > 0 and < 2000 && t[13] == t[29]
            && IsPtVolt(t[40]) && IsPtVolt(t[41]) && t[42] is > 0 and < 2000)
        {
            baseIdx = 40;
            confirm = true;
        }
        if (baseIdx < 0) return null;

        return new PtLayout
        {
            PptLimitIdx   = 0,
            PptCurrentIdx = 1,
            TdcLimitIdx   = 2,
            TdcCurrentIdx = 3,
            ThmLimitIdx   = 4,
            EdcLimitIdx   = 8,
            EdcCurrentIdx = 9,
            CpuVidIdx     = baseIdx,
            CpuTelIdx     = baseIdx + 1,
        };
    }

    /// <summary>Finds a per-core voltage segment followed by an equal-length temperature segment, preferring the first
    /// candidate whose frequency segment is also found. Constant blocks can pass the voltage/temperature test alone
    /// (9800X3D: 0.624 V then 25 °C), and idle per-core power below 1.6 W directly before the real segment looks
    /// like a voltage. Skips fused-off slots and returns -1 when absent.</summary>
    private static int ProbePerCoreVolt(float[] t, int cores, float bclkScale)
    {
        int voltOnly = -1;
        for (int i = 24; i + 2 * cores <= t.Length; i++)
        {
            bool ok = true;
            for (int k = 0; k < cores && ok; k++) ok = IsSlotMaskedNoLock(k) || IsPtVolt(t[i + k]);
            for (int k = 0; k < cores && ok; k++) ok = IsSlotMaskedNoLock(k) || IsPtTemp(t[i + cores + k]);
            if (!ok) continue;
            if (ProbePerCoreFreq(t, i, cores, bclkScale) >= 0) return i;
            if (voltOnly < 0 && !IsPtVolt(t[i - 1])) voltOnly = i;   // fallback for tables without a frequency segment
        }
        return voltOnly;
    }

    /// <summary>Finds per-core frequency and effective-frequency segments after temperature.
    /// Allows 10% sampling slack when comparing the adjacent segments; CORE_FREQ is reported at 100 MHz BCLK and
    /// FREQEFF at the actual BCLK, so CORE_FREQ is scaled by <paramref name="bclkScale"/> first.
    /// Skips fused-off slots and returns -1 when absent.</summary>
    private static int ProbePerCoreFreq(float[] t, int voltIdx, int cores, float bclkScale)
    {
        if (voltIdx < 0) return -1;
        for (int seg = 2; seg <= 6; seg++)
        {
            int f = voltIdx + seg * cores;
            if (f + 2 * cores > t.Length) break;
            bool ok = true;
            for (int k = 0; k < cores && ok; k++)
            {
                if (IsSlotMaskedNoLock(k)) continue;
                float freq = t[f + k], eff = t[f + cores + k];
                ok = freq is >= 0.2f and <= 7.5f && eff >= -0.01f && eff <= freq * bclkScale * 1.10f;
            }
            if (ok) return f;
        }
        return -1;
    }

    private static PtLayout? ProbeCezanneHeader(float[] t)
    {
        // 0x400005 has separate CPU and SoC limits. The PPT setter uses the fast pair, not STAPM or slow PPT.
        if (t.Length != 0x944 / sizeof(float) || !IsPtTemp(t[16]) || !IsPtSensorTemp(t[17]) || t[17] == 0
            || !IsPtVolt(t[98]) || !IsPtVolt(t[99]) || !(t[100] is > 0 and < 2000 && t[101] is > 0 and < 2000)
            || (t[34] != t[101] && Math.Abs(t[99] * t[100] - t[101]) > t[101] * 0.005f)) return null;
        return new PtLayout
        {
            PptLimitIdx = 2, PptCurrentIdx = 3, TdcLimitIdx = 8, TdcCurrentIdx = 9,
            EdcLimitIdx = 12, EdcCurrentIdx = 13, ThmLimitIdx = 16, CpuVidIdx = 98, CpuTelIdx = 99,
        };
    }

    private static bool IsVoltageBlock(float[] t, int start, int cores, bool[]? disabled)
    {
        if (start + cores > t.Length) return false;
        for (int k = 0; k < cores; k++)
            if (disabled?[k] != true && !IsPtVolt(t[start + k])) return false;
        return true;
    }

    /// <summary>Rank all voltage/temperature pairs by the fit of their frequency, effective frequency and C0 blocks.</summary>
    private static (int Volt, int Freq) ProbeCoreSegments(float[] t, int cores, float scale, float ceiling,
                                                         uint version, int iddMax, bool[]? disabled)
    {
        if (cores <= 0 || (disabled != null && disabled.Length != cores)) return (-1, -1);
        int first = disabled == null ? 0 : Array.IndexOf(disabled, false);
        if (first < 0) return (-1, -1);
        int preferred = (version, cores) switch
        {
            (0x380805, 16) or (0x380905, 8) => 4, // Vermeer
            (0x540104 or 0x620105, 8) or (0x620205, 16) => 2, // Raphael, Granite Ridge
            _ => 0
        };
        int voltOnly = -1, volt = -1, freq = -1;
        float best = float.PositiveInfinity, next = float.PositiveInfinity;
        for (int i = 24; i + 2 * cores <= t.Length; i++)
        {
            if (!IsVoltageBlock(t, i, cores, disabled)) continue;
            // Without known spacing, idle power followed by VID is indistinguishable from two voltage blocks.
            if (preferred == 0 && IsVoltageBlock(t, i + cores, cores, disabled)) continue;
            bool ok = true, varies = false;
            float minTemp = float.PositiveInfinity;
            for (int k = first; k < cores && ok; k++)
            {
                if (disabled?[k] == true) continue;
                float temp = t[i + cores + k];
                ok = IsPtSensorTemp(temp);
                minTemp = Math.Min(minTemp, temp);
                varies |= t[i + k] != t[i + first] || temp != t[i + cores + first];
            }
            // A zero can be a crossing only when another enabled core is already below freezing.
            if (!ok || minTemp == 0) continue;
            bool cold = !IsPtTemp(minTemp);
            // Cold readings and constant filler blocks need corroboration from FREQ, FREQEFF and C0.
            if (!cold && varies && voltOnly < 0 && !IsPtVolt(t[i - 1])) voltOnly = i;
            for (int seg = 2; seg <= 6; seg++)
            {
                // On Vermeer an unrelated pair near FREQ can also resemble cold cores.
                if (cold && preferred != 0 && seg != preferred) continue;
                int f = i + seg * cores;
                // The current block immediately before CORE_FREQ can look like a plausible GHz value.
                if (iddMax >= 0 && f < iddMax + cores && f + cores > iddMax) continue;
                float error = FrequencyError(t, f, cores, scale, ceiling, disabled);
                if (!float.IsFinite(error)) continue;
                if (seg == preferred) error -= 1; // One percentage point of sampling noise.
                if (error < best)
                {
                    next = best;
                    best = error;
                    volt = i;
                    freq = f;
                }
                else next = Math.Min(next, error);
            }
        }
        // Wait for a more informative frame if the two best scores are within half a percentage point.
        if (freq < 0) return (voltOnly, -1);
        return next - best > 0.5f ? (volt, freq) : (-1, -1);
    }

    /// <summary>Mean absolute C0 error in percentage points. A majority must agree despite sampling skew.</summary>
    private static float FrequencyError(float[] t, int f, int cores, float scale, float ceiling, bool[]? disabled)
    {
        if (f + 3 * cores > t.Length) return float.PositiveInfinity;
        int active = 0, matches = 0;
        float error = 0;
        for (int k = 0; k < cores; k++)
        {
            if (disabled?[k] == true) continue;
            float freq = t[f + k], eff = t[f + cores + k], c0 = t[f + 2 * cores + k];
            if (!(freq >= 0.2f && freq <= ceiling && eff >= -0.01f && eff <= freq * scale * 1.10f
                  && c0 is >= 0f and <= 100f)) return float.PositiveInfinity;
            float delta = Math.Abs(100f * eff / (freq * scale) - c0);
            if (delta <= 10f) matches++;
            error += delta;
            active++;
        }
        return matches * 2 > active ? error / active : float.PositiveInfinity;
    }

    /// <summary>Reads configured PPT and thermal limits; returns (0, 0) on failure.</summary>
    public static (int pptLimit, int thmLimit) ReadSystemLimits()
    {
        try
        {
            lock (IoLock)
            {
                var lim = GetCpu().GetSystemPowerLimit();
                return lim.HasValue ? (lim.Value.PowerLimit, lim.Value.TemperatureLimit) : (0, 0);
            }
        }
        catch (Exception e) { Log.Write(L.F("Failed to read the system power / temperature limits: {0}", e.Message), "WARN"); return (0, 0); }
    }

    /// <summary>Reads fused PPT and TDC defaults for the editor; returns (0, 0) on failure.</summary>
    public static (int fusedPpt, int fusedTdc) ReadFusedLimits()
    {
        try
        {
            lock (IoLock)
            {
                var f = GetCpu().GetPboFusedLimits();
                return f.HasValue ? (f.Value.PowerLimit, f.Value.VrmVddTdcCurrent) : (0, 0);
            }
        }
        catch (Exception e) { Log.Write(L.F("Failed to read the fused default limits: {0}", e.Message), "WARN"); return (0, 0); }
    }

    /// <summary>Sets the sustained PPT power limit in watts.</summary>
    public static bool SetPptLimit(uint watts)
    {
        try { lock (IoLock) return GetCpu().SetPPTLimit(watts) == SMU.Status.OK; }
        catch (Exception e) { Log.Write(L.F("Error setting PPT: {0}", e.Message), "ERROR"); return false; }
    }

    /// <summary>Sets the sustained TDC current limit in amperes.</summary>
    public static bool SetTdcLimit(uint amps)
    {
        try
        {
            lock (IoLock)
            {
                bool ok = GetCpu().SetTDCVDDLimit(amps) == SMU.Status.OK;
                if (ok) LastTdcLimit = (int)amps;
                return ok;
            }
        }
        catch (Exception e) { Log.Write(L.F("Error setting TDC: {0}", e.Message), "ERROR"); return false; }
    }

    /// <summary>Sets the peak EDC current limit in amperes.</summary>
    public static bool SetEdcLimit(uint amps)
    {
        try
        {
            lock (IoLock)
            {
                bool ok = GetCpu().SetEDCVDDLimit(amps) == SMU.Status.OK;
                if (ok) LastEdcLimit = (int)amps;
                return ok;
            }
        }
        catch (Exception e) { Log.Write(L.F("Error setting EDC: {0}", e.Message), "ERROR"); return false; }
    }

    /// <summary>Reads current PPT, EDC, and TDC limits; Granite Ridge prefers live PM Table values.</summary>
    public static (int pptLimit, int edcLimit, int tdcLimit) ReadPboLimits()
    {
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                var topo = cpu.info.topology;
                int coreCount = (int)(topo.physicalCores > 0 ? topo.physicalCores : topo.cores);
                if (cpu.RefreshPowerTable() == SMU.Status.OK
                    && cpu.powerTable?.Table is { } tbl
                    && ProbePtLayout(tbl, coreCount) is { } lay && tbl.Length > lay.EdcLimitIdx)
                {
                    // 999 (1000 on ASUS) means the board set the limit unlocked; show it as is.
                    float ppt = tbl[lay.PptLimitIdx], edc = tbl[lay.EdcLimitIdx], tdc = tbl[lay.TdcLimitIdx];
                    return ((int)Math.Round(ppt), (int)Math.Round(edc), (int)Math.Round(tdc));
                }

                var sys = cpu.GetSystemPowerLimit();
                var fused = cpu.GetPboFusedLimits();
                return (sys?.PowerLimit ?? fused?.PowerLimit ?? 0,
                        LastEdcLimit ?? 0,
                        LastTdcLimit ?? fused?.VrmVddTdcCurrent ?? 0);
            }
        }
        catch (Exception e) { Log.Write(L.F("Failed to read the PBO limits: {0}", e.Message), "WARN"); return (0, 0, 0); }
    }

    /// <summary>Reads PPT, EDC, and TDC limits live from the PM Table only, since the fallbacks in ReadPboLimits are not
    /// what the CPU is running. Returns null when the table is unavailable; a non-positive item is null on its own.
    /// The unlocked-PBO value (999, or 1000 on ASUS) is returned as is: it is the limit in effect, not a failed read.</summary>
    public static (int? ppt, int? edc, int? tdc)? ReadLivePboLimits()
    {
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                var topo = cpu.info.topology;
                int coreCount = (int)(topo.physicalCores > 0 ? topo.physicalCores : topo.cores);
                if (cpu.RefreshPowerTable() != SMU.Status.OK
                    || cpu.powerTable?.Table is not { } tbl
                    || ProbePtLayout(tbl, coreCount) is not { } lay || tbl.Length <= lay.EdcLimitIdx)
                    return null;
                static int? Limit(float v) => v > 0 ? (int)Math.Round(v) : null;
                return (Limit(tbl[lay.PptLimitIdx]), Limit(tbl[lay.EdcLimitIdx]), Limit(tbl[lay.TdcLimitIdx]));
            }
        }
        catch (Exception e) { Log.Write(L.F("Failed to read the PBO limits: {0}", e.Message), "WARN"); return null; }
    }

    // The editor and PBO history use whole W/A. Keep unlocked limits (999/1000) including float noise.
    internal static int? PtLimit(float value) =>
        value is > 0.5f and < 1000.5f ? (int)Math.Round(value) : null;

    private const int CoReadbackPolls = 3;          // readbacks after each write
    private const int CoMinWaitMs = 75;             // first wait between readbacks / rewrites
    private const int CoMaxWaitMs = 1000;           // the wait doubles up to this while the SMU stays busy
    private const int CoCoreTimeoutMs = 20_000;     // per core; a busy SMU clears long before this

    /// <summary>
    /// Writes each active core whose CO readback differs from the target and verifies it. A busy SMU mailbox makes writes or readbacks fail for
    /// a while, so a core is rewritten with a growing wait until its readback matches; only a core that still does not
    /// match after CoCoreTimeoutMs fails the call. Retries are not logged; the caller reports a failure.
    /// </summary>
    public static bool SetOffsets(IReadOnlyList<int> offsets)
    {
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();

                bool WriteVerified(int i)
                {
                    var (ccd, core) = MapIndex(cpu, i);
                    uint mask = cpu.MakeCoreMask(core, ccd, 0);
                    long deadline = Environment.TickCount64 + CoCoreTimeoutMs;
                    int wait = CoMinWaitMs;
                    while (true)
                    {
                        cpu.SetPsmMarginSingleCore(mask, offsets[i]);   // the readback decides, not the return value
                        for (int poll = 0; poll < CoReadbackPolls; poll++)
                        {
                            Thread.Sleep(wait);
                            if (TryReadMargin(cpu, ccd, core) == offsets[i]) return true;
                        }
                        if (Environment.TickCount64 >= deadline) return false;
                        wait = Math.Min(wait * 2, CoMaxWaitMs);
                    }
                }

                for (int i = 0; i < offsets.Count; i++)
                {
                    if (IsSlotDisabledNoLock(cpu, i)) continue;
                    var (ccd, core) = MapIndex(cpu, i);
                    if (TryReadMargin(cpu, ccd, core) == offsets[i]) continue;   // already at target
                    if (!WriteVerified(i)) return false;
                }

                // Final pass: a core that drifted while the others were written is written again the same way
                for (int i = 0; i < offsets.Count; i++)
                {
                    if (IsSlotDisabledNoLock(cpu, i)) continue;
                    var (ccd, core) = MapIndex(cpu, i);
                    if (TryReadMargin(cpu, ccd, core) != offsets[i] && !WriteVerified(i)) return false;
                }
                return true;
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Error setting CO: {0}", e.Message), "ERROR");
            return false;
        }
    }

    /// <summary>Checks for the all-core boost-limit message before calling SetBoostLimitAllCore.
    /// Zen3 reports ID zero, which that command would otherwise send to the SMU.</summary>
    public static bool IsFmaxWriteSupported()
    {
        try
        {
            lock (IoLock)
            {
                var smu = GetCpu().smu;
                return smu.Rsmu.SMU_MSG_SetBoostLimitFrequencyAllCores != 0
                    || smu.Mp1Smu.SMU_MSG_SetBoostLimitFrequencyAllCores != 0;
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to check Fmax write support: {0}", e.Message), "WARN");
            return false;
        }
    }

    // Vermeer uses the Zen2 CCD temperature address, not Raphael’s 0x59B08 used for family 19h.
    private const uint VermeerCcdTempReg = 0x00059954;

    /// <summary>Reads CCD hotspot temperature; returns zero when unavailable or out of range.</summary>
    public static float ReadCcdTemperature(uint ccd)
    {
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                if (cpu.info.codeName != Cpu.CodeName.Vermeer)
                    return cpu.GetSingleCcdTemperature(ccd) ?? 0;

                uint raw = 0;
                if (!cpu.ReadDwordEx(VermeerCcdTempReg + ccd * 4, ref raw)) return 0;
                float t = (raw & 0xfff) * 0.125f - 305.0f;
                return t is > 0f and < 125f ? t : 0;
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to read the CCD{0} temperature: {1}", ccd, e.Message), "WARN");
            return 0;
        }
    }

    /// <summary>Checks whether this CPU exposes Curve Shaper commands.</summary>
    public static bool IsCurveShaperSupported()
    {
        try { lock (IoLock) return GetCpu().IsCurveShaperSupported(); }
        catch { return false; }
    }

    /// <summary>Reads the 5-by-3 Curve Shaper grid; returns zeros on failure.</summary>
    /// <param name="interfaceAvailable">False when old BIOS readback returns all-zero raw arguments
    /// despite applied CS values; newer BIOS responses include a tier ID.</param>
    public static int[,] ReadCurveShaper(out bool interfaceAvailable)
    {
        var grid = new int[5, 3];
        interfaceAvailable = false;
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                uint[] raw = cpu.GetAllCurveShaperMargins();
                interfaceAvailable = ReadableCs(raw);
                for (int t = 0; raw != null && t < 5 && t < raw.Length; t++)
                {
                    grid[t, 0] = (sbyte)((raw[t] >> 8) & 0xFF);
                    grid[t, 1] = (sbyte)((raw[t] >> 16) & 0xFF);
                    grid[t, 2] = (sbyte)((raw[t] >> 24) & 0xFF);
                }
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to read Curve Shaper: {0}", e.Message), "WARN");
        }
        return grid;
    }

    internal static bool ReadableCs(uint[]? raw) => raw is { Length: >= 5 } && raw.Take(5).Any(x => x != 0);

    /// <summary>Writes the 5-by-3 Curve Shaper grid.</summary>
    public static bool SetCurveShaper(int[,] grid)
    {
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                bool ok = true;
                for (int t = 0; t < 5; t++)
                {
                    // Pause between tier writes so the SMU mailbox can settle before readback.
                    if (t > 0) Thread.Sleep(2);
                    var st = cpu.SetCurveShaperMargin(grid[t, 2], grid[t, 1], grid[t, 0], t);
                    if (st != SMU.Status.OK)
                    {
                        // Retry one undefined mailbox response before declaring the write failed.
                        Thread.Sleep(5);
                        st = cpu.SetCurveShaperMargin(grid[t, 2], grid[t, 1], grid[t, 0], t);
                    }
                    if (st != SMU.Status.OK)
                    {
                        ok = false;
                        Log.Write(L.F("Curve Shaper write failed: frequency band {0} returned {1}", t, st), "WARN");
                    }
                }
                return ok;
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Error setting Curve Shaper: {0}", e.Message), "ERROR");
            return false;
        }
    }

    // Raphael and Granite Ridge SMN fuse storing the stock Fmax boost baseline in 25 MHz units at bits [26:19].
    private const uint BoostFuse = 0x0005D584;

    /// <summary>True on Zen 5 desktop (Granite Ridge), where Fmax fuse decoding is verified.</summary>
    public static bool IsGraniteRidge()
    {
        try { lock (IoLock) return GetCpu().info.codeName == Cpu.CodeName.GraniteRidge; }
        catch { return false; }
    }

    /// <summary>Reads the stock Fmax in MHz on Zen 4 and Zen 5 desktop; an implausible value counts as unreadable.</summary>
    public static bool TryReadBoostBaseline(out int baselineMHz)
    {
        baselineMHz = 0;
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                if (cpu.info.codeName is not (Cpu.CodeName.Raphael or Cpu.CodeName.GraniteRidge)) return false;
                uint raw = 0;
                if (!cpu.ReadDwordEx(BoostFuse, ref raw)) return false;
                if (raw is 0 or uint.MaxValue) return false;
                int mhz = (int)(((raw >> 19) & 0xFF) * 25);
                if (mhz is < 4000 or > 6500) return false;
                baselineMHz = mhz;
                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Maps enabled SMU physical slots to compact 0-based BIOS AOD CO indices in ascending slot order.</summary>
    public static bool TryGetBiosCoreTargets(out List<(int Slot, int TargetIndex)> map, out string? error)
    {
        map = new List<(int, int)>();
        error = null;
        try
        {
            lock (IoLock)
            {
                var cpu = GetCpu();
                EnsureSlotMap(cpu);
                for (int s = 0; s < _slotDisabled!.Length; s++)
                {
                    if (!_slotDisabled[s])
                        map.Add((s, _slotOsCore![s]));
                }
                uint enabledCores = cpu.info.topology.cores;
                if (map.Count == 0 || map.Count > 256)
                {
                    error = L.T("Cannot determine enabled physical cores for BIOS CO mapping");
                    map.Clear();
                    return false;
                }
                if (enabledCores > 0 && map.Count != enabledCores)
                {
                    error = L.T("Core fuse map disagrees with enabled core count; CO was skipped for safety");
                    map.Clear();
                    return false;
                }
                return true;
            }
        }
        catch (Exception e)
        {
            error = e.Message;
            map.Clear();
            return false;
        }
    }
}
