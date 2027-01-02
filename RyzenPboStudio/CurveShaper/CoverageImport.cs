using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace RyzenPboStudio.CurveShaper;

// Only explicitly selected, time-paired monitor data. Test summaries containing
// independent average clocks and peak temperatures are intentionally not importable.
internal static class CoverageImport
{
    internal static (CoverageRun Run, int Skipped) Read(Stream data, string title)
    {
        using var csv = new TextFieldParser(data, Encoding.UTF8, true, true)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true
        };
        csv.SetDelimiters(",");
        var fields = csv.ReadFields() ?? throw new InvalidDataException("没有 CSV 表头");
        int Col(string name) => Array.FindIndex(fields, p => name.Equals(p, StringComparison.OrdinalIgnoreCase));
        foreach (var key in new[] { "sample_time", "cpu", "core", "ccd", "actual_mhz", "temp_c", "load_percent" })
            if (Col(key) < 0) throw new InvalidDataException($"需要同步监控记录，缺少列 {key}。可使用分析器的「导出记录」。");
        if (title.Trim().Length is 0 or > 60) throw new InvalidDataException("测试名称长度应为 1 至 60 个字符");
        CoverageRun? run = null;
        int skipped = 0, lines = 0;
        var positions = fields.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => p.i, StringComparer.OrdinalIgnoreCase);
        while (!csv.EndOfData)
        {
            if (++lines > 250_000) throw new InvalidDataException("单次最多读取 25 万行，请分段导入");
            var row = csv.ReadFields();
            if (row == null || row.Length != fields.Length) { skipped++; continue; }
            string Get(string key) => positions.TryGetValue(key, out int i) ? row[i].Trim() : "";
            double? Number(string key) => double.TryParse(Get(key), NumberStyles.Float, CultureInfo.InvariantCulture,
                out var v) && double.IsFinite(v) ? v : null;
            string cpu = Get("cpu"), sensor = Get("temp_source");
            if (Get("mode") is not ("" or "monitor") || Get("status") is not ("" or "实时采样") ||
                sensor is "模拟" or "示例" || cpu.Length is 0 or > 160 ||
                !DateTime.TryParse(Get("sample_time"), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var time) || time == default ||
                !int.TryParse(Get("core"), out int core) || !int.TryParse(Get("ccd"), out int ccd))
            { skipped++; continue; }
            if (time.Kind == DateTimeKind.Utc) time = time.ToLocalTime();
            if (run != null && run.Cpu != cpu) throw new InvalidDataException("文件包含多种处理器，请分开导入");
            if (run?.Ended > time) throw new InvalidDataException("请按采样时间升序排列 CSV 后导入");
            var mhz = Number("actual_mhz");
            var reference = Number("reference_mhz") ?? CurveModel.Reference(mhz, Number("bclk_mhz"));
            run ??= new CoverageRun { Cpu = cpu, Name = title.Trim(), Source = "导入", Started = time, Outcome = "imported" };
            if (run.Add(time, run.Name, 0, core, ccd, mhz, reference, Number("temp_c"),
                sensor.Length == 0 ? "CSV" : sensor, Number("load_percent"))) run.Ended = time;
            else skipped++;
        }
        if (run == null || !run.Valid)
            throw new InvalidDataException("没有有效采样。仅导入真实监控数据，要求同一行具有频率、温度及 ≥ 50% 的核心负载。");
        return (run, skipped);
    }
}
