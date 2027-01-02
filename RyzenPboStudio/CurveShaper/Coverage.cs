using System.Text;
using System.Text.Json.Serialization;

namespace RyzenPboStudio.CurveShaper;

// The workload, scope and outcome come from the test report, never from a busy CPU alone.
// A null scope is explicitly all cores. An empty scope admits no samples.
internal sealed record StressStage(string Id, string Workload, DateTime Start, string Outcome,
    int[]? Cores, int Events, DateTime? End = null)
{
    internal bool Running => End == null && Outcome == "running";
}

internal readonly record struct GridPoint(int Mhz, int Celsius)
{
    // Labels are bin centers. For example 5.4 GHz × 65 °C covers [5350,5450) × [62.5,67.5).
    internal static int Frequency(double mhz) => (int)Math.Floor((mhz + 50) / 100) * 100;
    internal static int Temperature(double c) => (int)Math.Floor((c + 2.5) / 5) * 5;
}

// Keep the joint distribution, including the two different frequency axes. Combining
// separate temperature and clock extrema would invent points that were never sampled.
internal readonly record struct CoverageKey(string Workload, int Events, int Core, int Ccd, string Sensor,
    int Mhz, int? Reference, int Celsius);

internal sealed class CoverageBin
{
    public CoverageKey Key { get; init; }
    public long Count { get; set; }
    public DateTime First { get; set; }
    public DateTime Last { get; set; }
    public double LowMhz { get; set; }
    public double HighMhz { get; set; }
    public double? LowReference { get; set; }
    public double? HighReference { get; set; }
    public double LowTemp { get; set; }
    public double HighTemp { get; set; }
    public double LowLoad { get; set; }
    public double HighLoad { get; set; }

    internal void Add(DateTime time, double freq, double? reference, double temp, double load)
    {
        if (Count++ == 0)
        {
            First = time;
            LowMhz = HighMhz = freq;
            LowReference = HighReference = reference;
            LowTemp = HighTemp = temp;
            LowLoad = HighLoad = load;
        }
        Last = time;
        LowMhz = Math.Min(LowMhz, freq);
        HighMhz = Math.Max(HighMhz, freq);
        if (reference is double r)
        {
            LowReference = Math.Min(LowReference!.Value, r);
            HighReference = Math.Max(HighReference!.Value, r);
        }
        LowTemp = Math.Min(LowTemp, temp);
        HighTemp = Math.Max(HighTemp, temp);
        LowLoad = Math.Min(LowLoad, load);
        HighLoad = Math.Max(HighLoad, load);
    }

    internal bool Valid => Count is > 0 and <= 10_000_000_000 && First != default && Last >= First &&
        Key.Core is >= 0 and < 256 && Key.Ccd is >= 0 and < 32 && Key.Events >= 0 &&
        Key.Workload is { Length: > 0 and <= 96 } && Key.Sensor is { Length: > 0 and <= 32 } &&
        LowLoad >= CoverageRun.MinLoad && LowLoad <= HighLoad && HighLoad <= 100 &&
        LowMhz >= 100 && LowMhz <= HighMhz && HighMhz <= 15000 &&
        GridPoint.Frequency(LowMhz) == Key.Mhz && GridPoint.Frequency(HighMhz) == Key.Mhz &&
        LowTemp >= -100 && LowTemp <= HighTemp && HighTemp <= 150 &&
        GridPoint.Temperature(LowTemp) == Key.Celsius && GridPoint.Temperature(HighTemp) == Key.Celsius &&
        (Key.Reference == null ? LowReference == null && HighReference == null :
            LowReference is >= 100 && HighReference is <= 15000 && LowReference <= HighReference &&
            GridPoint.Frequency(LowReference.Value) == Key.Reference && GridPoint.Frequency(HighReference.Value) == Key.Reference);
}

internal sealed class CoverageRun
{
    internal const double MinLoad = 50;
    public int Version { get; init; } = 1;
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Cpu { get; init; }
    public required string Name { get; init; }
    public required string Source { get; init; }
    public string? Report { get; init; }
    public required DateTime Started { get; init; }
    public DateTime? Ended { get; set; }
    public string Outcome { get; set; } = "running";
    public int Events { get; set; }
    public List<CoverageBin> Bins { get; init; } = [];
    private readonly Dictionary<CoverageKey, CoverageBin> _index = [];
    private readonly Dictionary<int, DateTime> _last = [];
    [JsonIgnore] internal bool Manual => Source == "外部";
    internal bool Valid => Version == 1 && Id != Guid.Empty && Cpu is { Length: > 0 and <= 160 } &&
        Name is { Length: > 0 and <= 96 } && Source is "Studio" or "外部" or "导入" && Events >= 0 &&
        Outcome is { Length: > 0 and <= 48 } && Started != default && (Ended == null || Ended >= Started) &&
        Bins is { Count: > 0 and <= 100000 } && Bins.All(b => b is { Valid: true } && b.First >= Started);
    internal string Result => Outcome switch
    {
        "running" => "记录中", "passed" => "通过", "stopped" => "已停止", "restarted" => "重新启动",
        "manual" => "手动结束", "imported" => "未判定", "unknown" => "结果未知",
        "core_error" => "核心报错", "co_limit" => "达到 CO 限制", "write_failed" => "写入失败",
        "launch_failed" => "启动失败", "error" => "测试出错", _ => "结果未知"
    };

