using CodeName = ZenStates.Core.Cpu.CodeName;

namespace RyzenPboStudio;

internal static class AlignmentTests
{
    public static void Run()
    {
        CoLimits();
        HardwareSelection();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        int writes = 0;
        Check.That(!VoltageAlign.ApplyStart(cancelled.Token, () => { writes++; return true; }) && writes == 0,
                   "stop during initialization prevents the first CO write");
        Check.That(VoltageAlign.ApplyStart(CancellationToken.None, () => { writes++; return true; }) && writes == 1,
                   "normal alignment applies its initial CO once");
        Check.That(VoltageAlign.BaselineCo(-20) == 0 && VoltageAlign.BaselineCo(0) == 0 && VoltageAlign.BaselineCo(10) == 10,
                   "a negative start is compared with CO 0; a positive start never drops to CO 0");
        Check.That(VoltageAlign.ResultColumns(-20)[3].Header == "default" && VoltageAlign.ResultColumns(10)[3].Header == "all +10",
                   "the before columns name the CO they were measured at");
        var cleanRow = new ScbRow(0, 0, 0, 5600, 5500, 1.2, 1.2, 1.2, 50, 10, 100, 0, 0, 20, true);
        var rows = new Dictionary<int, ScbRow>
        {
            [0] = cleanRow with { Errors = 1, Freq = 5900, CoreVid = 1.21 },
            [1] = cleanRow with { Slot = 1, Freq = 5700, CoreVid = 1.25 },
            [2] = cleanRow with { Slot = 2 },
        };
        double slope = FvAnalysis.Slope(rows.Values.ToList(), out bool fallback);
        Check.That(!fallback && Math.Abs(slope - .0005) < 1e-10, "error sample does not influence the F/V slope");
        Check.That(VoltageAlign.PickTarget([200, 190, 180], [0, 1, 2], rows, slope) == 1, "choose the best usable CPPC core");
        Check.That(VoltageAlign.PickTarget([200], [0], rows, slope) == -1, "no error core as reference");
        Check.That(!VoltageAlign.HasReference(1, rows, [1]) && !VoltageAlign.HasReference(0, rows, []),
                   "a later failed reference cannot steer the next CCD pass");
        var changed = cleanRow with { MeasuredCo = -10 };
        Check.That(VoltageAlign.MatchingSample(changed, -14) == null && VoltageAlign.MatchingSample(changed, -10) == changed,
                   "cancel after a write never pairs previous measurements with the new offset");
        var row = new AlignmentRow(ResultCore.Layout([0], 1, [200])[0], -20, false, false, cleanRow, cleanRow, 20, 2, "");
        Check.That((row with { Stopped = true }).Abnormal && (row with { AfterMv = 9 }).Abnormal && (row with { AfterMv = -9 }).Abnormal &&
                   (row with { After = cleanRow with { Errors = 1 } }).Abnormal, "faults are marked as abnormal");
        Check.That(!row.Abnormal && !(row with { AfterMv = -9, LowOk = true }).Abnormal && !(row with { After = null }).Abnormal &&
                   !(row with { Reference = true }).Abnormal, "aligned, intentionally low, unmeasured and reference cores are not");
        int[] slotOs = [0, 1, 2, -1, -1, 3, 4, 5, 6, 7, -1, -1, 8, 9, 10, 11];
        uint[] cppc = [170, 174, 162, 166, 154, 158, 150, 154, 133, 141, 146, 178];
        Check.That(MonitorView.CppcBySlot(slotOs, cppc) is
                   [170, 174, 162, 0, 0, 166, 154, 158, 150, 154, 0, 0, 133, 141, 146, 178],
                   "5900X Event 55 scores skip disabled slots on both CCDs");
        Check.That(MonitorView.CppcBySlot([0, 1, 2], [170, 0, 162]) is [170, 0, 162],
                   "a missing Event 55 score leaves later cores in place");
        Check.That(SingleCoreBoost.RankLabel(1) == "#1" && SingleCoreBoost.RankLabel(2) == "#1",
                   "gold and silver keep the shared #1 label");
        var clean = Search([], -1, (_, _, _) => false);
        Check.That(clean.Writes.Select(w => w[0]).SequenceEqual([-14, -18, -22, -12, -20]),
                   "Fmax still gets three coarse rounds, fine probing and back-off");

        var prior = Search([3], 3, (_, _, _) => false);
        Check.That(prior.Writes.All(w => w[3] == -10) && prior.Writes.Last()[0] == -20,
                   "voltage error protects a lagging non-probe core during CCD and per-core shifts");

        var coarse = Search([], 0, (s, co, _) => s == 0 && co == -22);
        Check.That(coarse.Realign?.SetEquals([0]) == true && coarse.Writes.Last()[1] == -16
                   && coarse.Writes.Skip(3).All(w => w[0] == -10),
                   "coarse probe error backs off and stays protected through fine probing and realignment");

        var fine = Search([], 0, (s, co, _) => s == 0 && co == -12);
        Check.That(fine.Realign?.SetEquals([0]) == true && fine.Writes.Last()[0] == -10,
                   "fine probe error cannot re-enter per-core lowering");

        var stopped = new HashSet<int>();
        var final = Search(stopped, 3, (s, _, count) => s == 3 && count == 4);
        Check.That(final.Realign == null && stopped.SetEquals([3]) && final.Writes.Last().All(co => co == -10),
                   "full CCD recheck records the failing core and restores the starting offsets");

        var individual = Search([], 3, (s, co, count) => s == 3 && count == 1 && co == -24);
        Check.That(individual.Realign?.SetEquals([3]) == true && individual.Writes.Last()[3] == -20,
                   "per-core error undoes both pending steps before voltage realignment");
    }

