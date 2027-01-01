namespace RyzenPboStudio;

internal static class SafetyTests
{
    public static void Run()
    {
        var sample = new HtfSample(65, 5700, 5600, 0, false, 95);
        Check.That(HtfTestDialog.Usable(sample), "valid temperature and frequency limit");
        foreach (float t in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            Check.That(!HtfTestDialog.Usable(sample with { Tctl = t }), "invalid temperature stops heating");
        Check.That(!HtfTestDialog.Usable(sample with { Limit = 0 }) &&
                   !HtfTestDialog.Usable(sample with { Limit = double.NaN }), "a missing limit is not a sample");
        // Strix Halo under full load: power holds the limit near 4.4 GHz while the cap falls by about 10 MHz per °C.
        foreach (var (fmax, onset) in new[] { (5150, 76), (5350, 56) })
        {
            var ramp = Enumerable.Range(45, 50).Select(c => new HtfTestDialog.Rec(c, new HtfSample(c, fmax, c < 50 ? fmax : 4400,
                Math.Min(fmax, 5894 - 9.935 * c), false, 97, OnsetByCap: true))).ToList();
            var got = HtfTestDialog.HtfChart.Summary(ramp);
            Check.That(got.Onset is { } at && Math.Abs(at - onset) <= 1 && Math.Abs(got.MinLimit - 4960) < 15 && got.MinAt == 94,
                       $"HTFmax onset with Fmax {fmax} ignores the power limit: {got}");
            Check.That(HtfTestDialog.HtfChart.Summary(ramp.Select(r => r with { S = r.S with { HtfCap = fmax } }).ToList()).Onset == null,
                       "a power limit alone is not HTFmax");
            var desktop = ramp.Select(r => r with { S = r.S with { Limit = r.S.HtfCap, OnsetByCap = false } }).ToList();
            Check.That(HtfTestDialog.HtfChart.Summary(desktop).Onset is { } same && Math.Abs(same - onset) <= 1, "desktop onset still follows Freq Limit");
        }
        Check.That(HtfTestDialog.NextDuty(1, null, 1000) == 0, "wait for the first fresh sample");
        Check.That(HtfTestDialog.NextDuty(240, null, 1000) == null, "never ramp to full with no data");
        Check.That(HtfTestDialog.NextDuty(240, 210, 1000) == null, "lost telemetry aborts before the time limit");
        Check.That(HtfTestDialog.NextDuty(120, 119, 1000) == 50 && HtfTestDialog.NextDuty(240, 239, 1000) == 100,
                   "ordinary HTFmax ramp unchanged");

        Check.That(new WorkState().CanStart, "idle permits tests and BIOS writes");
        Check.That(!new WorkState(Testing: true).CanStart && !new WorkState(Measuring: true).CanStart,
                   "stress, measurement and manual HTFmax block BIOS writes");
        Check.That(!new WorkState(BiosWriting: true).CanStart && !new WorkState(Applying: true).CanStart,
                   "writes block new tests and BIOS operations");
        Check.That(MainForm.ResumeAllowed(true, false, 5, 5) && !MainForm.ResumeAllowed(false, false, 5, 5) &&
                   !MainForm.ResumeAllowed(true, true, 5, 5), "recheck boot apply and interrupted-test priority after the delay");
        Check.That(!MainForm.ResumeAllowed(true, false, 5, 6),
                   "turning boot apply off and back on or sleeping again invalidates the old resume request");

        var wake = MainForm.ResumeCo([-25, -25, -25], [-10, -12, null], [-10, 0, null], [false, false, true]);
        Check.That(wake is { Complete: true, Slots: [1], Values: [-10, -25, 0] },
                   "restore only the reset core and journal surviving manual values, skipping fused slots");
        Check.That(MainForm.ResumeCo([-25, -25], [-10, -12], [-10, -25], [false, false]).Slots.Count == 0,
                   "already saved and surviving slots need no write");
        Check.That(MainForm.ResumeCo([-25, -25], [-10, -12], [null, 0], [false, false]) is { Complete: false, Slots.Count: 0 },
                   "unknown current CO cannot become a zero in a recovery journal");
        Check.That(MainForm.ResumeCo([-25, -25], [null, -12], [-10, 0], [false, false]) is { Complete: false, Slots: [1] } &&
                   MainForm.ResumeCo([-25], null, [-10], [false]).Slots.Count == 0, "never infer a reset from a missing baseline");
        var desired = Enumerable.Repeat(-10, 15).ToList();
        var bios = Enumerable.Repeat(0, 15).ToList();
        Check.That(CsState.NeedsRestore(desired, null) == null && CsState.NeedsRestore(desired, [0]) == null &&
                   CsState.NeedsRestore(desired, desired) == false && CsState.NeedsRestore(desired, bios) == true &&
                   CsState.NeedsRestore(desired, bios, bios) == false, "CS restore requires a complete, different reading");
        Check.That(!RyzenSmu.ReadableCs([0, 0, 0, 0, 0, 1]) && !RyzenSmu.ReadableCs([1]) &&
                   RyzenSmu.ReadableCs([0, 0, 0, 0, 1]), "only five complete CS tiers can establish read support");
    }
}
