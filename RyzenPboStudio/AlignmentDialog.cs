using static RyzenPboStudio.Theme;

namespace RyzenPboStudio;

/// <summary>Owned modeless window. The result remains in the main window when this one closes.</summary>
internal sealed class AlignmentDialog : DpiForm
{
    public AlignmentDialog(AlignmentPage[] pages, int startCo, string cpu)
    {
        Text = L.T("Voltage alignment results");
        TitleIcon = TitleGlyph.Bolt;
        TitleNote = cpu;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        Font = new Font(Theme.FontFamily, 9f);
        BackColor = Theme.Bg;
        ClientSize = new Size(1180, 528);
        Controls.Add(new AlignmentView(pages, startCo) { Dock = DockStyle.Fill });
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        return true;
    }
}

internal readonly record struct PlotScale(double Min, double Max, double Step)
{
    public static PlotScale Fit(IEnumerable<double> values, bool voltage)
    {
        var numbers = values.Where(double.IsFinite).ToList();
        if (voltage) numbers.AddRange([-10, 10]); // Keep the zero line and both sides of the noise band in view.
        if (numbers.Count == 0) return new(0, 100, 25);
        double lo = numbers.Min(), hi = numbers.Max();
        double raw = Math.Max(voltage ? 5 : 10, (hi - lo) / 4);
        double unit = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double step = unit * new[] { 1d, 2d, 5d, 10d }.First(f => unit * f >= raw);
        double min = Math.Floor(lo / step) * step, max = Math.Ceiling(hi / step) * step;
        if (max - min < 2 * step) { min -= step; max += step; }
        return new(min, max, step);
    }

    public float Position(double value) => (float)((value - Min) / (Max - Min));
}

internal sealed class AlignmentView : Panel
{
    private const int W = 1180, H = 528;
    private readonly AlignmentPage[] _pages;
    private readonly ResultColumn[] _columns;
    private readonly string _before;
    internal SegmentToggle Views { get; } = new(L.T("Comparison"), L.T("Result table"));
    internal SegmentToggle Ccds { get; }

    public AlignmentView(AlignmentPage[] pages, int startCo)
    {
        _pages = pages;
        _columns = VoltageAlign.ResultColumns(startCo);
        _before = VoltageAlign.BaselineLabel(startCo);
        DoubleBuffered = ResizeRedraw = true;
        BackColor = Bg;
        Ccds = new SegmentToggle(pages.Select(p => $"CCD {p.Ccd}").ToArray()) { Visible = pages.Length > 1 };
        foreach (var toggle in new[] { Views, Ccds })
        {
            toggle.Font = new Font(Theme.FontFamily, 10f, FontStyle.Bold);
            toggle.BackColor = Bg;
            toggle.SelectedIndexChanged += (_, _) => Invalidate();
            Controls.Add(toggle);
        }
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (Ccds == null || ClientSize.Width == 0) return;
        int pad = (int)Math.Round(20 * ClientSize.Width / (double)W);
        int middle = (int)Math.Round(31 * ClientSize.Height / (double)H);
        Views.Location = new Point(pad, middle - Views.Height / 2);
        Ccds.Location = new Point(ClientSize.Width - pad - Ccds.Width, middle - Ccds.Height / 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 0 || Height <= 0) return;
        using var p = new ResultDrawing(e.Graphics, ClientSize, W, H);
        var page = _pages[Ccds.SelectedIndex];
        if (_pages.Length > 1)
            p.Text(L.T("View by CCD"), Ccds.Left * W / (float)Width - 14, 31, 240, 13, TextMid, false, HorizontalAlignment.Right);
        DrawSummary(p, page);
        p.Box(20, 149, 1140, 359, Surface, 10, Border);
        if (Views.SelectedIndex == 0) DrawCharts(p, page);
        else DrawTable(p, page);
    }

