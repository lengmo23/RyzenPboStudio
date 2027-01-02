using System.Globalization;
using System.Text;
using System.Text.Json;

namespace RyzenPboStudio.CurveShaper;

internal sealed class Scenario(Frame frame)
{
    public Frame Frame { get; private set; } = frame;
    public Dictionary<int, Axes> Models { get; } =
        frame.Rows.Select(p => p.Ccd).Distinct().ToDictionary(k => k, k => Axes.For(frame.Cpu, k));
    public bool Extend;
    public void Update(Frame frame)
    {
        Frame = frame;
        foreach (var p in frame.Rows)
            if (!Models.ContainsKey(p.Ccd)) Models.Add(p.Ccd, Axes.For(frame.Cpu, p.Ccd));
    }
    public Scenario Freeze()
    {
        var result = new Scenario(Frame.OfflineCopy()) { Extend = Extend };
        foreach (var k in result.Models.Keys.ToArray()) result.Models[k] = Models[k];
        return result;
    }
    public Scenario CopyReadOnly()
    {
        // Live frames, grids and axes are replaced atomically. Only the offline copy edits its arrays.
        var result = new Scenario(Frame) { Extend = Extend };
        foreach (var k in result.Models.Keys.ToArray()) result.Models[k] = Models[k];
        return result;
    }
    public Estimate? Evaluate(PointData row, bool offline) => row.Evaluate(Models[row.Ccd], Frame.Grid, Extend, offline);

    public string Csv(bool offline, string state, DateTime? settingsTime)
    {
        var s = new StringBuilder();
        WriteCsv(s, offline, state, settingsTime);
        return s.ToString();
    }
    internal void WriteCsv(StringBuilder s, bool offline, string state, DateTime? settingsTime)
    {
        if (s.Length == 0) s.AppendLine("mode,status,sample_time,tuning_time,cpu,core,ccd,actual_mhz,effective_mhz,bclk_mhz,reference_mhz,temp_c,temp_source,vid_v,co,cs_estimate,co_estimate,model,policy,frequency_outside,temperature_outside,min_mhz,low_mhz,med_mhz,high_mhz,max_mhz,low_c,med_c,high_c," +
            string.Join(",", Axes.Bands.SelectMany(b => Axes.Zones.Select(t => $"cs_{b}_{t}"))) +
            ",co_eq_0_30_60,co_eq_neg5_50_90,delta_temp_model,load_percent");
        foreach (var p in Frame.Rows)
        {
            var ax = Models[p.Ccd];
            var estimate = Evaluate(p, offline);
            var fields = new List<object?>
            {
                offline ? "offline" : "monitor", state, Frame.Time == DateTime.MinValue ? null : Frame.Time.ToString("O"),
                settingsTime?.ToString("O"), Frame.Cpu, p.Core, p.Ccd, p.Actual, p.Effective, Frame.Bclk, p.MHz,
                p.Temperature, p.Sensor, p.Vid, p.Co, estimate?.Cs, estimate?.Equivalent, ax.Origin,
                Extend ? "extend_max" : "clamp", estimate?.OutsideF, estimate?.OutsideT
            };
            fields.AddRange(ax.Frequencies.Cast<object>());
            fields.AddRange(ax.Temperatures.Cast<object>());
            for (int i = 0; i < 15; i++) fields.Add(Frame.Grid?[i]);
            var pair = estimate.HasValue ? p.Compare(ax, Frame.Grid, Extend) : default;
            fields.AddRange([pair.Article, pair.Alternate, pair.Delta, p.Load]);
            s.AppendLine(string.Join(",", fields.Select(CsvField)));
        }
    }

    internal static string CsvField(object? item)
    {
        if (item is not string s) return Convert.ToString(item, CultureInfo.InvariantCulture) ?? "";
        if (s.Length > 0 && "=+-@\r\t\n".Contains(s[0])) s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    private sealed record Preset(int Version, string Cpu, bool Extend, Dictionary<int, Axes> Models, PointData[] Rows, int[] Grid);
    public string ToJson()
    {
        var snapshot = Frame.OfflineCopy();
        return JsonSerializer.Serialize(new Preset(1, snapshot.Cpu, Extend, Models, snapshot.Rows, snapshot.Grid!),
            new JsonSerializerOptions { WriteIndented = true });
    }
    public static Scenario FromJson(string text)
    {
        var preset = JsonSerializer.Deserialize<Preset>(text);
        if (preset is not { Version: 1, Cpu.Length: > 0 and <= 120, Rows.Length: > 0 and <= 256,
                Grid.Length: 15, Models.Count: > 0 and <= 32 } ||
            preset.Cpu.Any(char.IsControl) ||
            preset.Models.Any(a => a.Key is < 0 or > 31 || a.Value is not { Valid: true }) ||
            preset.Rows.Any(p => p == null || p.Core is < 0 or > 255 || !preset.Models.ContainsKey(p.Ccd) ||
                p.Co is not (>= -128 and <= 127) || p.MHz is not (>= 100 and <= 10000) ||
                p.Temperature is not (>= -100 and <= 150)) ||
            preset.Rows.Select(p => p.Core).Distinct().Count() != preset.Rows.Length ||
            preset.Grid.Any(x => x is < -128 or > 127))
            throw new InvalidDataException("试算文件的版本、数值或锚点不正确");
        var snapshot = new Frame(preset.Cpu, DateTime.MinValue, null, preset.Rows, preset.Grid, true).OfflineCopy();
        var result = new Scenario(snapshot) { Extend = preset.Extend };
        foreach (int k in result.Models.Keys.ToArray()) result.Models[k] = preset.Models[k] with { Origin = "导入" };
        return result;
    }
}

// A bounded in-memory window. Never poll hardware from the recorder and never
// turn a duplicate, stale or offline frame into a fresh observation.
internal sealed class SampleWindow
{
    private readonly Queue<(Scenario Sample, DateTime TuningTime)> _history = new();
    private int _points;
    private DateTime _last;
    public int Count => _history.Count;
    public void Add(Scenario live, DateTime settingsTime)
    {
        DateTime now = live.Frame.Time;
        if (now == _last) return;
        if (now < _last || (_history.TryPeek(out var first) && first.Sample.Frame.Cpu != live.Frame.Cpu))
        {
            _history.Clear();
            _points = 0;
        }
        _last = now;
        _history.Enqueue((live.CopyReadOnly(), settingsTime));
        _points += live.Frame.Rows.Length;
        while (_history.Count > 400 || _points > 10000 || now - _history.Peek().Sample.Frame.Time > TimeSpan.FromMinutes(5))
            _points -= _history.Dequeue().Sample.Frame.Rows.Length;
    }

    public string Csv()
    {
        var text = new StringBuilder();
        foreach (var entry in _history) entry.Sample.WriteCsv(text, false, "实时采样", entry.TuningTime);
        return text.ToString();
    }
}
