namespace RyzenPboStudio;

/// <summary>Per-CCD frequency limit window. Auto calibration finds the highest CPPC MaxPerf within a target MHz and
/// writes it to every core; the − / + steppers (or the mouse wheel on a value) move MaxPerf one step for all cores or
/// for a single core and are written at once. While the window is open processor idle stays disabled and the clock
/// column is read live. Close turns into Stop while a calibration runs. The startup switch (shared by all CCDs) writes
/// the saved limits again after sign-in.</summary>
internal static class FreqLimitDialog
{
    // Credit shown in the title bar; the handle links to the author's page.
    private const string CreditName = "@记性差", CreditUrl = "https://v.douyin.com/qmWdGi3nKYI/";

    /// <param name="busy">A write is running elsewhere, so a calibration cannot start.</param>
    /// <param name="setCalibrating">Receives the running calibration, which counts as a measurement; null when it ends.</param>
    public static DpiForm Create(MonitorView? monitor, int ccd, Func<bool> busy, Action<CancellationTokenSource?> setCalibrating)
    {
        var bodyFont = new Font(Theme.FontFamily, 9.5F);
        var titleFont = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold);
        var valueFont = new Font(Theme.FontFamily, 10.5F, FontStyle.Bold);
        var cellFont = new Font(Theme.FontFamily, 9F);
        var cellBold = new Font(Theme.FontFamily, 9F, FontStyle.Bold);
        var headFont = new Font(Theme.FontFamily, 8.5F, FontStyle.Bold);
        var tips = new ToolTip { AutoPopDelay = 12000, InitialDelay = 350, ReshowDelay = 120 };
        Color bodyText = Color.FromArgb(0xCF, 0xD7, 0xE3);

        var dlg = new DpiForm
        {
            Text = L.F("CCD{0} Per-Core Limit", ccd),
            TitleIcon = TitleGlyph.Settings,
            TitleNote = L.F("Supported by {0}", CreditName),
            TitleNoteLink = CreditName,
            TitleNoteUrl = CreditUrl,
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
            foreach (var d in new IDisposable[] { bodyFont, titleFont, valueFont, cellFont, cellBold, headFont, tips }) d.Dispose();
        };

        const int W = 560, PadX = 16, PadY = 12;
        int innerW = W - PadX * 2;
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

