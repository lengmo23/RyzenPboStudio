using RyzenPboStudio.CurveShaper;

namespace RyzenPboStudio;

internal sealed partial class MainForm
{
    private StudioPluginWindows _plugins = null!;
    private readonly CoverageStore _coverage = new();
    private string? _coverageCpu;
    private volatile bool _recordExternal;

    private void InitAnalysisPlugins()
    {
        _plugins = new StudioPluginWindows(this, _sideRail.Plugins, _coverage, () => new EmbeddedSource(this), CoverageSource);
        _coverage.CaptureChanged += OnCaptureChanged;
        FormClosed += (_, _) => _coverage.CaptureChanged -= OnCaptureChanged;
    }

    private void OnCaptureChanged()
    {
        _recordExternal = _coverage.Current is { Manual: true };
        SyncMonitorPolling();
    }

    private void ShowCurveAnalyzer() => _plugins.OpenAnalyzer();

    private string CoverageCpu => _coverageCpu ??= SystemInfo.GetCpuName() ?? "AMD Ryzen";
    private static bool Stale(MonitorSnapshot snap) =>
        (DateTime.Now - snap.Time).TotalMilliseconds > 3000 + 3 * AppSettings.Current.MonitorIntervalMs;

    private (string? Cpu, string Status) CoverageSource()
    {
        if (_monitorView?.Latest is not { } snap) return (null, "等待监控数据");
        return (CoverageCpu, Stale(snap) ? "采样已过期" :
            _testActive && !_coverage.Busy ? "正在准备压测" : "实时采样");
    }

    // Called from MonitorView's polling thread. Take the test scope with the sample,
    // not later when a different CCD or workload may have started.
    private void RecordStressCoverage(MonitorSnapshot snap)
    {
        var report = _testReport;
        var stage = report?.ActiveCoverageStage();
        if (stage == null && !_recordExternal) return;
        Ui(() =>
        {
            if (stage != null && (!_testActive || report != _testReport)) return;
            if (stage == null && (_testActive || !_recordExternal)) return;
            _coverage.Observe(CoverageCpu, ToSensors(snap, Stale(snap)) with { Stress = stage });
        });
    }

    internal static Sensors ToSensors(MonitorSnapshot snap, bool stale)
    {
        var rows = snap.Cores.Select(c =>
        {
            var ccd = snap.CcdTempC.ElementAtOrDefault(c.Ccd);
            return new Reading(c.Core, c.Ccd, c.FreqMhz, c.EffFreqMhz, c.CoreVid,
                ccd ?? snap.TctlC, ccd.HasValue ? "CCD" : "Tctl", c.ReferenceMHz, c.CandidateTempC, c.LoadPercent);
        }).ToArray();
        return new Sensors(snap.Time, stale, snap.BclkMhz, rows);
    }

    // This adapter does not open a second driver or enable the external control pipe.
    private sealed class EmbeddedSource(MainForm host) : ICurveSource
    {
        public string Hint => "请保持主窗口可见，等待新的监控采样";
        public void Disconnect() { }
        public void Dispose() { }

        public Task<CurveTuning> ReadTuningAsync(CancellationToken token)
        {
            int n = host._coSlotCount;
            return Task.Run(() =>
            {
                var offsets = RyzenSmu.TryReadOffsets(n);
                bool supported = RyzenSmu.IsCurveShaperSupported();
                int[]? grid = null;
                if (supported)
                {
                    var values = RyzenSmu.ReadCurveShaper(out bool ok);
                    if (ok) grid = values.Cast<int>().ToArray();
                }
                return new CurveTuning(SystemInfo.GetCpuName() ?? "AMD Ryzen",
                    Enumerable.Range(0, offsets.Count).ToDictionary(i => i, i => offsets[i]),
                    grid, supported, DateTime.Now);
            }, token);
        }

        public Task<Sensors> ReadSensorsAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var snap = host._monitorView?.Latest ?? throw new InvalidDataException("等待监控数据");
            return Task.FromResult(ToSensors(snap, Stale(snap)));
        }
    }
}

// Both entry points share the same two windows. Coverage uses the host's monitor
// and never needs to create the analyzer or open another hardware connection.
internal sealed class StudioPluginWindows
{
    private readonly Form _owner;
    private readonly Func<ICurveSource> _source;
    private readonly Func<(string? Cpu, string Status)> _status;
    private readonly CoverageStore _store;
    private AnalyzerForm? _analyzer;
    private CoverageForm? _coverage;

    internal StudioPluginWindows(Form owner, StudioPluginBar bar, CoverageStore store, Func<ICurveSource> source,
        Func<(string? Cpu, string Status)> status)
    {
        _owner = owner;
        _store = store;
        _source = source;
        _status = status;
        bar.Analyze.Click += (_, _) => OpenAnalyzer();
        bar.Coverage.Click += (_, _) => OpenCoverage();
        void UpdateRecording() => bar.SetRecording(store.Busy);
        store.CaptureChanged += UpdateRecording;
        bar.Disposed += (_, _) => store.CaptureChanged -= UpdateRecording;
        UpdateRecording();
    }

    internal void OpenAnalyzer() => Open(ref _analyzer, () =>
        new AnalyzerForm(_source(), false, new AnalyzerHost(_store, OpenCoverage)));

    private void OpenCoverage() => Open(ref _coverage, () => new CoverageForm(_store, _status, true));

    private void Open<T>(ref T? window, Func<T> create) where T : Form
    {
        if (window is not { IsDisposed: false })
        {
            window = create();
            window.Icon = _owner.Icon;
            window.ShowInTaskbar = _owner.ShowInTaskbar;
            window.StartPosition = FormStartPosition.Manual;
            var area = Screen.FromControl(_owner).WorkingArea;
            var position = new Point(_owner.Left + (_owner.Width - window.Width) / 2,
                _owner.Top + (_owner.Height - window.Height) / 2);
            if (_owner.Bounds.IntersectsWith(area))
            {
                position.X = Math.Clamp(position.X, area.Left, Math.Max(area.Left, area.Right - window.Width));
                position.Y = Math.Clamp(position.Y, area.Top, Math.Max(area.Top, area.Bottom - window.Height));
            }
            window.Location = position;
            window.Show(_owner);
        }
        if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.Activate();
    }
}

internal sealed partial class TestReport
{
    internal StressStage? ActiveCoverageStage()
    {
        lock (_lock)
            return _data.Outcome == TestOutcome.Running && !string.IsNullOrWhiteSpace(_data.CurrentTest)
                ? CoverageStage() : null;
    }

    internal StressStage CoverageStage()
    {
        lock (_lock)
            return new StressStage(_data.Id, _data.CurrentTest ?? "", _data.StartedAt,
                System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(_data.Outcome.ToString()),
                _activeCores, _data.Events.Count, _data.FinishedAt);
    }
}
