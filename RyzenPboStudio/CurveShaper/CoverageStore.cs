using System.Text.Json;

namespace RyzenPboStudio.CurveShaper;

// UI-thread owned. Studio's poll thread only posts an immutable sample and its test scope.
// Each run has its own atomic checkpoint, so an interrupted stress test still leaves a map.
internal sealed class CoverageStore : IDisposable
{
    internal static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RyzenPboStudio", "CurveShaper", "Coverage");
    private readonly string? _folder;
    private readonly List<CoverageRun> _runs = [];
    private readonly HashSet<CoverageRun> _dirty = [];
    private bool _loaded;
    private DateTime _checkpoint;
    private FileStream? _lease;
    private string? _following;
    private long _nextCheck;
    internal CoverageRun? Current { get; private set; }
    internal bool Following => _following != null;
    internal bool Busy => Current != null || Following;
    internal event Action? CaptureChanged;
    internal int Revision { get; private set; }
    internal string? Error { get; private set; }
    internal int Skipped { get; private set; }
    internal IReadOnlyList<CoverageRun> Runs
    {
        get
        {
            if (!_loaded) Reload();
            return _runs;
        }
    }
    internal CoverageStore() : this(Folder) { }
    internal CoverageStore(string? folder) => _folder = folder;

    private static bool DataError(Exception ex) => ex is IOException or UnauthorizedAccessException
        or JsonException or NotSupportedException or ArgumentException or System.Security.SecurityException;

