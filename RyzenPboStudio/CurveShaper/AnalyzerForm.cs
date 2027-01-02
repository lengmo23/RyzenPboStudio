using System.Text;

namespace RyzenPboStudio.CurveShaper;

internal sealed record AnalyzerHost(CoverageStore Coverage, Action OpenCoverage);

internal sealed partial class AnalyzerForm : Form
{
    private readonly ICurveSource _source;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 800 };
    private readonly CancellationTokenSource _stop = new();
    private readonly ToolTip _tips = new() { InitialDelay = 300, AutoPopDelay = 12000 };
    private readonly CurvePlot _plot = new();
    private readonly SampleWindow _history = new();
    private readonly CoverageStore _coverage;
    private readonly AnalyzerHost? _host;
    private readonly CommandButton _coverageButton;
    private CoverageForm? _coverageForm;
    private readonly CommandButton _record;
    private readonly CommandButton _liveTab, _labTab, _pause, _refresh, _edit, _export, _reseed, _reset, _load, _save;
    private readonly CommandButton[] _modes;
    private readonly PreviewInput _f, _t, _co;
    private readonly bool _offlineStart;
    private Scenario? _live, _lab;
    private Scenario? Current => _offline ? _lab : _live;
    internal PointData? Row => Current?.Frame.Rows.FirstOrDefault(p => p.Core == _selected);
    private CurveTuning? _settings, _cache;
    private Sensors? _sensors;
    private int _selected, _skip, _hover = -1;
    private bool _offline, _paused, _busy, _editing, _sync, _stale, _pm;
    private string _failure = "", _offlineNote = "";
    private long _nextTry;
    private float _scale = 1, _w, _h, _rowHeight;
    private RectangleF _table, _chart, _details, _graph;
    private readonly Dictionary<int, RectangleF> _cards = [];
    private Point? _down, _previous;
    private bool _dragged;
    private bool _ready;
    internal string Status => _offline ? "离线试算" : _failure.Length > 0 ? "连接中断" :
        _stale ? "采样已过期" : _paused ? "已暂停" : _live == null || _cache == null ? "正在连接" : "实时采样";

    internal AnalyzerForm(ICurveSource source, bool offline, AnalyzerHost? host = null)
    {
        _source = source;
        _host = host;
        _coverage = host?.Coverage ?? new CoverageStore();
        _offlineStart = offline;
        Text = "Curve Shaper 分析器  ·  AMD Ryzen PBO Studio";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Ink.Bg;
        DoubleBuffered = true;
        ResizeRedraw = true;
        KeyPreview = true;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        var dpi = DeviceDpi / 96f;
        ClientSize = new Size((int)Math.Min(work.Width * .95, 1280 * dpi), (int)Math.Min(work.Height - 70, 820 * dpi));
        MinimumSize = new Size(Math.Min(work.Width, 980), Math.Min(work.Height, 646));
        _liveTab = Command("实时监控", () => Switch(false), "仅读取已应用的设置与当前监控数据");
        _labTab = Command("离线试算", () => Switch(true), "复制一次当前数据；编辑不会写入 CPU");
        _coverageButton = Command("压测覆盖", ShowCoverage, "查看实际测到的温度与频率组合，或记录外部压测");
        _pause = Command("暂停", () =>
        {
            _paused = !_paused;
            if (!_paused) ForceRead();
            Reflow();
        }, "冻结当前帧 / 继续采样");
        _refresh = Command("刷新读回", ForceRead, "重新读取 CO 与 CS，通常每 15 秒自动读回一次");
        _edit = Command("模型参数", Edit, "设置本 CCD 锚点，查看 15 个 CS 控制点");
        _edit.Primary = true;
        _export = Command("导出 CSV", Export, "导出完整单帧，含模型参数和读数来源");
        _record = Command("导出记录", () => WriteFile(false, true), "导出截至最后一个有效采样的 5 分钟内记录，最多 400 帧。关闭后清空");
        _reseed = Command("重新取样", Reseed, "将离线数据重置为最近一次监控快照，未连接时恢复示例");
        _save = Command("保存", Save, "保存为离线试算 JSON");
        _load = Command("打开", LoadPreset, "打开离线试算 JSON");
        _reset = Command("复位", () => { _plot.Reset(); Invalidate(); }, "双击曲面也可以恢复视角");
        _modes = [Command("3D 曲面", () => SetMode(PlotMode.Surface), "鼠标拖动旋转，滚轮缩放"),
            Command("2D 切片", () => SetMode(PlotMode.Slice), "同一温度与 CO 下比较各 CCD 的锚点"),
            Command("热力图", () => SetMode(PlotMode.Heat), "横轴为参考频率，纵轴为温度；离线时可点击取点")];
        _f = Input(100, 10000, 25, 0, "工作频率（100 MHz 参考外频）");
        _t = Input(-100, 150, 1, 1, "模拟温度（°C）");
        _co = Input(-128, 127, 1, 0, "当前核心的模拟 CO");
        _timer.Tick += async (_, _) => await PollAsync();
        _ready = true;
        Reflow();
    }

    internal void ShowCoverage()
    {
        if (_host != null) { _host.OpenCoverage(); return; }
        if (_coverageForm is not { IsDisposed: false })
        {
            _coverageForm = new CoverageForm(_coverage, () => (_live?.Frame.Cpu, Status)) { Icon = Icon };
            _coverageForm.StartPosition = FormStartPosition.Manual;
            _coverageForm.Location = new Point(Left + (Width - _coverageForm.Width) / 2, Top + (Height - _coverageForm.Height) / 2);
            _coverageForm.ShowInTaskbar = ShowInTaskbar;
            _coverageForm.Show(this);
        }
        if (_coverageForm.WindowState == FormWindowState.Minimized) _coverageForm.WindowState = FormWindowState.Normal;
        _coverageForm.Activate();
    }

    private void CoverageStatus()
    {
        bool active = _coverage.Busy;
        if (_coverageButton.Active == active) return;
        _coverageButton.Active = active;
        _coverageButton.Text = active ? "压测覆盖 · 记录中" : "压测覆盖";
        _coverageButton.Invalidate();
    }

    private CommandButton Command(string title, Action action, string tip)
    {
        var button = new CommandButton(title, action);
        Controls.Add(button);
        _tips.SetToolTip(button, tip);
        return button;
    }
    private PreviewInput Input(int min, int max, int step, int decimals, string tip)
    {
        var input = new PreviewInput
        {
            Minimum = min, Maximum = max, Increment = step, DecimalPlaces = decimals, AccessibleName = tip,
            BackColor = Ink.Field, ForeColor = Ink.Text, TextAlign = HorizontalAlignment.Center, BorderStyle = BorderStyle.FixedSingle
        };
        input.Observe(() =>
        {
            if (_sync || !_offline || _lab == null || Row is not { } point) return;
            if (_f.Draft is not decimal f || _t.Draft is not decimal t || _co.Draft is not decimal co) return;
            var rows = _lab.Frame.Rows;
            rows[Array.IndexOf(rows, point)] = point with { Co = (int)co, MHz = (double)f, Temperature = (double)t };
            Invalidate();
        });
        Controls.Add(input);
        _tips.SetToolTip(input, tip);
        return input;
    }
    private void SyncInputs()
    {
        if (!_offline || Row is not { } row) return;
        _sync = true;
        _f.Value = (decimal)row.MHz!.Value;
        _t.Value = (decimal)row.Temperature!.Value;
        _co.Value = row.Co!.Value;
        _sync = false;
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Reflow();
        _timer.Start();
        if (_offlineStart) Switch(true);
        else ForceRead();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && _ready)
        {
            _ready = false;
            _timer.Dispose();
            _stop.Cancel();
            if (_host == null) _coverage.Dispose();
            _source.Dispose();
            _tips.Dispose();
            _stop.Dispose();
        }
        base.Dispose(disposing);
    }

    private void ForceRead()
    {
        if (_busy) return;
        _paused = false;
        _pause.Text = "暂停";
        _cache = null;
        _nextTry = 0;
        _ = PollAsync();
    }
    private async Task PollAsync()
    {
        if (!_ready) return;
        CoverageStatus();
        if (_busy || _offline || _paused || _editing ||
            Environment.TickCount64 < _nextTry) return;
        _busy = true;
        _refresh.Enabled = false;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            timeout.CancelAfter(6000);
            var settings = _cache;
            if (settings == null || Math.Abs((DateTime.Now - settings.Time).TotalSeconds) >= 15)
                settings = await _source.ReadTuningAsync(timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            var data = await _source.ReadSensorsAsync(timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            if (!_ready || _offline || _paused || _editing) return;
            _cache = settings;
            if (_host == null) _coverage.Observe(settings.Cpu, data);
            CoverageStatus();
            if (data.Stale)
            {
                _failure = "";
                _stale = true;
                return;
            }
            var frame = Frame.Merge(settings, data, _pm);
            var changed = _live == null || _live.Frame.Cpu != frame.Cpu;
            var topology = changed || !_live!.Frame.Rows.Select(r => (r.Core, r.Ccd)).SequenceEqual(frame.Rows.Select(r => (r.Core, r.Ccd)));
            if (changed) _live = new Scenario(frame);
            else _live!.Update(frame);
            _sensors = data;
            _settings = settings;
            _failure = "";
            _stale = false;
            _history.Add(_live!, settings.Time);
            _record.Text = $"导出记录  ·  {_history.Count} 帧";
            _record.Enabled = true;
            if (topology) { EnsureSelection(); Reflow(); }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!_ready) return;
            _failure = ex is InvalidDataException ? ex.Message : ex is OperationCanceledException ? "读取超时" : "未连接到 Studio";
            _source.Disconnect();
            _cache = null;
            _nextTry = Environment.TickCount64 + 4500;
        }
        finally
        {
            _busy = false;
            if (_ready)
            {
                if (_offline) _source.Disconnect();
                _refresh.Enabled = true;
                _pause.Enabled = _live != null;
                Invalidate();
            }
        }
    }
    private void EnsureSelection()
    {
        if (Row == null) _selected = Current?.Frame.Rows.FirstOrDefault()?.Core ?? 0;
        _skip = 0;
        Reveal();
        SyncInputs();
    }
    private void Switch(bool offline)
    {
        if (_offline == offline) return;
        _offline = offline;
        if (offline)
        {
            if (_host == null && _coverage.Current is { Manual: true }) _coverage.Stop();
            CoverageStatus();
            if (!_busy) _source.Disconnect();
            if (_lab == null) SeedOffline();
        }
        else
        {
            _cache = null;
            _paused = false;
            _nextTry = 0;
            ForceRead();
        }
        _plot.Mouse = null;
        EnsureSelection();
        Reflow();
    }
    private void SeedOffline()
    {
        _lab = _live?.Freeze() ?? new Scenario(Frame.Exercise());
        _offlineNote = _live == null ? "示例数据" :
            _live.Frame.Grid == null || _live.Frame.Rows.Any(p => p.Co == null || p.MHz == null || p.Temperature == null)
            ? "缺失项已使用试算默认值（CO / CS 为 0，频率 4800 MHz，温度 45 °C）"
            : $"取自 {_live.Frame.Time:HH:mm:ss}";
    }
    private void Reseed()
    {
        var origin = _live == null ? "离线示例" : $"最近一次监控快照（{_live.Frame.Time:HH:mm:ss}）";
        if (MessageBox.Show(this, $"使用{origin}替换当前试算内容？", Text, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        SeedOffline();
        EnsureSelection();
        Reflow();
    }
    private void SetMode(PlotMode mode)
    {
        _plot.Mode = mode;
        _plot.Mouse = null;
        Reflow();
    }
    private void Edit()
    {
        if (Current == null || Row is not { } point) return;
        _editing = true;
        try
        {
            bool offerPm = _pm || _sensors?.Cores.Any(c => c.CandidateTemp.HasValue) == true;
            using var editor = new EditorForm(Current, point, _offline, offerPm, _pm, _scale);
            if (editor.ShowDialog(this) == DialogResult.OK && !_offline && _pm != editor.UseCandidate)
            {
                _pm = editor.UseCandidate;
                if (_settings != null && _sensors != null) _live?.Update(Frame.Merge(_settings, _sensors, _pm));
            }
        }
        finally { _editing = false; Invalidate(); }
    }
    private void Export() => WriteFile(false);
    private void Save() => WriteFile(true);
    private void WriteFile(bool json, bool history = false)
    {
        if (Current == null) return;
        // Materialize the exact visible state before the file picker pumps new samples.
        var payload = history ? _history.Csv() : json ? Current.ToJson() : Current.Csv(_offline, Status, _offline ? null : _settings?.Time);
        using var picker = new SaveFileDialog
        {
            Filter = json ? "试算方案 (*.json)|*.json" : "数据表 (*.csv)|*.csv",
            FileName = (history ? "CS-History-" : "CurveShaper-") + $"{DateTime.Now:yyyyMMdd-HHmmss}." + (json ? "json" : "csv"),
            RestoreDirectory = true
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try { File.WriteAllText(picker.FileName, payload, new UTF8Encoding(!json)); }
        catch (Exception e) { MessageBox.Show(this, e.Message, "保存失败"); }
    }
    private void LoadPreset()
    {
        using var picker = new OpenFileDialog { Filter = "试算方案 (*.json)|*.json", RestoreDirectory = true };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (new FileInfo(picker.FileName).Length > 1024 * 1024) throw new InvalidDataException("文件过大");
            _lab = Scenario.FromJson(File.ReadAllText(picker.FileName));
            _offlineNote = "已导入";
            EnsureSelection();
            Reflow();
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, "无法载入试算方案"); }
    }
}
