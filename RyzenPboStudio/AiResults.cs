namespace RyzenPboStudio;

internal sealed partial class TestReport
{
    // Capture the same enabled slots and CPPC ranking used by this run's results panel.
    public ResultCore[] Layout { get; init; } = [];

    public object AiResult()
    {
        TestReportData test;
        CoreReport stats;
        lock (_lock)
        {
            test = Snapshot();
            stats = CoreSnapshot();
        }

        var coreStats = new
        {
            started_at = stats.History.Start,
            elapsed_seconds = Math.Max(0, (long)((stats.End ?? DateTime.Now) - stats.History.Start).TotalSeconds),
            passed_rounds = stats.Passed, named_errors = stats.NamedErrors, unlocated_crashes = stats.Crashes,
            cores = Layout.Select(c =>
            {
                var row = stats.ForCore(c.Slot);
                return new
                {
                    core = c.Slot, ccd = c.Ccd, rank = c.RankNumber, rank_label = c.RankLabel, medal = c.MedalName,
                    in_scope = stats.InScope(c.Slot), initial_co = row.Initial, current_co = row.Current,
                    errors = row.Errors, group_backoffs = row.GroupBackoffs, total_backoff = row.Total,
                    last_error = row.LastError, steps = row.Steps,
                };
            }).ToArray(),
        };
        return new { kind = "test", test = test with { CoreStats = coreStats } };
    }
}

internal sealed partial class MeasureReport
{
    // Created once from the unrounded chart rows before Finish publishes this report.
    private object? _alignmentChart;

    public void SetAlignment(AlignmentPage[] pages, int startCo)
    {
        _alignmentChart = new
        {
            start_co = startCo, tolerance_mv = FvAnalysis.NoiseFloor * 1000,
            ccds = pages.Select(p => new
            {
                ccd = p.Ccd, reference_core = p.Reference, aligned = p.Aligned,
                non_reference_cores = p.Rows.Count(r => r.Status != "reference"),
                peak_before_mhz = Finite(p.PeakBefore), peak_after_mhz = Finite(p.PeakAfter),
                mean_gain_mhz = Finite(p.MeanGain), mean_abs_before_mv = Finite(p.MeanBeforeMv),
                mean_abs_after_mv = Finite(p.MeanAfterMv),
                cores = p.Rows.Select(r => new
                {
                    core = r.Core.Slot, rank = r.Core.RankNumber, rank_label = r.Core.RankLabel, medal = r.Core.MedalName,
                    co = r.Co, reference = r.Status == "reference", stopped = r.Stopped, aligned = r.Aligned, status = r.Status,
                    before_mhz = AlignmentRow.Usable(r.Before) ? r.Before!.Freq : (double?)null,
                    after_mhz = AlignmentRow.Usable(r.After) ? r.After!.Freq : (double?)null,
                    gain_mhz = Finite(r.Gain),
                    before_v = AlignmentRow.Usable(r.Before) ? r.Before!.AlignV : (double?)null,
                    after_v = AlignmentRow.Usable(r.After) ? r.After!.AlignV : (double?)null,
                    before_mv = Finite(r.BeforeMv), after_mv = Finite(r.AfterMv), note = r.Note,
                }).ToArray(),
            }).ToArray(),
        };
    }

    private static double? Finite(double? value) => value is double v && double.IsFinite(v) ? v : null;

    public object AiResult()
    {
        var (outcome, finished, rows, co) = Snapshot();
        return new
        {
            kind = Kind,
            measurement = new
            {
                id = Id, source = Source, outcome, started_at = StartedAt, finished_at = finished, co, htfmax = Htf,
                alignment_chart = Kind == "align" && outcome == MeasureOutcome.Done ? _alignmentChart : null,
                cores = rows.Select(r =>
                {
                    var align = Align?.Judge(r, rows);
                    return new
                    {
                        core = r.Slot, ccd = r.Ccd, freq_mhz = Finite(Math.Round(r.Freq)), eff_freq_mhz = Finite(Math.Round(r.EffFreq)),
                        vid = Finite(Math.Round(r.Vid, 3)), tel = Finite(Math.Round(r.Tel, 3)),
                        core_vid = r.CoreVid > 0 ? Finite(Math.Round(r.CoreVid, 3)) : null,
                        temp_c = Finite(Math.Round(r.Temp, 1)), power_w = Finite(Math.Round(r.Power, 1)), errors = r.Errors, valid = r.Valid,
                        align_state = align?.State, align_delta_mv = Finite(align?.DeltaMv),
                    };
                }).ToList(),
            },
        };
    }
}