    internal void Reload()
    {
        _loaded = true;
        if (_folder == null) return;
        try
        {
            Skipped = 0;
            _runs.RemoveAll(r => r != Current && !_dirty.Contains(r));
            var known = _runs.Select(r => r.Id).ToHashSet();
            if (Directory.Exists(_folder))
            foreach (var path in Directory.EnumerateFiles(_folder, "*.json"))
            {
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var id) || known.Contains(id)) continue;
                try
                {
                    if (new FileInfo(path).Length > 64 * 1024 * 1024) { Skipped++; continue; }
                    using var data = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                    var run = JsonSerializer.Deserialize<CoverageRun>(data);
                    if (run == null || run.Id != id || !run.Valid) { Skipped++; continue; }
                    if (run.Outcome == "running" && (_following == null || run.Report != _following))
                        run.Outcome = "unknown";
                    _runs.Add(run);
                }
                catch (Exception e) when (DataError(e)) { Skipped++; }
            }
            _runs.Sort((a, b) => b.Started.CompareTo(a.Started));
            Revision++;
        }
        catch (Exception e) when (DataError(e)) { Error = "历史记录读取失败 · " + e.Message; }
    }

    private void Save(CoverageRun run)
    {
        if (_folder == null || run.Bins.Count == 0) return;
        string path = Path.Combine(_folder, run.Id.ToString("N") + ".json");
        try
        {
            Directory.CreateDirectory(_folder);
            if (run.Manual && run.Outcome == "running" && _lease == null)
                _lease = OpenLease(run.Started, run.Id);
            using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(stream, run);
            File.Move(path + ".tmp", path, true);
            _dirty.Remove(run);
            if (_dirty.Count == 0) Error = null;
        }
        catch (Exception e) when (DataError(e))
        {
            _dirty.Add(run);
            Error = "未能保存历史，请先导出 CSV · " + e.Message;
        }
    }

    private string LeasePath(DateTime start, Guid? manualId) => Path.Combine(_folder!, manualId is Guid id
        ? $"manual-{id:N}.lock" : $"test-{start.ToUniversalTime().Ticks}.lock");

    private FileStream OpenLease(DateTime start, Guid? manualId = null) =>
        new(LeasePath(start, manualId), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
            1, FileOptions.DeleteOnClose);

    // The standalone and embedded builds can see the same Studio test. Do not
    // double its sample counts if both are running on the same desktop.
    private bool Acquire(StressStage stage)
    {
        if (_folder == null) return true;
        if (_following == stage.Id && Environment.TickCount64 < _nextCheck) return false;
        try
        {
            Directory.CreateDirectory(_folder);
            _lease = OpenLease(stage.Start);
            _following = null;
        }
        catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
        {
            bool changed = _following != stage.Id;
            _following = stage.Id;
            _nextCheck = Environment.TickCount64 + 5000;
            if (_loaded) Reload();
            if (changed) CaptureChanged?.Invoke();
            return false;
        }
        catch (Exception e) when (DataError(e)) { Error = "本地存储不可用 · " + e.Message; }
        return true; // A read-only profile can still view the measurements in memory.
    }

    internal void StartManual(string cpu, string name, DateTime start)
    {
        if (Busy || string.IsNullOrWhiteSpace(cpu) || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 60) return;
        Current = new CoverageRun { Cpu = cpu, Name = name.Trim(), Source = "外部", Started = start };
        Revision++;
        CaptureChanged?.Invoke();
    }

    internal void Stop(string outcome = "unknown", DateTime? end = null)
    {
        bool wasBusy = Busy;
        if (Current is { } run)
        {
            run.Outcome = outcome == "unknown" && run.Manual ? "manual" : outcome;
            run.Ended = end ?? DateTime.Now;
            if (run.Ended < run.Started) run.Ended = run.Started;
            Save(run);
            Current = null;
            Revision++;
        }
        _lease?.Dispose();
        _lease = null;
        if (_following != null)
        {
            _following = null;
            if (_loaded) Reload();
        }
        _checkpoint = default;
        if (wasBusy) CaptureChanged?.Invoke();
    }

    internal void Finish(StressStage stage)
    {
        if (Current is { Report: not null } run && run.Report == stage.Id)
        {
            run.Events = stage.Events;
            Stop(stage.Running ? "unknown" : stage.Outcome, stage.End);
        }
        else if (_following == stage.Id) Stop();
    }

    internal void Observe(string cpu, Sensors sensors)
    {
        var stage = sensors.Stress;
        if (stage != null && !stage.Running) Finish(stage);
        if (Current is { Report: not null } old && old.Report != stage?.Id ||
            _following != null && _following != stage?.Id) Stop();
        if (stage is { Running: true } && Current is { Manual: true }) Stop();
        if (sensors.Stale || sensors.Time == default || string.IsNullOrWhiteSpace(cpu)) return;
        if (Current != null && Current.Cpu != cpu) Stop();
        if (stage is { Running: true })
        {
            if (stage.Start == default || sensors.Time < stage.Start || string.IsNullOrWhiteSpace(stage.Workload) ||
                stage.Cores is { Length: 0 }) return;
            if (Current == null)
            {
                if (!Acquire(stage)) return;
                Current = new CoverageRun
                {
                    Cpu = cpu, Report = stage.Id, Name = stage.Workload, Source = "Studio", Started = stage.Start
                };
                Revision++;
                CaptureChanged?.Invoke();
            }
            Current.Events = stage.Events;
        }
        else if (Current is not { Manual: true }) return;
        var active = Current;
        bool added = false;
        foreach (var c in sensors.Cores)
        {
            if (!active.Manual && stage!.Cores != null && !stage.Cores.Contains(c.Core)) continue;
            added |= active.Add(sensors.Time, active.Manual ? active.Name : stage!.Workload, active.Events, c.Core, c.Ccd,
                c.ActualMHz, c.RawMHz ?? CurveModel.Reference(c.ActualMHz, sensors.Bclk), c.Temperature, c.Sensor, c.Load);
        }
        if (!added) return;
        if (_checkpoint == default) _runs.Insert(0, active);
        if ((sensors.Time - _checkpoint).TotalSeconds >= 5)
        {
            Save(active);
            _checkpoint = sensors.Time;
        }
        Revision++;
    }

    internal bool Import(CoverageRun run)
    {
        if (!run.Valid || run.Source != "导入") throw new InvalidDataException("没有有效的压测采样");
        if (Runs.Any(r => r.Id == run.Id || r.Source == "导入" && r.Cpu == run.Cpu &&
            r.Started == run.Started && r.Ended == run.Ended && r.Bins.Sum(b => b.Count) == run.Bins.Sum(b => b.Count))) return false;
        _runs.Add(run);
        _runs.Sort((a, b) => b.Started.CompareTo(a.Started));
        Save(run);
        Revision++;
        return true;
    }

    // A modal confirmation still pumps monitor callbacks. Only remove the
    // exact runs the user confirmed, even if a new test has already finished.
    internal int ClearHistory(IReadOnlySet<Guid> confirmed)
    {
        if (Busy || confirmed.Count == 0) return 0;
        int removed = _runs.RemoveAll(run =>
        {
            if (!confirmed.Contains(run.Id) || run.Outcome == "running") return false;
            if (_folder != null)
            {
                try
                {
                    // Another copy can own an unfinished checkpoint even when
                    // this window is offline and displays it as "unknown".
                    if (run.Ended == null && File.Exists(LeasePath(run.Started, run.Manual ? run.Id : null))) return false;
                    File.Delete(Path.Combine(_folder, run.Id.ToString("N") + ".json"));
                }
                catch (DirectoryNotFoundException) { /* Already removed. */ }
                catch (Exception e) when (DataError(e)) { return false; }
            }
            // Dispose retries failed saves. Forget cleared runs there as well.
            if (_dirty.Remove(run) && _dirty.Count == 0) Error = null;
            return true;
        });
        if (removed > 0) Revision++;
        return removed;
    }

    public void Dispose()
    {
        Stop();
        foreach (var run in _dirty.ToArray()) Save(run);
    }
}