    // One contribution per physical core and monitor timestamp, even when the pipe
    // returns the same poll repeatedly. A long pause never turns into extra samples.
    internal bool Add(DateTime time, string workload, int events, int core, int ccd,
        double? mhz, double? reference, double? celsius, string sensor, double? load)
    {
        if (time == default || time < Started || time <= _last.GetValueOrDefault(core) ||
            core is < 0 or > 255 || ccd is < 0 or > 31 || workload is not { Length: > 0 and <= 96 } ||
            sensor is not { Length: > 0 and <= 32 } || events < 0 || load is not (>= MinLoad and <= 100) ||
            mhz is not (>= 100 and <= 15000) || celsius is not (>= -100 and <= 150)) return false;
        if (reference is not (>= 100 and <= 15000)) reference = null;
        var key = new CoverageKey(workload, events, core, ccd, sensor, GridPoint.Frequency(mhz.Value),
            reference.HasValue ? GridPoint.Frequency(reference.Value) : null, GridPoint.Temperature(celsius.Value));
        if (!_index.TryGetValue(key, out var bin))
        {
            bin = new CoverageBin { Key = key };
            _index.Add(key, bin);
            Bins.Add(bin);
        }
        _last[core] = time;
        bin.Add(time, mhz.Value, reference, celsius.Value, load.Value);
        return true;
    }
}

internal readonly record struct CoverageScope(int? Ccd = null, int? Core = null)
{
    internal bool Accept(CoverageKey k) => (Ccd == null || k.Ccd == Ccd) && (Core == null || k.Core == Core);
    public override string ToString() => Core is int c ? $"CCD {Ccd}   /   C{c:00}" : Ccd != null ? $"CCD {Ccd}" : "全部核心";
}

internal sealed class CoverageMap
{
    internal readonly List<(CoverageRun Run, CoverageBin Bin)> Rows = [];
    internal readonly Dictionary<GridPoint, List<(CoverageRun Run, CoverageBin Bin)>> Cells = [];
    internal readonly bool Reference;
    internal long Samples, MissingReference;
    internal int MinMhz = 3600, MaxMhz = 6000, MinTemp = 0, MaxTemp = 100;
    internal GridPoint? Latest;
    internal DateTime Last;

    internal CoverageMap(IEnumerable<CoverageRun> runs, CoverageScope scope, bool reference, string? workload = null)
    {
        Reference = reference;
        foreach (var run in runs)
        foreach (var b in run.Bins)
        {
            var k = b.Key;
            if (!scope.Accept(k) || workload != null && workload != k.Workload) continue;
            if (reference && k.Reference == null) { MissingReference += b.Count; continue; }
            var p = new GridPoint(reference ? k.Reference!.Value : k.Mhz, k.Celsius);
            if (!Cells.TryGetValue(p, out var bins)) Cells[p] = bins = [];
            bins.Add((run, b));
            Rows.Add((run, b));
            Samples += b.Count;
            MinMhz = Math.Min(MinMhz, p.Mhz);
            MaxMhz = Math.Max(MaxMhz, p.Mhz);
            MinTemp = Math.Min(MinTemp, p.Celsius);
            MaxTemp = Math.Max(MaxTemp, p.Celsius);
            if (b.Last > Last) { Latest = p; Last = b.Last; }
        }
    }

    internal string Csv()
    {
        var s = new StringBuilder();
        s.AppendLine("run_id,cpu,source,test,run_outcome,run_events,workload,events_at_sample,core,ccd,temp_source,axis,center_mhz,center_c,core_samples,actual_min_mhz,actual_max_mhz,reference_min_mhz,reference_max_mhz,temp_min_c,temp_max_c,load_min_pct,load_max_pct,first_time,last_time");
        foreach (var (run, b) in Rows)
        {
            var k = b.Key;
            object?[] fields = [run.Id, run.Cpu, run.Source, run.Name, run.Outcome, run.Events, k.Workload, k.Events,
                k.Core, k.Ccd, k.Sensor, Reference ? "reference" : "actual", Reference ? k.Reference : k.Mhz, k.Celsius, b.Count,
                b.LowMhz, b.HighMhz, b.LowReference, b.HighReference, b.LowTemp, b.HighTemp, b.LowLoad, b.HighLoad,
                b.First.ToString("O"), b.Last.ToString("O")];
            s.AppendLine(string.Join(",", fields.Select(Scenario.CsvField)));
        }
        return s.ToString();
    }
}
