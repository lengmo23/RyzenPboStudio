namespace RyzenPboStudio;

internal static class StressTests
{
    public static void Run()
    {
        Coverage();
        Check.That(RyzenSmu.DecodeMargin(0x020D) == null && RyzenSmu.DecodeMargin(600) == null &&
                   RyzenSmu.DecodeMargin(31) == null && RyzenSmu.DecodeMargin(0xFFCD) == null,
                   "out-of-range mailbox data is never a CO value");
        Check.That(RyzenSmu.DecodeMargin(0xFFCE) == -50 && RyzenSmu.DecodeMargin(0x1070FFEC) == -20 &&
                   RyzenSmu.DecodeMargin(0) == 0 && RyzenSmu.DecodeMargin(30) == 30,
                   "signed CO decoding retains the valid range and ignores the slot bits");
        Check.That(CcdTilePanel.CoText(RyzenSmu.DecodeMargin(525)) == "—" && CcdTilePanel.CoText(0) == "0"
                   && CcdTilePanel.CoText(-20) == "-20" && CcdTilePanel.CoText(30) == "+30",
                   "a missing CO reading is distinct from zero and valid offsets");
        var halo = Enumerable.Repeat(RyzenSmu.DecodeMargin(525), 16).ToArray();
        Check.That(RyzenSmu.CompleteOffsets(halo, new bool[16]) == null &&
                   MainForm.ResumeCo(new int[16], halo, halo, new bool[16]) is { Complete: false, Slots.Count: 0 },
                   "the 395's repeated 525 cannot seed recovery or backoff");
        Check.That(RyzenSmu.CompleteOffsets([-20, null], [false, false]) == null, "unreadable active CO blocks backoff");
        Check.That(RyzenSmu.CompleteOffsets([-20, null], [false, true]) is [-20, 0], "disabled slot may be unreadable");
        Check.That(RyzenSmu.CompleteOffsets([-20, 0], [false, false]) is [-20, 0], "active CO zero is a real reading");
        Check.That(RyzenSmu.CompleteOffsets([-20], [false, false]) == null, "incomplete topology blocks backoff");

        static bool Disabled(int slot) => slot == 2;
        List<int> co = [-20, -15, 0, 29, 30];
        var slots = YCruncher.RaiseCo(co, [0, 1], [0, 0], Disabled);
        Check.That(slots is [0] && co is [-18, -15, 0, 29, 30], "one change and write per failing slot");
        Check.That(YCruncher.RaiseCo(co, [0], [0, 1], Disabled) == null, "out-of-scope error rejects the entire step");
        Check.That(YCruncher.RaiseCo(co, null, [2], Disabled) == null, "disabled core cannot be targeted");
        Check.That(YCruncher.RaiseCo(co, null, [5], Disabled) == null, "bad slot cannot be targeted");
        Check.That(YCruncher.RaiseCo(co, null, [0, 4], Disabled) is [], "one failing core at the limit stops the step");
        Check.That(co is [-18, -15, 0, 29, 30], "rejected steps leave the baseline intact");
        slots = YCruncher.RaiseCo(co, [1, 2, 3, 4], null, Disabled);
        Check.That(slots is [1, 3] && co is [-18, -13, 0, 30, 30], "crash writes only participating active slots with room");
        Check.That(YCruncher.RaiseCo(co, [3, 4], null, Disabled) is [], "no backoff beyond the cap");
        Check.That(YCruncher.RaiseCo(co, [], null, Disabled) is [], "empty scope never expands to all cores");

        var early = new YCruncher.StressOutput(10);
        early.Add("Iteration: 2");
        early.Add("Test Finished");
        Check.That(!early.Passed(0, false) && !early.Passed(1, false), "early finish fails regardless of exit code");
        var natural = new YCruncher.StressOutput(10);
        natural.Add("Iteration: 10");
        Check.That(!natural.Passed(0, false), "natural exit requires a finish marker");
        natural.Add("Test finished");
        Check.That(natural.Passed(0, false) && !natural.Passed(1, false), "natural finish requires successful exit");
        var stopped = new YCruncher.StressOutput(10);
        stopped.Add("Iteration: 10");
        Check.That(stopped.Passed(1, true), "explicit stop at target can pass");
        stopped.Add("Error on logical core 3");
        stopped.Add("Error on logical core 4");
        Check.That(!stopped.Passed(1, true) && stopped.Failed.SetEquals([3, 4]), "late errors override target stop");
        natural.Add("y-cruncher has crashed");
        Check.That(!natural.Passed(0, false), "late crash overrides normal finish");
    }

    private static void Coverage()
    {
        var report = new TestReport("user");
        Check.That(report.ActiveCoverageStage() == null, "no workload before the plan starts");
        report.BeginStats("BKT", [1]);
        report.SetProgress("BKT", 1, 10);
        var stage = report.ActiveCoverageStage();
        var snap = new MonitorSnapshot(DateTime.Now, [new(0, 0, 5300, 5200, 1.2, 99),
            new MonitorCore(1, 1, 5400, 5398, 1.2, 98) { ReferenceMHz = 5175, CandidateTempC = 32 }],
            [64, null], 72, null, null, null, null, null, null, null, null, null, null, null, false, null, 104, null, null);
        var sample = MainForm.ToSensors(snap, false) with { Stress = stage };
        Check.That(stage is { Cores: [1], Running: true, Events: 0 } &&
            sample.Cores[0] is { Sensor: "CCD", Temperature: 64 } &&
            sample.Cores[1] is { Sensor: "Tctl", Temperature: 72, RawMHz: 5175 },
            "embedded sample uses matching CCD or Tctl and the raw reference clock");
        using var store = new CurveShaper.CoverageStore(null);
        store.Observe("test", sample);
        report.AddEvent("core_error", "BKT", [2], [1]);
        report.BeginStats("VT3", [0]);
        report.SetProgress("VT3", 0, 20);
        store.Observe("test", sample with { Time = sample.Time.AddMilliseconds(1), Stress = report.ActiveCoverageStage() });
        report.Finish(TestOutcome.CoreError);
        store.Finish(report.CoverageStage());
        Check.That(store.Runs.Single().Bins is [{ Key.Core: 1, Key.Workload: "BKT", Key.Events: 0 },
            { Key.Core: 0, Key.Workload: "VT3", Key.Events: 1 }] &&
            store.Runs.Single().Outcome == "core_error" && report.ActiveCoverageStage() == null,
            "embedded report transitions preserve phase, participating cores, events and final outcome");
    }
}
