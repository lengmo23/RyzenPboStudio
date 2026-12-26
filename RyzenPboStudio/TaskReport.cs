namespace RyzenPboStudio;

/// <summary>How a stress test ended. Values from CoreError on are the failures a test can stop on by itself.</summary>
internal enum TestOutcome { Running, Passed, Stopped, Restarted, CoreError, CoLimit, WriteFailed, LaunchFailed, Error }

internal sealed record CoChange(int Core, int From, int To);

/// <summary>An error found during a test. Cores are SMU slots; empty when y-cruncher crashed without naming one.</summary>
internal sealed record TestEvent(DateTime Time, string Kind, string Test, List<int> LogicalCores, List<int> Cores, List<CoChange> CoChanges);

internal sealed record TestReportData(
    string Id, string Source, TestOutcome Outcome, DateTime StartedAt, DateTime? FinishedAt,
    string? Mode, string? Scope, List<int>? ScopeCores, int? EstimatedSeconds,
    string? CurrentTest, int Round, int Rounds, List<TestEvent> Events, List<int>? Co, string? SupersededBy, List<TestStatsData> Stats);

/// <summary>Progress and result of one stress test, written by the test thread and read from any thread.</summary>
internal sealed class TestReport(string source)
{
    private readonly object _lock = new();
    private TestReportData _data = new(ReportId.New("test"), source, TestOutcome.Running, DateTime.Now, null,
                                       null, null, null, null, null, 0, 0, new(), null, null, new());
    private readonly List<TestStats> _stats = new();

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

    public void SetProgress(string test, int round, int rounds) =>
        Set(d => d with { CurrentTest = test, Round = round, Rounds = rounds });

    /// <summary>Starts the statistics of a test. A rerun after a CO change starts over, so they describe its last run.</summary>
    public void BeginStats(string test, IReadOnlyList<int>? cores)
    {
        lock (_lock)
        {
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
        Set(d => d with { Co = copy });
    }

    public void AddEvent(string kind, string test, IEnumerable<int> logicalCores, IEnumerable<int> cores,
                         IReadOnlyList<int>? before = null, IReadOnlyList<int>? after = null)
    {
        var changes = new List<CoChange>();
        for (int i = 0; before != null && after != null && i < Math.Min(before.Count, after.Count); i++)
            if (before[i] != after[i]) changes.Add(new CoChange(i, before[i], after[i]));
        var entry = new TestEvent(DateTime.Now, kind, test, logicalCores.ToList(), cores.ToList(), changes);
        lock (_lock) _data.Events.Add(entry);
    }

    /// <summary>Records why the test is about to stop by itself; the first reason stays.</summary>
    public void Fail(TestOutcome reason) => Set(d => d.Outcome == TestOutcome.Running ? d with { Outcome = reason } : d);

    /// <summary>Closes the report; null keeps the recorded failure, or Error when none was recorded.</summary>
    public void Finish(TestOutcome? outcome) => Set(d => d with
    {
        Outcome = outcome ?? (d.Outcome == TestOutcome.Running ? TestOutcome.Error : d.Outcome),
        FinishedAt = DateTime.Now,
    });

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
internal sealed class MeasureReport(string source, string kind)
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
        lock (_lock) (_outcome, _finishedAt) = (outcome, DateTime.Now);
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