    private static void DrawSummary(ResultDrawing p, AlignmentPage page)
    {
        void Metric(int x, int width, string label, string value, Color color)
        {
            p.Box(x, 63, width, 72, Surface, 8, Border);
            p.Text(label, x + 17, 84, width - 30, 13, TextMid, false, HorizontalAlignment.Left);
            p.Text(value, x + 17, 111, width - 28, 20, color, true, HorizontalAlignment.Left);
        }

        Metric(20, 244, L.T("Peak single-core frequency"), page.PeakBefore == null ? "—" :
               $"{page.PeakBefore:F0} → {page.PeakAfter:F0} MHz", TextHi);
        Metric(274, 231, L.T("Mean frequency change"), page.MeanGain == null ? "—" :
               $"{page.MeanGain:+0.0;-0.0;0.0} MHz", Telemetry);
        Metric(515, 315, L.T("Mean |ΔV| excluding reference"), page.MeanBeforeMv == null ? "—" :
               $"{page.MeanBeforeMv:F2} → {page.MeanAfterMv:F2} mV",
               page.MeanAfterMv <= page.MeanBeforeMv ? ResultDrawing.Green : Danger);
        p.Box(840, 63, 320, 72, Surface, 8, Border);
        p.Text(L.T("Alignment result"), 857, 84, 280, 13, TextMid, false, HorizontalAlignment.Left);
        if (page.Reference is not int reference)
        {
            p.Text(page.InvalidReference ? L.T("Invalid reference measurement") : L.T("No reference core"),
                   857, 111, 226, 16, Danger, true, HorizontalAlignment.Left);
            p.Text("—", 1111, 111, 42, 16, TextMid, true);
            return;
        }
        p.Text(L.F("Reference C{0}", $"{reference:00}"), 857, 111, 114, 16, Gold, true, HorizontalAlignment.Left);
        p.Line(979, 101, 979, 121, Theme.SpinBorder);
        int count = page.Rows.Length - 1;
        p.Text(count == 0 ? "—" : L.F("{0} / {1} aligned", page.Aligned, count), 1069, 111, 154, 16,
               page.Aligned == count ? ResultDrawing.Green : TextHi, true);
    }

