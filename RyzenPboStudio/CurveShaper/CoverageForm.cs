using System.Drawing.Imaging;
using System.Text;

namespace RyzenPboStudio.CurveShaper;

internal sealed partial class CoverageForm : Form
{
    private readonly CoverageStore _store;
    private readonly Func<(string? Cpu, string Status)> _source;
    private readonly bool _embedded;
    private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 450 };
    private readonly ToolTip _tips = new() { InitialDelay = 280, AutoPopDelay = 10000 };
    private ContextMenuStrip? _popup;
    private Font? _popupFont;
    private readonly CommandButton _record, _clear, _import, _export, _png, _session, _work, _core, _actual, _reference, _counts;
    private bool _ready, _useReference, _showCounts;
    private string? _cpu, _workload;
    private Guid? _runId;
    private CoverageScope _scope;
    private int _revision = -1;
    private (string? Cpu, string Status) _connection;
    private readonly List<CoverageRun> _selection = [];
    private CoverageMap _map = new([], new(), false);
    private GridPoint? _hover, _pin;
    private float _scale, _w, _h, _column, _row;
    private RectangleF _grid;
    private float Sidebar => _w - 327;
    private int Columns => (_map.MaxMhz - _map.MinMhz) / 100 + 1;
    private int Rows => (_map.MaxTemp - _map.MinTemp) / 5 + 1;
    private string? SelectedCpu => _cpu ?? _store.Current?.Cpu ?? _connection.Cpu ?? _store.Runs.FirstOrDefault()?.Cpu;
    private bool Recording => _store.Busy || _connection.Status == "正在准备压测";

    internal CoverageForm(CoverageStore store, Func<(string? Cpu, string Status)> source, bool embedded = false)
    {
        _store = store;
        _source = source;
        _embedded = embedded;
        Text = "压测覆盖  ·  Curve Shaper  /  AMD Ryzen PBO Studio";
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Ink.Bg;
        KeyPreview = true;
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        var dpi = DeviceDpi / 96f;
        ClientSize = new Size((int)Math.Min(work.Width * .95, 1300 * dpi), (int)Math.Min(work.Height - 70, 830 * dpi));
        MinimumSize = new Size(Math.Min(work.Width, 985), Math.Min(work.Height, 666));
        CommandButton Button(string label, Action action, string tip)
        {
            var button = new CommandButton(label, action);
            Controls.Add(button);
            _tips.SetToolTip(button, tip);
            return button;
        }
        _record = Button("记录外部压测", ToggleRecording, "只记录外部工具的负载，不会启动测试。Studio 内置压测自动识别。");
        _import = Button("导入记录", Import, "从分析器导出的原始监控 CSV 导入已知压测时段");
        _export = Button("导出 CSV", () => Export(false), "导出当前筛选下的实测分组及每组采样范围");
        _png = Button("保存图片", () => Export(true), "保存当前覆盖图为 PNG 图片");
        _clear = Button("清空历史", ClearHistory, "清空当前处理器的全部压测覆盖记录，包含导入记录。记录期间不可清空。");
        _clear.Destructive = true;
        _session = Button("全部记录", Sessions, "按处理器和测试记录筛选");
        _work = Button("全部负载", Workloads, "按 VT3、BKT、R23 等负载筛选");
        _core = Button("全部核心", Cores, "仅查看某个 CCD 或指定物理核心");
        _actual = Button("实际频率", () => Frequency(false), "Studio 的核心频率，含外频影响");
        _reference = Button("参考频率", () => Frequency(true), "归一至 100 MHz BCLK，缺少参考频率的数据单独排除");
        _counts = Button("显示次数", () => { _showCounts = !_showCounts; RefreshMap(true); },
            "切换勾选和每格的核心采样数。同一帧有多个核心时分别计数。");
        _refresh.Tick += (_, _) => RefreshMap();
        _ready = true;
        RefreshMap(true);
        _refresh.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _ready)
        {
            _ready = false;
            _refresh.Dispose();
            _tips.Dispose();
            ReleasePopup();
        }
        base.Dispose(disposing);
    }

    private void RefreshMap(bool force = false)
    {
        var connection = _source();
        if (!force && _revision == _store.Revision && _connection == connection) return;
        _connection = connection;
        var all = _store.Runs;
        _revision = _store.Revision;
        string? cpu = SelectedCpu;
        _clear.Enabled = !Recording && all.Any(r => r.Cpu == cpu);
        if (_runId != null && _store.Current?.Id != _runId && !all.Any(r => r.Id == _runId)) _runId = null;
        _selection.Clear();
        _selection.AddRange(all.Where(r => r.Cpu == cpu && (_runId == null || _runId == r.Id)));
        if (_store.Current is { } pending && pending.Id == _runId && _selection.Count == 0) _selection.Add(pending);
        _session.Text = _runId != null && _selection.Count == 1 ? RunTitle(_selection[0]) + "   ▾" :
            $"全部记录   ·   {_selection.Count} 次    ▾";
        _work.Text = (_workload ?? "全部负载") + "    ▾";
        _core.Text = _scope + "    ▾";
        _actual.Active = !_useReference;
        _reference.Active = _useReference;
        _counts.Text = _showCounts ? "显示勾选" : "显示次数";
        _counts.Active = _showCounts;
        var manual = _store.Current is { Manual: true };
        _record.Enabled = manual || !_store.Busy && connection is { Cpu: not null, Status: "实时采样" };
        _record.Primary = !manual && _record.Enabled;
        _record.Active = manual;
        _record.Text = manual ? "结束记录" : _store.Busy ? "自动记录中" : "记录外部压测";
        _map = new CoverageMap(_selection, _scope, _useReference, _workload);
        _export.Enabled = _map.Samples > 0;
        _pin = VisiblePoint(_pin);
        _hover = VisiblePoint(_hover);
        Reflow();
    }

    private GridPoint? VisiblePoint(GridPoint? value) => value is GridPoint g && g.Mhz >= _map.MinMhz &&
        g.Mhz <= _map.MaxMhz && g.Celsius >= _map.MinTemp && g.Celsius <= _map.MaxTemp ? value : null;

    private static string RunTitle(CoverageRun run) =>
        $"{run.Started:MM-dd HH:mm}  ·  {RunName(run)}  ·  {run.Result}";
    private static string RunName(CoverageRun run) => run.Source == "Studio"
        ? string.Join(" + ", run.Bins.Select(b => b.Key.Workload).Distinct()) : run.Name;

    private void Reflow()
    {
        if (!_ready || ClientSize.Width < 100 || ClientSize.Height < 100) return;
        _scale = Math.Min(DeviceDpi / 96f, Math.Min(ClientSize.Width / 1160f, ClientSize.Height / 745f));
        _w = ClientSize.Width / _scale;
        _h = ClientSize.Height / _scale;
        _grid = new(78, 211, Sidebar - 112, _h - 303);
        _column = _grid.Width / Columns;
        _row = _grid.Height / Rows;
        int S(float v) => (int)Math.Round(v * _scale);
        void Place(CommandButton b, float x, float y, float w, bool card = false)
        {
            b.Factor = _scale;
            b.TextSize = card ? 12 : 14;
            b.BackColor = card ? Ink.Card : Ink.Bg;
            b.SetBounds(S(x), S(y), S(w), S(card ? 29 : 37));
            b.Invalidate();
        }
        Place(_clear, _w - 600, 17, 98);
        Place(_import, _w - 485, 17, 98);
        Place(_export, _w - 381, 17, 102);
        Place(_png, _w - 273, 17, 98);
        Place(_record, _w - 168, 17, 148);
        var width = Math.Min(392, _w - 818);
        Place(_session, 20, 73, width);
        Place(_work, width + 27, 73, 163);
        Place(_core, width + 197, 73, 163);
        Place(_actual, _w - 239, 73, 108);
        Place(_reference, _w - 128, 73, 108);
        Place(_counts, Sidebar - 119, 140, 88, true);
        Invalidate();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Reflow(); }
    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); Reflow(); }
    private void Frequency(bool reference)
    {
        if (_useReference == reference) return;
        _useReference = reference;
        _hover = _pin = null;
        RefreshMap(true);
    }

    private GridPoint? Hit(Point mouse)
    {
        PointF p = new(mouse.X / _scale, mouse.Y / _scale);
        return _grid.Contains(p) ? new GridPoint(_map.MinMhz + (int)((p.X - _grid.Left) / _column) * 100,
            _map.MinTemp + (int)((p.Y - _grid.Top) / _row) * 5) : null;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = Hit(e.Location);
        if (_hover == p) return;
        _hover = p;
        Cursor = p == null ? Cursors.Default : Cursors.Hand;
        if (_pin == null) Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = null; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var point = Hit(e.Location);
        _pin = _pin == point ? null : point;
        Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && _pin != null) { _pin = null; Invalidate(); return true; }
        if (keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right)
        {
            var p = _pin ?? _hover ?? _map.Latest ?? new GridPoint(_map.MinMhz, _map.MinTemp);
            _pin = VisiblePoint(new GridPoint(p.Mhz + (keyData == Keys.Left ? -100 : keyData == Keys.Right ? 100 : 0),
                p.Celsius + (keyData == Keys.Up ? -5 : keyData == Keys.Down ? 5 : 0))) ?? p;
            Invalidate();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void ReleasePopup()
    {
        _popup?.Dispose();
        _popupFont?.Dispose();
        _popup = null;
        _popupFont = null;
    }

    private void MenuAt(Button button, IEnumerable<(string Label, bool Active, Action Select)> options)
    {
        // WinForms closes a dropdown before its item has finished invoking its
        // click handler. Keep the last popup alive through the full dispatch.
        ReleasePopup();
        _popupFont = new Font("Microsoft YaHei UI", Math.Max(12, 14 * _scale), GraphicsUnit.Pixel);
        _popup = new ContextMenuStrip { ShowImageMargin = false, BackColor = Ink.Card, ForeColor = Ink.Text,
            Renderer = new MenuRenderer(), Font = _popupFont };
        foreach (var (label, active, select) in options)
        {
            var item = new ToolStripMenuItem((active ? "✓   " : "     ") + label.Replace("&", "&&"))
            {
                BackColor = Ink.Card, ForeColor = active ? Ink.Green : Ink.Text, Padding = new Padding(5, 5, 12, 5)
            };
            item.Click += (_, _) => { select(); _hover = _pin = null; RefreshMap(true); };
            _popup.Items.Add(item);
        }
        _popup.Show(button, new Point(0, button.Height + 3));
    }

    private sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var brush = new SolidBrush(e.Item.Selected ? Ink.Field : Ink.Card);
            e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Ink.Edge);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
    }

    private void Sessions()
    {
        var options = new List<(string, bool, Action)>();
        void Choose(string? cpu, Guid? id)
        {
            _cpu = cpu; _runId = id; _scope = new(); _workload = null;
        }
        var live = _store.Current?.Cpu ?? _connection.Cpu;
        var cpus = _store.Runs.Select(r => r.Cpu).Prepend(live).OfType<string>().Distinct().ToArray();
        if (cpus.Length == 0) options.Add(("全部记录", true, () => Choose(null, null)));
        foreach (var cpu in cpus)
        {
            var same = _store.Runs.Where(r => r.Cpu == cpu).ToArray();
            options.Add(($"全部记录  /  {cpu}", _runId == null && (_cpu ?? live ?? cpus[0]) == cpu,
                () => Choose(cpu, null)));
            foreach (var run in same)
                options.Add(($"{run.Started:yyyy-MM-dd HH:mm:ss}    {run.Source} · {RunName(run)}   /   {run.Result}", run.Id == _runId,
                    () => Choose(cpu, run.Id)));
        }
        options.Add(("重新读取历史", false, _store.Reload));
        MenuAt(_session, options);
    }
    private void Workloads()
    {
        var options = new List<(string, bool, Action)> { ("全部负载", _workload == null, () => _workload = null) };
        foreach (var key in _selection.SelectMany(r => r.Bins).Select(b => b.Key.Workload).Distinct())
            options.Add((key, key == _workload, () => _workload = key));
        MenuAt(_work, options);
    }
    private void Cores()
    {
        var options = new List<(string, bool, Action)>();
        void Add(CoverageScope scope) => options.Add((scope.ToString(), _scope == scope, () => _scope = scope));
        Add(new());
        foreach (var group in _selection.SelectMany(r => r.Bins).GroupBy(b => b.Key.Ccd).OrderBy(g => g.Key))
        {
            Add(new(group.Key));
            foreach (int core in group.Select(b => b.Key.Core).Distinct().Order()) Add(new(group.Key, core));
        }
        MenuAt(_core, options);
    }

    private string? AskName(bool import)
    {
        using var dialog = new Form
        {
            Text = import ? "导入压测记录" : "记录外部压测", BackColor = Ink.Bg, ForeColor = Ink.Text,
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None
        };
        float f = Math.Max(1, _scale);
        int S(int v) => (int)(v * f);
        dialog.ClientSize = new Size(S(462), S(210));
        using var font = new Font("Microsoft YaHei UI", 14 * f, GraphicsUnit.Pixel);
        dialog.Font = font;
        var label = new Label
        {
            Text = import ? "仅导入明确属于压测时段的监控 CSV。\n请输入测试名称。导入的数据不会标为通过。" :
                "请输入测试名称，例如 R23、OCCT 或 Prime95。\n这里只记录核心负载 ≥ 50% 的采样，请自行运行测试。",
            ForeColor = Ink.Text, Bounds = new(S(22), S(18), S(425), S(56))
        };
        var input = new TextBox { MaxLength = 60, BackColor = Ink.Field, ForeColor = Ink.Text,
            BorderStyle = BorderStyle.FixedSingle, Bounds = new(S(24), S(86), S(410), S(32)), AccessibleName = "测试名称" };
        var cancel = new CommandButton("取消", () => dialog.DialogResult = DialogResult.Cancel)
            { Bounds = new(S(218), S(147), S(96), S(38)), Factor = f };
        var start = new CommandButton(import ? "导入" : "开始记录", () => dialog.DialogResult = DialogResult.OK)
            { Bounds = new(S(322), S(147), S(112), S(38)), Factor = f, Primary = true, Enabled = false };
        input.TextChanged += (_, _) => start.Enabled = !string.IsNullOrWhiteSpace(input.Text);
        dialog.Controls.AddRange([label, input, cancel, start]);
        dialog.AcceptButton = start;
        dialog.CancelButton = cancel;
        dialog.Shown += (_, _) => input.Focus();
        return dialog.ShowDialog(this) == DialogResult.OK ? input.Text.Trim() : null;
    }

    private void ToggleRecording()
    {
        if (_store.Current is { Manual: true } run)
        {
            _store.Stop();
            if (run.Bins.Count == 0) MessageBox.Show(this, "没有采到符合条件的负载，未生成记录。", "记录已结束");
            else { _cpu = run.Cpu; _runId = run.Id; }
        }
        else if (AskName(false) is { } name)
        {
            if (_store.Busy || _source() is not { Cpu: string cpu, Status: "实时采样" })
            {
                MessageBox.Show(this, "请在 Studio 空闲且实时监控正常时开始记录。", "暂时无法记录");
                return;
            }
            _store.StartManual(cpu, name, DateTime.Now);
            _cpu = cpu; _runId = _store.Current?.Id;
        }
        _scope = new(); _workload = null; _pin = _hover = null;
        RefreshMap(true);
    }

    private void ClearHistory()
    {
        RefreshMap(true);
        if (Recording || SelectedCpu is not { } cpu) return;
        var runs = _store.Runs.ToArray();
        var ids = runs.Where(r => r.Cpu == cpu).Select(r => r.Id).ToHashSet();
        if (ids.Count == 0) return;
        using var dialog = new CoverageClearDialog(cpu, ids.Count, runs.Length, _scale);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        RefreshMap(true);
        if (Recording)
        {
            MessageBox.Show(this, "已开始记录，未清空历史。请在记录结束后重试。", "压测覆盖");
            return;
        }
        if (dialog.AllCpus) ids.UnionWith(runs.Select(r => r.Id));
        int removed = _store.ClearHistory(ids);
        if (removed > 0)
        {
            if (_connection.Cpu == null && !dialog.AllCpus) _cpu = cpu;
            _runId = null; _scope = new(); _workload = null; _pin = _hover = null;
            RefreshMap(true);
        }
        if (removed < ids.Count)
            MessageBox.Show(this, $"已清空 {removed} 条记录，另有 {ids.Count - removed} 条未清空。\n请检查其他窗口是否正在记录，或检查文件权限后重试。",
                "部分记录未清空", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void Import()
    {
        using var picker = new OpenFileDialog { Filter = "原始监控记录 (*.csv)|*.csv", RestoreDirectory = true };
        if (picker.ShowDialog(this) != DialogResult.OK || AskName(true) is not { } name) return;
        try
        {
            using var file = File.OpenRead(picker.FileName);
            if (file.Length > 64 * 1024 * 1024) throw new InvalidDataException("文件超过 64 MB，请分段导入");
            var (run, skipped) = CoverageImport.Read(file, name);
            if (!_store.Import(run)) { MessageBox.Show(this, "这段记录已经导入过。", "未重复导入"); return; }
            _cpu = run.Cpu; _runId = run.Id; _scope = new(); _workload = null;
            _useReference = false; _pin = _hover = null;
            RefreshMap(true);
            MessageBox.Show(this, $"已导入 {_map.Samples:N0} 个核心采样，覆盖 {_map.Cells.Count} 格。\n跳过 {skipped:N0} 行低负载、重复或缺失数据。", "导入完成");
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, "导入失败"); }
    }

    internal Bitmap Snapshot()
    {
        var image = new Bitmap(ClientSize.Width, ClientSize.Height);
        using (var g = Graphics.FromImage(image))
            DrawWindow(g, true);
        return image;
    }
    private void Export(bool png)
    {
        using var picker = new SaveFileDialog
        {
            Filter = png ? "PNG 图片 (*.png)|*.png" : "CSV 数据表 (*.csv)|*.csv",
            FileName = $"Coverage-{DateTime.Now:yyyyMMdd-HHmmss}." + (png ? "png" : "csv"),
            RestoreDirectory = true
        };
        try
        {
            using var image = png ? Snapshot() : null;
            var csv = png ? null : _map.Csv();
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            if (image != null) image.Save(picker.FileName, ImageFormat.Png);
            else File.WriteAllText(picker.FileName, csv, new UTF8Encoding(true));
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, "保存失败"); }
    }
}
