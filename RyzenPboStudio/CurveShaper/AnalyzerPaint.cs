using System.Drawing.Drawing2D;
using static RyzenPboStudio.CurveShaper.CurveModel;

namespace RyzenPboStudio.CurveShaper;

internal sealed partial class AnalyzerForm
{
    private static string Num(double? value, string fmt = "0") => value?.ToString(fmt) ?? "—";
    protected override void OnPaint(PaintEventArgs e)
    {
        if (!_ready || _w <= 0) return;
        var g = e.Graphics;
        g.Clear(Ink.Bg);
        g.ScaleTransform(_scale, _scale);
        using var d = new Draw(g);
        d.Prepare();
        HeaderBar(d);
        if (Current == null || Row is not { } point)
        {
            d.Box(new(20, 108, _w - 40, _h - 150), Ink.Card, 12, Ink.Edge);
            d.Text(_failure.Length > 0 ? _failure : _stale ? "监控采样已过期，等待下一帧" : "正在读取 PBO Studio", 40, _h * .43f, _w - 80, 50, Ink.Text, 22, true, 1);
            d.Text(_source.Hint, 40, _h * .43f + 50, _w - 80, 28, Ink.Muted, 15, false, 1);
            d.Text("未连接时也可使用左上角的「离线试算」", 40, _h * .43f + 83, _w - 80, 30, Ink.Blue, 14, false, 1);
            return;
        }
        var scenario = Current;
        var frame = scenario.Frame;
        var ax = scenario.Models[point.Ccd];
        var est = scenario.Evaluate(point, _offline);
        foreach (var (ccd, rect) in _cards) DrawAxes(d, rect, ccd, scenario.Models[ccd], ccd == point.Ccd);
        Table(d, scenario);
        d.Box(_chart, Ink.Card, 11, Ink.Edge);
        d.Box(_details, Ink.Card, 11, Ink.Edge);
        string problem = !frame.Supported ? "此 CPU 未提供 Curve Shaper" :
            frame.Grid == null ? "CS 未能读回，已停止估算" :
            ax.Origin == Axes.Generic && !_offline ? "请先在「模型参数」中确认这颗 CPU 的锚点" :
            point.Co == null ? "当前核心的 CO 未能读回" :
            point.MHz == null ? "缺少有效的频率或 BCLK" : "缺少有效温度";
        if (est is Estimate value)
        {
            var other = scenario.Models.FirstOrDefault(kv => kv.Key != point.Ccd && (_offline || kv.Value.Origin != Axes.Generic));
            Axes? compare = scenario.Models.Count == 2 && _plot.Mode == PlotMode.Slice ? other.Value : null;
            PlotHeader(d, point, compare == null ? null : other.Key);
            _plot.Paint(d, _graph, point, frame.Grid!, ax, scenario.Extend, compare);
            string tip = _plot.Mode == PlotMode.Surface ? "拖动旋转  ·  滚轮缩放" :
                _plot.Mode == PlotMode.Slice ? $"温度切片  {point.Temperature:0.0} °C   ·   相同 CO" : "纵轴  °C    ·    颜色表示等效 CO";
            if (_offline) tip += "  ·  点击取点";
            d.Text(tip, _chart.X + 17, _chart.Bottom - 30, _chart.Width - 202, 24, Ink.Muted, 12);
            d.Text("参考频率  MHz", _chart.Right - 164, _chart.Bottom - 30, 145, 24, Ink.Muted, 12, false, 2);
            Contributions(d, point, value, ax, scenario);
        }
        else
        {
            d.Text(problem, _graph.X, _graph.Y, _graph.Width, _graph.Height, Ink.Gold, 17, true, 1);
            d.Text("可切换到离线试算，手动输入缺失的参数。", _details.X, _details.Y, _details.Width, _details.Height, Ink.Muted, 15, false, 1);
        }
        string status = _offline ? "温标差 = 两组温度锚点的等效 CO 之差  ·  (−5 / 50 / 90) − (0 / 30 / 60)" :
            _failure.Length > 0 ? $"{_failure}，保留最后一帧  ·  {_source.Hint}" :
            _stale ? "采样过期，保留最后一帧  ·  请保持 PBO Studio 主窗口可见" :
            $"温度来源  {point.Sensor} {(_pm && point.Sensor == "PM 候选" ? "·  实验性" : "·  代理值")}    /    CO、CS 读回  {_settings?.Time:HH:mm:ss}";
        float statusX = _offline ? 20 : 180;
        d.Text(status, statusX, _h - 38, _w - 475 - statusX, 36, !_offline && (_stale || _failure.Length > 0) ? Ink.Gold : Ink.Muted, 12);
        d.Text("双线性估算  ·  不含出厂修正和 PSM 限制  ·  不代表实际电压", _w - 470, _h - 38, 450, 36, Ink.Muted, 12, false, 2);
    }
    private void HeaderBar(Draw d)
    {
        d.Box(new(20, 15, 33, 33), Ink.Mix(Ink.Bg, Ink.Blue, .15f), 8);
        using (var pen = new Pen(Ink.Blue, 2.3f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            d.G.DrawLines(pen, new PointF[] { new(26, 34), new(31, 34), new(35, 23), new(39, 40), new(43, 30), new(48, 30) });
        d.Text("Curve Shaper", 63, 9, 160, 42, Ink.Text, 22, true, 0, true);
        d.Text("等效 CO", 218, 12, 104, 38, Ink.Blue, 18, true);
        d.Line(317, 20, 317, 42, Ink.Edge);
        string cpu = Current?.Frame.Cpu ?? "AMD Ryzen PBO Studio";
        bool defaults = _offline && _offlineNote.StartsWith("缺失");
        d.Text(defaults ? _offlineNote : _offline ? $"{cpu}    /    {_offlineNote}" : cpu, 333, 12, _w - 735, 38, defaults ? Ink.Gold : Ink.Muted, 15);
        bool warn = !_offline && (_failure.Length > 0 || _stale || _paused);
        var statusColor = warn ? Ink.Gold : _offline ? Ink.Blue : _live == null ? Ink.Muted : Ink.Green;
        d.Box(new(_w - 230, 14, 210, 33), Ink.Card, 16, Ink.Edge);
        d.Dot(_w - 211, 30, 4, statusColor);
        d.Text(Status, _w - 200, 13, 94, 34, statusColor, 13, true);
        string time = _offline ? "不写入" : _live?.Frame.Time.ToString("HH:mm:ss") ?? "只读";
        d.Text(time, _w - 111, 13, 74, 34, Ink.Text, 13, false, 2);
        if (_offline)
        {
            d.Text("MHz", 237, 60, 47, 36, Ink.Muted, 14, true, 2);
            d.Text("°C", 398, 60, 41, 36, Ink.Muted, 14, true, 2);
            d.Text("CO", 531, 60, 34, 36, Ink.Muted, 14, true, 2);
        }
        else if (Row is { } p)
        {
            d.Text($"BCLK   {Num(Current?.Frame.Bclk, "0.00")} MHz", 246, 60, 155, 36, Ink.Text, 14, false, 0, true);
            d.Line(407, 70, 407, 86, Ink.Edge);
            d.Text($"C{p.Core:00}     {Num(p.Actual)} MHz   →   参考 {Num(p.MHz)} MHz", 424, 60, _w - 862, 36, Ink.Muted, 14);
        }
    }

    private static void DrawAxes(Draw d, RectangleF r, int ccd, Axes a, bool active)
    {
        var c = Ink.Chip(ccd);
        d.Box(r, Ink.Card, 10, active ? c : Ink.Edge);
        d.Text($"CCD {ccd}", r.X + 14, r.Y + 13, 105, 31, c, 19, true, 0, true);
        d.Text(a.Origin, r.X + 13, r.Y + 46, 105, 25, a.Origin == Axes.Generic ? Ink.Red : Ink.Muted, 12);
        float spacing = (r.Width - 160) / 8;
        float Mid(int i) => r.X + 113 + (i + .5f) * spacing + (i >= 5 ? 10 : 0);
        d.Line(Mid(0), r.Y + 43, Mid(4), r.Y + 43, Ink.Mix(Ink.Edge, c, .55f), 1.5f);
        d.Line(Mid(5), r.Y + 43, Mid(7), r.Y + 43, Ink.Muted, 1.5f);
        d.Line(Mid(4) + spacing / 2 + 5, r.Y + 16, Mid(4) + spacing / 2 + 5, r.Bottom - 16, Ink.Edge);
        for (int i = 0; i < 8; i++)
        {
            float x = Mid(i);
            string label = i < 5 ? Axes.Bands[i] : Axes.Zones[i - 5];
            string value = i < 5 ? a.Frequencies[i].ToString("0") : $"{a.Temperatures[i - 5]:0}°";
            d.Text(label, x - spacing / 2, r.Y + 9, spacing, 24, Ink.Muted, 13, false, 1, true);
            d.Dot(x, r.Y + 43, 4.6f, i < 5 ? c : Ink.Muted);
            d.Dot(x, r.Y + 43, 2.7f, Ink.Card);
            d.Text(value, x - spacing / 2 - 2, r.Y + 51, spacing + 4, 28, Ink.Text, 15, true, 1, true);
        }
        float cx = r.Right - 20, cy = r.Top + 44;
        for (int i = -1; i <= 1; i++)
        {
            d.Line(cx - 7, cy + i * 6, cx + 7, cy + i * 6, Ink.Muted, 1.5f);
            d.Dot(cx + (i == 0 ? 3 : -3), cy + i * 6, 2.3f, Ink.Muted);
        }
    }

    private void Table(Draw d, Scenario scenario)
    {
        d.Box(_table, Ink.Card, 11, Ink.Edge);
        string[] titles = ["核心", _offline ? "参考" : "MHz", _offline ? "温标差" : "Eff. MHz", "°C", "CO", "CS", "等效 CO"];
        float[] edges = [0, .119f, .239f, .39f, .51f, .62f, .78f, 1];
        float X(int i) => _table.X + 8 + edges[i] * (_table.Width - 16);
        for (int i = 0; i < titles.Length; i++)
            d.Text(titles[i], X(i), BodyTop + 2, X(i + 1) - X(i), Header - 3, Ink.Muted, 13, false, 1);
        d.Line(X(0), BodyTop + Header - 2, X(7), BodyTop + Header - 2, Ink.Edge);
        var rows = scenario.Frame.Rows;
        for (int j = _skip; j < Math.Min(_skip + Capacity, rows.Length); j++)
        {
            float y = BodyTop + Header + (j - _skip) * _rowHeight;
            var p = rows[j];
            var value = scenario.Evaluate(p, _offline);
            var c = Ink.Chip(p.Ccd);
            bool selected = p.Core == _selected;
            if (j > _skip && p.Ccd != rows[j - 1].Ccd) d.Line(X(0), y, X(7), y, Ink.Edge, 1.2f);
            if (selected || _hover == j)
            {
                d.Box(new(X(0), y + 1, X(7) - X(0), _rowHeight - 2), Ink.Mix(Ink.Card, selected ? c : Ink.Text, selected ? .12f : .05f), 5);
                if (selected) d.Box(new(X(0), y + 5, 3.5f, _rowHeight - 10), c, 2);
            }
            if (value != null)
            {
                float bar = (float)Math.Min(1, Math.Abs(value.Value.Equivalent) / 50) * (X(7) - X(6) - 2);
                d.Box(new(X(6), y + 4, bar, _rowHeight - 8), Color.FromArgb(29, c), 4);
            }
            string[] cells = [$"C{p.Core:00}", Num(_offline ? p.MHz : p.Actual),
                _offline ? Signed(p.Compare(scenario.Models[p.Ccd], scenario.Frame.Grid, scenario.Extend).Delta) : Num(p.Effective),
                Num(p.Temperature, "0.0"), Signed(p.Co, 0), Signed(value?.Cs), Signed(value?.Equivalent)];
            for (int i = 0; i < 7; i++)
                d.Text(cells[i], X(i), y, X(i + 1) - X(i), _rowHeight, i is 0 or 6 ? c : i == 2 ? Ink.Muted : Ink.Text,
                    15, i is 0 or 6 || selected, 1, true);
        }
        if (rows.Length > Capacity)
        {
            float step = (_table.Height - Header - 7) / rows.Length;
            d.Box(new(_table.Right - 6, BodyTop + Header + step * _skip, 3, step * Capacity), Ink.Muted, 1);
        }
    }
}
