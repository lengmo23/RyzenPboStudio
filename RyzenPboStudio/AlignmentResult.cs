namespace RyzenPboStudio;

/// <summary>One row of the completed alignment, before display rounding. The chart never samples the CPU.</summary>
internal sealed record AlignmentRow(ResultCore Core, int Co, bool Reference, bool Stopped, ScbRow? Before, ScbRow? After,
                                    double? BeforeMv, double? AfterMv, string Note)
{
    public static bool Usable(ScbRow? r) => FvAnalysis.Usable(r);

    public static double? Difference(ScbRow? row, ScbRow? reference, double slope) =>
        Usable(row) && Usable(reference) && row!.Ccd == reference!.Ccd && row.Slot != reference.Slot
            ? FvAnalysis.DeltaV(row, reference, slope) : null;

    public double? Gain => Usable(After) && Usable(Before) ? After!.Freq - Before!.Freq : null;
    public bool LowOk { get; init; }
    public bool Aligned => Status == "aligned";

    /// <summary>Shown in red. A core kept low on purpose or not measured again after a cancel is not a fault.</summary>
    public bool Abnormal => Status switch
    {
        "error_stop" or "above_target" => true,
        "below_target" => !LowOk,
        "unavailable" => After != null && !Usable(After),
        _ => false,
    };

    public string Status => Stopped ? "error_stop" : !Usable(After) ? "unavailable" : Reference ? "reference"
        : AfterMv is not double mv || !double.IsFinite(mv) ? "unavailable"
        : FvAnalysis.Band(mv) switch { 0 => "aligned", < 0 => "below_target", _ => "above_target" };

    public string ShortStatus => Status switch
    {
        "error_stop" => L.T("Error stop"),
        "reference" => L.T("Reference"),
        "aligned" => L.T("Aligned"),
        "below_target" => LowOk ? L.T("Low (OK)") : L.T("Overshoot"),
        "above_target" => L.T("Above target"),
        _ => L.T("unavailable"),
    };

    public string Description(int startCo, int coMin, bool clamped, bool cancelled, bool hasTarget) => Status switch
    {
        _ when cancelled && After == null => L.T("Not remeasured"),
        "error_stop" => L.T("Computation error, lowering stopped"),
        "reference" => L.T("Reference core"),
        "unavailable" when Reference => L.T("Invalid reference measurement"),
        "unavailable" when !hasTarget => cancelled ? L.T("Cancelled") : L.T("No reference core"),
        "unavailable" => L.T("Invalid measurement"),
        "below_target" when LowOk && Co == startCo => L.F("Below target, kept at {0}", VoltageAlign.CoLabel(startCo)),
        "below_target" => ShortStatus,
        "aligned" => Co == startCo ? L.T("No change needed") : L.T("Aligned"),
        _ when clamped => L.F("Reached the CO lower limit {0}", coMin),
        _ => cancelled ? L.T("Cancelled, not aligned") : L.T("Not converged (round limit reached)"),
    };

    public static string DeltaLabel(double? mv, bool signed = false)
    {
        if (mv is not double v || !double.IsFinite(v)) return "-";
        var rounded = FvAnalysis.DisplayMv(v);
        if (FvAnalysis.Band(Math.Round(v, 4)) != FvAnalysis.Band(v))
            return (v > 0 ? ">" : "<-") + (FvAnalysis.NoiseFloor * 1000).ToString("0");
        return rounded.ToString(signed ? "+0.0###;-0.0###;0.0" : "0.0###");
    }

    public string[] Cells() =>
    [
        Core.Ccd.ToString(), Core.Slot.ToString(), SingleCoreBoost.RankLabel(Core.Rank),
        Usable(Before) ? $"{Before!.Freq:F0}" : "-",
        Usable(After) ? $"{After!.Freq:F0}" : "-",
        Usable(Before) ? $"{Before!.AlignV:F3}" : "-",
        Usable(After) ? $"{After!.AlignV:F3}" : "-",
        DeltaLabel(BeforeMv), DeltaLabel(AfterMv), Co.ToString(), Note,
    ];
}

/// <summary>Only paired measurements enter the comparison. Reference cores do not dilute voltage error.</summary>
internal sealed class AlignmentPage
{
    public AlignmentRow[] Rows { get; }
    public int Ccd => Rows[0].Core.Ccd;
    public int? Reference { get; }
    public bool InvalidReference => Reference == null && Rows.Any(r => r.Reference);
    public int Aligned { get; }
    public double? PeakBefore { get; }
    public double? PeakAfter { get; }
    public double? MeanGain { get; }
    public double? MeanBeforeMv { get; }
    public double? MeanAfterMv { get; }

    public AlignmentPage(IEnumerable<AlignmentRow> rows)
    {
        Rows = rows.OrderBy(r => r.Core.Slot).ToArray();
        Reference = Rows.FirstOrDefault(r => r.Status == "reference")?.Core.Slot;
        Aligned = Reference == null ? 0 : Rows.Count(r => r.Aligned);
        var paired = Rows.Where(r => r.Gain.HasValue).ToArray();
        PeakBefore = paired.Max(r => r.Before?.Freq);
        PeakAfter = paired.Max(r => r.After?.Freq);
        MeanGain = paired.Average(r => r.Gain);
        var errors = paired.Where(r => !r.Reference && r.BeforeMv != null && r.AfterMv != null).ToArray();
        MeanBeforeMv = errors.Average(r => (double?)Math.Abs(r.BeforeMv!.Value));
        MeanAfterMv = errors.Average(r => (double?)Math.Abs(r.AfterMv!.Value));
    }

    public static AlignmentPage[] Group(IEnumerable<AlignmentRow> rows) =>
        rows.GroupBy(r => r.Core.Ccd).OrderBy(g => g.Key).Select(g => new AlignmentPage(g)).ToArray();
}
