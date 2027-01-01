using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RyzenPboStudio;

/// <summary>One monitor poll round of HTFmax readings; MHz values are at the 100 MHz BCLK reference.
/// OnsetByCap reads the onset from HtfCap where another cap holds Limit down under load.</summary>
internal readonly record struct HtfSample(float Tctl, double Fmax, double Limit, double HtfCap, bool Htf, int ThmLimit, bool OnsetByCap = false);

/// <summary>HTFmax test window. Start runs a synthetic load on every logical CPU and raises its duty cycle linearly
/// from 0 to 100 %, and ends at the temperature limit, a plateau or a time cap; Watch only records without load.
/// Samples come from the monitor's poll loop and are plotted against Tctl.</summary>
internal static class HtfTestDialog
{
    private const int RampMs = 240_000;     // duty cycle 0 → 100 % over this time
    private const int MaxLoadMs = 360_000;
    private const int PlateauMs = 30_000;   // after the ramp, stop once Tctl rose less than 1 °C over this window
    private const int LoadHeavyPct = 100;   // SyntheticLoad: pure brute-force path, the heaviest
    private const float ThmMarginC = 2f, ThmFallbackC = 95f;

    public const int MaxSeconds = MaxLoadMs / 1000;

    private enum Phase { Idle, Heating, Watching }

    internal sealed record Rec(double Sec, HtfSample S);

    /// <summary>One load per logical CPU at 0 %, with the duty windows spread over their period.</summary>
    private static List<SyntheticLoad> StartLoads(CancellationToken ct)
    {
        int logical = Math.Min(Environment.ProcessorCount, 64);
        var loads = new List<SyntheticLoad>();
        try
        {
            for (int i = 0; i < logical && !ct.IsCancellationRequested; i++)
                loads.Add(new SyntheticLoad(1UL << i, LoadHeavyPct, (double)i / logical) { DutyPct = 0 });
            return loads;
        }
        catch
        {
            foreach (var l in loads) l.Dispose();
            throw;
        }
    }

    /// <summary>Whether a load that has run for <paramref name="elapsed"/> seconds is done: at the temperature limit, on a
    /// plateau after the ramp, or at the time cap. Full load began at <paramref name="fullAt"/>, -1 before that.</summary>
    private static bool IsDone(List<Rec> records, HtfSample? last, double now, double elapsed, double fullAt)
    {
        float limitC = last is { ThmLimit: > 0 } l ? l.ThmLimit - ThmMarginC : ThmFallbackC;
        bool hot = last is { } cur && cur.Tctl >= limitC;
        bool plateau = false;
        if (fullAt >= 0 && now - fullAt >= PlateauMs / 1000.0 && last is { } c2)
        {
            var past = records.LastOrDefault(r => r.Sec <= now - PlateauMs / 1000.0);
            plateau = past != null && c2.Tctl - past.S.Tctl < 1f;
        }
        return hot || plateau || elapsed >= MaxLoadMs / 1000.0;
    }

    private static int RampDuty(double elapsed) => (int)Math.Min(100, elapsed * 1000 * 100 / RampMs);

    internal static bool Usable(HtfSample s) =>
        s.Tctl > 0 && float.IsFinite(s.Tctl) && s.Limit > 0 && double.IsFinite(s.Limit);

    internal static int? NextDuty(double elapsed, double? lastAt, int intervalMs)
    {
        if (elapsed - (lastAt ?? 0) > 10 + 3 * intervalMs / 1000.0) return null;
        return lastAt == null ? 0 : RampDuty(elapsed);
    }

    private static void LogSummary(List<Rec> records)
    {
        if (records.Count == 0) return;
        var (onset, minLim, minAt) = HtfChart.Summary(records);
        string found = records[^1].S.OnsetByCap ? "HTFmax test: onset ≈ {0} °C, lowest HTFmax {1} MHz at {2} °C"
                                                : "HTFmax test: onset ≈ {0} °C, lowest Freq Limit {1} MHz at {2} °C";
        Log.Write(onset is { } t
            ? L.F(found, t, minLim.ToString("F0"), minAt.ToString("F0"))
            : L.F("HTFmax test: no HTFmax limit seen, highest Tctl {0} °C", records.Max(r => r.S.Tctl).ToString("F1")));
    }

