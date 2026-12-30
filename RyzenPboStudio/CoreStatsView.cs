namespace RyzenPboStudio;

/// <summary>Current test, split by physical CCD. Selecting a row shows only writes that changed that slot.</summary>
internal sealed class CoreStatsView : Control
{
    private const int W = 699, H = 397, FirstRow = 69, TableHeight = 192, PageSteps = 5;
    private TestReport? _report;
    private ResultCore[][] _ccds = [];
    private int _selected = -1, _page, _activeCcd = -1;
    private int _pageCount;
    internal int Highlight { get; private set; } = -1;
    private long _refreshAt;

    public SegmentToggle Selector { get; } = new("CCD 0", "CCD 1")
    {
        Font = new Font(Theme.FontFamily, 9f, FontStyle.Bold), Visible = false,
    };
    public bool HasTwoCcds => _ccds.Length > 1;

    public CoreStatsView()
    {
        DoubleBuffered = ResizeRedraw = true;
        BackColor = Theme.Surface;
        TabStop = true;
        Selector.SelectedIndexChanged += (_, _) => ResetSelection();
    }

    public void Bind(TestReport report, ResultCore[] cores)
    {
        _report = report;
        _ccds = cores.GroupBy(c => c.Ccd).Select(g => g.ToArray()).ToArray();
        _activeCcd = -1;
        Selector.SelectIndex(0);
        ResetSelection();
    }

    private void ResetSelection()
    {
        _selected = Highlight = -1;
        _page = _pageCount = 0;
        Invalidate();
    }

    // Called by the existing log timer while testing. No UI polling thread or additional hardware reads.
    public void RefreshProgress()
    {
        if (!Visible || Environment.TickCount64 < _refreshAt) return;
        _refreshAt = Environment.TickCount64 + 500;
        Invalidate();
    }

    private ResultCore[] Rows => _ccds.Length == 0 ? [] : _ccds[Selector.SelectedIndex];

    private void SelectRow(int row)
    {
        if (row < 0 || row >= Rows.Length) return;
        _selected = Highlight = row;
        _page = _pageCount = 0;
        Invalidate();
    }