    private static void HardwareSelection()
    {
        var medals = new Dictionary<int, int> { [0] = 1, [3] = 2, [13] = 1, [12] = 2 };
        uint[] cppc = [220, 230, 215, 210, 0, 0, 0, 0, 221, 219, 0, 0, 210, 215];
        ScbRow Row(int slot, double mhz, double v) =>
            new(slot, slot, slot / 8, mhz, mhz, v, v, v, 50, 10, 100, slot, 0, 20, true);
        var rows = new Dictionary<int, ScbRow>
        {
            [0] = Row(0, 5700, 1.250), [3] = Row(3, 5600, 1.197), [1] = Row(1, 5800, 1.180), [2] = Row(2, 5790, 1.19),
            [13] = Row(13, 5600, 1.230), [12] = Row(12, 5500, 1.195), [8] = Row(8, 5740, 1.15), [9] = Row(9, 5730, 1.14),
        };
        var ccds = new Dictionary<int, List<int>> { [0] = [0, 1, 2, 3], [1] = [8, 9, 12, 13] };
        int Target(int ccd) => VoltageAlign.PickTarget(cppc, ccds[ccd], rows, 0.0005, medals);
        Check.That(Target(0) == 3, "silver wins by 3 mV at equal frequency despite a faster gold and lower-voltage non-medal core");
        Check.That(Target(1) == 13, "second CCD gold wins after frequency correction despite higher raw VID");
        Check.That(VoltageAlign.PickTarget(cppc, ccds[0], rows, 0.0005) == 1, "missing hardware order keeps the CPPC target");
        Check.That(VoltageAlign.PickTarget([220, 210, 210, 220], ccds[0], rows, 0.0005) == 0,
                   "CPPC fallback retains its 5 mV tie rule");
        Check.That(VoltageAlign.PickTarget(new uint[4], ccds[0], rows, 0.0005) == 1 &&
                   VoltageAlign.PickTarget(new uint[4], ccds[0], rows, 0.0005, medals) == 3,
                   "all valid cores compete only when neither hardware nor CPPC can rank them");

        void CheckProbes(IReadOnlyDictionary<int, int>? hardware, HashSet<int> stopped, int[][] expected)
        {
            var measured = new List<int[]>();
            var probe = new VoltageAlign.FrequencyProbe(6000, s => ccds[s / 8].OrderByDescending(i => cppc[i]).ToList().IndexOf(s) + 1,
                stopped, (slots, _) => { measured.Add(slots.ToArray()); return []; },
                (_, _) => throw new InvalidOperationException("no writes for invalid probe measurements"), hardware);
            VoltageAlign.ProbeFrequencyPlatforms(probe, ccds, Enumerable.Repeat(-10, 16).ToList(), new(rows), -50,
                CancellationToken.None, [], [], _ => true);
            Check.That(measured.Count == expected.Length && measured.Zip(expected).All(p => p.First.SequenceEqual(p.Second)),
                       $"frequency probe slots, hardware={hardware != null}, stopped={stopped.Count}");
        }
        CheckProbes(medals, [], [[0, 3, 1], [13, 12, 8]]);
        CheckProbes(medals, [0, 12], [[3, 1, 2], [13, 8, 9]]);
        CheckProbes(null, [], [[1, 0, 2], [8, 9, 13]]);
        rows[3] = rows[3] with { Freq = 5700, CoreVid = 1.250 };
        Check.That(Target(0) == 0, "equal voltage and frequency favor the gold core");
        rows[3] = rows[3] with { Errors = 1 };
        Check.That(Target(0) == 0, "one valid hardware leader remains the reference");
        rows[0] = rows[0] with { Valid = false };
        Check.That(Target(0) == -1 && Target(1) == 13, "two unusable leaders skip just their CCD without substituting a CPPC core");
    }