    /// <summary>Shared load loop for the dialog and MCP. A stalled UI cannot stall the telemetry timeout.</summary>
    public static HtfResult? Run(MonitorView monitor, CancellationToken ct, IProgress<int>? progress = null)
    {
        var records = new List<Rec>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool invalid = false;
        void OnSample(HtfSample s)
        {
            lock (records)
            {
                if (!Usable(s)) invalid = true;
                else records.Add(new Rec(clock.Elapsed.TotalSeconds, s));
            }
        }
        int interval = AppSettings.Current.MonitorIntervalMs;
        List<SyntheticLoad> loads = [];
        List<Rec> got = [];
        monitor.HtfSampled += OnSample;
        try
        {
            double fullAt = -1;
            int previous = -1;
            while (!ct.WaitHandle.WaitOne(500))
            {
                double now = clock.Elapsed.TotalSeconds;
                int? duty;
                lock (records)
                {
                    got = new(records);
                    duty = invalid ? null : NextDuty(now, got.LastOrDefault()?.Sec, interval);
                }
                if (duty == null)
                {
                    Log.Write(L.T("HTFmax test stopped because temperature or frequency readings are missing or invalid"), "ERROR");
                    return null;
                }
                if (got.Count == 0) continue;
                if (IsDone(got, got[^1].S, now, now, fullAt)) break;
                if (loads.Count == 0) loads = StartLoads(ct);
                if (ct.IsCancellationRequested) break;
                foreach (var l in loads) l.DutyPct = duty.Value;
                if (duty != previous) progress?.Report(previous = duty.Value);
                if (duty == 100 && fullAt < 0) fullAt = now;
            }
        }
        finally
        {
            monitor.HtfSampled -= OnSample;
            foreach (var l in loads) l.Dispose();
        }
        if (got.Count == 0) return null;
        LogSummary(got);
        return new HtfResult(HtfChart.Summary(got).Onset, Math.Round(got[^1].S.Fmax), Math.Round(got.Max(r => r.S.Tctl), 1),
            HtfChart.Table(got).Select(p => new HtfPoint(p.T, Math.Round(p.Limit), p.Cap is { } c ? Math.Round(c) : null, p.Onset)).ToList());
    }

    /// <summary>Model number from the brand string, e.g. "9950X" from "AMD Ryzen 9 9950X 16-Core Processor".</summary>
    private static string CpuModel()
    {
        var m = Regex.Match(SystemInfo.GetCpuName() ?? "", @"\b\d{4}[A-Z0-9]*\b");
        return m.Success ? m.Value : "CPU";
    }

    /// <param name="blocked">Why the load cannot start now; null when it can.</param>
    public static DpiForm Create(MonitorView monitor, Func<string?> blocked, Action<CancellationTokenSource?> setHeating)
    {
        var bodyFont = new Font(Theme.FontFamily, 9.5F);
        var titleFont = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold);
        var capFont = new Font(Theme.FontFamily, 8.5F);
        var valueFont = new Font(Theme.FontFamily, 13F, FontStyle.Bold);
        var chartFont = new Font(Theme.FontFamily, 8.5F);
        var tips = new ToolTip { AutoPopDelay = 12000, InitialDelay = 350, ReshowDelay = 120 };

