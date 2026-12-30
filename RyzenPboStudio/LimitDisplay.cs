namespace RyzenPboStudio;

internal enum LimitSource { None, Software, Board, Power, Laptop, External, Dynamic, Unavailable }

// MHz alone never grants ownership. Only a matching software profile can light up the button.
internal readonly record struct LimitDisplay(LimitSource Source, int MHz = 0, bool Estimated = false,
                                             string Detail = "", bool Saved = false)
{
    public bool Highlight => Source == LimitSource.Software;
    public string Clock => (Estimated ? "≈" : "") + MHz;
    public string Button => Source == LimitSource.Dynamic ? L.T("Per-Core Limit dynamic")
        : MHz > 0 ? L.F("Per-Core Limit {0}", Clock)
        : Highlight ? L.T("Per-Core Limit on") : L.T("Per-Core Limit");

    public string Status => Source switch
    {
        LimitSource.Software => L.T("Software limit active"),
        LimitSource.Board => L.T("Possible motherboard BIOS limit"),
        LimitSource.Power => L.T("Possible power policy limit"),
        LimitSource.Laptop => L.T("Possible platform default limit"),
        LimitSource.External => L.T("External limit detected"),
        LimitSource.Dynamic => L.T("MaxPerf is changing"),
        LimitSource.Unavailable => L.T("CPPC reading unavailable"),
        _ => Saved ? L.T("Saved limit inactive") : L.T("No limit in effect"),
    };

    public Color Dot => Source switch
    {
        LimitSource.Software => Theme.Success,
        LimitSource.Board or LimitSource.Power or LimitSource.Laptop => Theme.Telemetry,
        LimitSource.Dynamic => Theme.Warn,
        _ => Theme.TextLo,
    };
}

internal sealed record LimitReading(int[] Requests, int[] LimitedSlots, CppcLimit.Entry? Active = null,
                                    bool Saved = false, int[]? CoreValues = null)
{
    // Only use the already BCLK-corrected CORE_FREQ of capped slots. A sleeping core can retain
    // an old clock. Accept a busy core or a coherent boosted plateau across several active cores.
    public int Peak(Func<int, double> clock, Func<int, double> load, double baseMHz)
    {
        double lo = double.MaxValue, hi = 0, peak = 0;
        int awake = 0;
        foreach (int slot in LimitedSlots)
        {
            double f = clock(slot), usage = load(slot);
            if (f is not (>= 200 and <= 10000) || !(usage > 0)) continue;
            if (usage >= 50) peak = Math.Max(peak, f);
            lo = Math.Min(lo, f);
            hi = Math.Max(hi, f);
            awake++;
        }
        if (awake >= 2 && baseMHz > 0 && lo >= baseMHz && hi - lo <= 25) peak = hi;
        return (int)Math.Round(peak);
    }
}

/// <summary>Read-only, per-CCD observations shared by the monitor and the limit dialog.</summary>
internal sealed class LimitTracker
{
    private LimitReading? _last;
    private (int MHz, int Percent) _plan;
    private readonly Queue<int> _clocks = new();
    private int _changes, _steady;
    public LimitDisplay Display { get; private set; }
    public bool Unrestricted => _last is { LimitedSlots.Length: 0 } && _changes < 2;

    // A null peak is a UI refresh, not another independent observation.
    public void Observe(LimitReading? reading, (int MHz, int Percent) plan, bool laptop, bool isolatedAsus, int? peak)
    {
        var previous = _last;
        _last = reading;
        bool reset = previous == null || reading == null || _plan != plan ||
                     previous.Active?.AppliedUtc != reading.Active?.AppliedUtc ||
                     (previous.Active == null) != (reading.Active == null);
        _plan = plan;
        bool changed = !reset && (!previous!.Requests.SequenceEqual(reading!.Requests)
            || !previous.LimitedSlots.SequenceEqual(reading.LimitedSlots));
        if (reset || changed)
        {
            _clocks.Clear();
            _steady = 0;
            _changes = reset ? 0 : _changes + 1;
        }
        else if (peak != null && ++_steady >= 2) _changes = 0;

        if (reading == null)
        {
            Display = new(LimitSource.Unavailable);
            return;
        }
        // An idle sample carries no new clock information. Keep an established estimate only
        // while the request is unchanged. Missing telemetry invalidates the whole window.
        if (peak < 0 || (peak == 0 && _clocks.Count < 3)) _clocks.Clear();
        if (peak is > 0)
        {
            _clocks.Enqueue(peak.Value);
            if (_clocks.Count > 3) _clocks.Dequeue();
        }
        int estimate = _clocks.Count == 3 && _clocks.Max() - _clocks.Min() <= 25
            ? _clocks.Order().ElementAt(1) : 0;
        if (reading.Active is { } active)
        {
            int target = active.TargetMHz > 0 ? active.TargetMHz : estimate;
            bool measured = active.MeasuredMHz || active.CoreMHz != null || active.TargetMHz == 0;
            string detail = target <= 0 ? L.F("{0} threads verified", active.Applied.Count)
                : measured ? L.F("Measured ≈{0} MHz · {1} threads verified", target, active.Applied.Count)
                : L.F("Target {0} MHz · {1} threads verified", target, active.Applied.Count);
            if (active.Before is { Count: > 0 } before)
            {
                int lo = before.Values.Min(), hi = before.Values.Max();
                detail += Environment.NewLine + L.F("Previous MaxPerf {0}", lo == hi ? $"{lo}" : $"{lo}–{hi}");
            }
            Display = new(LimitSource.Software, target, measured, detail, true);
            return;
        }
        if (_changes >= 2)
        {
            Display = new(LimitSource.Dynamic, Detail: L.T("No stable frequency limit"), Saved: reading.Saved);
            return;
        }
        if (reading.LimitedSlots.Length == 0 && plan.MHz <= 0)
        {
            Display = new(LimitSource.None, Saved: reading.Saved);
            return;
        }

        // A configured plan maximum may coexist with a tighter per-core restriction.
        bool planMatches = plan.MHz > 0 && (estimate == 0 || Math.Abs(estimate - plan.MHz) <= 50);
        bool uniform = reading.Requests.All(p => p == reading.Requests[0]);
        var source = planMatches || plan.Percent > 0 ? LimitSource.Power
            : laptop && uniform && _steady >= 2 ? LimitSource.Laptop
            : !laptop && isolatedAsus && uniform && _steady >= 2 ? LimitSource.Board
            : LimitSource.External;
        int mhz = planMatches ? plan.MHz : estimate;
        string reason = planMatches ? L.F("Power plan maximum {0} MHz", mhz)
            : mhz > 0 ? L.F("Estimated ceiling ≈{0} MHz", mhz)
            : plan.Percent > 0 ? L.F("Maximum processor state {0}%", plan.Percent)
            : L.T("Frequency limit not confirmed");
        if (reading.Saved) reason = L.T("Saved limit inactive") + " · " + reason;
        Display = new(source, mhz, !planMatches && mhz > 0, reason, reading.Saved);
    }
}
