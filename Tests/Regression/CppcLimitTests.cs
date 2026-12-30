using System.Text.Json;
using static RyzenPboStudio.CppcLimit;

namespace RyzenPboStudio;

internal static class CppcLimitTests
{
    public static void Run()
    {
        DisplayCases();
        var live = new Dictionary<int, int> { [16] = 206, [17] = 206, [18] = 206, [19] = 206 };
        ThreadPerf? Read(int lp) => live.TryGetValue(lp, out int perf)
            ? new ThreadPerf(lp, lp == 19 ? 206 : 236, 148, 74, 74, perf) : null;
        var writes = new List<(int, int)>();
        bool Write(int lp, int target, int? expected)
        {
            if (live[lp] != expected) return false;
            writes.Add((lp, target));
            live[lp] = target;
            return true;
        }

        var original = new Dictionary<int, int>(live);
        var external = MakeLimit(1, 5000, original, live);
        Check.That(!external.Matches(Read) && external.Applied.Count == 0, "206 / 236 stock cap has no software owner");
        Check.That(RestoreOwned(external, Read, Write) && writes.Count == 0, "restore cannot raise a firmware-only limit");
        var opening = new Dictionary<int, int>();
        Check.That(EditableMax(Read(16)!.Value, null, null, opening) == 206, "manual and automatic tuning respect the laptop ceiling");
        live[16] = 236;
        Check.That(EditableMax(Read(16)!.Value, null, null, opening) == 206, "idle policy reset cannot raise the opening ceiling");

        original[17] = 203;
        live[16] = live[17] = 190;
        var first = MakeLimit(1, 4700, original, live);
        Check.That(first.Matches(Read) && first.Applied.Count == 2 && !first.Applied.ContainsKey(18),
                   "only the two lowered SMT threads belong to the software");
        var saved = JsonSerializer.Deserialize<Entry>(JsonSerializer.Serialize(first))!;
        saved.AppliedUtc = DateTime.UtcNow;
        saved.CheckBoot(saved.AppliedUtc.Value.AddHours(-1));
        Check.That(saved.Matches(Read), "reopening the app in the same boot keeps the original values");
        var restarted = JsonSerializer.Deserialize<Entry>(JsonSerializer.Serialize(saved))!;
        restarted.CheckBoot(saved.AppliedUtc.Value.AddHours(1));
        Check.That(!restarted.Matches(Read) && restarted.Applied.Count == 2 &&
                   RestoreOwned(restarted, Read, Write) && writes.Count == 0,
                   "matching BIOS caps after a reboot are not owned, but the startup request remains available");
        var prior = live.Keys.ToDictionary(lp => lp, lp => EditableMax(Read(lp)!.Value, saved, null, null));
        Check.That(prior[16] == 206 && prior[17] == 203 && prior[18] == 206 &&
                   EditableMax(Read(17)!.Value, null, saved, null) == 203, "user and AI profiles preserve separate SMT ceilings");
        live[16] = live[17] = 181;
        var second = MakeLimit(1, 4500, prior, live);
        Check.That(!first.Matches(Read) && second.Matches(Read), "only the matching edit is active");
        Check.That(RestoreOwned(second, Read, Write) && writes.SequenceEqual([(16, 206), (17, 203)]),
                   "multiple adjustments restore the first baseline exactly and leave other cores alone");
        Check.That(!second.Matches(Read), "restored values do not highlight the CCD");

        writes.Clear();
        live[16] = 175;
        live[17] = 181;
        Check.That(!second.Matches(Read) && EditableMax(Read(16)!.Value, second, null, null) == 175,
                   "a later lower external cap disables the highlight and constrains the next edit");
        Check.That(RestoreOwned(second, Read, Write) && writes.SequenceEqual([(17, 203)]) && live[16] == 175,
                   "undo skips an external write");
        live[16] = 181;
        live[17] = 181;
        Check.That(!RestoreOwned(second, Read, (_, _, _) => false) && second.Matches(Read), "failed restore remains retryable");
        live.Remove(17);
        Check.That(!second.Matches(Read) && !RestoreOwned(second, Read, Write), "missing thread cannot pass verification or restore");

        var old = JsonSerializer.Deserialize<Entry>("""{"ccd":1,"target_mhz":5000,"applied":{"16":206}}""")!;
        writes.Clear();
        Check.That(!old.Matches(Read) && RestoreOwned(old, Read, Write) && writes.Count == 0,
                   "legacy manual limits never guess Highest when the prior value is unknown");
        Check.That(ReapplyCeiling(180, 190, 206) == null && ReapplyCeiling(190, 190, 206) == null,
                   "startup and guard never raise or adopt an equal platform cap");
        Check.That(ReapplyCeiling(236, 190, 206) == 206 && ReapplyCeiling(200, 190, 206) == 200 &&
                   ReapplyCeiling(201, 190, null) == 201 && ReapplyCeiling(206, 190, null) == 206,
                   "guard retains first baseline, new logon captures the current cap");

        int Search(Func<int, double> clock, int target, int hi, List<int> tried) =>
            SearchPerf(74, hi, 34, target + 10, p => { tried.Add(p); return clock(p); }) ?? -1;
        var tried = new List<int>();
        Check.That(Search(p => Math.Min(p * 34.7, 5033), 5100, 204, tried) == 204 && tried.Count <= 4,
                   "a clock held at 5033 by the BIOS ends at the ceiling and saves no limit");
        foreach (int target in new[] { 4500, 5000, 5033, 5400 })
        {
            int perf = Search(p => p * 34.7, target, 204, []);
            Check.That(perf * 34.7 <= target + 10 && (perf + 1) * 34.7 > target + 10, $"calibration finds the highest MaxPerf for {target}");
        }
        Check.That(Search(p => Math.Min(p * 34.7, 5033), 4800, 204, []) == 138, "a target below the BIOS cap still gets a limit");
        Check.That(Search(p => p * 34.7, 1000, 204, []) == 74 && SearchPerf(74, 204, 34, 5110, _ => null) == null,
                   "a target below the range uses the floor, a failed measurement gives no result");

        var snapshot = new Dictionary<int, (int, int)> { [16] = (206, 236), [17] = (181, 236), [19] = (206, 206) };
        live[16] = live[17] = 236;
        Check.That(RestoreSnapshot(snapshot, "recovery", Read, Write) && writes.SequenceEqual([(16, 206), (17, 181)]),
                   "crash recovery restores the firmware and software caps after a reset");
        writes.Clear();
        Check.That(RestoreSnapshot(snapshot, "recovery", Read, Write) && writes.Count == 0,
                   "unchanged recovery does not rewrite any thread");
        live[16] = 175;
        Check.That(RestoreSnapshot(snapshot, "recovery", Read, Write) && writes.Count == 0,
                   "recovery never raises a platform ceiling tightened during the write");
        Check.That(!RestoreSnapshot(snapshot, "recovery", _ => null, Write), "incomplete recovery fails verification");
    }

