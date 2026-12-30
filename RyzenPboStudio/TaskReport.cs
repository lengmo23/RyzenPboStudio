namespace RyzenPboStudio;

/// <summary>How a stress test ended. Values from CoreError on are the failures a test can stop on by itself.</summary>
internal enum TestOutcome { Running, Passed, Stopped, Restarted, CoreError, CoLimit, WriteFailed, LaunchFailed, Error }

internal sealed record CoChange(int Core, int From, int To);

/// <summary>An error found during a test. Cores are SMU slots; empty when y-cruncher crashed without naming one.</summary>
internal sealed record TestEvent(DateTime Time, string Kind, string Test, List<int> LogicalCores, List<int> Cores, List<CoChange> CoChanges);

// Core statistics retain the original baseline across a resume. Events still describe only this run.
internal sealed record CoreIncident(int Round, TestEvent Event);
internal sealed record CoreHistory(DateTime Start, int[] Initial, CoreIncident[] Incidents);
internal sealed record BackoffStep(DateTime Time, string Test, int Round, string Kind, int From, int To);
internal sealed record CoreResult(int? Initial, int? Current, int Errors, DateTime? LastError, List<BackoffStep> Steps)
{
    public int GroupBackoffs => Steps.Count(s => s.Kind is "crash" or "crash_recovery");
    public int Total => Steps.Sum(s => s.To - s.From);
}

internal sealed record CoreReport(CoreHistory History, int?[] Current, int[] Unconfirmed, int[]? ActiveCores, string? Test,
                                  int Round, int Rounds, int Passed, DateTime? End, TestOutcome Outcome)
{
    public bool InScope(int slot) => ActiveCores == null || ActiveCores.Contains(slot);
    public int NamedErrors => History.Incidents.Where(i => i.Event.Kind == "core_error").Sum(i => i.Event.Cores.Count);
    public int Crashes => History.Incidents.Count(i => i.Event.Kind == "crash");

    public CoreResult ForCore(int slot)
    {
        int errors = 0;
        DateTime? last = null;
        var steps = new List<BackoffStep>();
        foreach (var (round, e) in History.Incidents)
        {
            bool named = e.Kind == "core_error" && e.Cores.Contains(slot);
            if (named) { errors++; last = e.Time; }
            if (!named && e.Kind is not ("crash" or "crash_recovery")) continue;
            foreach (var change in e.CoChanges)
                if (change.Core == slot && change.To > change.From)
                    steps.Add(new(e.Time, e.Test, round, e.Kind, change.From, change.To));
        }
        return new(slot < History.Initial.Length ? History.Initial[slot] : null,
                   slot < Current.Length ? Current[slot] : null, errors, last, steps);
    }
}

internal sealed record TestReportData(
    string Id, string Source, TestOutcome Outcome, DateTime StartedAt, DateTime? FinishedAt,
    string? Mode, string? Scope, List<int>? ScopeCores, int? EstimatedSeconds,
    string? CurrentTest, int Round, int Rounds, List<TestEvent> Events, List<int>? Co, string? SupersededBy, List<TestStatsData> Stats,
    object? CoreStats = null);

/// <summary>Progress and result of one stress test, written by the test thread and read from any thread.</summary>
internal sealed partial class TestReport(string source)
{
    private readonly object _lock = new();
    private TestReportData _data = new(ReportId.New("test"), source, TestOutcome.Running, DateTime.Now, null,
                                       null, null, null, null, null, 0, 0, new(), null, null, new());
    private readonly List<TestStats> _stats = new();
    private readonly List<CoreIncident> _incidents = new();
    private DateTime? _start;
    private int[] _initial = [], _unconfirmed = [];
    private int?[] _current = [];
    private int[]? _activeCores;
    private int _changedAt, _passed;

