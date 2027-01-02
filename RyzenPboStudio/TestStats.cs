using System.Text.Json.Serialization;

namespace RyzenPboStudio;

internal sealed record MonitorCore(int Core, int Ccd, double? FreqMhz, double? EffFreqMhz, double? CoreVid, double LoadPercent)
{
    // Internal-only measurements. Keep the public monitor JSON unchanged.
    internal double? ReferenceMHz { get; init; }
    internal double? CandidateTempC { get; init; }
}

/// <summary>One poll round of the monitor; null marks a value that could not be read.</summary>
internal sealed record MonitorSnapshot(
    DateTime Time, List<MonitorCore> Cores, List<double?> CcdTempC, double? TctlC, double? TempLimitC,
    double? PptW, double? PptLimitW, double? TdcA, double? TdcLimitA, double? EdcRawA, double? EdcLimitA,
    double? Vid, double? Tel, double? FmaxMhz, double? FreqLimitMhz, bool HtfLimited, double? HtfCapMhz, double? BclkMhz, double? FclkMhz, double? UclkMhz,
    [property: JsonIgnore] double? EdcEstimateA = null)
{
    public double? EdcA => EdcEstimateA ?? EdcRawA;
    public bool EdcEstimated => EdcEstimateA.HasValue;
}

internal sealed record CoreFreq(int Core, int AvgMhz);

/// <summary>Readings of one stress test under full load. Cores are the SMU slots in the test, null for all.
/// TargetMhz is Fmax at the real BCLK. HtfLimitedPercent is null when the CPU offers no HTFmax reading.</summary>
internal sealed record TestStatsData(
    string Test, List<int>? Cores, int Samples, int Seconds, List<CoreFreq> CoreFreq, double? TargetMhz,
    double? AvgTempC, double? MaxTempC, double? TempLimitC, double? AvgPptW, double? MaxPptW, double? PptLimitW,
    double? MaxTdcA, double? TdcLimitA, double? MaxEdcA, double? EdcLimitA, double? HtfLimitedPercent,
    double? MaxEdcRawA, bool MaxEdcEstimated);

/// <summary>Averages the monitor's samples while a stress test loads its cores.</summary>
internal sealed class TestStats(string test, IReadOnlyList<int>? cores)
{
    /// <summary>Skipped after the load starts, while temperature and clocks settle.</summary>
    public const int WarmupSeconds = 20;
    internal const double LoadedPercent = 50;   // Gaps between tests stay far below.

    private struct Reading
    {
        private double _sum, _max;
        private int _count;

        public void Add(double? value)
        {
            if (value is not { } v) return;
            _max = _count == 0 ? v : Math.Max(_max, v);
            _sum += v;
            _count++;
        }

        public readonly double? Avg => _count > 0 ? Math.Round(_sum / _count, 1) : null;
        public readonly double? Max => _count > 0 ? _max : null;
    }

    private readonly List<int>? _cores = cores?.ToList();
    private readonly SortedDictionary<int, Reading> _freq = new();
    private DateTime? _loadedAt;
    private DateTime _first;
    private MonitorSnapshot? _last;
    private Reading _temp, _ppt, _tdc, _edcRaw, _edcEstimate, _htf;
    private int _samples;

    public bool Is(string otherTest, IReadOnlyList<int>? otherCores) =>
        test == otherTest && (_cores == null ? otherCores == null : otherCores != null && _cores.SequenceEqual(otherCores));

    public void Add(MonitorSnapshot s)
    {
        var used = s.Cores.Where(c => _cores == null || _cores.Contains(c.Core)).ToList();
        if (used.Count == 0 || used.Average(c => c.LoadPercent) < LoadedPercent) return;
        _loadedAt ??= s.Time;
        if ((s.Time - _loadedAt.Value).TotalSeconds < WarmupSeconds) return;

        if (_samples++ == 0) _first = s.Time;
        _last = s;
        foreach (var c in used)
        {
            var f = _freq.GetValueOrDefault(c.Core);
            f.Add(c.FreqMhz);
            _freq[c.Core] = f;
        }
        _temp.Add(s.TctlC);
        _ppt.Add(s.PptW);
        _tdc.Add(s.TdcA);
        // A frame without C0 or AVG_CORE_COUNT must not inflate the estimated peak.
        _edcRaw.Add(s.EdcRawA);
        _edcEstimate.Add(s.EdcEstimateA);
        if (s.HtfCapMhz != null) _htf.Add(s.HtfLimited ? 100 : 0);
    }

    /// <summary>null until a sample under load was counted.</summary>
    public TestStatsData? Snapshot() => _last is not { } s ? null : new TestStatsData(
        test, _cores, _samples, (int)(s.Time - _first).TotalSeconds,
        _freq.Where(f => f.Value.Avg != null).Select(f => new CoreFreq(f.Key, (int)Math.Round(f.Value.Avg!.Value))).ToList(),
        s.FmaxMhz is { } fmax ? Math.Round(fmax * (s.BclkMhz ?? 100) / 100) : null,
        _temp.Avg, _temp.Max, s.TempLimitC, _ppt.Avg, _ppt.Max, s.PptLimitW, _tdc.Max, s.TdcLimitA,
        _edcEstimate.Max ?? _edcRaw.Max, s.EdcLimitA, _htf.Avg, _edcRaw.Max, _edcEstimate.Max.HasValue);
}
