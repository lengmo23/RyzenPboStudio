using System.Text.Json;
using System.Text.Json.Nodes;

namespace RyzenPboStudio;

internal static class ResultViewTests
{
    private static JsonNode Reply(object value) => JsonSerializer.SerializeToNode(value, AiProtocol.Json)!;

    public static void Run()
    {
        var report = new TestReport("user");
        int[] start = [-26, -17, 29, 30, 0];
        report.BeginCores(start);
        report.BeginStats("VT3", [0, 1, 2, 3]);
        report.SetProgress("VT3", 7, 20);
        Check.That(report.CoreSnapshot().Passed == 6, "the active round has not passed yet");
        int[] first = [-24, -17, 29, 30, 0];
        report.AddEvent("core_error", "VT3", [0, 1], [0, 0], start, first);
        var a = report.CoreSnapshot();
        Check.That(a.Passed == 0 && a.ForCore(0) is { Errors: 1, GroupBackoffs: 0, Total: 2, Current: -24 },
                   "two siblings count as one named error and reset the pass count");
        Check.That(a.ForCore(0).Steps.Single() is { Round: 7, Test: "VT3", From: -26, To: -24 }, "track exact round and CO");
        report.BeginStats("VT3", [0, 1, 2, 3]);
        report.SetProgress("VT3", 2, 20);
        int[] second = [-22, -15, 30, 30, 0];
        report.AddEvent("crash", "VT3", [], [], first, second);
        var b = report.CoreSnapshot();
        Check.That(b is { NamedErrors: 1, Crashes: 1 } && b.ForCore(0) is { Errors: 1, GroupBackoffs: 1, Total: 4 },
                   "a process crash counts once regardless of affected core count");
        Check.That(b.ForCore(1) is { Errors: 0, LastError: null, GroupBackoffs: 1, Total: 2 }, "a group change is not a named error");
        Check.That(b.ForCore(2).Total == 1 && b.ForCore(3).GroupBackoffs == 0 && b.ForCore(4).Total == 0,
                   "actual step at the ceiling and unchanged slots");
        Check.That(a.ForCore(0).Steps.Count == 1 && a.ForCore(0).Current == -24, "prior snapshot remains unchanged");
        report.BeginStats("BKT", [1]);
        Check.That(report.CoreSnapshot().InScope(1) && !report.CoreSnapshot().InScope(0), "outside cores never inherit phase pass counts");
        report.SetProgress("BKT", 4, 10);
        report.ConfigurationChanged([-22, -20, 30, 30, 0]);
        report.SetProgress("BKT", 5, 10);
        Check.That(report.CoreSnapshot().Passed == 0 && report.CoreSnapshot().ForCore(1) is { Current: -20, Total: 2 },
                   "a manual edit is not an automatic step or a complete round");
        report.SetProgress("BKT", 6, 10);
        Check.That(report.CoreSnapshot().Passed == 1, "only complete rounds after a mid-test change count");
        Check.That(!report.ConfigurationChanged([-22, -20, 30, 30, 0]) && report.CoreSnapshot().Passed == 1,
                   "an identical CO apply preserves passed rounds without a restart prompt");
        report.AddEvent("core_error", "BKT", [2], [1]);
        report.AddEvent("crash", "BKT", [], []);
        Check.That(report.CoreSnapshot().ForCore(1) is { Errors: 1, GroupBackoffs: 1, Total: 2, Steps.Count: 1 },
                   "manual errors and unsuccessful writes never add a backoff");

        var saved = new TestState { CoreHistory = report.CoreSnapshot().History };
        var resumed = new TestReport("resume")
        {
            Layout = ResultCore.Layout([0, 1, 2, 3], 2, [180, 170, 160, 155]),
        };
        resumed.BeginCores(second, JsonSerializer.Deserialize<TestState>(JsonSerializer.Serialize(saved))!.CoreHistory);
        resumed.AddEvent("crash_recovery", "BKT", [], [0, 1, 2, 3], second, [-20, -13, 30, 30, 0]);
        var c = resumed.CoreSnapshot();
        Check.That(c.ForCore(0) is { Initial: -26, Current: -20, Errors: 1, GroupBackoffs: 2, Total: 6 } &&
                   c.Crashes == 2 && c.ForCore(0).Steps.Last().Kind == "crash_recovery", "resume preserves history and distinguishes system recovery");
        Check.That(resumed.Snapshot().Events.Count == 1, "earlier runs do not change current MCP events");
        var test = Reply(resumed.AiResult())["test"]!;
        var stats = test["core_stats"]!;
        var entries = stats["cores"]!;
        var own = entries[0]!;
        var group = entries[1]!;
        Check.That(test["events"]!.AsArray().Count == 1 && test["stats"]!.AsArray().Count == 0 &&
                   (string)test["id"]! == resumed.Id && (DateTime)stats["started_at"]! == a.History.Start &&
                   (int)stats["named_errors"]! == 2 && (int)stats["unlocated_crashes"]! == 2,
                   "MCP preserves current events and reports cumulative history once");
        Check.That((int)own["initial_co"]! == -26 && (int)own["current_co"]! == -20 &&
                   (int)own["errors"]! == 1 && (int)own["group_backoffs"]! == 2 &&
                   (int)own["total_backoff"]! == 6 && (DateTime)own["last_error"]! == a.ForCore(0).LastError,
                   "MCP current CO and actual step totals span recovery");
        var steps = own["steps"]!.AsArray();
        var firstStep = steps[0]!;
        Check.That(steps.Count == 3 && (DateTime)firstStep["time"]! == a.ForCore(0).LastError &&
                   (string)firstStep["test"]! == "VT3" && (int)firstStep["round"]! == 7 &&
                   (int)firstStep["from"]! == -26 && (int)firstStep["to"]! == -24 &&
                   (string)steps[1]!["kind"]! == "crash" && (string)steps[2]!["kind"]! == "crash_recovery" &&
                   (int)steps[2]!["round"]! == 0, "MCP timeline has times, tests, original rounds and recovery marker");
        Check.That((int)group["errors"]! == 1 && (int)group["group_backoffs"]! == 2 &&
                   (int)group["total_backoff"]! == 4 && group["steps"]!.AsArray().Count == 2 &&
                   (int)entries[2]!["errors"]! == 0 && entries[2]!["last_error"] == null &&
                   (int)entries[2]!["total_backoff"]! == 1, "MCP distinguishes group steps, manual edits and errors without writes");
        resumed.BeginStats("YC018", null);
        resumed.SetProgress("YC018", 3, 3);
        resumed.RoundPassed();
        resumed.Finish(TestOutcome.Passed);
        Check.That(resumed.CoreSnapshot().Outcome == TestOutcome.Passed, "terminal state is part of the core report");
        var partial = new TestReport("user");
        partial.BeginCores([-20, -15, -10]);
        var when = DateTime.Now.AddSeconds(-3);
        partial.AddEvent("crash", "VSTv3", [], [], [-20, -15, -10], [-18, -13, -10], when, [-18, -15, -7]);
        partial.Finish(TestOutcome.WriteFailed);
        var snap = partial.CoreSnapshot();
        Check.That(snap.ForCore(0) is { GroupBackoffs: 1, Total: 2, Current: -18 } && snap.ForCore(1).Total == 0 &&
                   snap.ForCore(2) is { GroupBackoffs: 0, Current: -7 } && snap.ForCore(0).Steps.Single().Time == when &&
                   snap.Unconfirmed is [1],
                   "a partial write counts only intended, confirmed changes at the time the incident occurred");
        var incomplete = new TestReport("user");
        incomplete.BeginCores([-20, -15]);
        incomplete.AddEvent("crash", "BKT", [], [], [-20, -15], [-18, -13], when, [-18, null]);
        var incompleteStats = incomplete.CoreSnapshot();
        Check.That(incompleteStats.ForCore(0) is { GroupBackoffs: 1, Total: 2, Current: -18 } &&
                   incompleteStats.ForCore(1) is { Current: null, GroupBackoffs: 0 } && incompleteStats.Unconfirmed is [1],
                   "a missing read on one core cannot erase verified progress on another");
        incomplete.CoUnavailable([-18, null]);
        Check.That(incomplete.Snapshot().Co == null && incomplete.CoreSnapshot().ForCore(0).Current == -18 &&
                   incomplete.CoreSnapshot().ForCore(1).Current == null,
                   "individual readings stay visible without publishing an incomplete final configuration");
        Check.That(CoreStatsView.ProgressLabel(snap) == L.T("CO apply failed") &&
                   CoreStatsView.StepLabel(snap.ForCore(0).Steps.Single()).Contains("VT3"),
                   "a failed write before round one is not preparing and the timeline names the phase");
        var launch = new TestReport("user");
        Check.That(CoreStatsView.ProgressLabel(launch.CoreSnapshot()) == L.T("Preparing…"), "preparing before launch");
        launch.Fail(TestOutcome.LaunchFailed);
        launch.Finish(null);
        Check.That(CoreStatsView.ProgressLabel(launch.CoreSnapshot()) == L.T("y-cruncher failed to start"),
                   "launch failure replaces the zero-round preparing state");
        Check.That(CoreStatsView.ProgressLabel(snap with { Outcome = TestOutcome.Stopped }) == L.T("Stopped") &&
                   CoreStatsView.ProgressLabel(snap with { Outcome = TestOutcome.Passed }) == L.T("Test passed"),
                   "stopped and passed test states are distinct");
        partial.CoUnavailable();
        Check.That(partial.CoreSnapshot().ForCore(0).Current == null && partial.Snapshot().Co == null,
                   "failed final read must not keep presenting old CO as live");
        Check.That(resumed.CoreSnapshot().Passed == 3 && resumed.CoreSnapshot().End != null, "last successful round confirmed");
        var unknown = new TestReport("user");
        unknown.BeginCores([]);
        Check.That(unknown.CoreSnapshot().ForCore(0) is { Initial: null, Current: null, Total: 0 }, "missing baseline is never CO zero");
        var longRun = new TestReport("user") { Layout = ResultCore.Layout([0, 2], 2, [0, 0, 0]) };
        longRun.BeginCores([-30, -12, -6]);
        for (int i = 0; i < 13; i++)
        {
            longRun.BeginStats("VT3+BKT", [0, 1]);
            longRun.SetProgress("VT3+BKT", i + 1, 20);
            longRun.AddEvent("core_error", "VT3+BKT", [0, 1], [0], [-30 + i, -12, -6], [-29 + i, -12, -6]);
        }
        var all = longRun.CoreSnapshot();
        Check.That(all.ForCore(0) is { Total: 13, Errors: 13, Current: -17, Steps.Count: 13 } &&
                   all.ForCore(0).Steps[12].Round == 13, "a long run retains earlier attempts");
        Check.That(all.ForCore(2) is { Errors: 0, GroupBackoffs: 0, Total: 0 }, "custom scope cannot change outside slots");
        var rows = Reply(longRun.AiResult())["test"]!["core_stats"]!["cores"]!.AsArray();
        Check.That(rows.Count == 2 && rows[0]!["steps"]!.AsArray().Count == 13 && rows[0]!["rank"] == null &&
                   (int)rows[1]!["core"]! == 2 && (int)rows[1]!["ccd"]! == 1 && !(bool)rows[1]!["in_scope"]!,
                   "MCP returns all pages without renumbering enabled slots");
        var unrelated = new TestReport("resume");
        unrelated.BeginCores([-5], all.History);
        Check.That(unrelated.CoreSnapshot().ForCore(0) is { Initial: -5, Errors: 0 }, "mismatched CPU slot count does not reuse history");
        ChartData();
        ToggleAlignment();
        Controls(longRun);
    }