    public void BeginCores(IReadOnlyList<int> co, CoreHistory? history = null)
    {
        lock (_lock)
        {
            _current = co.Select(v => (int?)v).ToArray();
            if (history is { Initial: not null, Incidents: not null } && history.Start != default && history.Initial.Length == co.Count)
            {
                _start = history.Start;
                _initial = history.Initial;
                _incidents.AddRange(history.Incidents.Where(i =>
                    i?.Event is { Cores: not null, CoChanges: not null, Kind: "core_error" or "crash" or "crash_recovery" } e &&
                    e.Time != default && e.Test != null && e.Cores.All(c => c >= 0 && c < co.Count) &&
                    e.CoChanges.All(c => c != null && c.Core >= 0 && c.Core < co.Count)));
            }
            else _initial = co.ToArray();
        }
    }

    public CoreReport CoreSnapshot()
    {
        lock (_lock) return new(new(_start ?? _data.StartedAt, _initial, _incidents.ToArray()),
            _current, _unconfirmed, _activeCores, _data.CurrentTest, _data.Round, _data.Rounds, _passed, _data.FinishedAt, _data.Outcome);
    }

    public bool ConfigurationChanged(IReadOnlyList<int>? co = null)
    {
        lock (_lock)
        {
            if (co != null)
            {
                var values = co.Select(v => (int?)v).ToArray();
                if (_current.SequenceEqual(values)) return false;
                _current = values;
            }
            _changedAt = _data.Round;
            _passed = 0;
            return true;
        }
    }

    public string Id => _data.Id;
    public string Source => _data.Source;

    public TestReportData Snapshot()
    {
        lock (_lock) return _data with { Events = new(_data.Events), Stats = _stats.Select(s => s.Snapshot()).OfType<TestStatsData>().ToList() };
    }

    private void Set(Func<TestReportData, TestReportData> change)
    {
        lock (_lock) _data = change(_data);
    }

    public void SetPlan(string mode, string scope, List<int>? scopeCores, int? estimatedSeconds) =>
        Set(d => d with { Mode = mode, Scope = scope, ScopeCores = scopeCores, EstimatedSeconds = estimatedSeconds });

    public void SetProgress(string test, int round, int rounds)
    {
        lock (_lock)
        {
            _data = _data with { CurrentTest = test, Round = round, Rounds = rounds };
            _passed = Math.Max(0, Math.Min(round - 1, rounds) - _changedAt);
        }
    }

    public void RoundPassed()
    {
        lock (_lock) _passed = Math.Max(0, Math.Min(_data.Round, _data.Rounds) - _changedAt);
    }

    /// <summary>Starts the statistics of a test. A rerun after a CO change starts over, so they describe its last run.</summary>
    public void BeginStats(string test, IReadOnlyList<int>? cores)
    {
        lock (_lock)
        {
            _activeCores = cores?.ToArray();
            _changedAt = _passed = 0;
            _stats.RemoveAll(s => s.Is(test, cores));
            _stats.Add(new TestStats(test, cores));
        }
    }

    public void AddSample(MonitorSnapshot sample)
    {
        lock (_lock)
            if (_data.FinishedAt == null && _stats.Count > 0) _stats[^1].Add(sample);
    }

    public void SetCo(IEnumerable<int> co)
    {
        var copy = co.ToList();
        lock (_lock)
        {
            _current = copy.Select(v => (int?)v).ToArray();
            _data = _data with { Co = copy };
        }
    }

    public void CoUnavailable(IReadOnlyList<int?>? readings = null)
    {
        lock (_lock)
        {
            _current = readings?.ToArray() ?? [];
            _data = _data with { Co = null };
        }
    }