    private static void DisplayCases()
    {
        var tracker = new LimitTracker();
        var board = new LimitReading([145, 145, 145, 145], [8, 10]);
        var laptop = new LimitReading([206, 206, 206, 206], [0, 1]);
        var normal = new LimitReading([178, 178, 161, 161], []);
        int Peak(double load) => board.Peak(i => i is 8 or 10 ? 5033 : 5551, _ => load, 4300);
        Check.That(Peak(5) == 5033 && Peak(0) == 0, "ignore parked cores, fused slots and the faster CCD");
        Check.That(board.Peak(_ => 1600, _ => 2, 4300) == 0 &&
                   board.Peak(_ => double.NaN, _ => 100, 4300) == 0, "idle clocks and invalid PM data cannot set a ceiling");
        tracker.Observe(normal, default, false, false, 0);
        Check.That(tracker.Display.Source == LimitSource.None && !tracker.Display.Highlight, "unrestricted default");
        tracker.Observe(board, default, false, true, Peak(5));
        Check.That(tracker.Display.MHz == 0, "one clock is not an external limit");
        tracker.Observe(board, default, false, true, 5029);
        tracker.Observe(board, default, false, true, 5036);
        Check.That(tracker.Display is { Source: LimitSource.Board, MHz: 5033, Estimated: true, Highlight: false } &&
                   tracker.Display.Button.Contains("≈5033"), "isolated ASUS CCD uses the BCLK-adjusted median, neutral");
        tracker.Observe(board, default, false, false, null);
        Check.That(tracker.Display.Source == LimitSource.External && tracker.Display.MHz == 5033,
                   "no motherboard attribution without an unrestricted sibling CCD");
        tracker.Observe(board, default, false, true, 0);
        Check.That(tracker.Display.MHz == 5033, "idle samples do not replace a confirmed estimate");
        tracker.Observe(board, default, false, true, -1);
        Check.That(tracker.Display.MHz == 0, "missing PM data invalidates previous estimates");
        tracker.Observe(board, (4600, 0), false, true, 4590);
        Check.That(tracker.Display is { Source: LimitSource.Power, MHz: 4600, Highlight: false, Estimated: false }
                   && !tracker.Display.Button.Contains('≈'), "explicit power plan maximum is not the observed 4590 MHz");
        tracker.Observe(board, (0, 80), false, true, 0);
        Check.That(tracker.Display is { Source: LimitSource.Power, MHz: 0 } && tracker.Display.Detail.Contains("80%"),
                   "a percentage is not a frequency");
        for (int i = 0; i < 3; i++) tracker.Observe(laptop, default, true, false, 4775);
        Check.That(tracker.Display is { Source: LimitSource.Laptop, MHz: 4775, Highlight: false, Estimated: true },
                   "uniform laptop cap 206 with differing capabilities");
        tracker.Observe(null, default, false, false, 0);
        Check.That(tracker.Display is { Source: LimitSource.Unavailable, MHz: 0, Highlight: false }, "missing CPPC clears the estimate");
        foreach (int request in new[] { 171, 196, 181 })
            tracker.Observe(new([request, request], request == 196 ? [] : [0]), default, true, false, 4980);
        Check.That(tracker.Display is { Source: LimitSource.Dynamic, MHz: 0, Highlight: false }, "changing values have no fixed MHz");
        for (int i = 0; i < 3; i++) tracker.Observe(board, (5400, 0), false, true, 5033);
        Check.That(tracker.Display is { Source: LimitSource.Board, Estimated: true, MHz: 5033 },
                   "a looser plan does not hide the tighter measured board ceiling");
        var own = MakeLimit(1, 5000, new() { [16] = 145 }, new() { [16] = 144 });
        var studio = new LimitReading([144], [8], own, true);
        tracker.Observe(studio, (4600, 0), false, true, 4998);
        Check.That(tracker.Display is { Highlight: true, Estimated: false, MHz: 5000 } && tracker.Display.Detail.Contains("145"),
                   "software shows verified target, never the live sample");
        own.MeasuredMHz = true;
        tracker.Observe(studio, default, false, false, 0);
        Check.That(tracker.Display.Highlight && tracker.Display.Button.Contains("≈5000"), "a measured manual limit remains owned");
        tracker.Observe(board with { Saved = true }, default, false, true, 5033);
        Check.That(!tracker.Display.Highlight && tracker.Display.MHz == 0 &&
                   tracker.Display.Detail.Contains(L.T("Saved limit inactive")), "stale profile never lights up the external limit");
        foreach (int mhz in new[] { 3600, 5100, 4000 }) tracker.Observe(board, default, false, true, mhz);
        Check.That(tracker.Display.MHz == 0, "unstable clocks do not become a number");

        string language = L.Code;
        try
        {
            foreach (string code in new[] { "zh-Hans", "en" })
            {
                L.Init(code);
                var bios = new LimitDisplay(LimitSource.Board, 5033, true);
                var app = new LimitDisplay(LimitSource.Software, 5000);
                Check.That(bios.Button == (code == "en" ? "Per-Core Limit ≈5033" : "逐核限频 ≈5033") &&
                           app.Button == (code == "en" ? "Per-Core Limit 5000" : "逐核限频 5000"), "localized limit badges " + code);
                foreach (float scale in new[] { .8f, 1f, 1.5f, 2f })
                {
                    using var font = new Font(Theme.FontFamily, 9 * scale);
                    using var panel = new CcdTilePanel(1, 8, -1, -1, new uint[16], new bool[16])
                    {
                        Size = new Size((int)(564 * scale), (int)(178 * scale)), Font = font,
                    };
                    using var image = new Bitmap(panel.Width, panel.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                    foreach (var limit in new[] { bios, app, new LimitDisplay(LimitSource.Dynamic) })
                    {
                        panel.SetLimit(limit);
                        panel.DrawToBitmap(image, panel.ClientRectangle);
                        // The CCD icon uses the same red fill as an active limit. Check the button separately.
                        bool HasColor(Color color, int left, int right) => Enumerable.Range((int)(left * scale), (int)((right - left) * scale))
                            .Any(x => image.GetPixel(x, (int)(12 * scale)).ToArgb() == color.ToArgb());
                        Check.That(HasColor(Theme.AccentSoft, 80, 260) == limit.Highlight && HasColor(Theme.TelemetrySoft, 380, 560) &&
                                   HasColor(Theme.SurfaceAlt, 265, 455), $"CCD badge, temperature and usage {limit.Source} {code} {scale}");
                    }
                }
            }
        }
        finally { L.Init(language); }
    }
}