    private static void ToggleAlignment()
    {
        using var toggle = new AccentToggle { BackColor = Theme.Surface };
        foreach (int height in new[] { 24, 30, 37, 38, 45, 60 })
        {
            toggle.Size = new Size(height * 2, height);
            foreach (bool on in new[] { false, true })
            {
                toggle.Checked = on;
                using var bitmap = new Bitmap(toggle.Width, height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                toggle.DrawToBitmap(bitmap, toggle.ClientRectangle);
                int ink = (on ? Theme.AccentText : Theme.TextMid).ToArgb();
                int top = height, bottom = -1;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < bitmap.Width; x++)
                        if (bitmap.GetPixel(x, y).ToArgb() == ink) { top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
                Check.That(bottom > top && Math.Abs(top + bottom - (height - 1)) <= 1,
                           $"switch thumb and track share a center at height {height}, checked={on}");
            }
            var center = Point.Round(new PointF(toggle.Track.Left + toggle.Track.Width / 2, height / 2f));
            Check.That(toggle.HitTrack(center) && !toggle.HitTrack(new Point(center.X, 0)) &&
                       !toggle.HitTrack(new Point(0, center.Y)), $"switch hit testing excludes margins at {height}");
        }
    }

    private static ScbRow Sample(int slot, double mhz, double v) =>
        new(slot, slot, slot / 8, mhz, mhz, v, v, v, 50, 10, 100, slot, 0, 20, true);

    private static void ChartData()
    {
        var cores = ResultCore.Layout([0, 2, 3, 8, 10], 8, [190, 999, 175, 190, 0, 0, 0, 0, 150, 0, 162]);
        Check.That(cores.Select(c => c.Slot).SequenceEqual([0, 2, 3, 8, 10]), "fused-off slots never become rows");
        Check.That(cores[0] is { Medal: 1, Rank: 1 } && cores[2] is { Medal: 2, Rank: 2 } &&
                   cores[3] is { Ccd: 1, Rank: 2, Medal: 0 }, "medals are global, CPPC rank is local");
        Check.That(ResultCore.Layout([0, 1], 8, [160, 160]).All(c => c.Rank == 0 && c.Medal == 0),
                   "no ranking for a uniform CPPC table");
        var r0 = Sample(0, 5700, 1.36);
        var r1 = Sample(0, 5750, 1.34);
        var b = Sample(2, 5600, 1.35);
        var f = Sample(2, 5750, 1.345);
        double? Mv(ScbRow lhs, ScbRow rhs) => 1000 * AlignmentRow.Difference(lhs, rhs, .0005);
        Check.That(Math.Abs(Mv(b, r0)!.Value - 40) < 1e-6, "voltage difference accounts for clock speed");
        Check.That(Mv(b, b) == null && Mv(b, Sample(8, 5400, 1.2)) == null, "never compare against self or another CCD");
        Check.That(Mv(b with { Errors = 1 }, r0) == null && Mv(b, r0 with { Valid = false }) == null,
                   "omit invalid comparisons");
        var reference = new AlignmentRow(cores[0], -10, true, false, r0, r1, null, null, "ref");
        var good = new AlignmentRow(cores[1], -15, false, false, b, f, Mv(b, r0), Mv(f, r1), "ok");
        var invalid = new AlignmentRow(cores[2], -6, false, true, Sample(3, 5900, 1.2), null, 40, null, "error");
        var other = new AlignmentRow(cores[3], -21, false, false, null, null, null, null, "invalid");
        var pages = AlignmentPage.Group([other, good, invalid, reference]);
        Check.That(pages.Length == 2 && pages[0] is { Ccd: 0, Reference: 0, Aligned: 1 } &&
                   pages[0].Rows[0] == reference, "CCD and slot order is stable");
        Check.That(pages[0] is { PeakBefore: 5700, PeakAfter: 5750, MeanGain: 100 }, "only paired valid frequencies enter averages and peaks");
        Check.That(Math.Abs(pages[0].MeanBeforeMv!.Value - 40) < 1e-6 &&
                   Math.Abs(pages[0].MeanAfterMv!.Value - 5) < 1e-6, "reference and missing pairs excluded from mean absolute delta");
        Check.That(pages[1] is { PeakBefore: null, PeakAfter: null, MeanGain: null, MeanBeforeMv: null, MeanAfterMv: null },
                   "no fake zeros without usable samples");
        Check.That((good with { AfterMv = -5 }).Aligned && !(good with { AfterMv = -5.1 }).Aligned &&
                   !(good with { Stopped = true }).Aligned, "symmetric tolerance and stopped core");
        var low = good with { AfterMv = -5.04 };
        Check.That(low.Status == "below_target" && double.Parse(low.Cells()[8]) == -5.04 &&
                   low.Description(-10, -50, false, false, true) == L.T("Overshoot"),
                   "the table must not label overshoot as aligned or round it back to the boundary");
        var allowed = low with { LowOk = true };
        Check.That(allowed.ShortStatus == L.T("Low (OK)") && !allowed.Aligned && low.ShortStatus == L.T("Overshoot"),
                   "intentional low voltage and overshoot have distinct labels");
        var exact = good with { AfterMv = (1.135 - 1.130) * 1000 };
        Check.That(exact.Status == "aligned" && exact.Description(-10, -50, false, false, true) == L.T("Aligned") &&
                   (good with { AfterMv = 5.04 }).Status == "above_target" &&
                   AlignmentRow.DeltaLabel(4.9999, true) != AlignmentRow.DeltaLabel(5.04, true),
                   "table, plot and MCP agree at the inclusive upper boundary");
        var bad = reference with { After = r1 with { Errors = 1 } };
        Check.That(new AlignmentPage([bad]).Reference == null && bad.Status == "unavailable" && bad.Cells()[4] == "-",
                   "an unusable reference is neither a frequency reading nor a comparison target");
        Check.That(new AlignmentPage([bad]).InvalidReference && !new AlignmentPage([other]).InvalidReference,
                   "distinguish a lost reference from a CCD without a baseline");
        Check.That((good with { After = null }).Status == "unavailable", "no delta can replace a missing measurement");
        Check.That(good.Cells().Length == VoltageAlign.ResultColumns(0).Length && good.Cells()[9] == "-15",
                   "chart and source table share final CO");
        var align = new MeasureReport("ai", "align")
        {
            Align = new AlignRef(new Dictionary<int, int> { [0] = 0 }, .0005, new HashSet<int>(), new HashSet<int>()),
        };
        align.AddRow(r1);
        align.AddRow(f);
        align.SetCo([-10, 0, -15, -6]);
        align.SetAlignment(pages, -6);
        Check.That(Reply(align.AiResult())["measurement"]!["alignment_chart"] == null, "pending alignment hides staged chart");
        align.Finish(MeasureOutcome.Done);
        var measured = Reply(align.AiResult())["measurement"]!;
        var chart = measured["alignment_chart"]!;
        var ccds = chart["ccds"]!.AsArray();
        var summary = ccds[0]!;
        var detail = summary["cores"]!;
        Check.That((string)measured["id"]! == align.Id && (int)measured["co"]![2]! == -15 &&
                   (double)measured["cores"]![0]!["align_delta_mv"]! == 0 &&
                   (int)chart["start_co"]! == -6 && (double)chart["tolerance_mv"]! == 5 &&
                   detail[0]!["before_mv"] == null && (string)detail[0]!["status"]! == "reference",
                   "chart does not alter legacy measurement values");
        Check.That(ccds.Count == 2 && (int)summary["reference_core"]! == 0 &&
                   (double)summary["peak_before_mhz"]! == 5700 && (double)summary["peak_after_mhz"]! == 5750 &&
                   (double)summary["mean_gain_mhz"]! == 100 && (int)summary["aligned"]! == 1 &&
                   (int)summary["non_reference_cores"]! == 2 &&
                   Math.Abs((double)summary["mean_abs_before_mv"]! - 40) < 1e-6 &&
                   Math.Abs((double)summary["mean_abs_after_mv"]! - 5) < 1e-6,
                   "MCP CCD summary uses the same paired rows and reference exclusions as the chart");
        var item = detail[1]!;
        Check.That((int)item["core"]! == 2 && (double)item["before_mhz"]! == 5600 &&
                   (double)item["after_mhz"]! == 5750 && (double)item["gain_mhz"]! == 150 &&
                   (double)item["before_v"]! == 1.35 && (double)item["after_v"]! == 1.345 &&
                   Math.Abs((double)item["before_mv"]! - 40) < 1e-6 && (int)item["co"]! == -15 &&
                   (bool)item["aligned"]! && (string)item["note"]! == "ok", "MCP chart row uses V, MHz and corrected mV");
        Check.That((bool)detail[2]!["stopped"]! && (string)detail[2]!["status"]! == "error_stop" &&
                   detail[2]!["after_v"] == null && ccds[1]!["reference_core"] == null && ccds[1]!["mean_gain_mhz"] == null &&
                   (string)ccds[1]!["cores"]![0]!["status"]! == "unavailable",
                   "MCP distinguishes stopped cores and unavailable comparisons from zero");
        Check.That((string)detail[0]!["medal"]! == "gold" && (int)detail[2]!["rank"]! == 2 &&
                   (string)detail[2]!["rank_label"]! == "#1" && (string)detail[2]!["medal"]! == "silver" &&
                   (good with { AfterMv = -6 }).Status == "below_target" && (good with { AfterMv = 6 }).Status == "above_target",
                   "MCP rank labels and signed deviations follow chart semantics");
        foreach (var outcome in new[] { MeasureOutcome.Stopped, MeasureOutcome.Failed })
        {
            var cancelled = new MeasureReport("user", "align");
            cancelled.SetAlignment(pages, 0);
            cancelled.Finish(outcome);
            Check.That(Reply(cancelled.AiResult())["measurement"]!["alignment_chart"] == null, $"{outcome} hides the chart");
        }
        var later = new MeasureReport("ai", "measure");
        later.AddRow(f with { Freq = double.NaN });
        later.Finish(MeasureOutcome.Done);
        var next = Reply(later.AiResult())["measurement"]!;
        Check.That(next["alignment_chart"] == null && next["cores"]![0]!["freq_mhz"] == null &&
                   JsonNode.DeepEquals(Reply(align.AiResult())["measurement"]!["alignment_chart"], chart),
                   "no stale chart after a later measurement and no non-finite JSON");
        var single = PlotScale.Fit([5700, 5700], false);
        var empty = PlotScale.Fit([], false);
        var voltage = PlotScale.Fit([-12, 54], true);
        Check.That(single.Min < 5700 && single.Max > 5700 && empty.Step > 0 && voltage.Min <= -12 && voltage.Max >= 54,
                   "axes handle flat clocks, empty frames and negative voltage deviations");
        Check.That(PlotScale.Fit([0], true) is { Min: <= -5, Max: >= 5 }, "both edges of the target band remain visible");
    }

    private static void Controls(TestReport report)
    {
        var cores = ResultCore.Layout([0, 1, 2, 3], 2, [180, 170, 160, 155]);
        var rows = cores.Select(c => new AlignmentRow(c, -10, c.Rank == 1, false, Sample(c.Slot, 5600, 1.3),
            Sample(c.Slot, 5650, 1.27), 12, 3, "test")).ToArray();
        var pages = AlignmentPage.Group(rows);
        using var results = new ResultsPanel { Size = new Size(699, 397 + 44) };
        results.HeaderActions.Controls.Add(results.ChartButton);
        results.CreateControl();
        results.Begin();
        Check.That(!results.ChartButton.Enabled, "chart starts disabled");
        results.SetAlignment(pages, 0);
        results.Finish("cancelled", false);
        Application.DoEvents();
        Check.That(!results.ChartButton.Enabled, "cancelled first run cannot publish a chart");
        results.Begin();
        results.SetAlignment(pages, 0);
        results.Finish("failed", false);
        Application.DoEvents();
        Check.That(!results.ChartButton.Enabled, "failed first run cannot publish staged chart rows");
        results.Begin();
        results.SetAlignment([new AlignmentPage([rows[0] with { After = null }])], 0);
        results.Finish("no paired samples", true);
        Application.DoEvents();
        Check.That(!results.ChartButton.Enabled, "run without any usable before/after pair has no chart");
        results.Begin();
        results.SetTable(VoltageAlign.ResultColumns(0));
        var reference = new AlignRef(new Dictionary<int, int> { [0] = 0 }, .0005, new HashSet<int>(), new HashSet<int>());
        results.SetAlignment(pages, 0, reference);
        Application.DoEvents();
        Check.That(!results.ChartButton.Enabled, "a pending chart is not visible before successful completion");
        results.Finish("done", true);
        Application.DoEvents();
        Check.That(results.ChartButton.Enabled, "finished voltage alignment enables chart");
        results.Begin();
        results.Finish("single-core measurement", true);
        Application.DoEvents();
        Check.That(results.ChartButton.Enabled, "single-core measurement keeps the last completed comparison");
        results.Begin();
        results.SetAlignment(pages, 0);
        results.Finish("cancelled", false);
        Application.DoEvents();
        Check.That(results.ChartButton.Enabled && results.LastReference == reference,
                   "cancelled measurement preserves the last successful chart and reference");
        results.Begin();
        var replacement = reference with { Slope = .0006 };
        results.SetAlignment(pages, -5, replacement);
        results.Finish("done", true);
        Application.DoEvents();
        Check.That(results.LastReference == replacement, "next successful chart and reference replace the previous pair");
        results.BeginTest(report, cores);
        using var plot = new AlignmentView(pages, 0);
        using var single = new AlignmentView([pages[1]], 0);
        Check.That(!single.Ccds.Visible && plot.Ccds.Visible, "hide the CCD switch on a single CCD");
        foreach (float scale in new[] { .8f, 1f, 1.5f, 2f })
        {
            plot.Size = new Size((int)(1180 * scale), (int)(528 * scale));
            plot.Views.SelectIndex(0);
            plot.Ccds.SelectIndex(0);
            using var bitmap = new Bitmap(plot.Width, plot.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            plot.DrawToBitmap(bitmap, plot.ClientRectangle);
            Check.That(plot.Views.Right < plot.Ccds.Left && plot.Ccds.Right <= plot.Width, $"chart tabs fit at {scale}");
            Check.That(bitmap.GetPixel((int)(200 * scale), (int)(130 * scale)).ToArgb() == Theme.Surface.ToArgb(),
                       $"summary painted off screen at {scale}");
            plot.Views.SelectIndex(1);
            plot.Ccds.SelectIndex(1);
            plot.DrawToBitmap(bitmap, plot.ClientRectangle);
            Check.That(plot.Views.SelectedIndex == 1 && plot.Ccds.SelectedIndex == 1, $"result table CCD selection at {scale}");
        }
        using var surface = new Bitmap(results.Width, results.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        results.DrawToBitmap(surface, results.ClientRectangle);
        var stats = results.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<CoreStatsView>()).Single();
        Check.That(stats.Visible && stats.Selector.Visible, "stress starts on the core statistics page");
        stats.Selector.SelectIndex(1);
        results.DrawToBitmap(surface, results.ClientRectangle);
        Check.That(stats.Selector.SelectedIndex == 1, "user CCD choice persists across paints");
        report.BeginStats("VT3", [0, 1]);
        report.SetProgress("VT3", 1, 3);
        report.BeginStats("VT3", [2, 3]);
        results.DrawToBitmap(surface, results.ClientRectangle);
        report.BeginStats("BKT", [0, 1]);
        results.DrawToBitmap(surface, results.ClientRectangle);
        Check.That(stats.Selector.SelectedIndex == 0, "moving to the next CCD follows the active test");
        var narrow = new TestReport("user");
        narrow.BeginCores(Enumerable.Repeat(-20, 12).ToArray());
        for (int i = 0; i < 6; i++)
            narrow.AddEvent("core_error", "BKT", [14], [7], [0,0,0,0,0,0,0,-20+i], [0,0,0,0,0,0,0,-19+i]);
        stats.Bind(narrow, ResultCore.Layout(Enumerable.Range(0, 12), 8, []));
        stats.DrawToBitmap(surface, stats.ClientRectangle);
        stats.Selector.SelectIndex(1);
        stats.MovePage(1);
        stats.DrawToBitmap(surface, stats.ClientRectangle);
        Check.That(stats.Selector.SelectedIndex == 1 && stats.Highlight == 0,
                   "paging between CCD selection and repaint cannot retain an out-of-range row");
        results.Begin();
        Check.That(!stats.Visible && !stats.Selector.Visible, "measurement restores the results view");
    }
}