    private static void CoLimits()
    {
        foreach (var cpu in new[] { CodeName.Vermeer, CodeName.Cezanne, CodeName.Rembrandt, CodeName.Chagall, CodeName.Milan })
            Check.That(new long?[] { null, 0, 10, 30, 50, 60 }.All(max => VoltageAlign.GenerationCoMin(cpu, max) == -30),
                       $"{cpu} keeps the fixed CO minimum");
        foreach (var cpu in new[] { CodeName.Raphael, CodeName.GraniteRidge, CodeName.Phoenix, CodeName.KrackanPoint, CodeName.StrixPoint, CodeName.StrixHalo })
            foreach (var (max, expected) in new (long?, int)[] { (30, -30), (50, -50), (60, -50), (0, -50), (null, -50), (1, -1), (-1, -50) })
                Check.That(VoltageAlign.GenerationCoMin(cpu, max) == expected, $"{cpu} CO minimum with BIOS Max {max}");

        using var cell = new NumericUpDown { Minimum = -50, Maximum = Config.CoMax, Value = -42 };
        using var other = new NumericUpDown { Minimum = -50, Maximum = Config.CoMax, Value = 5 };
        MainForm.SetCoMinimum(cell, -30);
        MainForm.SetCoMinimum(other, -30);
        Check.That(cell.Value == -42 && cell.Minimum == -42 && other.Value == 5 && other.Minimum == -30 && other.Maximum == 30,
                   "a late CO range preserves edits and only widens the affected cell");
        MainForm.SetCoReading(other, -40);
        Check.That(other.Value == -40 && other.Minimum == -40 && RyzenSmu.DecodeMargin(0xFFD8) == -40,
                   "a CO below the editor minimum is shown as read");
        cell.Minimum = -42;
        other.Minimum = -40;
        Check.That(MainForm.LoadCoValues([cell, other], [-48, -41], -30) && cell.Value == -30 && other.Value == -30,
                   "saved CO values use the CPU limit even in widened cells");
        Check.That(!MainForm.LoadCoValues([cell, other], [-25, 30], -30) && cell.Value == -25 && other.Value == 30,
                   "valid saved CO values do not trigger a warning");
    }

    private static (List<int[]> Writes, HashSet<int>? Realign) Search(HashSet<int> stopped, int lagging,
                                                                  Func<int, int, int, bool> error)
    {
        List<int> offsets = [-10, -10, -10, -10];
        var writes = new List<int[]>();
        HashSet<int>? realign = null;
        var ccds = new Dictionary<int, List<int>> { [0] = [0, 1, 2, 3] };
        ScbRow Row(int s, int count) => new(s, s, 0, s == lagging ? 5200 : 5300, 5200, 1.2, 1.2, 1.2,
            50, 10, 100, s, error(s, offsets[s], count) ? 1 : 0, 20, true);
        var latest = ccds[0].ToDictionary(s => s, s => Row(s, 0));
        var probe = new VoltageAlign.FrequencyProbe(5300, s => s + 1, stopped,
            (cores, _) => cores.ToDictionary(s => s, s => Row(s, cores.Count)),
            (next, _) => { writes.Add(next.ToArray()); return true; });
        bool ok = VoltageAlign.ProbeFrequencyPlatforms(probe, ccds, offsets, latest, -50, CancellationToken.None,
            [], [], _ => { realign = new(stopped); return true; });
        Check.That(ok, "simulated frequency search completes");
        return (writes, realign);
    }
}
