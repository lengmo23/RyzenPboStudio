namespace RyzenPboStudio;

/// <summary>Removes frequency differences from single-core voltages (ScbRow.AlignV: the per-core voltage, or the
/// global VID when the per-core segment is missing). Each core boosts to its own Fmax and the SMU follows the F/V
/// curve, so a faster core legitimately asks for more voltage; comparing raw voltages would rank well-binned fast
/// cores as voltage-hungry.</summary>
internal static class FvAnalysis
{
    /// <summary>Typical Zen4 / Zen5 F/V slope near 5.5 GHz, used when the samples cannot give a sane fit.</summary>
    public const double DefaultSlope = 0.00049;   // V/MHz

    private const double SlopeMin = 0.0001;       // 0.1 mV/MHz
    private const double SlopeMax = 0.0015;       // 1.5 mV/MHz

    /// <summary>SVI3 quantisation step; voltage differences below this are noise.</summary>
    public const double NoiseFloor = 0.005;

    public static bool Usable(ScbRow? r) =>
        r is { Valid: true, Errors: 0, Freq: > 0, AlignV: > 0 } && double.IsFinite(r.Freq) && double.IsFinite(r.AlignV);

    // Keep the ±5 mV boundary inclusive despite subtraction of two volt readings.
    public static int Band(double deltaMv) => Math.Abs(deltaMv) <= NoiseFloor * 1000 + 1e-9 ? 0 : Math.Sign(deltaMv);

    public static double DisplayMv(double mv)
    {
        double rounded = Math.Round(mv, 1);
        return Band(rounded) == Band(mv) ? rounded : Math.Round(mv, 9);
    }

    /// <summary>One least-squares fit over all CCDs after centring each CCD on its own mean, which cancels the
    /// die-to-die bin offset while keeping more samples than per-CCD fits. Falls back to DefaultSlope when off-range.</summary>
    public static double Slope(IReadOnlyList<ScbRow> rows, out bool fallback)
    {
        double sxy = 0, sxx = 0;
        foreach (var g in rows.Where(Usable).GroupBy(r => r.Ccd))
        {
            var g2 = g.ToList();
            if (g2.Count < 2) continue;
            double mf = g2.Average(r => r.Freq), mv = g2.Average(r => r.AlignV);
            foreach (var r in g2)
            {
                double df = r.Freq - mf, dv = r.AlignV - mv;
                sxy += df * dv;
                sxx += df * df;
            }
        }

        double s = sxx > 0 ? sxy / sxx : 0;
        fallback = s < SlopeMin || s > SlopeMax;
        return fallback ? DefaultSlope : s;
    }

    /// <summary>Voltage of <paramref name="r"/> above <paramref name="target"/> at the target's frequency (V).
    /// Equals the residual difference of the two cores; with equal frequencies it is just the voltage difference.</summary>
    public static double DeltaV(ScbRow r, ScbRow target, double slope) =>
        (r.AlignV - target.AlignV) - slope * (r.Freq - target.Freq);
}

/// <summary>What the last voltage alignment compared the cores with, so its result and later single-core measurements
/// can be judged the same way. LowOk: cores meant to sit below the reference, either never lowered or lowered further
/// for frequency. Stopped: cores with a computation error on the way down.</summary>
internal sealed record AlignRef(IReadOnlyDictionary<int, int> Targets, double Slope, IReadOnlySet<int> LowOk, IReadOnlySet<int> Stopped)
{
    /// <summary>State of a core and its voltage above the reference core of its CCD in mV, from rows of one measurement.</summary>
    public (string? State, double? DeltaMv) Judge(ScbRow row, IReadOnlyList<ScbRow> rows)
    {
        if (!Targets.TryGetValue(row.Ccd, out int target)) return (null, null);
        if (row.Errors > 0) return ("error", null);
        if (!FvAnalysis.Usable(row) || Stopped.Contains(target)) return ("invalid", null);
        if (row.Slot == target) return ("reference", 0);
        var reference = rows.FirstOrDefault(r => r.Slot == target && r.Ccd == row.Ccd);
        if (!FvAnalysis.Usable(reference)) return ("invalid", null);
        double mv = FvAnalysis.DeltaV(row, reference!, Slope) * 1000;
        string state = Stopped.Contains(row.Slot) ? "error_limit" : FvAnalysis.Band(mv) switch
        {
            > 0 => "high",
            < 0 => LowOk.Contains(row.Slot) ? "low_ok" : "low",
            _ => "aligned",
        };
        return (state, FvAnalysis.DisplayMv(mv));
    }
}

