using System.Globalization;
using System.Text.RegularExpressions;

namespace RyzenPboStudio.CurveShaper;

// Frequency is always in the 100 MHz reference domain. Anchors and the response law
// are model inputs, never outputs of GetCurveShaperMargin (which returns offsets).
internal sealed record Axes(double[] Frequencies, double[] Temperatures, string Origin)
{
    internal static readonly string[] Bands = ["Min", "Low", "Med", "High", "Max"];
    internal static readonly string[] Zones = ["Low", "Med", "High"];
    internal static readonly double[] ArticleTemps = [0, 30, 60], AlternateTemps = [-5, 50, 90];
    internal const string Article = "复读坤 · 经验";
    internal const string Generic = "示例 · 待确认";
    internal const string Manual = "手动";
    internal static Axes For(string cpu, int ccd)
    {
        // Only exact SKUs from the article. In particular X, X3D and X3D2 differ.
        var sku = Regex.Match(cpu, @"\b(9950X3D|9950X|9800X3D|9700X)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Value.ToUpperInvariant();
        var high = (sku, ccd) switch
        {
            ("9800X3D", 0) => 5200,
            ("9700X", 0) => 5500,
            ("9950X", 0) => 5700,
            ("9950X", 1) => 5400,
            ("9950X3D", 0) => 5500,
            ("9950X3D", 1) => 5700,
            _ => 0
        };
        var d = high == 0 ? 5300 : high;
        return new([3600, 4200, 4800, d, d + 200], ArticleTemps, high == 0 ? Generic : Article);
    }

    public bool Valid => Ordered(Frequencies, 5, 100, 10000) && Ordered(Temperatures, 3, -100, 150);
    private static bool Ordered(double[]? a, int n, double min, double max) =>
        a?.Length == n && a.All(x => double.IsFinite(x) && x >= min && x <= max) &&
        Enumerable.Range(1, n - 1).All(i => a[i] - a[i - 1] >= 1);
}

internal readonly record struct Part(int Band, int Zone, double Weight, int Margin)
{
    public double Contribution => Weight * Margin;
}

internal readonly record struct Estimate(double Cs, double Equivalent, bool OutsideF, bool OutsideT, bool Extended);

internal static class CurveModel
{
    public static double? Reference(double? mhz, double? bclk) =>
        mhz is > 0 and < 15000 && bclk is >= 50 and <= 250 ? mhz * 100 / bclk : null;

    private static (int Index, double T) Interval(double[] a, double coordinate, bool extend)
    {
        int i = 0;
        while (i < a.Length - 2 && coordinate > a[i + 1]) i++;
        double t = (coordinate - a[i]) / (a[i + 1] - a[i]);
        return (i, extend ? Math.Max(0, t) : Math.Clamp(t, 0, 1));
    }

    // A bilinear estimate, not the firmware's AVFS curve. Only the upper frequency
    // edge may optionally extrapolate. The same method serves table, plot and CSV.
    public static Estimate At(Axes axes, int[] grid, int co, double mhz, double temp,
        bool extendMax, Span<Part> terms = default)
    {
        var f = axes.Frequencies;
        var t = axes.Temperatures;
        var (i, u) = Interval(f, mhz, extendMax);
        var (j, v) = Interval(t, temp, false);
        double sum = 0;
        for (int k = 0; k < 4; k++)
        {
            int a = i + k / 2, b = j + k % 2;
            double w = (a == i ? 1 - u : u) * (b == j ? 1 - v : v);
            var p = new Part(a, b, w, grid[3 * a + b]);
            if (!terms.IsEmpty) terms[k] = p;
            sum += p.Contribution;
        }
        return new(sum, sum + co, mhz < f[0] || mhz > f[^1], temp < t[0] || temp > t[^1], u > 1);
    }