    internal void MovePage(int direction)
    {
        if (Highlight < 0 || Highlight >= Rows.Length || _pageCount == 0) return;
        _selected = Highlight;
        _page = Math.Clamp(_page + direction, 0, _pageCount);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || Width <= 0 || Height <= 0) return;
        Focus();
        int x = e.X * W / Width, y = e.Y * H / Height;
        if (y >= FirstRow && y < FirstRow + TableHeight)
            SelectRow((y - FirstRow) * Rows.Length / TableHeight);
        else if (_pageCount > 0 && y >= 270 && y < 302 && x >= 290 && x < 410)
            MovePage(x < 350 ? 1 : -1);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_pageCount > 0) MovePage(Math.Sign(e.Delta));
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Up or Keys.Down)
            SelectRow(Highlight + (e.KeyCode == Keys.Up ? -1 : 1));
        if (_pageCount > 0 && e.KeyCode is Keys.Left or Keys.Right) MovePage(e.KeyCode == Keys.Left ? 1 : -1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 0 || Height <= 0) return;
        using var p = new ResultDrawing(e.Graphics, ClientSize, W, H);
        if (_report == null || _ccds.Length == 0)
        {
            p.Text(L.T("Start a stress test to see core statistics"), W / 2, H / 2, W - 20, 14, Theme.TextMid);
            return;
        }
        var data = _report.CoreSnapshot();
        int active = Array.FindIndex(_ccds, cc => cc.Any(c => data.ActiveCores?.Contains(c.Slot) == true));
        if (active >= 0 && active != _activeCcd)
        {
            _activeCcd = active;
            Selector.SelectIndex(active);
        }
        var slots = Rows;
        var rows = slots.Select(c => data.ForCore(c.Slot)).ToArray();
        int selection = _selected;
        if (selection < 0 || selection >= slots.Length)
        {
            selection = Math.Max(0, Array.FindIndex(slots, c => data.InScope(c.Slot)));
            for (int i = 0; i < rows.Length; i++)
                if (data.InScope(slots[i].Slot) && rows[i].Errors > rows[selection].Errors) selection = i;
        }
        Highlight = selection;
        Header(p, data);
        int[] x = [40, 103, 177, 257, 344, 438, 533, 641];
        string[] titles = [L.T("Core"), L.T("Rank"), L.T("Initial CO"), L.T("Current CO"), L.T("Core errors"),
                           L.T("Group steps"), L.T("CO backed off"), L.T("Last error")];
        p.Box(0, 43, W, 26, Theme.SurfaceAlt, 4);
        for (int i = 0; i < titles.Length; i++)
            p.Text(titles[i], x[i], 56, i < 2 ? 59 : i < 4 ? 74 : i < 7 ? 89 : 109, 12, Theme.TextMid, true);
        float dy = TableHeight / (float)slots.Length;
        for (int i = 0; i < slots.Length; i++)
        {
            var c = slots[i];
            var row = rows[i];
            float y = FirstRow + (i + .5f) * dy;
            bool selected = i == selection;
            if (selected)
            {
                p.Box(0, y - dy / 2, W, dy, Color.FromArgb(26, 48, 66), 3);
                p.Box(0, y - dy / 2 + 1, 3, dy - 2, Theme.Telemetry, 1);
            }
            else if (i % 2 == 1) p.Box(0, y - dy / 2, W, dy, Color.FromArgb(25, 32, 43));
            p.Core(c, x[0], y, selected);
            p.Text(SingleCoreBoost.RankLabel(c.Rank), x[1], y, 50, 12, c.Medal == 1 ? Theme.Gold : c.Medal == 2 ? Theme.Silver : Theme.TextMid, c.Medal > 0);
            p.Text(row.Initial?.ToString() ?? "—", x[2], y, 66, 13, Theme.TextMid);
            p.Text(row.Current?.ToString() ?? "—", x[3], y, 66, 13, selected ? Theme.Telemetry : Theme.TextHi, true);
            string Count(int n) => n == 0 && !data.InScope(c.Slot) ? "—" : L.F("{0}×", n);
            p.Text(Count(row.Errors), x[4], y, 87, 13, row.Errors > 0 ? Theme.Danger : Theme.TextMid, row.Errors > 0);
            p.Text(Count(row.GroupBackoffs), x[5], y, 87, 13, row.GroupBackoffs > 0 ? Theme.Telemetry : Theme.TextMid);
            bool uncertain = data.Unconfirmed.Contains(c.Slot);
            string total = row.Total == 0 ? "—" : $"+{row.Total}";
            p.Text(uncertain ? total + " ?" : total, x[6], y, 84, 13,
                   uncertain ? ResultDrawing.Amber : row.Errors > 0 ? Theme.TextHi : Theme.TextMid, row.Errors > 0);
            p.Text(row.LastError?.ToString("HH:mm:ss") ?? "—", x[7], y, 105, 12.5f, row.Errors > 0 ? Theme.TextHi : Theme.TextLo);
        }
        Timeline(p, slots[selection].Slot, rows[selection], data);
    }

    private static string Phase(string? test) => test?.Contains('+') == true ? L.T("Combined")
        : test == "VSTv3" ? "VT3" : test ?? "";

    internal static string StepLabel(BackoffStep step) => step.Kind == "crash_recovery" ? L.T("Recovery")
        : Phase(step.Test) + " · " + L.F("Round {0}", step.Round);

    internal static string ProgressLabel(CoreReport data) => data.Outcome switch
    {
        TestOutcome.Running when data.Rounds == 0 => L.T("Preparing…"),
        TestOutcome.Running => Phase(data.Test) + "   " + L.F("Round {0}", $"{data.Round} / {data.Rounds}"),
        TestOutcome.Passed => L.T("Test passed"),
        TestOutcome.Stopped => L.T("Stopped"),
        TestOutcome.Restarted => L.T("Restarted"),
        TestOutcome.LaunchFailed => L.T("y-cruncher failed to start"),
        TestOutcome.WriteFailed => L.T("CO apply failed"),
        TestOutcome.CoLimit => L.T("CO limit reached"),
        _ => L.T("Test failed"),
    };

    private static void Header(ResultDrawing p, CoreReport data)
    {
        var elapsed = (data.End ?? DateTime.Now) - data.History.Start;
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        var ink = data.Outcome == TestOutcome.Passed ? ResultDrawing.Green :
            data.Outcome == TestOutcome.Running ? Theme.Telemetry :
            data.Outcome is TestOutcome.Stopped or TestOutcome.Restarted ? Theme.TextMid : Theme.Danger;
        p.Text(ProgressLabel(data), 80, 13, 157, 14, ink, true);
        foreach (int x in new[] { 158, 341, 500 }) p.Line(x, 4, x, 21, Theme.SpinBorder);
        p.Text(L.T("Elapsed"), 203, 13, 82, 12.5f, Theme.TextMid);
        p.Text($"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}", 293, 13, 92, 14, Theme.TextHi, true);
        p.Text(L.T("Named errors"), 392, 13, 98, 12.5f, Theme.TextMid);
        p.Text(L.F("{0}×", data.NamedErrors), 469, 13, 56, 14, data.NamedErrors > 0 ? Theme.Danger : Theme.TextMid, true);
        p.Text(L.T("Unlocated crashes"), 569, 13, 133, 12.5f, Theme.TextMid);
        p.Text(L.F("{0}×", data.Crashes), 668, 13, 59, 14, Theme.Telemetry, true);
        p.Box(0, 29, W, 4, Theme.SpinButton, 2);
        if (data.Rounds > 0) p.Box(0, 29, W * Math.Min(1f, data.Passed / (float)data.Rounds), 4, Theme.Telemetry, 2);
    }

    private void Timeline(ResultDrawing p, int slot, CoreResult row, CoreReport data)
    {
        p.Box(1, 270, W - 2, 125, Theme.WellBg, 7, Theme.Border);
        p.Text($"C{slot:00}", 29, 287, 45, 14, Theme.Telemetry, true);
        p.Text(L.T("CO history"), 109, 287, 111, 13, Theme.TextHi, true);
        p.Text(L.F("{0}×", row.Steps.Count) + $"   ·   +{row.Total}", 221, 287, 108, 12.5f, Theme.TextMid);
        bool active = data.InScope(slot);
        bool uncertain = data.Unconfirmed.Contains(slot);
        p.Text(uncertain ? L.T("Backoff unconfirmed") :
               active ? L.F("Passed with current settings: {0}", data.Passed) : L.T("Outside this test scope"),
               684, 287, 257, 13, uncertain ? ResultDrawing.Amber : active ? ResultDrawing.Green : Theme.TextMid, true, HorizontalAlignment.Right);
        p.Line(13, 302, 686, 302, Theme.Border);
        _pageCount = Math.Max(0, (row.Steps.Count - 1) / PageSteps);
        _page = Math.Min(_page, _pageCount);
        if (_pageCount > 0)
        {
            p.Text("‹", 303, 286, 26, 20, _page < _pageCount ? Theme.TextHi : Theme.TextLo);
            p.Text($"{_pageCount + 1 - _page}/{_pageCount + 1}", 350, 287, 60, 12, Theme.TextMid);
            p.Text("›", 395, 286, 26, 20, _page > 0 ? Theme.TextHi : Theme.TextLo);
        }
        if (row.Steps.Count == 0)
        {
            p.Text(uncertain ? L.T("CO apply failed") : L.T("No CO backoff on this core"), 350, 347, 620, 13, Theme.TextMid);
            return;
        }
        int end = row.Steps.Count - _page * PageSteps;
        int start = Math.Max(0, end - PageSteps);
        var steps = row.Steps.GetRange(start, end - start);
        int low = steps.Min(s => s.From), high = steps.Max(s => s.To);
        float Y(int co) => 349 - 24f * (co - low) / Math.Max(1, high - low);
        float X(int j) => 59 + j * 580f / steps.Count;
        float prevY = Y(steps[0].From);
        p.Dot(X(0), prevY, Theme.TextMid, Theme.WellBg);
        p.Text(steps[0].From.ToString(), X(0), prevY - 12, 55, 13, Theme.TextHi, true);
        bool first = start == 0 && row.Initial == steps[0].From;
        p.Text(first ? L.T("Initial") : L.T("Before"), X(0), 366, 108, 12, Theme.TextMid);
        p.Text(first ? data.History.Start.ToString("HH:mm:ss") : "—", X(0), 383, 98, 12, Theme.TextMid);
        for (int j = 1; j <= steps.Count; j++)
        {
            var step = steps[j - 1];
            bool named = step.Kind == "core_error";
            var color = named ? Theme.Danger : Theme.Telemetry;
            float x = X(j), y = Y(step.To), mid = (x + X(j - 1)) / 2;
            if (j == 1 || steps[j - 2].To == step.From)
            {
                p.Line(X(j - 1) + 4, prevY, mid, prevY, color, 1.8f);
                p.Line(mid, prevY, mid, y, color, 1.8f);
                p.Line(mid, y, x, y, color, 1.8f);
            }
            if (named) p.Dot(x, y, color, Theme.WellBg);
            else p.Box(x - 3.5f, y - 3.5f, 7, 7, color, 1);
            p.Text(step.To.ToString(), x, y - 12, 56, 13, Theme.TextHi, true);
            p.Text(StepLabel(step), x, 366, 111, 12, color);
            string source = named ? L.T("Own") : L.T("Group");
            p.Text(source + " · " + step.Time.ToString("HH:mm:ss"), x, 383, 111, 12, Theme.TextMid);
            prevY = y;
        }
    }
}