    public void AddEvent(string kind, string test, IEnumerable<int> logicalCores, IEnumerable<int> cores,
                         IReadOnlyList<int>? before = null, IReadOnlyList<int>? after = null,
                         DateTime? time = null, IReadOnlyList<int?>? observed = null)
    {
        var changes = new List<CoChange>();
        var unconfirmed = new List<int>();
        for (int i = 0; before != null && after != null && i < Math.Min(before.Count, after.Count); i++)
        {
            if (before[i] == after[i]) continue;
            if (observed != null && (i >= observed.Count || observed[i] != after[i])) unconfirmed.Add(i);
            else changes.Add(new CoChange(i, before[i], after[i]));
        }
        var entry = new TestEvent(time ?? DateTime.Now, kind, test, logicalCores.ToList(), cores.Distinct().ToList(), changes);
        lock (_lock)
        {
            _data.Events.Add(entry);
            _incidents.Add(new(kind == "crash_recovery" ? 0 : Math.Max(1, _data.Round), entry));
            if (observed != null)
            {
                _unconfirmed = unconfirmed.ToArray();
                if (!_current.SequenceEqual(observed)) ConfigurationChanged();
                _current = observed.ToArray();
            }
            else if (changes.Count != 0) ConfigurationChanged(after);
        }
    }

    /// <summary>Records why the test is about to stop by itself; the first reason stays.</summary>
    public void Fail(TestOutcome reason) => Set(d => d.Outcome == TestOutcome.Running ? d with { Outcome = reason } : d);

    /// <summary>Closes the report; null keeps the recorded failure, or Error when none was recorded.</summary>
    public void Finish(TestOutcome? outcome)
    {
        Set(d => d with
        {
            Outcome = outcome ?? (d.Outcome == TestOutcome.Running ? TestOutcome.Error : d.Outcome),
            FinishedAt = DateTime.Now,
        });
    }

    public void SetSupersededBy(string id) => Set(d => d with { SupersededBy = id });
}

internal enum MeasureOutcome { Running, Done, Stopped, Failed }

/// <summary>One marked point of an HTFmax curve; HtfmaxMhz is null where the CPU offers no cap reading.</summary>
internal sealed record HtfPoint(int TempC, double FreqLimitMhz, double? HtfmaxMhz, bool Onset);

/// <summary>Result of an HTFmax test at the 100 MHz BCLK reference; OnsetC is null when no limit was seen.</summary>
internal sealed record HtfResult(int? OnsetC, double FmaxMhz, double MaxTempC, List<HtfPoint> Points);

/// <summary>Progress and rows of one measurement, written by the measuring thread and read from any thread. Kind is measure
/// (Single Core Boost), align (Voltage Alignment, with the final CO), limit (CCD frequency limit), htfmax (HTFmax test)
/// or pm_table (PM table export).</summary>
internal sealed partial class MeasureReport(string source, string kind)
{
    private readonly object _lock = new();
    private readonly List<ScbRow> _rows = new();
    private MeasureOutcome _outcome = MeasureOutcome.Running;
    private DateTime? _finishedAt;
    private List<int>? _co;

    public string Id { get; } = ReportId.New(kind);
    public string Kind { get; } = kind;
    public string Source { get; } = source;
    public DateTime StartedAt { get; } = DateTime.Now;
    public HtfResult? Htf { get; set; }   // Set before Finish.
    public AlignRef? Align { get; set; }  // Set before Finish.

    public void AddRow(ScbRow row)
    {
        lock (_lock) _rows.Add(row);
    }

    public void SetCo(IEnumerable<int> co)
    {
        lock (_lock) _co = co.ToList();
    }

    public void Finish(MeasureOutcome outcome)
    {
        lock (_lock)
        {
            if (Kind == "align" && outcome != MeasureOutcome.Done) Align = null;
            (_outcome, _finishedAt) = (outcome, DateTime.Now);
        }
    }

    public (MeasureOutcome Outcome, DateTime? FinishedAt, List<ScbRow> Rows, List<int>? Co) Snapshot()
    {
        lock (_lock) return (_outcome, _finishedAt, new(_rows), _co);
    }
}

internal static class ReportId
{
    private static int _count;

    /// <summary>The time keeps an ID from before a restart from naming a later run.</summary>
    public static string New(string kind) => $"{kind}-{DateTime.Now:yyyyMMdd-HHmmss}-{Interlocked.Increment(ref _count)}";
}