    internal static string Signed(double? value, int digits = 2) => value is double v && double.IsFinite(v)
        ? Math.Round(v, digits, MidpointRounding.AwayFromZero).ToString(digits == 0 ? "+0;-0;0" : "+0.00;-0.00;0.00",
            CultureInfo.InvariantCulture) : "—";
}

internal sealed record Reading(int Core, int Ccd, double? ActualMHz, double? EffectiveMHz, double? Vid,
    double? Temperature, string Sensor, double? RawMHz = null, double? CandidateTemp = null, double? Load = null);

internal static class PmTemperature
{
    // Only the tested layout family, with both adjacent blocks identified this frame.
    // Its use as an AVFS temperature is not confirmed. Opt-in, never replace CCD data silently.
    public static double? Read(float[]? table, uint version, int count, int slot, int volt, int freq)
    {
        if (table is null || version != 0x620205 || count != 16 || slot < 0 || slot >= count ||
            volt < 0 || freq != volt + 2 * count || freq > table.Length - count) return null;
        float t = table[volt + count + slot];
        return t is > 0 and <= 115 ? Math.Round(t, 1) : null;
    }
}
internal sealed record Sensors(DateTime Time, bool Stale, double? Bclk, Reading[] Cores, StressStage? Stress = null);
internal sealed record CurveTuning(string Cpu, Dictionary<int, int?> Co, int[]? Grid, bool Supported, DateTime Time);
internal interface ICurveSource : IDisposable
{
    Task<CurveTuning> ReadTuningAsync(CancellationToken token);
    Task<Sensors> ReadSensorsAsync(CancellationToken token);
    void Disconnect();
    string Hint { get; }
}

internal sealed record PointData(int Core, int Ccd, int? Co, double? MHz, double? Actual,
    double? Effective, double? Temperature, string Sensor, double? Vid, double? Load = null)
{
    internal Estimate? Evaluate(Axes axes, int[]? grid, bool extend, bool simulated = false) =>
        (simulated || axes.Origin != Axes.Generic) && grid is { Length: 15 } &&
        Co is int co && MHz is > 0 and <= 15000 && Temperature is >= -100 and <= 150
            ? CurveModel.At(axes, grid, co, MHz.Value, Temperature.Value, extend) : null;

    // Hold the frequency axis, core offset, temperature reading and CS grid constant.
    // This measures sensitivity to the two published temperature hypotheses only.
    internal (double? Article, double? Alternate, double? Delta) Compare(Axes axes, int[]? grid, bool extend)
    {
        var first = Evaluate(axes with { Temperatures = Axes.ArticleTemps }, grid, extend, true)?.Equivalent;
        var second = Evaluate(axes with { Temperatures = Axes.AlternateTemps }, grid, extend, true)?.Equivalent;
        return (first, second, second - first);
    }
}

internal sealed record Frame(string Cpu, DateTime Time, double? Bclk, PointData[] Rows, int[]? Grid, bool Supported)
{
    public static Frame Merge(CurveTuning settings, Sensors sensors, bool preferCandidate = false)
    {
        var rows = sensors.Cores.OrderBy(x => x.Ccd).ThenBy(x => x.Core)
            .Select(x => new PointData(x.Core, x.Ccd, settings.Co.GetValueOrDefault(x.Core),
                x.RawMHz ?? CurveModel.Reference(x.ActualMHz, sensors.Bclk), x.ActualMHz, x.EffectiveMHz,
                preferCandidate && x.CandidateTemp.HasValue ? x.CandidateTemp : x.Temperature,
                preferCandidate && x.CandidateTemp.HasValue ? "PM 候选" : x.Sensor, x.Vid, x.Load)).ToArray();
        if (rows.Length == 0 || rows.Length > 256 || rows.Any(p => p.Core is < 0 or > 255 || p.Ccd is < 0 or > 31)
            || rows.Select(p => p.Core).Distinct().Count() != rows.Length)
            throw new InvalidDataException("核心拓扑无效");
        if (rows.Any(p => p.Co is < -128 or > 127) || settings.Grid is { } cells &&
            (cells.Length != 15 || cells.Any(v => v is < -128 or > 127)))
            throw new InvalidDataException("CO 或 CS 读回无效");
        return new(settings.Cpu, sensors.Time, sensors.Bclk, rows, settings.Grid, settings.Supported);
    }

    // Unavailable telemetry must not become a hardware zero. Defaults below exist
    // exclusively inside the editable offline sandbox.
    public Frame OfflineCopy() => new(Cpu, Time, null, Rows.Select(p => new PointData(p.Core, p.Ccd, p.Co ?? 0,
        Math.Clamp(Math.Round(p.MHz ?? 4800), 100, 10000), null, null,
        Math.Round(Math.Clamp(p.Temperature ?? 45, -100, 150), 1), "模拟", null)).ToArray(),
        Grid?.ToArray() ?? new int[15], true);

    // A synthetic exercise, independent of any video or captured user settings.
    public static Frame Exercise() => new("离线示例 · 9950X3D", DateTime.MinValue, null,
        Enumerable.Range(0, 16).Select(i => new PointData(i, i / 8, -10 - i % 7, 4900 + (i * 75) % 900,
            null, null, 42 + (i * 3) % 25, "模拟", null)).ToArray(),
        [2, 1, 0, 0, -2, -4, -1, -5, -7, 1, -3, -4, 8, 4, 2], true);
}