        TableLayoutPanel AddCard()
        {
            var card = new Card { Fill = Theme.Surface, Stroke = Theme.Border, Radius = 10, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 10) };
            var inner = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = Theme.Surface,
                Location = new Point(PadX, PadY),
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, innerW));
            card.Controls.Add(inner);
            root.Controls.Add(card);
            // Sized from the inner panel's live bounds so it follows DPI / window-zoom scaling.
            void Fit() => card.Size = new Size(inner.Width + inner.Left * 2, inner.Height + inner.Top * 2);
            inner.SizeChanged += (_, _) => Fit();
            inner.LocationChanged += (_, _) => Fit();
            return inner;
        }

        Label NewLabel(string text, Font? font = null, Color? color = null, Padding? margin = null) => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(innerW, 0),
            ForeColor = color ?? bodyText,
            BackColor = Theme.Surface,
            Font = font ?? bodyFont,
            Margin = margin ?? Padding.Empty,
        };

        PillButton NewButton(string text, bool primary, Size size, Color back) => new()
        {
            Text = text,
            Size = size,
            Radius = 8,
            BackColor = back,
            Normal = primary ? Theme.Accent : Theme.SurfaceAlt,
            Hover = primary ? Theme.AccentHover : Theme.SurfaceHover,
            Outline = primary ? Color.Empty : Theme.Border,
            ForeColor = primary ? Theme.AccentText : Theme.TextHi,
            Font = primary ? titleFont : bodyFont,
            Margin = Padding.Empty,
        };

        // Card 1: how it works
        var help = AddCard();
        help.Controls.Add(NewLabel(L.T("How it works"), titleFont, Theme.TextHi, new Padding(0, 0, 0, 5)));
        help.Controls.Add(NewLabel(string.Join("\n",
            L.T("1. Enter the all-core target and click Calibrate. Calibration and fine-tuning keep existing platform limits."),
            L.T("2. Click All cores to expand the list. Adjust MaxPerf with − / + or the mouse wheel."),
            L.T("3. Restore default returns each thread to its MaxPerf before the first adjustment."),
            L.T("4. Apply limit at startup reapplies saved limits at sign-in and during use, keeping any lower limits."),
            L.T("5. Processor idle is disabled while this window is open and restored on close."))));

        // Card 2: MaxPerf table. The All cores row steps every core, the rows below step one core each.
        var table = AddCard();
        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            BackColor = Theme.Surface,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, innerW * 0.26f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, innerW * 0.40f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, innerW * 0.34f));
        Label Cell(string text, Font font, Color color, ContentAlignment align = ContentAlignment.MiddleLeft) => new()
        {
            Text = text,
            AutoSize = false,
            Size = new Size(10, 30),
            Dock = DockStyle.Fill,
            TextAlign = align,
            ForeColor = color,
            BackColor = Theme.Surface,
            Font = font,
            Margin = new Padding(0, 1, 0, 1),
        };

        // Stepper: − value +; returns the three controls.
        (PillButton Minus, Label Value, PillButton Plus) AddStepper(int row, Font font)
        {
            var flow = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 1, 0, 1),
                Anchor = AnchorStyles.Left,
            };
            var minus = NewButton("−", false, new Size(28, 28), Theme.Surface);
            var plus = NewButton("+", false, new Size(28, 28), Theme.Surface);
            var value = new Label
            {
                AutoSize = false,
                Size = new Size(92, 28),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.TextHi,
                BackColor = Theme.Surface,
                Font = font,
                Margin = Padding.Empty,
            };
            flow.Controls.Add(minus);
            flow.Controls.Add(value);
            flow.Controls.Add(plus);
            grid.Controls.Add(flow, 1, row);
            return (minus, value, plus);
        }

        grid.Controls.Add(Cell(L.T("Core"), headFont, Theme.TextLo), 0, 0);
        grid.Controls.Add(Cell(L.T("CPPC MaxPerf"), headFont, Theme.TextLo, ContentAlignment.MiddleCenter), 1, 0);
        grid.Controls.Add(Cell(L.T("Measured frequency"), headFont, Theme.TextLo), 2, 0);

        var expand = new LinkLabel
        {
            Text = "▸ " + L.T("All cores"), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = cellBold, LinkColor = Theme.TextHi, ActiveLinkColor = Theme.Telemetry,
            LinkBehavior = LinkBehavior.HoverUnderline, Margin = Padding.Empty,
        };
        grid.Controls.Add(expand, 0, 1);
        var all = AddStepper(1, valueFont);
        var allFreq = Cell("-", cellBold, Theme.Telemetry);
        grid.Controls.Add(allFreq, 2, 1);

        var divider = new Panel { Height = 1, Anchor = AnchorStyles.Left | AnchorStyles.Right, BackColor = Theme.Border, Margin = new Padding(0, 3, 0, 3) };
        grid.Controls.Add(divider, 0, 2);
        grid.SetColumnSpan(divider, 3);

        var slots = CppcLimit.Slots(ccd);
        var rows = new Dictionary<int, (PillButton Minus, Label Value, PillButton Plus, Label Freq)>();
        for (int i = 0; i < slots.Count; i++)
        {
            int slot = slots[i], row = i + 3;
            grid.Controls.Add(Cell($"Core {slot:D2}", cellFont, Theme.TextMid), 0, row);
            var st = AddStepper(row, cellFont);
            var freq = Cell("-", cellFont, Theme.Telemetry);
            grid.Controls.Add(freq, 2, row);
            rows[slot] = (st.Minus, st.Value, st.Plus, freq);
        }
        var coreRows = grid.Controls.Cast<Control>().Where(c => grid.GetRow(c) >= 2).ToArray();
        foreach (var control in coreRows) control.Visible = false;
        expand.LinkClicked += (_, _) =>
        {
            bool show = !divider.Visible;
            grid.SuspendLayout();
            foreach (var control in coreRows) control.Visible = show;
            expand.Text = (show ? "▾ " : "▸ ") + L.T("All cores");
            grid.ResumeLayout(true);
            var area = Screen.FromControl(dlg).WorkingArea;
            if (dlg.Bottom > area.Bottom) dlg.Top = Math.Max(area.Top, area.Bottom - dlg.Height);
        };
        table.Controls.Add(grid);

        // Card footer: status with a colour dot (green = limit in effect, amber = calibrating, red = failed) on the
        // left, the startup switch on the right.
        table.Controls.Add(new Panel { Height = 1, Width = innerW, BackColor = Theme.Border, Margin = new Padding(0, 8, 0, 8) });
        string startupLabel = L.T("Apply limit at startup");
        int toggleWidth = Math.Clamp(DpiForm.DesignPx(TextRenderer.MeasureText(startupLabel, cellFont).Width) + 46, 150, innerW / 2);
        var footer = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = Theme.Surface,
            Margin = Padding.Empty,
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, innerW - toggleWidth));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, toggleWidth));
        var statusRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Surface,
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Left,
        };
        var statusDot = NewLabel("●", cellFont, Theme.TextLo, new Padding(0, 0, 4, 0));
        var statusLines = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty,
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
        };
        var statusText = NewLabel("", bodyFont, Theme.TextHi);
        var statusDetail = NewLabel("", cellFont, Theme.TextMid, new Padding(0, 2, 0, 0));
        statusText.MaximumSize = statusDetail.MaximumSize = new Size(innerW - toggleWidth - 32, 0);
        statusLines.Controls.Add(statusText);
        statusLines.Controls.Add(statusDetail);
        statusRow.Controls.Add(statusDot);
        statusRow.Controls.Add(statusLines);
        var startup = new AccentToggle
        {
            Text = startupLabel,
            Checked = AutoStart.LimitApplyEnabled,
            Size = new Size(toggleWidth, 30),
            Font = cellFont,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextMid,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
        };
        tips.SetToolTip(startup, L.T("After sign-in, writes the saved limit of every CCD"));
        footer.Controls.Add(statusRow, 0, 0);
        footer.Controls.Add(startup, 1, 0);
        table.Controls.Add(footer);

        // Action bar: all-core target and Calibrate on the left, Restore default and Close (Stop while running) on
        // the right; every control is 34 px high and centred on one line.
        var bar = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 7,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Width = W,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
        };
        for (int c = 0; c < 7; c++)
            bar.ColumnStyles.Add(c == 4 ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));

        // Target defaults to the CCD's unlimited clock; the live reader fills it in when that is not known yet.
        // Arrows and the wheel snap an off-grid value such as 5267 to 5250 / 5275 first, then move 25 MHz.
        int? knownMax = CppcLimit.KnownMaxMHz(ccd);
        var spin = new SnapUpDown
        {
            Minimum = CppcLimit.MinTargetMHz,
            Maximum = CppcLimit.MaxTargetMHz,
            Increment = 25,
            Value = Math.Clamp(knownMax ?? 5000, CppcLimit.MinTargetMHz, CppcLimit.MaxTargetMHz),
            Width = 92,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.TextHi,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Font = valueFont,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 6, 0),
        };
        DarkSpin.Apply(spin);
        bool spinTouched = knownMax.HasValue, settingSpin = false;
        spin.ValueChanged += (_, _) => { if (!settingSpin) spinTouched = true; };

        Label BarLabel(string text, Color color, Font font, Padding margin) => new()
        {
            Text = text,
            AutoSize = true,
            ForeColor = color,
            BackColor = Theme.Bg,
            Font = font,
            Anchor = AnchorStyles.Left,
            Margin = margin,
        };
        var calibrate = NewButton(L.T("Calibrate"), true, new Size(76, 34), Theme.Bg);
        calibrate.Anchor = AnchorStyles.Left;
        var restore = NewButton(L.T("Restore default"), false, new Size(110, 34), Theme.Bg);
        restore.Anchor = AnchorStyles.Left;
        var close = NewButton(L.T("Close"), false, new Size(96, 34), Theme.Bg);
        close.DialogResult = DialogResult.Cancel;
        close.Anchor = AnchorStyles.Left;
        close.Margin = new Padding(10, 0, 0, 0);
        bar.Controls.Add(BarLabel(L.T("All-core target"), Theme.TextHi, titleFont, new Padding(0, 0, 10, 0)), 0, 0);
        bar.Controls.Add(spin, 1, 0);
        bar.Controls.Add(BarLabel("MHz", Theme.TextMid, bodyFont, new Padding(0, 0, 10, 0)), 2, 0);
        bar.Controls.Add(calibrate, 3, 0);
        bar.Controls.Add(restore, 5, 0);
        bar.Controls.Add(close, 6, 0);
        root.Controls.Add(bar);
        dlg.CancelButton = close;

        CancellationTokenSource? cts = null;
        bool running = false, limited = false, manualChanged = false;
        LimitDisplay display = default;
        int revision = 0;
        var opening = new Dictionary<int, int>();
        List<CppcLimit.CorePerf> perfs = new();
        double liveMax = 0;

        void Ui(Action a)
        {
            try
            {
                if (dlg.IsHandleCreated && !dlg.IsDisposed) dlg.BeginInvoke(a);
            }
            catch (InvalidOperationException) { /* window closed between the check and the call */ }
        }

        static string Span(IEnumerable<int> v) => v.Min() == v.Max() ? $"{v.Min()}" : $"{v.Min()}–{v.Max()}";

        // Shows per-core MaxPerf (perf / highest) and the All cores summary.
        void ShowPerfs(IReadOnlyList<int> values)
        {
            for (int i = 0; i < perfs.Count && i < values.Count; i++)
                if (rows.TryGetValue(perfs[i].Slot, out var r)) r.Value.Text = $"{values[i]} / {perfs[i].Highest}";
            all.Value.Text = values.Count > 0 ? Span(values) : "-";
        }

        void ShowFreqs(IReadOnlyList<double> freqs)
        {
            for (int i = 0; i < slots.Count && i < freqs.Count; i++)
                rows[slots[i]].Freq.Text = freqs[i] > 0 ? $"{freqs[i]:F0} MHz" : "-";
            var valid = freqs.Where(f => f > 0).ToList();
            allFreq.Text = valid.Count == 0 ? "-"
                         : Math.Round(valid.Min()) == Math.Round(valid.Max()) ? $"{valid[0]:F0} MHz"
                         : $"{valid.Min():F0}–{valid.Max():F0} MHz";
        }

        // Failure and cancel messages stay a few seconds before the live reader shows the idle status again.
        DateTime holdUntil = DateTime.MinValue;
        void SetStatus(string text, Color color, bool hold = false, string detail = "")
        {
            statusDot.ForeColor = color;
            statusText.ForeColor = color == Theme.Danger ? Theme.Danger : Theme.TextHi;
            statusText.Text = text;
            statusDetail.Text = detail;
            statusDetail.Visible = !string.IsNullOrEmpty(detail);
            holdUntil = hold ? DateTime.Now.AddSeconds(4) : DateTime.MinValue;
        }
        void ShowIdle() => SetStatus(display.Status, display.Dot, detail: display.Detail);

        // Reads the MSRs back and updates the steppers and button states.
        void RefreshState(bool readStatus = true)
        {
            perfs = CppcLimit.CorePerfs(ccd, opening) ?? new List<CppcLimit.CorePerf>();
            limited = perfs.Any(p => p.Current < p.Highest || p.Hi < p.Highest);
            if (readStatus) display = monitor?.RefreshFreqLimit(ccd) ?? default;
            Interlocked.Increment(ref revision);
            ShowPerfs(perfs.Select(p => p.Current).ToList());
            bool idle = !running && perfs.Count > 0;
            foreach (var p in perfs)
                if (rows.TryGetValue(p.Slot, out var r))
                {
                    r.Minus.Enabled = idle && p.Current > p.Lo;
                    r.Plus.Enabled = idle && p.Current < p.Hi;
                }
            all.Minus.Enabled = idle && perfs.Any(p => p.Current > p.Lo);
            all.Plus.Enabled = idle && perfs.Any(p => p.Current < p.Hi);
            restore.Enabled = idle && CppcLimit.HasSavedLimit(ccd);
        }

        void SetRunning(bool on)
        {
            running = on;
            close.Text = on ? L.T("Stop") : L.T("Close");
            spin.Enabled = calibrate.Enabled = !on && perfs.Count > 0;
            if (!on) return;
            all.Minus.Enabled = all.Plus.Enabled = restore.Enabled = false;
            foreach (var r in rows.Values) r.Minus.Enabled = r.Plus.Enabled = false;
        }

        // Live clocks: one PM table read every 250 ms, median of the last four per core.
        const int LiveMs = 250, LiveWindow = 4;
        bool liveOn = false;
        Thread? live = null;
        dlg.Shown += (_, _) =>
        {
            CppcLimit.GuardPaused = true;
            bool idleDisabled = ProcessorIdle.Disable();
            if (!idleDisabled) Log.Write(L.T("Failed to disable processor idle"), "ERROR");
            liveOn = true;
            double bclk = SingleCoreBoost.ResolveBclk(monitor);
            var history = slots.Select(_ => new Queue<double>()).ToArray();
            live = new Thread(() =>
            {
                var reader = new RyzenSmu.CoreTableReader(bclk);
                long nextCheck = 0;
                while (liveOn)
                {
                    var now = CppcLimit.ReadFreqs(ccd, reader);
                    if (!Volatile.Read(ref running) && Environment.TickCount64 >= nextCheck)
                    {
                        int stamp = Volatile.Read(ref revision);
                        var reading = CppcLimit.ReadForDisplay(ccd);
                        var plan = ProcessorIdle.ReadLimits();
                        int peak = idleDisabled && now != null && now.Length == slots.Count
                            ? reading?.Peak(slot => now[slots.IndexOf(slot)], _ => 100, 0) ?? 0 : -1;
                        nextCheck = Environment.TickCount64 + 700;
                        Ui(() =>
                        {
                            if (running || stamp != revision || !liveOn || monitor == null) return;
                            display = monitor.ShowLimit(ccd, reading, plan, peak);
                            if (reading?.CoreValues is { } values && !values.SequenceEqual(perfs.Select(p => p.Current)))
                                RefreshState(readStatus: false);
                            if (DateTime.Now >= holdUntil) ShowIdle();
                        });
                    }
                    if (now != null)
                    {
                        var med = new double[slots.Count];
                        for (int i = 0; i < slots.Count && i < now.Length; i++)
                        {
                            if (now[i] > 0) history[i].Enqueue(now[i]);
                            while (history[i].Count > LiveWindow) history[i].Dequeue();
                            var v = history[i].OrderBy(x => x).ToArray();
                            med[i] = v.Length == 0 ? 0 : v.Length % 2 == 1 ? v[v.Length / 2] : (v[v.Length / 2 - 1] + v[v.Length / 2]) / 2;
                        }
                        bool settled = history.All(h => h.Count >= LiveWindow);
                        Ui(() =>
                        {
                            ShowFreqs(med);
                            liveMax = med.DefaultIfEmpty(0).Max();
                            if (!running && DateTime.Now >= holdUntil) ShowIdle();
                            if (settled && !limited && display.Source == LimitSource.None && !running && liveMax > 0)
                            {
                                int mhz = (int)Math.Round(liveMax);
                                CppcLimit.RecordMaxMHz(ccd, mhz);
                                if (!spinTouched)
                                {
                                    settingSpin = true;
                                    spin.Value = Math.Clamp(mhz, CppcLimit.MinTargetMHz, CppcLimit.MaxTargetMHz);
                                    settingSpin = false;
                                    spinTouched = true;
                                }
                            }
                        });
                    }
                    Thread.Sleep(LiveMs);
                }
            }) { IsBackground = true, Name = "FreqLimitLive" };
            live.Start();
        };

        // Runs a calibration on a worker thread; the clock column keeps coming from the live reader.
        void Run(string runningText, int target, Func<Action<int[], double[]>, CancellationToken, List<CppcLimit.CoreResult>?> work)
        {
            cts?.Dispose();
            setCalibrating(cts = new CancellationTokenSource());
            var ct = cts.Token;
            SetRunning(true);
            SetStatus(runningText, Theme.Warn);

            Task.Run(() =>
            {
                List<CppcLimit.CoreResult>? res = null;
                try
                {
                    res = work((values, _) => Ui(() =>
                    {
                        SetStatus(runningText + $" · MaxPerf {Span(values)}", Theme.Warn);
                        ShowPerfs(values);
                    }), ct);
                }
                catch (Exception e) { Log.Write(L.F("Frequency limit error: {0}", e.Message), "ERROR"); }

                bool cancelled = ct.IsCancellationRequested;
                Ui(() =>
                {
                    setCalibrating(null);
                    SetRunning(false);
                    RefreshState();
                    if (res != null) manualChanged = false;   // the calibration already logged and saved its result
                    // Nothing saved below the target: another cap holds the clock.
                    double reached = res?.Max(r => r.MHz) ?? 0;
                    if (reached > 0 && reached < target - 10 && !CppcLimit.HasSavedLimit(ccd))
                    {
                        string stuck = L.F("MaxPerf at its ceiling, frequency still ≈{0:F0} MHz", reached);
                        Log.Write($"CCD{ccd} · " + stuck, "WARN");
                        SetStatus(stuck, Theme.Warn, hold: true, L.T("The BIOS, firmware or the processor itself may limit it"));
                    }
                    else if (res != null) ShowIdle();
                    else if (cancelled) SetStatus(L.T("Cancelled"), Theme.TextLo, hold: true);
                    else SetStatus(L.T("Failed, see the run log"), Theme.Danger, hold: true);
                });
            });
        }

        // One step on the given slots (all cores or one core), written at once; each core moves from its own value.
        void Step(IEnumerable<int> stepSlots, int delta)
        {
            if (running) return;
            var target = perfs.Where(p => stepSlots.Contains(p.Slot))
                              .ToDictionary(p => p.Slot, p => Math.Clamp(p.Current + delta, p.Lo, p.Hi));
            if (target.Count == 0 || target.All(kv => perfs.First(p => p.Slot == kv.Key).Current == kv.Value)) return;
            bool ok = CppcLimit.SetPerfs(ccd, target, opening);
            if (ok) manualChanged = true;
            RefreshState();
            if (ok) ShowIdle();
            else SetStatus(L.T("Failed, see the run log"), Theme.Danger, hold: true);
        }

        void Wheel(Label value, IEnumerable<int> wheelSlots) =>
            value.MouseWheel += (_, e) => Step(wheelSlots, e.Delta > 0 ? +1 : -1);

        calibrate.Click += (_, _) =>
        {
            if (running) return;
            if (busy())
            {
                SetStatus(L.T("Settings are being written; wait for it to finish"), Theme.Warn, hold: true);
                return;
            }
            int target = (int)spin.Value;
            Run(L.F("Calibrating for {0} MHz", target), target, (onStep, ct) => CppcLimit.Calibrate(monitor, ccd, target, onStep, ct, opening));
        };
        all.Minus.Click += (_, _) => Step(slots, -1);
        all.Plus.Click += (_, _) => Step(slots, +1);
        Wheel(all.Value, slots);
        foreach (var kv in rows)
        {
            int[] one = { kv.Key };
            kv.Value.Minus.Click += (_, _) => Step(one, -1);
            kv.Value.Plus.Click += (_, _) => Step(one, +1);
            Wheel(kv.Value.Value, one);
        }

        // The startup switch is shared by all CCDs.
        startup.Click += (_, _) =>
        {
            bool on = !startup.Checked;
            if (on && manualChanged && !running) CppcLimit.RecordManualMHz(ccd, (int)Math.Round(liveMax));
            string? saved = CppcLimit.SavedSummary();
            if (on && saved == null)
            {
                SetStatus(L.T("No saved limit yet: calibrate or adjust first"), Theme.Danger, hold: true);
                return;
            }
            if (!AutoStart.SetLimitApply(on))
            {
                SetStatus(L.T("Failed to save the startup apply setting"), Theme.Danger, hold: true);
                return;
            }
            startup.Checked = on;
            Log.Write(on ? L.F("Per-Core Limit at startup on: {0}", saved!) : L.T("Per-Core Limit at startup off"));
            Task.Run(() =>
            {
                string? err = AutoStart.Sync();
                if (err != null) Ui(() => SetStatus(err, Theme.Danger, hold: true));
            });
        };

        restore.Click += (_, _) =>
        {
            if (running) return;
            bool ok = CppcLimit.Remove(ccd);
            if (ok) manualChanged = false;
            RefreshState();
            if (ok) ShowIdle();
            else SetStatus(L.T("Failed, see the run log"), Theme.Danger, hold: true);
        };

        // Close acts as Stop while a calibration runs: cancel it and keep the window until the MSRs are restored.
        // The main window asks before it closes during a calibration.
        dlg.FormClosing += (_, e) =>
        {
            if (!running || e.CloseReason == CloseReason.FormOwnerClosing) return;
            cts?.Cancel();
            e.Cancel = true;
        };

        // Leaving: stop the live reader, give idle back, and record a manual limit under its live clock.
        dlg.FormClosed += (_, _) =>
        {
            liveOn = false;
            live?.Join(1000);
            ProcessorIdle.Release();
            if (manualChanged)
            {
                CppcLimit.RecordManualMHz(ccd, (int)Math.Round(liveMax));
                if (perfs.Count > 0)
                    Log.Write(L.F("CCD{0}: MaxPerf {1}, {2:F0} MHz", ccd, Span(perfs.Select(p => p.Current)), liveMax));
            }
            monitor?.RefreshFreqLimit(ccd);
            CppcLimit.GuardPaused = false;
            cts?.Dispose();
        };

        RefreshState();
        SetRunning(false);
        ShowIdle();
        return dlg;
    }

    /// <summary>Up / down (buttons, arrow keys, wheel) land on the next multiple of Increment, so an off-grid value
    /// snaps to the grid on the first step.</summary>
    private sealed class SnapUpDown : NumericUpDown
    {
        public override void UpButton()
        {
            if (UserEdit) ParseEditText();   // take a value still being typed
            Value = Math.Min(Maximum, Math.Floor(Value / Increment) * Increment + Increment);
        }

        public override void DownButton()
        {
            if (UserEdit) ParseEditText();   // take a value still being typed
            Value = Math.Max(Minimum, Math.Ceiling(Value / Increment) * Increment - Increment);
        }
    }
}
