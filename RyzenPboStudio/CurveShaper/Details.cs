using static RyzenPboStudio.CurveShaper.CurveModel;

namespace RyzenPboStudio.CurveShaper;

internal sealed partial class AnalyzerForm
{
    private void PlotHeader(Draw d, PointData row, int? other)
    {
        float right = _chart.Right - (_plot.Mode == PlotMode.Surface ? 82 : 19);
        if (_plot.Mode == PlotMode.Slice)
        {
            d.Line(right - 224, BodyTop + 25, right - 200, BodyTop + 25, Ink.Chip(row.Ccd), 2);
            d.Text($"CCD {row.Ccd}", right - 194, BodyTop + 10, 70, 30, Ink.Chip(row.Ccd), 14, true, 0, true);
            if (other is int k)
            {
                d.Line(right - 108, BodyTop + 25, right - 84, BodyTop + 25, Ink.Chip(k), 2, true);
                d.Text($"CCD {k}", right - 78, BodyTop + 10, 73, 30, Ink.Chip(k), 14, true, 0, true);
            }
        }
        else
        {
            d.Text($"C{row.Core:00}  ·  等效 CO", right - 271, BodyTop + 10, 111, 30, Ink.Text, 13, true, 2);
            d.Text("低", right - 154, BodyTop + 10, 25, 30, Ink.Muted, 12, false, 1);
            for (int i = 0; i < 50; i++) d.Box(new(right - 126 + 2 * i, BodyTop + 22, 2.4f, 6), CurvePlot.Shade(i / 49f), 0);
            d.Text("高", right - 23, BodyTop + 10, 25, 30, Ink.Muted, 12, false, 1);
        }
    }
    private void Contributions(Draw d, PointData point, Estimate val, Axes axes, Scenario scenario)
    {
        var c = Ink.Chip(point.Ccd);
        var r = _details;
        float x = r.Left + 17, y = r.Top, w = r.Width - 34;
        d.Text($"CCD {point.Ccd}   /   C{point.Core:00}", x, y + 7, w * .38f, 26, c, 17, true, 0, true);
        d.Text($"{point.MHz:0} MHz  ·  {point.Temperature:0.0} °C", x, y + 31, w * .38f, 23, Ink.Muted, 13, false, 0, true);
        float left = x + w * .38f;
        void Metric(float position, float width, string label, string v, Color color)
        {
            d.Text(label, position, y + 5, width, 22, Ink.Muted, 12, false, 1);
            d.Text(v, position, y + 23, width, 31, color, 19, true, 1, true);
        }
        Metric(left, w * .11f, "CO", Signed(point.Co, 0), Ink.Text);
        d.Text("+", x + w * .49f, y + 16, w * .05f, 30, Ink.Muted, 17, false, 1);
        Metric(x + w * .54f, w * .15f, "CS", Signed(val.Cs), Ink.Text);
        d.Text("≈", x + w * .69f, y + 16, w * .075f, 30, Ink.Muted, 17, false, 1);
        d.Box(new(x + w * .77f, y + 5, w * .23f, 49), Ink.Mix(Ink.Card, c, .1f), 7);
        Metric(x + w * .77f, w * .23f, "等效 CO", Signed(val.Equivalent), c);
        d.Line(x, y + 60, x + w, y + 60, Ink.Edge);
        string policy = val.Extended ? "Max 外推" : val.OutsideF || val.OutsideT ? "端点限幅" : "区间插值";
        if (val.Extended && val.OutsideT) policy += " / 温度限幅";
        d.Text(policy, x, y + 62, .26f * w, 24, val.OutsideF || val.OutsideT ? Ink.Gold : Ink.Muted, 12);
        d.Text("控制点", x + .255f * w, y + 62, .13f * w, 24, Ink.Muted, 12, false, 1);
        d.Text("偏移", x + .38f * w, y + 62, .11f * w, 24, Ink.Muted, 12, false, 1);
        d.Text("权重", x + .49f * w, y + 62, .31f * w, 24, Ink.Muted, 12, false, 1);
        d.Text("贡献", x + .82f * w, y + 62, .175f * w, 24, Ink.Muted, 12, false, 2);
        Span<Part> terms = stackalloc Part[4];
        CurveModel.At(axes, scenario.Frame.Grid!, point.Co!.Value, point.MHz!.Value, point.Temperature!.Value, scenario.Extend, terms);
        for (int i = 0; i < 4; i++)
        {
            var t = terms[i];
            float top = y + 85 + 24 * i;
            var dim = Math.Abs(t.Weight) < 1e-9;
            var color = dim ? Ink.Muted : Ink.Text;
            d.Text($"{Axes.Bands[t.Band]}  /  {Axes.Zones[t.Zone]}", x, top, w * .235f, 23, dim ? Ink.Muted : c, 14, true, 0, true);
            d.Text($"{axes.Frequencies[t.Band]:0} · {axes.Temperatures[t.Zone]:0}°", x + w * .218f, top, .2f * w, 23, color, 13, false, 1, true);
            d.Text(Signed(t.Margin, 0), x + w * .38f, top, .11f * w, 23, color, 14, false, 1, true);
            var bar = new RectangleF(x + .513f * w, top + 9, .175f * w, 6);
            d.Box(bar, Ink.Edge, 3);
            bar.Width *= (float)Math.Min(Math.Abs(t.Weight), 1);
            d.Box(bar, t.Weight < 0 ? Ink.Red : c, 3);
            d.Text($"{t.Weight * 100:0.#}%", x + .688f * w, top, .145f * w, 23, color, 13, false, 2, true);
            d.Text(Signed(t.Contribution), x + .84f * w, top, .155f * w, 23, color, 14, !dim, 2, true);
        }
    }
}