    private void DrawCharts(ResultDrawing p, AlignmentPage page)
    {
        var freq = PlotScale.Fit(page.Rows.Where(r => r.Gain.HasValue)
            .SelectMany(r => new[] { r.Before!.Freq, r.After!.Freq }), false);
        var mv = PlotScale.Fit(page.Rows.SelectMany(r => new[] { r.BeforeMv, r.AfterMv }).OfType<double>(), true);
        float Fx(double f) => 151 + freq.Position(f) * 278;
        float Dx(double d) => 632 + mv.Position(d) * 260;
        p.Text(L.T("Single-core frequency") + "  MHz", 125, 175, 248, 15, TextHi, true, HorizontalAlignment.Left);
        p.Text(L.T("Voltage offset at equal frequency") + "  mV", 610, 175, 256, 15, TextHi, true, HorizontalAlignment.Left);
        p.Dot(391, 175, TextMid, Surface);
        p.Text(_before, 432, 175, 67, 12, TextMid);
        p.Dot(482, 175, Telemetry);
        p.Text(L.T("final"), 527, 175, 74, 12, TextMid);
        var band = Color.FromArgb(20, 56, 51);
        double noise = FvAnalysis.NoiseFloor * 1000;
        p.Box(886, 169, 22, 12, band, 2);
        p.Text(L.F("Target ±{0} mV", noise), 918, 175, 216, 13, TextMid, false, HorizontalAlignment.Left);
        p.Line(35, 197, 1145, 197, Border);
        p.Line(597, 161, 597, 491, Border);
        p.Text(L.T("Core"), 73, 215, 74, 12, TextMid, true);
        p.Text(L.T("final"), 488, 215, 63, 12, TextMid, true);
        p.Text(L.T("Change"), 552, 215, 72, 12, TextMid, true);
        p.Text(L.T("Final ΔV"), 956, 215, 84, 12, TextMid, true);
        p.Text("CO", 1029, 215, 47, 12, TextMid, true);
        p.Text(L.T("Status"), 1101, 215, 96, 12, TextMid, true);
        p.Box(Dx(-noise), 229, Dx(noise) - Dx(-noise), 261, band, 2);
        void Ticks(PlotScale axis, Func<double, float> position)
        {
            for (double v = axis.Min; v <= axis.Max; v += axis.Step)
            {
                float x = position(v);
                p.Text(v.ToString("0"), x, 215, 48, 12, v == 0 ? ResultDrawing.Green : TextMid);
                p.Line(x, 229, x, 490, v == 0 ? Color.FromArgb(41, 111, 89) : Border, 1, v != 0);
            }
        }
        Ticks(freq, Fx);
        Ticks(mv, Dx);
        void Pair(float start, float end, float y, Color ink)
        {
            p.Line(start, y, end, y, Color.FromArgb(150, ink), 2.5f);
            p.Dot(start, y, TextMid, Surface);
            p.Dot(end, y, ink);
        }
        for (int i = 0; i < page.Rows.Length; i++)
        {
            var row = page.Rows[i];
            float y = 228 + (i + .5f) * 264 / page.Rows.Length;
            p.Core(row.Core, 75, y);
            if (row.Gain is double gain)
            {
                Pair(Fx(row.Before!.Freq), Fx(row.After!.Freq), y, Telemetry);
                p.Text($"{gain:+0;-0;0}", 552, y, 74, 13, Telemetry);
            }
            else p.Text("—", 552, y, 74, 13, TextMid);
            p.Text(AlignmentRow.Usable(row.After) ? $"{row.After!.Freq:F0}" : "—", 488, y, 65, 13, TextHi, true);
            bool reference = row.Status == "reference";
            Color color = row.Abnormal ? Danger : reference ? Gold :
                          row.Aligned ? ResultDrawing.Green : row.AfterMv == null ? TextMid : TextHi;
            if (reference) p.Dot(Dx(0), y, color);
            else if (row.BeforeMv is double a && row.AfterMv is double b) Pair(Dx(a), Dx(b), y, color);
            else if (row.AfterMv is double final) p.Dot(Dx(final), y, color);
            string dv = reference ? "0.0" : row.AfterMv == null ? "—" : AlignmentRow.DeltaLabel(row.AfterMv, true);
            p.Text(dv, 956, y, 85, 13, color, true);
            p.Text(row.Co.ToString(), 1029, y, 49, 13, TextHi, true);
            p.Text(row.ShortStatus, 1101, y, 99, 13, color);
        }
    }

    private void DrawTable(ResultDrawing p, AlignmentPage page)
    {
        int[] x = [62, 130, 207, 292, 382, 478, 570, 657, 740, 834, 1012];
        int[] widths = [60, 60, 73, 85, 85, 88, 88, 81, 81, 96, 248];
        for (int c = 0; c < _columns.Length; c++)
        {
            var column = _columns[c];
            if (column.Group != null && (c == 0 || _columns[c - 1].Group != column.Group))
                p.Text(column.Group, (x[c] + x[c + 1]) / 2, 170, 166, 13, TextHi, true);
            p.Text(column.Header, x[c], column.Group != null ? 191 : 181, widths[c], 12, TextMid, true);
        }
        p.Line(35, 206, 1145, 206, Border);
        float height = 286f / page.Rows.Length;
        for (int i = 0; i < page.Rows.Length; i++)
        {
            var row = page.Rows[i];
            var cells = row.Cells();
            if ((i & 1) != 0) p.Box(33, 209 + i * height, 1114, height, Theme.SurfaceAlt);
            for (int c = 0; c < cells.Length; c++)
            {
                Color color = _columns[c].Dim ? TextMid : !_columns[c].Status ? TextHi :
                    row.Abnormal ? Danger : row.Status == "reference" ? Gold : row.Aligned ? ResultDrawing.Green : TextHi;
                p.Text(cells[c], x[c], 209 + (i + .5f) * height, widths[c], 13, color);
            }
        }
    }
}
