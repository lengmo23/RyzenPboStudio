using System.Drawing.Drawing2D;

namespace RyzenPboStudio.CurveShaper;

internal sealed partial class CoverageForm
{
    private static readonly Color Blank = Color.FromArgb(30, 42, 56),
        CheckedCell = Color.FromArgb(46, 208, 160), Tick = Color.FromArgb(6, 47, 47);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!_ready) return;
        DrawWindow(e.Graphics, false);
    }

    private void DrawWindow(Graphics g, bool export)
    {
        g.Clear(Ink.Bg);
        g.ScaleTransform(_scale, _scale);
        using var d = new Draw(g);
        d.Prepare();
        string cpu = SelectedCpu ?? "AMD Ryzen PBO Studio";
        for (int i = 0; i < 9; i++)
            d.Box(new(22 + i % 3 * 11, 21 + i / 3 * 11, 8, 8), i is 2 or 4 or 5 or 7 ? CheckedCell : Ink.Edge, 2);
        d.Text("压测覆盖", 64, 13, 136, 44, Ink.Text, 24, true);
        d.Line(183, 24, 183, 48, Ink.Edge);
        d.Text(cpu, 199, 13, _w - (export ? 700 : 814), 44, Ink.Muted, 15);
        if (export)
        {
            d.Text($"Curve Shaper    /    {DateTime.Now:yyyy-MM-dd HH:mm:ss}", _w - 470, 14, 450, 42, Ink.Muted, 15, false, 2);
            string filter = _session.Text.TrimEnd('▾', ' ') + "     /     " + (_workload ?? "全部负载") + "     /     " + _scope;
            d.Text(filter, 20, 72, _w - 300, 40, Ink.Text, 16, true);
            d.Text(_useReference ? "参考频率 · BCLK 100 MHz" : "实际频率 · 含外频影响", _w - 295, 72, 275, 40, Ink.Blue, 15, true, 2);
        }
        else
        {
            string state = _store.Following ? "另一窗口正在记录" : _store.Current is { } r
                ? r.Manual ? "正在记录 " + r.Name : "Studio 自动记录中"
                : _connection.Status == "实时采样" ? "等待 Studio 压测" : _connection.Status;
            var color = _store.Busy ? Ink.Green : Ink.Muted;
            d.Dot(_w - 418, 92, 3.5f, color);
            d.Text(state, _w - 408, 73, 158, 37, color, 13);
        }

        var point = _pin ?? _hover ?? _map.Latest;
        d.Box(new(20, 129, Sidebar - 34, _h - 176), Ink.Card, 12, Ink.Edge);
        d.Text("频率 (GHz) × 温度 (°C)", 38, 136, 220, 37, Ink.Text, 16, true);
        d.Text("100 MHz  /  5 °C", 252, 137, 150, 36, Ink.Muted, 14, false, 0, true);
        float legend = Sidebar - (export ? 244 : 340);
        d.Box(new(legend, 147, 15, 15), Blank, 3, Ink.Edge);
        d.Text("未采到", legend + 21, 137, 67, 35, Ink.Muted, 13);
        d.Box(new(legend + 91, 147, 15, 15), CheckedCell, 3);
        if (!_showCounts) Check(d, legend + 98.5f, 154.5f, 4.5f);
        d.Text(_showCounts ? "核心采样数" : "已采到", legend + 112, 137, 94, 35, Ink.Text, 13);
        DrawMatrix(d, point);
        string tip = export ? "绿色仅表示在该频率和温度下采到负载样本" :
            _pin != null ? "已固定此格    ·    方向键移动    /    再次点击或按 Esc 解除" : "悬停查看读数    ·    单击固定    ·    方向键移动";
        d.Text(tip, 38, _h - 86, Sidebar - 360, 33, _pin != null ? Ink.Blue : Ink.Muted, 12);
        d.Text(_map.MissingReference > 0 ? $"缺少参考频率，排除 {_map.MissingReference:N0} 个样本" : "仅计入单核负载 ≥ 50% 的采样",
            Sidebar - 315, _h - 86, 280, 33, _map.MissingReference > 0 ? Ink.Gold : Ink.Muted, 12, false, 2);
        Summary(d);
        Detail(d, point);
        var error = _store.Error ?? (_store.Skipped > 0 ? $"已跳过 {_store.Skipped} 个无效历史文件" : null);
        var note = _connection.Status != "实时采样" && !export
            ? $"{_connection.Status}    ·    当前不采样，可查看历史或导入记录"
            : "每个物理核心每帧计 1 次，温度优先取对应 CCD，缺失时使用 Tctl";
        d.Text(error ?? note, 21, _h - 44, _w - 437, 40, error == null ? Ink.Muted : Ink.Gold, 12);
        d.Text("覆盖只表示测到过，不能据此判定稳定", _w - 422, _h - 44, 402, 40, Ink.Gold, 13, true, 2);
    }

    private static void Check(Draw d, float x, float y, float r)
    {
        using var pen = new Pen(Tick, Math.Max(1.5f, r * .34f))
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        d.G.DrawLines(pen, new PointF[] { new(x - r * .82f, y), new(x - r * .24f, y + r * .54f), new(x + r * .86f, y - r * .66f) });
    }

    private void DrawMatrix(Draw d, GridPoint? point)
    {
        float x = _grid.X, y = _grid.Y, w = _column, h = _row;
        d.Text("°C", 28, y - 31, 43, 25, Ink.Muted, 13, true, 2, true);
        int every = w >= 25 ? 1 : w >= 14 ? 2 : w >= 7 ? 5 : 10;
        int everyRow = h >= 17 ? 1 : h >= 10 ? 2 : 5;
        long max = _showCounts && _map.Cells.Count > 0 ? _map.Cells.Values.Max(b => b.Sum(e => e.Bin.Count)) : 1;
        float gap = Math.Min(2.5f, Math.Min(w, h) * .15f);
        for (int i = 0; i < Columns; i++)
        {
            int mhz = _map.MinMhz + 100 * i;
            bool selected = point?.Mhz == mhz;
            float cx = x + w * (i + .5f);
            if (selected || mhz / 100 % every == 0 && (point == null || Math.Abs(point.Value.Mhz - mhz) >= every * 100))
                d.Text($"{mhz / 1000d:0.0}", cx - w * every * .5f - 2, y - 32, w * every + 4, 26,
                    selected ? Ink.Blue : mhz % 500 == 0 ? Ink.Text : Ink.Muted, 13, true, 1, true);
        }
        for (int j = 0; j < Rows; j++)
        {
            int temp = _map.MinTemp + j * 5;
            float cy = y + h * (j + .5f);
            bool activeTemp = point?.Celsius == temp;
            if (activeTemp || temp / 5 % everyRow == 0 && (point == null || Math.Abs(point.Value.Celsius - temp) >= everyRow * 5))
                d.Text(temp.ToString(), 27, cy - 12, 44, 24, activeTemp ? Ink.Blue : temp % 25 == 0 ? Ink.Text : Ink.Muted,
                    13, true, 2, true);
            for (int i = 0; i < Columns; i++)
            {
                var p = new GridPoint(_map.MinMhz + i * 100, temp);
                float cx = x + w * (i + .5f);
                var rect = new RectangleF(cx - (w - gap) / 2, cy - (h - gap) / 2, w - gap, h - gap);
                bool hit = _map.Cells.TryGetValue(p, out var bins);
                bool selected = point == p;
                bool cross = activeTemp || point?.Mhz == p.Mhz;
                long count = hit && _showCounts ? bins!.Sum(e => e.Bin.Count) : 0;
                var color = hit ? !_showCounts ? CheckedCell :
                    Ink.Mix(Color.FromArgb(27, 85, 87), CheckedCell, Math.Log(1 + count) / Math.Log(1 + max))
                    : cross ? Ink.Mix(Blank, Ink.Blue, .13) : (i / 5 + j / 5) % 2 == 0 ? Blank : Ink.Mix(Blank, Ink.Edge, .23);
                d.Box(rect, color, Math.Min(3, h / 6));
                if (hit && w >= 10 && h >= 9)
                {
                    if (_showCounts && w >= 21 && h >= 15)
                    {
                        string value = count switch { >= 1_000_000 => $"{count / 1e6:0.#}M", >= 1000 => $"{count / 1e3:0.#}k", _ => count.ToString() };
                        d.Text(value, rect.Left - 2, rect.Top, rect.Width + 4, rect.Height,
                            color.G < 151 ? Ink.Text : Tick, Math.Clamp((w - 4) / (value.Length * .64f + .5f), 8, 13), true, 1, true);
                    }
                    else Check(d, cx, cy, Math.Min(6.2f, Math.Min(w, h) * .27f));
                }
                if (selected)
                {
                    using var pen = new Pen(hit ? Ink.Text : Ink.Blue, 1.8f);
                    d.G.DrawRectangle(pen, rect.X + .5f, rect.Y + .5f, rect.Width - 1, rect.Height - 1);
                }
            }
        }
    }

    private string Range(IEnumerable<CoverageBin> bins)
    {
        var low = bins.Min(b => _useReference ? b.LowReference!.Value : b.LowMhz);
        var high = bins.Max(b => _useReference ? b.HighReference!.Value : b.HighMhz);
        return low == high ? $"{low:0.#} MHz" : $"{low:0.#} – {high:0.#} MHz";
    }
    private static string Temps(IEnumerable<CoverageBin> bins)
    {
        var low = bins.Min(b => b.LowTemp);
        var high = bins.Max(b => b.HighTemp);
        return low == high ? $"{low:0.0} °C" : $"{low:0.0} – {high:0.0} °C";
    }

    private void Pair(Draw d, float y, string key, string value, Color? color = null)
    {
        d.Text(key, Sidebar + 16, y, 86, 25, Ink.Muted, 13);
        d.Text(value, Sidebar + 98, y, 193, 25, color ?? Ink.Text, 13, true, 2);
    }
    private void Summary(Draw d)
    {
        float x = Sidebar;
        d.Box(new(x, 129, 307, 188), Ink.Card, 12, Ink.Edge);
        d.Text("已测组合", x + 16, 142, 129, 25, Ink.Muted, 13);
        d.Text("核心采样数", x + 158, 142, 132, 25, Ink.Muted, 13);
        d.Text($"{_map.Cells.Count:N0}", x + 15, 164, 125, 43, Ink.Green, 30, true, 0, true);
        d.Line(x + 137, 151, x + 137, 200, Ink.Edge);
        d.Text($"{_map.Samples:N0}", x + 157, 164, 147, 43, Ink.Text, _map.Samples >= 1_000_000 ? 21 : 26, true, 0, true);
        d.Line(x + 17, 214, x + 290, 214, Ink.Edge);
        var bins = _map.Rows.Select(p => p.Bin);
        Pair(d, 223, _useReference ? "参考频率" : "实际频率", _map.Samples > 0 ? Range(bins) : "—");
        Pair(d, 251, "温度范围", _map.Samples > 0 ? Temps(bins) : "—");
        if (_selection.Count == 1)
        {
            var r = _selection[0];
            Pair(d, 279, "整次测试", r.Result + (r.Events > 0 ? $"  ·  {r.Events} 次事件" : ""),
                r.Events > 0 ? Ink.Gold : r.Outcome == "passed" ? Ink.Green : Ink.Text);
        }
        else Pair(d, 279, "负载类型", $"{bins.Select(b => b.Key.Workload).Distinct().Count()} 种");
    }

    private void Detail(Draw d, GridPoint? point)
    {
        float x = Sidebar;
        d.Box(new(x, 330, 307, _h - 377), Ink.Card, 12, Ink.Edge);
        if (point == null)
        {
            bool empty = _selection.Count == 0;
            d.Text(empty ? "还没有压测记录" : "当前筛选下没有采样", x + 16, 346, 274, 34, Ink.Text, 17, true);
            d.Text(_store.Busy ? "正在等待 ≥ 50% 的核心负载" : empty ? "首次记录" : "可切换记录、负载或频率轴",
                x + 16, 384, 274, 26, Ink.Blue, 13, true);
            string[] lines = [ "Studio 内置压测",
                _embedded ? "启动测试后自动记录，关闭分析窗口" : "保持分析器在实时监控模式，启动",
                _embedded ? "也能继续采集。" : "Studio 测试后自动记录。",
                "外部压测", "点「记录外部压测」，再运行 R23 等工具。", "测试完成后点「结束记录」。",
                "历史数据", "用「导入记录」读取压测时段的监控 CSV。" ];
            for (int i = 0; i < lines.Length; i++)
            {
                bool title = i % 3 == 0;
                d.Text(lines[i], x + 16, 427 + (i / 3) * 86 + (i % 3) * 23, 279, 24,
                    title ? Ink.Text : Ink.Muted, 13, title);
            }
            return;
        }
        var p = point.Value;
        d.Text(_pin != null ? "固定网格" : _hover != null ? "当前网格" : "最近采样", x + 16, 344, 143, 26, Ink.Muted, 13);
        bool hit = _map.Cells.TryGetValue(p, out var list);
        d.Text(hit ? "已采到" : "未采到", x + 165, 344, 126, 26, hit ? Ink.Green : Ink.Muted, 13, true, 2);
        d.Text($"{p.Mhz / 1000d:0.0} GHz   ×   {p.Celsius} °C", x + 15, 373, 279, 38, Ink.Text, 23, true, 0, true);
        d.Text($"{p.Mhz - 50}–{p.Mhz + 50} MHz     /     {p.Celsius - 2.5:0.#}–{p.Celsius + 2.5:0.#} °C",
            x + 16, 410, 282, 23, Ink.Muted, 13, false, 0, true);
        d.Line(x + 17, 446, x + 290, 446, Ink.Edge);
        if (!hit)
        {
            d.Text("没有落入这个区间的负载样本。", x + 16, 465, 277, 26, Ink.Text, 14);
            d.Text("空格不能说明这个工作点是否可达。", x + 16, 494, 277, 26, Ink.Muted, 13);
            return;
        }
        var entries = list!;
        var bins = entries.Select(a => a.Bin).ToArray();
        long total = bins.Sum(b => b.Count);
        var cores = bins.Select(b => b.Key.Core).Distinct().Order().ToArray();
        string coreLabel = cores.Length <= 3 ? string.Join("  ", cores.Select(c => $"C{c:00}")) : $"{cores.Length} 个核心";
        Pair(d, 458, _useReference ? "参考频率" : "实测频率", Range(bins));
        Pair(d, 485, "实测温度", Temps(bins));
        Pair(d, 512, "温度来源", string.Join(" / ", bins.Select(b => b.Key.Sensor == "CCD" ? $"CCD {b.Key.Ccd}" : b.Key.Sensor).Distinct().Order()));
        Pair(d, 539, "采样分布", $"{coreLabel}  ·  {total:N0} 次", Ink.Green);
        Pair(d, 566, "最后采到", $"{bins.Max(b => b.Last):yyyy-MM-dd HH:mm:ss}");
        d.Line(x + 17, 603, x + 290, 603, Ink.Edge);
        d.Text("负载来源", x + 16, 611, 102, 26, Ink.Muted, 13);
        d.Text($"{entries.Select(a => a.Run.Id).Distinct().Count()} 次测试", x + 155, 611, 136, 26, Ink.Muted, 12, false, 2);
        var loads = bins.GroupBy(b => b.Key.Workload).Select(g => (Name: g.Key, Count: g.Sum(b => b.Count)))
            .OrderByDescending(g => g.Count).ToArray();
        int capacity = Math.Max(2, (int)((_h - 693) / 25));
        for (int i = 0; i < Math.Min(loads.Length, capacity); i++)
        {
            float y = 639 + 25 * i;
            var item = loads[i];
            if (i == capacity - 1 && loads.Length > capacity)
                item = ($"其余 {loads.Length - i} 种", loads.Skip(i).Sum(t => t.Count));
            d.Text(item.Name, x + 16, y, 102, 24, Ink.Text, 13, true);
            d.Box(new(x + 125, y + 9, 86, 6), Ink.Edge, 3);
            d.Box(new(x + 125, y + 9, Math.Max(2, 86f * item.Count / total), 6), CheckedCell, 3);
            d.Text($"{item.Count:N0}", x + 214, y, 77, 24, Ink.Text, 13, true, 2, true);
        }
    }
}