        var dlg = new DpiForm
        {
            Text = L.T("HTFmax Test"),
            TitleIcon = TitleGlyph.Bolt,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Theme.Bg,
            ForeColor = Theme.TextHi,
            Font = bodyFont,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        dlg.HandleCreated += (_, _) => DarkTitleBar.Apply(dlg.Handle);
        dlg.Disposed += (_, _) =>
        {
            foreach (var d in new IDisposable[] { bodyFont, titleFont, capFont, valueFont, chartFont, tips }) d.Dispose();
        };

        const int W = 640, TileGap = 8;
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Padding = new Padding(20, 16, 20, 18),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, W));
        dlg.Controls.Add(root);

        // Readout tiles: Tctl, Fmax, Freq Limit, HTFmax onset.
        var tiles = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 4,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 10),
        };
        int tileW = (W - TileGap * 3) / 4;
        Label Tile(int col, string caption)
        {
            var card = new Card { Fill = Theme.Surface, Stroke = Theme.Border, Radius = 8, BackColor = Theme.Bg,
                                  Size = new Size(tileW, 56), Padding = new Padding(12, 7, 10, 6),
                                  Margin = new Padding(col == 0 ? 0 : TileGap, 0, 0, 0) };
            var value = new Label { Text = "--", Dock = DockStyle.Fill, AutoSize = false, Font = valueFont,
                                    ForeColor = Theme.TextHi, BackColor = Theme.Surface, TextAlign = ContentAlignment.MiddleLeft };
            var cap = new Label { Text = caption, Dock = DockStyle.Top, AutoSize = false, Height = 18, Font = capFont,
                                  ForeColor = Theme.TextLo, BackColor = Theme.Surface };
            card.Controls.Add(value);
            card.Controls.Add(cap);
            tiles.Controls.Add(card, col, 0);
            return value;
        }
        var tctlVal = Tile(0, "Tctl");
        var fmaxVal = Tile(1, "Fmax");
        var limVal = Tile(2, "Freq Limit");
        var onsetVal = Tile(3, L.T("HTFmax onset"));
        root.Controls.Add(tiles);

        var records = new List<Rec>();
        var chart = new HtfChart(records) { Size = new Size(W, 280), Font = chartFont, Margin = new Padding(0, 0, 0, 12) };
        root.Controls.Add(chart);

        // Action bar: status on the left, Export CSV, Watch only and Start (Stop while running) on the right.
        var bar = new TableLayoutPanel
        {
            ColumnCount = 4,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Size = new Size(W, 34),
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int c = 0; c < 3; c++) bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var status = new Label { Text = L.T("Ready"), AutoSize = true, ForeColor = Theme.TextMid, BackColor = Theme.Bg,
                                 Font = bodyFont, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
        PillButton NewButton(string text, bool primary, int width) => new()
        {
            Text = text,
            Size = new Size(width, 34),
            Radius = 8,
            BackColor = Theme.Bg,
            Normal = primary ? Theme.Accent : Theme.SurfaceAlt,
            Hover = primary ? Theme.AccentHover : Theme.SurfaceHover,
            Outline = primary ? Color.Empty : Theme.Border,
            ForeColor = primary ? Theme.AccentText : Theme.TextHi,
            Font = primary ? titleFont : bodyFont,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 0, 0, 0),
        };
        var export = NewButton(L.T("Export CSV"), false, 96);
        var watch = NewButton(L.T("Watch only"), false, 96);
        var start = NewButton(L.T("Start test"), true, 104);
        tips.SetToolTip(start, L.T("Ramps a load onto every thread and records the curve"));
        tips.SetToolTip(watch, L.T("Records the curve without load"));
        bar.Controls.Add(status, 0, 0);
        bar.Controls.Add(export, 1, 0);
        bar.Controls.Add(watch, 2, 0);
        bar.Controls.Add(start, 3, 0);
        root.Controls.Add(bar);

        var phase = Phase.Idle;
        CancellationTokenSource? heating = null;
        bool closeAfterStop = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        DateTime testStart = DateTime.Now;

        double Now() => clock.Elapsed.TotalSeconds;

        void SetPhase(Phase p, string text, Color color)
        {
            phase = p;
            status.Text = text;
            status.ForeColor = color;
            bool running = p != Phase.Idle;
            start.Text = running ? L.T("Stop") : L.T("Start test");
            watch.Enabled = export.Enabled = !running;
            chart.Interactive = !running;
            chart.Invalidate();
        }

        async Task HeatAsync()
        {
            using var cts = new CancellationTokenSource();
            setHeating(heating = cts);
            SetPhase(Phase.Heating, L.T("Preparing…"), Theme.Warn);
            var progress = new Progress<int>(pct =>
            {
                if (heating == cts && !cts.IsCancellationRequested)
                    status.Text = L.F("Heating · load {0}%", pct);
            });
            try
            {
                var result = await Task.Run(() =>
                {
                    KeepAwake.Begin();
                    try { return Run(monitor, cts.Token, progress); }
                    finally { KeepAwake.End(); }
                });
                if (dlg.IsDisposed) return;
                if (cts.IsCancellationRequested) SetPhase(Phase.Idle, L.T("Stopped"), Theme.TextMid);
                else if (result == null) SetPhase(Phase.Idle, L.T("Failed, see the run log"), Theme.Danger);
                else SetPhase(Phase.Idle, L.T("Done"), Theme.Success);
            }
            catch (Exception e)
            {
                if (!dlg.IsDisposed) SetPhase(Phase.Idle, e.Message, Theme.Danger);
            }
            finally
            {
                setHeating(heating = null);
                if (!dlg.IsDisposed && closeAfterStop) dlg.Close();
            }
        }

        void OnSample(HtfSample s)
        {
            if (!Usable(s))
            {
                tctlVal.Text = limVal.Text = "--";
                return;
            }
            tctlVal.Text = $"{s.Tctl:F1} °C";
            fmaxVal.Text = s.Fmax > 0 ? $"{s.Fmax:F0}" : "--";
            limVal.Text = $"{s.Limit:F0}";
            limVal.ForeColor = s.Htf ? Theme.Warn : Theme.TextHi;
            if (records.Count == 0 && chart.LiveFmax != s.Fmax)
            {
                chart.LiveFmax = s.Fmax;
                chart.Invalidate();
            }
            if (phase == Phase.Idle) return;
            records.Add(new Rec(Now(), s));
            var (onset, _, _) = HtfChart.Summary(records);
            onsetVal.Text = onset is { } t ? $"≈ {t} °C" : "--";
            chart.Invalidate();
        }
        monitor.HtfSampled += OnSample;

        void Begin(Phase p)
        {
            records.Clear();
            testStart = DateTime.Now;
            onsetVal.Text = "--";
            chart.Invalidate();
            if (p == Phase.Heating) _ = HeatAsync();
            else SetPhase(Phase.Watching, L.T("Recording"), Theme.Telemetry);
        }

        start.Click += (_, _) =>
        {
            if (heating != null)
            {
                heating.Cancel();
                status.Text = L.T("Stopping...");
                return;
            }
            if (phase == Phase.Watching)
            {
                LogSummary(records);
                SetPhase(Phase.Idle, L.T("Stopped"), Theme.TextMid);
                return;
            }
            if (blocked() is { } why)
            {
                ThemedDialog.Show(dlg, why, L.T("HTFmax Test"));
                return;
            }
            Begin(Phase.Heating);
        };
        watch.Click += (_, _) => { if (phase == Phase.Idle) Begin(Phase.Watching); };

        export.Click += (_, _) =>
        {
            if (records.Count == 0) return;
            using var save = new SaveFileDialog
            {
                Filter = "CSV|*.csv",
                FileName = $"{CpuModel()}_HTFmax_test_{testStart:yyyyMMdd_HHmmss}.csv",
            };
            if (save.ShowDialog(dlg) != DialogResult.OK) return;
            // Summary of the marked points (every 5 °C and the HTFmax onset), with the values the chart shows.
            var (onset, _, _) = HtfChart.Summary(records);
            var sb = new StringBuilder();
            sb.Append($"CPU,{SystemInfo.GetCpuName()}\r\n");
            sb.Append(string.Create(CultureInfo.InvariantCulture, $"Fmax_MHz,{records[^1].S.Fmax:F0}\r\n"));
            sb.Append($"HTFmax_onset_C,{onset?.ToString(CultureInfo.InvariantCulture) ?? ""}\r\n");
            sb.Append("Temp_C,FreqLimit_MHz,HTFmax_MHz,Point\r\n");
            foreach (var row in HtfChart.Table(records))
                sb.Append(string.Create(CultureInfo.InvariantCulture,
                    $"{row.T},{row.Limit:F0},{(row.Cap is { } c ? c.ToString("F0", CultureInfo.InvariantCulture) : "")},{(row.Onset ? "onset" : "")}\r\n"));
            try { File.WriteAllText(save.FileName, sb.ToString(), new UTF8Encoding(false)); }
            catch (Exception e) { ThemedDialog.Show(dlg, e.Message, L.T("HTFmax Test")); }
        };

        dlg.FormClosing += (_, e) =>
        {
            // The main window asks before it closes during a test.
            if (heating == null || e.CloseReason == CloseReason.FormOwnerClosing) return;
            heating.Cancel();
            if (e.CloseReason == CloseReason.UserClosing) closeAfterStop = e.Cancel = true;
        };
        dlg.FormClosed += (_, _) =>
        {
            monitor.HtfSampled -= OnSample;
            if (phase == Phase.Watching) LogSummary(records);
        };

        return dlg;
    }

    /// <summary>Freq Limit and the HTFmax cap averaged per 1 °C of Tctl and drawn as monotone cubic curves (no
    /// overshoot at the Fmax knee), raw samples as faint dots, Fmax as a dashed line and the HTFmax onset marked.
    /// Points every 5 °C are marked on the curve; while idle they can be picked with the mouse to read their values. Drawn from the
    /// current size, so it follows DPI and window-zoom scaling.</summary>
    internal sealed class HtfChart : Control
    {
        private const float DesignH = 280f;
        private static readonly Color LimitColor = Theme.Telemetry, CapColor = Theme.Warn, FmaxColor = Theme.TextLo;
        private readonly List<Rec> _records;
        private int? _hoverT;
        private RectangleF _plot;
        private double _tMin, _tMax;
        private int _firstT, _lastT;

        private const int PointStepC = 5;   // curve points are marked, and picked, every 5 °C, plus the HTFmax onset
        private int[] _points = Array.Empty<int>();

        private static int[] Points(int first, int last, int? onset)
        {
            var pts = new SortedSet<int>();
            for (int t = (int)Math.Ceiling(first / (double)PointStepC) * PointStepC; t <= last; t += PointStepC) pts.Add(t);
            if (onset is { } on) pts.Add(on);
            return pts.ToArray();
        }

        private static (Curve Limit, Curve? Cap) Curves(List<Bin> bins)
        {
            var capBins = bins.Where(b => b.Cap > 0).ToList();
            return (new Curve(bins.Select(b => ((double)b.T, b.Limit, b.LimBlock)).ToList()),
                    capBins.Count > 0 ? new Curve(capBins.Select(b => ((double)b.T, b.Cap, b.CapBlock)).ToList()) : null);
        }

        private static double? CapAt(Curve? cap, int t) => cap != null && t >= cap.First && t <= cap.Last ? cap.Eval(t) : null;

        /// <summary>The marked points with the fitted values, as the chart shows them.</summary>
        public static List<(int T, double Limit, double? Cap, bool Onset)> Table(List<Rec> records)
        {
            var bins = Bins(records);
            if (bins.Count == 0) return new();
            var (lim, cap) = Curves(bins);
            int? onset = Onset(bins, records[^1].S);
            return Points(bins[0].T, bins[^1].T, onset).Select(t => (t, lim.Eval(t), CapAt(cap, t), t == onset)).ToList();
        }
        private int? _onset;

        /// <summary>Fmax drawn on the empty chart before any sample is recorded.</summary>
        public double LiveFmax { get; set; }

        /// <summary>The 5 °C points can be picked with the mouse.</summary>
        public bool Interactive { get; set; }

        public HtfChart(List<Rec> records)
        {
            _records = records;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        private const double OnsetTolMHz = 10;    // within this of Fmax a bucket still counts as at Fmax
        private const double OnsetDropMHz = 25;   // the last bucket must be this far below Fmax for an onset

        // Raw: bucket mean of Freq Limit; Limit / Cap: fitted values. LimBlock / CapBlock: buckets pooled into one
        // level by the non-increasing fit share an id.
        private sealed record Bin(int T, double Raw, double Limit, double Cap, int LimBlock, int CapBlock);

        // Buckets skipped between two consecutive samples get a value interpolated at the bucket temperature.
        // Tctl stalls while the limit keeps falling, so bucket means scatter around the true curve: each series is
        // smoothed with a penalty on slope changes, then fitted non-increasing (HTFmax only lowers the limit as
        // temperature rises) and kept within the measured range.
        private static List<Bin> Bins(List<Rec> records)
        {
            var acc = new SortedDictionary<int, (double Lim, int NLim, double Cap, int NCap)>();
            void Add(int t, double lim, double cap)
            {
                acc.TryGetValue(t, out var a);
                acc[t] = (a.Lim + lim, a.NLim + 1, a.Cap + cap, a.NCap + (cap > 0 ? 1 : 0));
            }
            Rec? prev = null;
            foreach (var r in records)
            {
                int t = (int)Math.Round(r.S.Tctl);
                int t0 = prev != null ? (int)Math.Round(prev.S.Tctl) : t;
                if (prev != null && Math.Abs(t - t0) > 1)
                {
                    int step = t > t0 ? 1 : -1;
                    double span = r.S.Tctl - prev.S.Tctl;
                    for (int k = t0 + step; k != t; k += step)
                    {
                        double f = Math.Clamp((k - prev.S.Tctl) / span, 0, 1);
                        double cap = prev.S.HtfCap > 0 && r.S.HtfCap > 0 ? prev.S.HtfCap + (r.S.HtfCap - prev.S.HtfCap) * f : 0;
                        Add(k, prev.S.Limit + (r.S.Limit - prev.S.Limit) * f, cap);
                    }
                }
                Add(t, r.S.Limit, r.S.HtfCap);
                prev = r;
            }
            var items = acc.ToList();
            var (lim, limBlock) = Fit(items.Select(kv => kv.Value.Lim / kv.Value.NLim).ToArray(),
                                      items.Select(kv => (double)kv.Value.NLim).ToArray());
            var capIdx = Enumerable.Range(0, items.Count).Where(i => items[i].Value.NCap > 0).ToArray();
            var (capFit, capFitBlock) = Fit(capIdx.Select(i => items[i].Value.Cap / items[i].Value.NCap).ToArray(),
                                            capIdx.Select(i => (double)items[i].Value.NCap).ToArray());
            var capOut = new double[items.Count];
            var capBlock = new int[items.Count];
            for (int j = 0; j < capIdx.Length; j++) { capOut[capIdx[j]] = capFit[j]; capBlock[capIdx[j]] = capFitBlock[j]; }
            return items.Select((kv, i) => new Bin(kv.Key, kv.Value.Lim / kv.Value.NLim, lim[i], capOut[i], limBlock[i], capBlock[i]))
                        .ToList();
        }

        private const double SmoothLambda = 20;   // weight of the slope-change penalty against the bucket means

        /// <summary>Bucket means with sample counts → smoothed, non-increasing values clamped to the measured range.
        /// Weights are √count so a bucket where Tctl stalled does not pull the curve flat.</summary>
        private static (double[] Fit, int[] Block) Fit(double[] y, double[] count)
        {
            var w = count.Select(Math.Sqrt).ToArray();
            var (fit, block) = NonIncreasing(Whittaker(y, w, SmoothLambda), w);
            double lo = y.Length > 0 ? y.Min() : 0, hi = y.Length > 0 ? y.Max() : 0;
            for (int i = 0; i < fit.Length; i++) fit[i] = Math.Clamp(fit[i], lo, hi);
            return (fit, block);
        }

        /// <summary>Whittaker smoother on the 1 °C grid: minimises Σ w·(y − z)² + λ·Σ (Δ²z)², i.e. stays close to the
        /// data while penalising changes of slope. Solved as (W + λ·DᵀD) z = W·y; the system is a few dozen rows.</summary>
        private static double[] Whittaker(double[] y, double[] w, double lambda)
        {
            int n = y.Length;
            if (n < 3) return (double[])y.Clone();
            var a = new double[n, n];
            var b = new double[n];
            for (int i = 0; i < n; i++) { a[i, i] = w[i]; b[i] = w[i] * y[i]; }
            for (int k = 0; k < n - 2; k++)   // second difference row: z[k] − 2 z[k+1] + z[k+2]
            {
                int[] idx = { k, k + 1, k + 2 };
                double[] c = { 1, -2, 1 };
                for (int p = 0; p < 3; p++)
                    for (int q = 0; q < 3; q++) a[idx[p], idx[q]] += lambda * c[p] * c[q];
            }
            // Symmetric positive definite: Gaussian elimination without pivoting is stable.
            for (int k = 0; k < n; k++)
                for (int i = k + 1; i < Math.Min(n, k + 3); i++)
                {
                    double f = a[i, k] / a[k, k];
                    for (int j = k; j < Math.Min(n, k + 3); j++) a[i, j] -= f * a[k, j];
                    b[i] -= f * b[k];
                }
            var z = new double[n];
            for (int i = n - 1; i >= 0; i--)
            {
                double sum = b[i];
                for (int j = i + 1; j < Math.Min(n, i + 3); j++) sum -= a[i, j] * z[j];
                z[i] = sum / a[i, i];
            }
            return z;
        }

        /// <summary>Weighted least-squares non-increasing fit (pool adjacent violators): a rise merges the
        /// neighbouring buckets into their weighted mean.</summary>
        private static (double[] Fit, int[] Block) NonIncreasing(double[] y, double[] w)
        {
            var val = new List<double>();
            var wt = new List<double>();
            var len = new List<int>();
            for (int i = 0; i < y.Length; i++)
            {
                val.Add(y[i]); wt.Add(w[i]); len.Add(1);
                while (val.Count > 1 && val[^1] > val[^2])
                {
                    int a = val.Count - 2, b = val.Count - 1;
                    double sw = wt[a] + wt[b];
                    val[a] = (val[a] * wt[a] + val[b] * wt[b]) / sw;
                    wt[a] = sw;
                    len[a] += len[b];
                    val.RemoveAt(b); wt.RemoveAt(b); len.RemoveAt(b);
                }
            }
            var fit = new double[y.Length];
            var block = new int[y.Length];
            for (int k = 0, i = 0; k < val.Count; k++)
                for (int j = 0; j < len[k]; j++) { fit[i] = val[k]; block[i++] = k; }
            return (fit, block);
        }

        /// <summary>Fritsch–Carlson monotone cubic in data space (°C, MHz). A pooled level of the fit becomes one knot at
        /// its centre so the curve does not step; the outermost buckets stay knots so it spans the whole range.</summary>
        private sealed class Curve
        {
            private readonly double[] _x, _y, _m;

            public Curve(List<(double T, double V, int Block)> pts)
            {
                var knots = new List<(double T, double V)>();
                for (int i = 0; i < pts.Count;)
                {
                    int j = i;
                    while (j + 1 < pts.Count && pts[j + 1].Block == pts[i].Block) j++;
                    if (i == 0 && j > 0) knots.Add((pts[0].T, pts[0].V));
                    knots.Add(((pts[i].T + pts[j].T) / 2, pts[i].V));
                    if (j == pts.Count - 1 && j > i) knots.Add((pts[j].T, pts[j].V));
                    i = j + 1;
                }
                _x = knots.Select(k => k.T).ToArray();
                _y = knots.Select(k => k.V).ToArray();
                int n = _x.Length;
                _m = new double[n];
                if (n < 2) return;
                var d = new double[n - 1];
                for (int i = 0; i < n - 1; i++) d[i] = (_y[i + 1] - _y[i]) / (_x[i + 1] - _x[i]);
                _m[0] = d[0];
                _m[n - 1] = d[n - 2];
                for (int i = 1; i < n - 1; i++) _m[i] = d[i - 1] * d[i] <= 0 ? 0 : (d[i - 1] + d[i]) / 2;
                for (int i = 0; i < n - 1; i++)
                {
                    if (d[i] == 0) { _m[i] = _m[i + 1] = 0; continue; }
                    double a = _m[i] / d[i], b = _m[i + 1] / d[i], q = a * a + b * b;
                    if (q <= 9) continue;
                    double k = 3 / Math.Sqrt(q);
                    _m[i] = k * a * d[i];
                    _m[i + 1] = k * b * d[i];
                }
            }

            public int Count => _x.Length;
            public double First => _x[0];
            public double Last => _x[^1];

            public double Eval(double x)
            {
                if (_x.Length == 1 || x <= _x[0]) return _y[0];
                if (x >= _x[^1]) return _y[^1];
                int i = 0;
                while (x > _x[i + 1]) i++;
                double h = _x[i + 1] - _x[i], t = (x - _x[i]) / h, t2 = t * t, t3 = t2 * t;
                return (2 * t3 - 3 * t2 + 1) * _y[i] + (t3 - 2 * t2 + t) * h * _m[i]
                     + (-2 * t3 + 3 * t2) * _y[i + 1] + (t3 - t2) * h * _m[i + 1];
            }

            /// <summary>Bézier segments mapped to pixels; the mapping is affine, so the shape is the same curve.</summary>
            public void AddTo(GraphicsPath path, Func<double, float> mapX, Func<double, float> mapY)
            {
                for (int i = 0; i < _x.Length - 1; i++)
                {
                    double h = (_x[i + 1] - _x[i]) / 3;
                    path.AddBezier(mapX(_x[i]), mapY(_y[i]), mapX(_x[i] + h), mapY(_y[i] + _m[i] * h),
                                   mapX(_x[i + 1] - h), mapY(_y[i + 1] - _m[i + 1] * h), mapX(_x[i + 1]), mapY(_y[i + 1]));
                }
            }
        }

        /// <summary>First bucket from which Freq Limit stays below Fmax for good (no bucket after it is back at Fmax),
        /// provided it ends clearly below Fmax; earlier dips that return to Fmax are fluctuation, not the onset.</summary>
        private static int? Onset(List<Bin> bins, HtfSample last)
        {
            if (last.OnsetByCap) bins = bins.Where(b => b.Cap > 0).ToList();
            if (bins.Count == 0) return null;
            double Value(Bin b) => last.OnsetByCap ? b.Cap : b.Raw;
            double fmax = last.Fmax > 0 ? last.Fmax : bins.Max(Value);
            if (Value(bins[^1]) > fmax - OnsetDropMHz) return null;
            int i = bins.Count - 1;
            while (i > 0 && Value(bins[i - 1]) <= fmax - OnsetTolMHz) i--;
            return bins[i].T;
        }

        /// <summary>HTFmax onset, and the lowest fitted value of the curve it is read from with its Tctl.</summary>
        public static (int? Onset, double MinLimit, double MinAt) Summary(List<Rec> records)
        {
            var bins = Bins(records);
            if (bins.Count == 0) return (null, 0, 0);
            var last = records[^1].S;
            var (min, at) = bins.Select(b => (last.OnsetByCap && b.Cap > 0 ? b.Cap : b.Limit, b.T)).Min();
            return (Onset(bins, last), min, at);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int? t = null;
            if (Interactive && _points.Length > 0 && _plot.Width > 0 && _plot.Contains(e.Location))
            {
                double at = _tMin + (e.X - _plot.Left) / _plot.Width * (_tMax - _tMin);
                t = _points.MinBy(p => Math.Abs(p - at));
            }
            if (t == _hoverT) return;
            _hoverT = t;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverT == null) return;
            _hoverT = null;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Bg);
            if (Width < 60 || Height < 60) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Height / DesignH;
            int radius = (int)Math.Round(10 * s);
            using (var path = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), radius))
            using (var fill = new SolidBrush(Theme.Surface))
            using (var border = new Pen(Theme.Border, Math.Max(1f, s)))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            var plot = new RectangleF(54 * s, 34 * s, Width - 72 * s, Height - 64 * s);
            using var textBrush = new SolidBrush(Theme.TextLo);
            using var gridPen = new Pen(Theme.BorderSubtle, Math.Max(1f, s));

            // Legend across the top.
            float lx = plot.Left, ly = 16 * s;
            void Legend(string text, Color color, DashStyle dash, float width)
            {
                using var pen = new Pen(color, width * s) { DashStyle = dash };
                g.DrawLine(pen, lx, ly, lx + 18 * s, ly);
                lx += 24 * s;
                var size = g.MeasureString(text, Font);
                g.DrawString(text, Font, textBrush, lx, ly - size.Height / 2);
                lx += size.Width + 18 * s;
            }
            Legend("Freq Limit", LimitColor, DashStyle.Solid, 2.5f);
            Legend(L.T("HTFmax curve"), CapColor, DashStyle.Dot, 2f);
            Legend("Fmax", FmaxColor, DashStyle.Dash, 1.5f);

            // Axes: from the data, or a default range around the live Fmax before anything is recorded.
            var bins = Bins(_records);
            double fmax = _records.Count > 0 ? _records[^1].S.Fmax : LiveFmax;
            double yMin, yMax, tMin, tMax;
            if (bins.Count == 0)
            {
                (tMin, tMax) = (30, 100);
                (yMin, yMax) = fmax > 0 ? (Math.Floor((fmax - 700) / 100) * 100, Math.Ceiling((fmax + 100) / 100) * 100) : (4800, 6000);
            }
            else
            {
                var ys = bins.Select(b => b.Limit).Concat(bins.Where(b => b.Cap > 0).Select(b => b.Cap)).ToList();
                if (fmax > 0) ys.Add(fmax);
                yMin = Math.Floor((ys.Min() - 50) / 100) * 100;
                yMax = Math.Ceiling((ys.Max() + 50) / 100) * 100;
                if (yMax - yMin < 400) { double mid = (yMax + yMin) / 2; yMin = Math.Floor((mid - 200) / 100) * 100; yMax = yMin + 400; }
                tMin = Math.Floor((bins[0].T - 2) / 5.0) * 5;
                tMax = Math.Ceiling((bins[^1].T + 2) / 5.0) * 5;
                if (tMax - tMin < 20) tMax = tMin + 20;
            }
            (_plot, _tMin, _tMax) = (plot, tMin, tMax);
            (_firstT, _lastT) = bins.Count > 0 ? (bins[0].T, bins[^1].T) : (0, -1);

            float X(double t) => plot.Left + (float)((t - tMin) / (tMax - tMin)) * plot.Width;
            float Y(double mhz) => plot.Bottom - (float)((mhz - yMin) / (yMax - yMin)) * plot.Height;

            using var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
            using var mid2 = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
            double yStep = yMax - yMin <= 800 ? 100 : 200;
            for (double v = yMin; v <= yMax + 0.1; v += yStep)
            {
                g.DrawLine(gridPen, plot.Left, Y(v), plot.Right, Y(v));
                g.DrawString(v.ToString("F0"), Font, textBrush, new RectangleF(0, Y(v) - 10 * s, plot.Left - 6 * s, 20 * s), right);
            }
            double tStep = tMax - tMin <= 40 ? 5 : 10;
            for (double t = tMin; t <= tMax + 0.1; t += tStep)
            {
                g.DrawLine(gridPen, X(t), plot.Top, X(t), plot.Bottom);
                g.DrawString(t.ToString("F0"), Font, textBrush, new RectangleF(X(t) - 20 * s, plot.Bottom + 4 * s, 40 * s, 18 * s), mid2);
            }
            g.DrawString("X: Tctl °C   Y: MHz", Font, textBrush, new RectangleF(plot.Left, ly - 10 * s, plot.Width, 20 * s), right);

            if (fmax > 0)
            {
                using var pen = new Pen(FmaxColor, 1.5f * s) { DashStyle = DashStyle.Dash };
                g.DrawLine(pen, plot.Left, Y(fmax), plot.Right, Y(fmax));
            }
            if (bins.Count == 0) return;

            // Raw samples behind the curves.
            using (var raw = new SolidBrush(Color.FromArgb(70, LimitColor)))
                foreach (var r in _records)
                    g.FillEllipse(raw, X(r.S.Tctl) - 1.5f * s, Y(r.S.Limit) - 1.5f * s, 3 * s, 3 * s);

            var (limCurve, capCurve) = Curves(bins);

            void Series(Curve c, Color color, float width, DashStyle dash, bool fillBelow)
            {
                if (c.Count == 1)
                {
                    using var brush = new SolidBrush(color);
                    g.FillEllipse(brush, X(c.First) - 2 * s, Y(c.Eval(c.First)) - 2 * s, 4 * s, 4 * s);
                    return;
                }
                using var path = new GraphicsPath();
                c.AddTo(path, X, Y);
                if (fillBelow)
                {
                    using var area = (GraphicsPath)path.Clone();
                    var end = new PointF(X(c.Last), Y(c.Eval(c.Last)));
                    area.AddLine(end, new PointF(end.X, plot.Bottom));
                    area.AddLine(new PointF(end.X, plot.Bottom), new PointF(X(c.First), plot.Bottom));
                    area.CloseFigure();
                    using var grad = new LinearGradientBrush(new PointF(0, plot.Top - 1), new PointF(0, plot.Bottom + 1),
                                                             Color.FromArgb(56, color), Color.FromArgb(0, color));
                    g.FillPath(grad, area);
                }
                using var pen = new Pen(color, width * s) { DashStyle = dash, LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(pen, path);
            }
            if (capCurve != null) Series(capCurve, CapColor, 2f, DashStyle.Dot, false);
            Series(limCurve, LimitColor, 2.5f, DashStyle.Solid, true);

            _onset = Onset(bins, _records[^1].S);
            if (_onset is { } on)
            {
                using var pen = new Pen(CapColor, Math.Max(1f, s)) { DashStyle = DashStyle.Dash };
                g.DrawLine(pen, X(on), plot.Top, X(on), plot.Bottom);
                using var warn = new SolidBrush(CapColor);
                g.DrawString(L.F("HTFmax onset ≈ {0} °C", on), Font, warn, X(on) + 4 * s, plot.Top + 2 * s);
            }

            // A point every 5 °C on the curve and one at the HTFmax onset (amber); once idle, the one under the mouse
            // shows its values.
            _points = Points(_firstT, _lastT, _onset);
            using (var ring = new Pen(LimitColor, Math.Max(1f, 1.5f * s)))
            using (var onsetRing = new Pen(CapColor, Math.Max(1f, 1.5f * s)))
            using (var hole = new SolidBrush(Theme.Surface))
                foreach (int t in _points)
                {
                    double v = _records[^1].S.OnsetByCap && CapAt(capCurve, t) is { } mark ? mark : limCurve.Eval(t);
                    float px = X(t), py = Y(v), r = 3.5f * s;
                    g.FillEllipse(hole, px - r, py - r, 2 * r, 2 * r);
                    g.DrawEllipse(t == _onset ? onsetRing : ring, px - r, py - r, 2 * r, 2 * r);
                }

            if (!Interactive)
            {
                var cur = _records[^1].S;
                using var dot = new SolidBrush(LimitColor);
                g.FillEllipse(dot, X(cur.Tctl) - 4 * s, Y(cur.Limit) - 4 * s, 8 * s, 8 * s);
                return;
            }
            if (_hoverT is not { } ht) return;

            double lim = limCurve.Eval(ht);
            double? cap = CapAt(capCurve, ht);
            if (cap is { } same && Math.Round(same) == Math.Round(lim)) cap = null;   // one value when both coincide
            using (var guide = new Pen(Color.FromArgb(120, Theme.TextMid), Math.Max(1f, s)) { DashStyle = DashStyle.Dot })
                g.DrawLine(guide, X(ht), plot.Top, X(ht), plot.Bottom);
            void Marker(double v, Color color)
            {
                float r = 5 * s;
                using var b = new SolidBrush(color);
                using var halo = new Pen(Theme.Surface, 2 * s);
                g.FillEllipse(b, X(ht) - r, Y(v) - r, 2 * r, 2 * r);
                g.DrawEllipse(halo, X(ht) - r, Y(v) - r, 2 * r, 2 * r);
            }
            if (cap is { } cv) Marker(cv, CapColor);
            Marker(lim, LimitColor);

            // Readout box beside the point, kept inside the plot.
            var lines = new List<(string Text, Color Color)>
            {
                (ht == _onset ? $"{ht} °C · {L.T("HTFmax onset")}" : $"{ht} °C", ht == _onset ? CapColor : Theme.TextHi),
                ($"Freq Limit  {lim:F0} MHz", LimitColor),
            };
            if (cap is { } c2) lines.Add(($"HTFmax  {c2:F0} MHz", CapColor));
            float lineH = Font.GetHeight(g) + 2 * s, boxW = lines.Max(l => g.MeasureString(l.Text, Font).Width) + 16 * s;
            float boxH = lineH * lines.Count + 10 * s;
            float bx = X(ht) + 12 * s, by = Y(lim) - boxH - 10 * s;
            if (bx + boxW > plot.Right) bx = X(ht) - 12 * s - boxW;
            if (by < plot.Top) by = Y(lim) + 10 * s;
            if (by + boxH > plot.Bottom) by = plot.Bottom - boxH;
            using (var box = Theme.RoundRect(Rectangle.Round(new RectangleF(bx, by, boxW, boxH)), (int)Math.Round(6 * s)))
            using (var boxFill = new SolidBrush(Color.FromArgb(235, Theme.SurfaceAlt)))
            using (var boxPen = new Pen(Theme.Border, Math.Max(1f, s)))
            {
                g.FillPath(boxFill, box);
                g.DrawPath(boxPen, box);
            }
            for (int i = 0; i < lines.Count; i++)
            {
                using var b = new SolidBrush(lines[i].Color);
                g.DrawString(lines[i].Text, Font, b, bx + 8 * s, by + 5 * s + i * lineH);
            }
        }
    }
}
