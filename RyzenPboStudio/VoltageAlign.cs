using System.Drawing.Drawing2D;
using System.Text;
using ZenStates.Core;

namespace RyzenPboStudio;

/// <summary>Aligns each CCD to the hardware leader requiring less voltage at a common frequency, falling back to CPPC.
/// The target stays at the start CO during voltage alignment; frequency probing then shifts the CCD together, which
/// spreads the voltages again, so each CCD is aligned once more afterwards.
/// All CO writes go through Tuning.Apply.</summary>
internal static class VoltageAlign
{
    private const int MaxIterations = 8;
    private const int MaxStepPerIteration = 10;   // negative CO counts per core per iteration
    private const int MaxStepPerIterationPositive = 4;  // a positive start means the margin below it is thin
    private const int MaxRealignIterations = 4;   // per CCD, after the frequency phase changed its CO
    private const int MaxStepPerRealignIteration = 4;   // CO is already deep there
    private const double OcBclkMHz = 100.2;       // CPU BCLK above this counts as raised; leaves room for 100.05 readings
    private const int MaxStartCo = 30;            // same ceiling as the CO editor
    private const int CautionStartCo = -20;          // a start below this is shown in yellow
    private const int RecommendedMinStartCo = -30;   // a start below this is allowed but shown in red
    private const int OvershootBackoff = 1;       // a core overshot below the target gets this many counts back per iteration
    private const int CoarseFrequencyStep = 4;
    private const int FineFrequencyStep = 2;
    private const int MaxCoarseRounds = 12;
    private const int FmaxRounds = 3;   // rounds after Fmax is reached; they only lower the voltage
    private const double FmaxTolMHz = 25;
    private const double PlateauGainMHz = 10;
    private const double NearPeakMHz = 5;
    private const int FrequencyBackoff = 2;   // keep this margin from the deepest valid shift

    // Per-core frequency alignment after the plateau search
    private const double FreqAlignTolMHz = 15;      // within this of the CCD's best core counts as aligned
    private const int FreqAlignStep = 2;             // extra CO counts per lagging core per round
    private const int MaxFreqAlignRounds = 4;        // so at most 8 counts beyond the CCD-wide shift
    private const double FreqAlignMinGainMHz = 5;    // one step gaining less is kept on probation for one more step
    private const double FreqAlignMinGain2StepMHz = 10;   // two steps gaining less: not voltage-limited, undo both

    // Start at 5 mV per CO count to avoid a large voltage overshoot on the first step.
    private const double InitialK = 0.005;   // V per CO count
    private const double KMin = 0.002, KMax = 0.010;
    private const int MinSecantSpan = 2;     // a 1-count move is buried in measurement noise, keep the old k

    private const int Zen3CoMin = -30, Zen4CoMin = -50;

    private const string Mode = "ALIGN", Reason = "voltage-align";

    internal static ResultColumn[] ResultColumns(int startCo)
    {
        string start = BaselineLabel(startCo);
        string final = L.T("final");
        string freq = L.T("Frequency (MHz)");
        const string vid = "Core VID (V)", dv = "ΔV (mV)";
        return new ResultColumn[]
        {
            new("CCD", 40), new("Core", 44, Status: true), new(L.T("Rank"), 48),
            new(start, 58, freq, Dim: true), new(final, 58, freq),
            new(start, 54, vid, Dim: true), new(final, 54, vid),
            new(start, 50, dv, Dim: true), new(final, 50, dv, Status: true),
            new(L.T("Final CO"), 74), new(L.T("Note"), 160, Status: true),
        };
    }

    /// <summary>CO of the "before" measurement: stock 0 for a negative start. A positive start is measured where it is,
    /// because CO 0 may freeze the PC at the raised BCLK it is meant for.</summary>
    internal static int BaselineCo(int startCo) => Math.Max(startCo, 0);

    /// <summary>Name of the "before" values in the table and chart; only CO 0 is the default.</summary>
    internal static string BaselineLabel(int startCo) =>
        BaselineCo(startCo) == 0 ? L.T("default") : L.F("all {0}", CoLabel(startCo));

    private static bool IsBclkRaised(double bclk) => bclk > OcBclkMHz;

    internal static string CoLabel(int co) => co > 0 ? $"+{co}" : co.ToString();

    private static volatile int _coMin;

    internal static int GenerationCoMin() => _coMin != 0 ? _coMin : DetectCoMin(readBios: false);

    internal static int DetectCoMin(bool readBios)
    {
        long? max = readBios && CppcLimit.IsZen4OrLater() ? AmdAcpi.ReadCoMax() : null;
        lock (RyzenSmu.IoLock)
            return _coMin = GenerationCoMin(RyzenSmu.SharedCpu.info.codeName, max);
    }

    internal static int GenerationCoMin(Cpu.CodeName codeName, long? biosMax)
    {
        if (codeName is Cpu.CodeName.Vermeer or Cpu.CodeName.Cezanne or Cpu.CodeName.Chagall
                     or Cpu.CodeName.Milan or Cpu.CodeName.Rembrandt) return Zen3CoMin;
        // The firmware range describes the magnitude of a negative offset.
        return biosMax is > 0 and <= -Zen4CoMin ? -(int)biosMax.Value : Zen4CoMin;
    }

    /// <summary>Longest run time.</summary>
    public static int MaxSeconds()
    {
        int cores = Enumerable.Range(0, RyzenSmu.SlotCount).Count(s => !RyzenSmu.IsSlotDisabled(s));
        int ccdCount = CoreTopology.CcdCount; // OS L3 groups, so a BIOS-disabled CCD is not counted
        const int probePoints = 1 + MaxCoarseRounds + 2 + 1;   // baseline, coarse, both fine neighbors, candidate
        return (cores * (3 + MaxIterations + MaxFreqAlignRounds + MaxRealignIterations) + ccdCount * 3 * probePoints) * SingleCoreBoost.SecondsPerCore;
    }

    /// <summary>Confirmation dialog; the target core is chosen from the starting measurement, not by the user.
    /// The user sets the common starting CO; a raised BCLK often needs a positive one.</summary>
    public static bool Confirm(IWin32Window owner, MonitorView? monitor, out int startCo)
    {
        startCo = 0;
        double bclk = SingleCoreBoost.ResolveBclk(monitor);
        bool raised = IsBclkRaised(bclk);
        int minutes = (int)Math.Ceiling(MaxSeconds() / 60.0);

        // 1px accent strips and rounded badges match the V4.0.0 Studio card layout while keeping existing i18n keys.
        Color bodyText = Color.FromArgb(0xCF, 0xD7, 0xE3);
        Color stepText = Color.FromArgb(0xDC, 0xE3, 0xEE);
        Color warnFill = Color.FromArgb(0x1A, 0x1A, 0x18), warnStroke = Color.FromArgb(0x52, 0x45, 0x1A);
        Color warnTitle = Color.FromArgb(0xFA, 0xCC, 0x15), warnText = Color.FromArgb(0xEE, 0xD4, 0x8A);
        Color riskFill = Color.FromArgb(0x1B, 0x17, 0x1D), riskStroke = Color.FromArgb(0x4E, 0x22, 0x25);
        Color riskTitle = Color.FromArgb(0xF8, 0x71, 0x71), riskText = Color.FromArgb(0xD7, 0xDC, 0xE6);
        Color stepFill = Color.FromArgb(0x12, 0x29, 0x1B), stepStroke = Color.FromArgb(0x24, 0x69, 0x3F), stepAccent = Color.FromArgb(0x5A, 0xD6, 0x8A);
        Color bclkFill = Color.FromArgb(0x10, 0x20, 0x2E), bclkStroke = Color.FromArgb(0x2B, 0x7D, 0xB5), bclkTitle = Color.FromArgb(0x5C, 0xC8, 0xFA);

        using var bodyFont = new Font(Theme.FontFamily, 9.5F);
        using var titleFont = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold);
        using var pillFont = new Font(Theme.FontFamily, 8.5F, FontStyle.Bold);
        using var stepNumFont = new Font(Theme.FontFamily, 8.25F, FontStyle.Bold);
        using var bclkFont = new Font(Theme.FontFamily, 11.5F, FontStyle.Bold);
        using var spinFont = new Font(Theme.FontFamily, 10F, FontStyle.Bold);
        using var btnPrimaryFont = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold);
        using var btnSecondaryFont = new Font(Theme.FontFamily, 9.5F);

        using var dlg = new DpiForm
        {
            Text = L.T("Voltage Alignment"),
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

        const int CardWidth = 740;
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Padding = new Padding(20, 16, 20, 18),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, CardWidth));
        // Add root before populating so child controls inherit dlg.Font prior to preferred-size measurement.
        dlg.Controls.Add(root);

        static string CleanTitle(string s) => s.Trim().Trim('[', ']', '【', '】', ':', '：');
        static string StripStepPrefix(string s, int n)
        {
            string t = s.Trim();
            string prefix = $"{n}. ";
            return t.StartsWith(prefix, StringComparison.Ordinal) ? t[prefix.Length..] : t;
        }

        Card AddCard(Color fill, Color stroke, Color accentBar, Action<TableLayoutPanel, int> populate)
        {
            const int padX = 16, padY = 12;
            int leftInset = accentBar != Color.Empty ? padX + 4 : padX;
            int innerW = CardWidth - leftInset - padX;

            var card = new Card
            {
                Fill = fill,
                Stroke = stroke,
                Radius = 10,
                BackColor = Theme.Bg,
                Margin = new Padding(0, 0, 0, 10),
            };
            var inner = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = fill,
                Location = new Point(leftInset, padY),
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, innerW));
            card.Controls.Add(inner);
            root.Controls.Add(card);

            populate(inner, innerW);

            DpiForm.FitHeight(card, CardWidth, inner, padY * 2);
            if (accentBar != Color.Empty)
            {
                // Theme.Card skips base.OnPaint, so render the left accent strip as a child Panel inset from rounded corners.
                var strip = new Panel
                {
                    Location = new Point(1, 10),
                    Size = new Size(3, card.Height - 20),
                    BackColor = accentBar,
                };
                card.SizeChanged += (_, _) => strip.Height = card.Height - 2 * strip.Top;
                card.Controls.Add(strip);
                strip.BringToFront();
            }
            return card;
        }

        // Card 1: Read before starting
        AddCard(Theme.Surface, Theme.Border, Color.Empty, (inner, innerW) =>
        {
            inner.Controls.Add(new Label
            {
                Text = CleanTitle(L.T("[Read before starting]\n")),
                AutoSize = true,
                ForeColor = Theme.TextHi,
                BackColor = Theme.Surface,
                Font = titleFont,
                Margin = new Padding(0, 0, 0, 5),
            });
            string beforeBody = string.Join("\n",
                L.T("· Save your documents and work and close programs you don't need. The PC may freeze during the test and unsaved data will be lost;\n").Trim(),
                L.T("· Close browsers, games, downloaders and other background programs, and pause Windows Update, antivirus scans and other background tasks;\n").Trim(),
                L.T("· Do not use the PC during the test. Any extra load disturbs the single-core measurement and skews the results.\n\n").Trim());
            inner.Controls.Add(new Label
            {
                Text = beforeBody,
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                ForeColor = bodyText,
                BackColor = Theme.Surface,
                Margin = Padding.Empty,
            });
        });

        // Card 2: Automatic steps + estimated duration pill
        AddCard(Theme.Surface, Theme.Border, Color.Empty, (inner, innerW) =>
        {
            string pillText = L.F("Takes up to about {0} min.", minutes).TrimEnd('.', '。');
            var pillSz = TextRenderer.MeasureText(pillText, pillFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            var pill = new Panel
            {
                Size = new Size(DpiForm.DesignPx(pillSz.Width) + 18, DpiForm.DesignPx(pillSz.Height) + 6),
                BackColor = Theme.Surface,
                Font = pillFont,   // painted with its own Font, which follows the DPI
                Anchor = AnchorStyles.Right,
                Margin = Padding.Empty,
            };
            pill.Paint += (_, e) =>
            {
                e.Graphics.Clear(Theme.Surface);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, pill.Width - 1, pill.Height - 1);
                using var path = Theme.RoundRect(r, r.Height / 2);
                using var bg = new SolidBrush(stepFill);
                using var pen = new Pen(stepStroke);
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(pen, path);
                TextRenderer.DrawText(e.Graphics, pillText, pill.Font, new Rectangle(0, 0, pill.Width, pill.Height),
                    stepAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            };

            var hdr = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = innerW,
                ColumnCount = 2,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 0, 0, 7),
                Padding = Padding.Empty,
            };
            hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            hdr.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            hdr.Controls.Add(new Label
            {
                Text = CleanTitle(L.T("Voltage Alignment runs these steps automatically:\n")),
                AutoSize = true,
                MaximumSize = new Size(Math.Max(120, innerW - pill.Width - 12), 0),
                ForeColor = Theme.TextHi,
                BackColor = Theme.Surface,
                Font = titleFont,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty,
            }, 0, 0);
            hdr.Controls.Add(pill, 1, 0);
            inner.Controls.Add(hdr);

            string[] steps =
            {
                L.T("1. Set every core's CO to the start CO below, CS unchanged; a negative start runs the default voltage measurement (CO 0) first;\n"),
                L.T("2. Run Single Core Boost to record each core's frequency and voltage, and pick a reference core per CCD;\n"),
                L.F("3. Voltage alignment: lower CO step by step on cores above the reference core until they converge to it (up to {0} rounds);\n", MaxIterations),
                L.T("4. Frequency alignment: lower CO per CCD to find the single-core frequency plateau, re-measure all cores, then fine-tune cores that run low.\n"),
                L.F("5. Voltage re-alignment: repeat step 3 at the lowered CO (up to {0} rounds per CCD).\n", MaxRealignIterations),
            };
            var stepsGrid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = innerW,
                ColumnCount = 2,
                BackColor = Theme.Surface,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            stepsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 26));
            stepsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, innerW - 26));
            for (int i = 0; i < steps.Length; i++)
            {
                int stepNum = i + 1;
                string badgeText = stepNum.ToString();
                var badge = new Panel
                {
                    Size = new Size(18, 18),
                    BackColor = Theme.Surface,
                    Font = stepNumFont,
                    Margin = new Padding(0, 2, 8, i == steps.Length - 1 ? 0 : 4),
                };
                badge.Paint += (_, e) =>
                {
                    e.Graphics.Clear(Theme.Surface);
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using var path = Theme.RoundRect(new Rectangle(0, 0, badge.Width - 1, badge.Height - 1), badge.Height * 5 / 18);
                    using var bg = new SolidBrush(stepFill);
                    using var pen = new Pen(stepStroke);
                    e.Graphics.FillPath(bg, path);
                    e.Graphics.DrawPath(pen, path);
                    TextRenderer.DrawText(e.Graphics, badgeText, badge.Font, badge.ClientRectangle,
                        stepAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                };
                stepsGrid.Controls.Add(badge, 0, i);
                stepsGrid.Controls.Add(new Label
                {
                    Text = StripStepPrefix(steps[i], stepNum),
                    AutoSize = true,
                    MaximumSize = new Size(innerW - 26, 0),
                    ForeColor = stepText,
                    BackColor = Theme.Surface,
                    Margin = new Padding(0, 1, 0, i == steps.Length - 1 ? 0 : 4),
                }, 1, i);
            }
            inner.Controls.Add(stepsGrid);
        });

        // Card 3: About the result
        AddCard(warnFill, warnStroke, Theme.Warn, (inner, innerW) =>
        {
            inner.Controls.Add(new Label
            {
                Text = CleanTitle(L.T("[About the result]\n")),
                AutoSize = true,
                ForeColor = warnTitle,
                BackColor = warnFill,
                Font = titleFont,
                Margin = new Padding(0, 0, 0, 5),
            });
            string noteBody = string.Join("\n",
                L.T("· Voltage Alignment evens out the cores' single-core voltages; it does not find each core's CO limit;\n").Trim(),
                L.T("· The result reflects voltages under the single-core test load; all-core load and daily use need different voltages;\n").Trim(),
                L.T("· Starting from the result, raise or lower the CO of all cores based on stress tests and real use.").Trim());
            inner.Controls.Add(new Label
            {
                Text = noteBody,
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                ForeColor = warnText,
                BackColor = warnFill,
                Margin = Padding.Empty,
            });
        });

        // Card 4: Risk notice (+ optional interrupted-test note)
        AddCard(riskFill, riskStroke, Theme.Accent, (inner, innerW) =>
        {
            inner.Controls.Add(new Label
            {
                Text = CleanTitle(L.T("[Risk notice]\n")),
                AutoSize = true,
                ForeColor = riskTitle,
                BackColor = riskFill,
                Font = titleFont,
                Margin = new Padding(0, 0, 0, 5),
            });
            string riskBody = string.Join("\n",
                L.T("· Voltage Alignment writes CO to the CPU; too low a voltage can make the system unstable or freeze. The CO written here is lost after a restart;\n").Trim(),
                L.T("· The result is based on single-core measurements only and is not verified for stability; stress test it before saving;\n").Trim(),
                L.T("· The result is filled into the CO editor and is not saved automatically;\n").Trim(),
                L.T("· Undervolting and overclocking carry hardware risk; you are responsible for any data loss or hardware damage.").Trim());
            inner.Controls.Add(new Label
            {
                Text = riskBody,
                AutoSize = true,
                MaximumSize = new Size(innerW, 0),
                ForeColor = riskText,
                BackColor = riskFill,
                Margin = Padding.Empty,
            });
            if (Workspace.WasInterrupted())
            {
                inner.Controls.Add(new Label
                {
                    Text = L.F("\n\nNote: an interrupted stress test was found. When a test starts later, it continues from this result with every core backed off by {0} steps.", Config.StepOnError).Trim(),
                    AutoSize = true,
                    MaximumSize = new Size(innerW, 0),
                    ForeColor = Theme.Warn,
                    BackColor = riskFill,
                    Margin = new Padding(0, 8, 0, 0),
                });
            }
        });

        // Card 5: horizontal bar with the description on the left and the Start CO spinbox on the right
        NumericUpDown startBox = null!;
        Color startFill = raised ? bclkFill : Theme.Surface, startStroke = raised ? bclkStroke : Theme.Border;
        // Default to the highest positive CO now in effect, usually what the BIOS needs for this BCLK
        int current = Math.Max(0, RyzenSmu.ReadOffsets(RyzenSmu.SlotCount).DefaultIfEmpty(0).Max());
        AddCard(startFill, startStroke, raised ? Theme.Telemetry : Color.Empty, (inner, innerW) =>
        {
            var ctrlFlow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,   // the default size would cover the card's border
                BackColor = Theme.Surface,
                Location = new Point(12, 8),
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            var startLabel = new Label
            {
                Text = L.T("Start CO"),
                AutoSize = true,
                ForeColor = Theme.TextHi,
                BackColor = Theme.Surface,
                Font = titleFont,
                Margin = new Padding(0, 5, 8, 0),
            };
            ctrlFlow.Controls.Add(startLabel);
            startBox = new NumericUpDown
            {
                Minimum = GenerationCoMin(),
                Maximum = MaxStartCo,
                Value = Math.Min(current, MaxStartCo),
                Width = 66,
                BackColor = Theme.SurfaceAlt,
                ForeColor = Theme.TextHi,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Center,
                Font = spinFont,
                Margin = Padding.Empty,
            };
            DarkSpin.Apply(startBox);
            ctrlFlow.Controls.Add(startBox);

            var ctrlCard = new Card
            {
                Fill = Theme.Surface,
                Stroke = startStroke,
                Radius = 8,
                BackColor = startFill,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(16, 0, 0, 0),
            };
            ctrlCard.Controls.Add(ctrlFlow);
            int ctrlW = DpiForm.DesignPx(startLabel.PreferredSize.Width) + startLabel.Margin.Horizontal + startBox.Width + 24;
            DpiForm.FitHeight(ctrlCard, ctrlW, ctrlFlow, 16);

            int rightColW = ctrlCard.Width + 16;
            int leftColW = Math.Max(200, innerW - rightColW);
            var bclkRow = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = innerW,
                ColumnCount = 2,
                BackColor = startFill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
            };
            bclkRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, leftColW));
            bclkRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, rightColW));
            Label StartText(string text, Font font, Color color, AnchorStyles anchor, int bottom) => new()
            {
                Text = text,
                AutoSize = true,
                MaximumSize = new Size(leftColW, 0),
                ForeColor = color,
                BackColor = startFill,
                Font = font,
                Anchor = AnchorStyles.Left | anchor,
                Margin = new Padding(0, 0, 0, bottom),
            };
            bclkRow.Controls.Add(StartText(raised ? L.F("Current BCLK: {0:0.##} MHz", bclk) : L.T("Start CO setting"),
                raised ? bclkFont : titleFont, raised ? bclkTitle : Theme.TextHi, AnchorStyles.Bottom, 4), 0, 0);
            bclkRow.Controls.Add(StartText(raised
                    ? L.T("Start from a positive CO; too low a value can freeze the PC")
                    : L.T("Alignment starts with every core at this value"),
                bodyFont, raised ? Theme.TextHi : bodyText, AnchorStyles.Top, 0), 0, 1);
            bclkRow.Controls.Add(ctrlCard, 1, 0);
            bclkRow.SetRowSpan(ctrlCard, 2);
            startBox.ValueChanged += (_, _) => startBox.ForeColor =
                startBox.Value < RecommendedMinStartCo ? Theme.Danger : startBox.Value < CautionStartCo ? Theme.Warn : Theme.TextHi;
            inner.Controls.Add(bclkRow);
        });

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 4, 0, 0),
        };
        var ok = new PillButton
        {
            Text = L.T("Start"),
            DialogResult = DialogResult.OK,
            Size = new Size(104, 34),
            Radius = 8,
            BackColor = Theme.Bg,
            Normal = Theme.Accent,
            Hover = Theme.AccentHover,
            ForeColor = Theme.AccentText,
            Font = btnPrimaryFont,
            Margin = Padding.Empty,
        };
        var cancel = new PillButton
        {
            Text = L.T("Cancel"),
            DialogResult = DialogResult.Cancel,
            Size = new Size(104, 34),
            Radius = 8,
            BackColor = Theme.Bg,
            Normal = Theme.SurfaceAlt,
            Hover = Theme.SurfaceHover,
            Outline = Theme.Border,
            ForeColor = Theme.TextHi,
            Font = btnSecondaryFont,
            Margin = new Padding(10, 0, 0, 0),
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        root.Controls.Add(buttons);
        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;

        if (dlg.ShowDialog(owner) != DialogResult.OK) return false;
        startCo = (int)startBox.Value;
        return true;
    }

    internal static bool ApplyStart(CancellationToken ct, Func<bool> write) => !ct.IsCancellationRequested && write();

    internal static bool HasReference(int target, IReadOnlyDictionary<int, ScbRow> rows, HashSet<int> stopped) =>
        !stopped.Contains(target) && rows.TryGetValue(target, out var row) && FvAnalysis.Usable(row);

    internal static ScbRow? MatchingSample(ScbRow? row, int co) => row?.MeasuredCo == co ? row : null;

    /// <summary>Runs the alignment. Returns the offsets last applied to the CPU (also after cancel), or null when
    /// nothing was applied. The report keeps the final measurements and the matching chart.</summary>
    public static List<int>? Run(MonitorView? monitor, int editorMin, int startCo, ResultsPanel win, MeasureReport report, CancellationToken ct)
    {
        Log.Write(L.T("Voltage Alignment started"));
        if (ct.IsCancellationRequested) return null;
        using var scb = SingleCoreBoost.Open(monitor);
        if (scb == null || ct.IsCancellationRequested) return null;

        int n = scb.SlotCount;
        int coMin = Math.Max(editorMin, GenerationCoMin());
        var slots = Enumerable.Range(0, n).Where(scb.IsUsable).ToList();
        var ccds = slots.GroupBy(scb.CcdOf).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.ToList());
        int maxStep = startCo > 0 ? MaxStepPerIterationPositive : MaxStepPerIteration;
        if (IsBclkRaised(scb.Bclk))
            Log.Write(L.F("Core BCLK {0:F2} MHz, start CO {1}, max {2} per step", scb.Bclk, CoLabel(startCo), maxStep));

        // Every core starts at the same CO so the cross-core F/V fit stays valid; the start writes are not logged,
        // later writes log only the cores they change relative to them
        int baselineCo = BaselineCo(startCo);
        var offsets = Enumerable.Repeat(baselineCo, n).ToList();
        if (!ApplyStart(ct, () => Tuning.Apply(offsets, Mode, null, Reason)))
        {
            if (ct.IsCancellationRequested) return null;
            Log.Write(L.F("Failed to set CO to {0}", CoLabel(baselineCo)), "ERROR");
            return null;
        }
        lastApplied = new List<int>(offsets);

        var stopped = new HashSet<int>();
        var before = MeasurePass(scb, slots, offsets, baselineCo == 0 ? L.T("Default voltage measurement")
            : L.F("Baseline (all CO {0})", CoLabel(baselineCo)), win, ct);
        var baseline = before;   // measured at the start CO; the alignment itself uses only this one
        if (startCo != baselineCo && !ct.IsCancellationRequested)
        {
            var start = Enumerable.Repeat(startCo, n).ToList();
            if (!Tuning.Apply(start, Mode, null, Reason))
            {
                Log.Write(L.F("Failed to set CO to {0}", CoLabel(startCo)), "ERROR");
                return null;
            }
            offsets = start;
            lastApplied = new List<int>(offsets);
            baseline = MeasurePass(scb, slots, offsets, L.F("Baseline (all CO {0})", CoLabel(startCo)), win, ct);
        }
        if (ct.IsCancellationRequested)
            return Finish(scb, offsets, before, baseline, new Dictionary<int, int>(), 0, coMin, new HashSet<int>(), stopped, startCo, win, report, true);

        // Slope from the common-start pass only: once CO differs per core the cross-core fit no longer measures the F/V curve
        double slope = FvAnalysis.Slope(baseline.Values.ToList(), out _);
        if (baseline.Values.Any(r => r.Valid && r.CoreVid <= 0)) Log.Write(L.T("Some cores have no Core VID, using VID"), "WARN");

        var hardwareMedals = monitor?.HardwareMedals;
        var targets = new Dictionary<int, int>();
        foreach (var (ccd, cores) in ccds)
        {
            int t = PickTarget(scb.Cppc, cores, baseline, slope, hardwareMedals);
            if (t < 0 || !baseline.TryGetValue(t, out var tr))
            {
                Log.Write(L.F("CCD{0}: no usable reference core, skipped", ccd), "WARN");
                continue;
            }
            targets[ccd] = t;
            Log.Write(L.F("CCD{0} reference core: Core {1}, {2:F3} V @ {3:F0} MHz", ccd, $"{t:D2}", tr.AlignV, tr.Freq));
        }

        var k = slots.ToDictionary(s => s, _ => InitialK);
        var latest = new Dictionary<int, ScbRow>(baseline);
        var clamped = new HashSet<int>();

        foreach (var (s, r) in baseline)
            if (r.Errors > 0 && stopped.Add(s))
                Log.Write(L.F("Core {0}: computation error at the start CO {1}, not lowered", $"{s:D2}", CoLabel(startCo)), "WARN");

        int iterations = AlignVoltages(scb, ccds, targets, slope, k, offsets, latest, clamped, stopped, coMin, maxStep, MaxIterations,
                                       i => L.F("Alignment round {0}", i), i => L.F("Voltage alignment round {0}", i),
                                       i => L.F("Alignment round {0} error back-off", i), win, ct);
        if (iterations < 0) return null;

        var lowOk = slots.Where(s => offsets[s] == startCo).ToHashSet();
        var frequencyNotes = new List<string>();
        bool Realign(int ccd) => RealignCcd(scb, ccd, ccds[ccd], targets, slope, k, offsets, latest, clamped, stopped, coMin, win, ct, frequencyNotes);
        if (!ct.IsCancellationRequested)
        {
            // Fmax is set against a 100 MHz reference; measured clocks already include BCLK.
            var probe = new FrequencyProbe(RyzenSmu.ReadFmax() * scb.Bclk / 100.0, scb.CcdRank, stopped,
                (cores, tag) => MeasurePass(scb, cores, offsets, tag, win, ct), Apply, hardwareMedals);
            var ready = ccds.Where(p => targets.TryGetValue(p.Key, out int t) && HasReference(t, latest, stopped))
                            .ToDictionary(p => p.Key, p => p.Value);
            if (!ProbeFrequencyPlatforms(probe, ready, offsets, latest, coMin, ct, frequencyNotes, lowOk, Realign)) return null;
        }

        if (!ct.IsCancellationRequested)
        {
            var validTargets = targets.Where(p => HasReference(p.Value, latest, stopped) &&
                MatchingSample(latest[p.Value], offsets[p.Value]) != null).ToDictionary();
            report.Align = new AlignRef(validTargets, slope, lowOk, stopped);
        }
        return Finish(scb, offsets, before, latest, targets, slope, coMin, clamped, stopped, startCo, win, report,
                      ct.IsCancellationRequested, iterations, frequencyNotes);
    }

    /// <summary>Lowers CO round by round on cores above their CCD's reference core until every difference is within the
    /// noise floor. Works on offsets and latest in place and never raises a core above the CO it came in with. A core with
    /// a computation error returns to the last CO it measured clean at and joins <paramref name="stopped"/>.
    /// Returns the rounds run, or -1 when a CO write fails.</summary>
    private static int AlignVoltages(SingleCoreBoost scb, IReadOnlyDictionary<int, List<int>> ccds, IReadOnlyDictionary<int, int> targets,
                                     double slope, Dictionary<int, double> k, List<int> offsets, Dictionary<int, ScbRow> latest,
                                     HashSet<int> clamped, HashSet<int> stopped, int coMin, int maxStep, int maxRounds,
                                     Func<int, string> applyTag, Func<int, string> measureTag, Func<int, string> backoffTag,
                                     ResultsPanel win, CancellationToken ct)
    {
        var ceiling = new List<int>(offsets);
        int iterations = 0;

        bool Write(List<int> next, string what)
        {
            if (!Apply(next, what)) return false;
            for (int i = 0; i < offsets.Count; i++) offsets[i] = next[i];
            return true;
        }

        // Last CO each core measured without computation errors, with that measurement
        var lastGood = new Dictionary<int, (int Co, ScbRow Row)>();
        foreach (var (s, r) in latest)
            if (ccds.ContainsKey(scb.CcdOf(s)) && FvAnalysis.Usable(r)) lastGood[s] = (offsets[s], r);

        for (int iter = 1; iter <= maxRounds && !ct.IsCancellationRequested; iter++)
        {
            var next = new List<int>(offsets);
            var usedDv = new Dictionary<int, double>();
            foreach (var (ccd, cores) in ccds)
            {
                if (!targets.TryGetValue(ccd, out int t)) continue;
                if (!HasReference(t, latest, stopped))
                {
                    Log.Write(L.F("CCD{0}: reference Core {1} measurement invalid, round skipped", ccd, $"{t:D2}"), "WARN");
                    continue;
                }
                foreach (int s in cores)
                {
                    if (s == t || stopped.Contains(s) || !latest.TryGetValue(s, out var r) || !FvAnalysis.Usable(r)) continue;
                    double dv = FvAnalysis.DeltaV(r, latest[t], slope);
                    int band = FvAnalysis.Band(dv * 1000);
                    // Overshot below the target: back off one count per round
                    if (band < 0 && offsets[s] < ceiling[s])
                    {
                        next[s] = offsets[s] + OvershootBackoff;
                        clamped.Remove(s);
                        usedDv[s] = dv;
                        continue;
                    }
                    if (band <= 0) continue;
                    if (offsets[s] <= coMin) { clamped.Add(s); continue; }

                    int step = Math.Clamp((int)Math.Round(dv / k[s]), 1, maxStep);
                    next[s] = Math.Max(offsets[s] - step, coMin);
                    if (next[s] == coMin) clamped.Add(s);
                    usedDv[s] = dv;
                }
            }
            if (usedDv.Count == 0) break;

            iterations = iter;
            var before = new List<int>(offsets);
            if (!Write(next, applyTag(iter))) return -1;

            // Re-measure every core of the touched CCDs, target included, so drift between passes cancels out
            var touched = usedDv.Keys.Select(scb.CcdOf).Distinct().OrderBy(c => c).SelectMany(c => ccds[c]).ToList();
            var pass = MeasurePass(scb, touched, offsets, measureTag(iter), win, ct);
            foreach (var (s, r) in pass) latest[s] = r;
            if (ct.IsCancellationRequested) break;

            // Secant update of V per CO count from the measured change. A non-positive response is noise, not a
            // reason to take bigger steps, so the previous k is kept then.
            foreach (var (s, dvBefore) in usedDv)
            {
                int span = before[s] - offsets[s];
                int t = targets[scb.CcdOf(s)];
                if (span < MinSecantSpan || !pass.TryGetValue(s, out var r) || !FvAnalysis.Usable(r)
                    || !pass.TryGetValue(t, out var tr) || !FvAnalysis.Usable(tr)) continue;
                double measured = (dvBefore - FvAnalysis.DeltaV(r, tr, slope)) / span;
                if (measured > 0) k[s] = Math.Clamp(measured, KMin, KMax);
            }

            // A computation error means the core went past its stable point: return it to the CO it last
            // measured clean at and stop lowering it
            var reverted = new List<int>(offsets);
            bool anyReverted = false;
            foreach (var (s, r) in pass)
            {
                if (r.Errors == 0)
                {
                    if (FvAnalysis.Usable(r)) lastGood[s] = (offsets[s], r);
                    continue;
                }
                if (!stopped.Add(s)) continue;
                if (lastGood.TryGetValue(s, out var g) && g.Co > offsets[s])
                {
                    reverted[s] = g.Co;
                    latest[s] = g.Row;
                    clamped.Remove(s);
                    anyReverted = true;
                    Log.Write(L.F("Core {0}: computation error, back to {1} and no further lowering", $"{s:D2}", CoLabel(g.Co)), "WARN");
                }
                else Log.Write(L.F("Core {0}: computation error, no further lowering", $"{s:D2}"), "WARN");
            }
            if (anyReverted && !Write(reverted, backoffTag(iter))) return -1;
        }
        return iterations;
    }

    /// <summary>Aligns the voltages of one CCD again after the frequency phase, since a CO count is worth a different
    /// voltage on each core. Returns false only when a CO write fails.</summary>
    private static bool RealignCcd(SingleCoreBoost scb, int ccd, List<int> cores, IReadOnlyDictionary<int, int> targets, double slope,
                                   Dictionary<int, double> k, List<int> offsets, Dictionary<int, ScbRow> latest,
                                   HashSet<int> clamped, HashSet<int> stopped, int coMin, ResultsPanel win,
                                   CancellationToken ct, List<string> notes)
    {
        if (!targets.TryGetValue(ccd, out int target) || !HasReference(target, latest, stopped)) return true;
        var before = new List<int>(offsets);
        var rows = new Dictionary<int, ScbRow>(latest);
        string Round(int i) => L.F("CCD{0} voltage re-alignment round {1}", ccd, i);
        if (AlignVoltages(scb, new Dictionary<int, List<int>> { [ccd] = cores }, targets, slope, k, offsets, latest, clamped, stopped,
                          coMin, MaxStepPerRealignIteration, MaxRealignIterations, Round, Round, _ => L.F("CCD{0} back-off", ccd), win, ct) < 0)
            return false;

        // Nothing re-measures the CCD after this, so a lowered core without a valid measurement goes back
        var unverified = ct.IsCancellationRequested ? new List<int>() : cores.Where(s => offsets[s] != before[s] && !FvAnalysis.Usable(latest[s])).ToList();
        if (unverified.Count > 0)
        {
            var back = new List<int>(offsets);
            foreach (int s in unverified)
            {
                back[s] = before[s];
                Log.Write(L.F("CCD{0} Core {1}: invalid measurement, back to {2}", ccd, $"{s:D2}", before[s]), "WARN");
            }
            if (!Apply(back, L.F("CCD{0} back-off", ccd))) return false;
            foreach (int s in unverified) (offsets[s], latest[s]) = (before[s], rows[s]);
        }

        var changed = cores.Where(s => offsets[s] != before[s]).ToList();
        string note = changed.Count == 0 ? L.F("CCD{0} voltage re-alignment: no changes", ccd)
            : L.F("CCD{0} voltage re-alignment:", ccd) + string.Concat(changed.Select(s => $"\nCore {s:D2}  {before[s],3} → {offsets[s],3}"));
        Log.Write(note);
        notes.Add(note);
        return true;
    }

    internal sealed record FrequencyProbe(double FmaxMHz, Func<int, int> CppcRank, HashSet<int> Stopped,
        Func<List<int>, string, Dictionary<int, ScbRow>> Read, Func<List<int>, string, bool> Apply,
        IReadOnlyDictionary<int, int>? HardwareMedals = null)
    {
        public int Rank(int slot) => HardwareMedals?.GetValueOrDefault(slot) ?? CppcRank(slot);

        public Dictionary<int, ScbRow> Measure(List<int> cores, string tag)
        {
            var pass = Read(cores, tag);
            foreach (var (s, r) in pass)
                if (r.Errors > 0) Stopped.Add(s);
            return pass;
        }
    }

    private sealed record FrequencyPoint(int Shift, double Peak, double Mean)
    {
        // Give the fastest core and the whole cohort equal weight when locating the plateau.
        public double Score => (Peak + Mean) / 2;
    }

    private static FrequencyPoint? MeasurePoint(FrequencyProbe probe, List<int> cores, int shift, string tag)
    {
        var pass = probe.Measure(cores, tag);
        if (pass.Count != cores.Count || pass.Values.Any(r => !FvAnalysis.Usable(r))) return null;
        return new FrequencyPoint(shift, pass.Values.Max(r => r.Freq), pass.Values.Average(r => r.Freq));
    }

    /// <summary>Finds each CCD's frequency plateau with a short representative-core probe, checks every core, then aligns
    /// frequencies and voltages again at the new CO.</summary>
    internal static bool ProbeFrequencyPlatforms(FrequencyProbe probe, Dictionary<int, List<int>> ccds,
                                                  List<int> offsets, Dictionary<int, ScbRow> latest, int coMin,
                                                  CancellationToken ct, List<string> notes, HashSet<int> lowered,
                                                  Func<int, bool> realign)
    {
        Log.Write(L.T("Frequency search started"));

        foreach (var (ccd, cores) in ccds)
        {
            if (ct.IsCancellationRequested) break;
            var adjustable = cores.Where(s => !probe.Stopped.Contains(s) && FvAnalysis.Usable(latest.GetValueOrDefault(s))).ToList();
            if (adjustable.Count == 0) continue;
            var probeCores = adjustable.Where(s => probe.Rank(s) is 1 or 2).OrderBy(probe.Rank).ToList();
            foreach (int s in adjustable.OrderByDescending(s => latest[s].Freq))
            {
                if (probeCores.Count >= 3) break;
                if (!probeCores.Contains(s)) probeCores.Add(s);
            }
            var baseline = MeasurePoint(probe, probeCores, 0, L.F("CCD{0} frequency search start", ccd));
            if (ct.IsCancellationRequested) break;
            if (baseline == null)
            {
                string skipped = L.F("CCD{0}: start measurement invalid, frequency search skipped", ccd);
                Log.Write(skipped, "WARN");
                notes.Add(skipped);
                continue;
            }

            var startingCo = adjustable.ToDictionary(s => s, s => offsets[s]);
            int maxShift = startingCo.Values.Min() - coMin;
            int currentShift = 0;
            bool SetShift(int shift, string what)
            {
                if (shift == currentShift) return true;
                var next = new List<int>(offsets);
                // A failed probe goes back to its verified search baseline, even during a later fine-tune.
                foreach (var (s, co) in startingCo) next[s] = probe.Stopped.Contains(s) ? co : co - shift;
                if (!probe.Apply(next, what)) return false;
                for (int i = 0; i < offsets.Count; i++) offsets[i] = next[i];
                currentShift = shift;
                return true;
            }

            var observed = new List<FrequencyPoint> { baseline };
            double peakMHz = baseline.Peak;
            int lastValidShift = 0, roundsAtFmax = 0;
            bool weakWindow = false;
            bool AtFmax() => probe.FmaxMHz > 0 && peakMHz >= probe.FmaxMHz - FmaxTolMHz;
            string stopReason = L.T("CO lower limit reached");
            string probes = string.Join(L.T(", "), probeCores.Select(s => $"{s:D2}"));
            Log.Write(L.F("CCD{0}: probe cores Core {1}, start {2:F0} MHz", ccd, probes, peakMHz));

            for (int round = 1; round <= MaxCoarseRounds && !ct.IsCancellationRequested; round++)
            {
                if (AtFmax() && ++roundsAtFmax > FmaxRounds)
                {
                    stopReason = L.T("Fmax reached");
                    break;
                }
                int shift = Math.Min(maxShift, currentShift + CoarseFrequencyStep);
                if (shift <= currentShift) break;
                if (!SetShift(shift, L.F("CCD{0} all -{1}", ccd, shift))) return false;

                var point = MeasurePoint(probe, probeCores, shift, L.F("CCD{0} frequency search round {1}", ccd, round));
                if (ct.IsCancellationRequested) break;
                if (point == null)
                {
                    stopReason = L.T("invalid measurement");
                    Log.Write(L.F("CCD{0}: invalid measurement, search stopped", ccd), "WARN");
                    break;
                }

                observed.Add(point);
                lastValidShift = shift;
                Log.Write(L.F("CCD{0}: all -{1}, {2:F0} MHz", ccd, shift, point.Peak));
                peakMHz = Math.Max(peakMHz, point.Peak);
                if (round >= 2 && !AtFmax())
                {
                    // Compare across two steps. A marginal gain needs a second weak window before stopping.
                    var from = observed[^3];
                    double gain = Math.Max(point.Peak - from.Peak, point.Mean - from.Mean);
                    bool weak = gain < PlateauGainMHz + NearPeakMHz;
                    if (gain < PlateauGainMHz - NearPeakMHz || (weak && weakWindow))
                    {
                        stopReason = L.T("frequency at its peak");
                        break;
                    }
                    weakWindow = weak;
                }
                if (round == MaxCoarseRounds) stopReason = L.T("round limit reached");
            }

            if (ct.IsCancellationRequested) break;
            int selectionLimit = lastValidShift;
            double threshold = observed.Max(p => p.Score) - NearPeakMHz;
            int center = observed.Where(p => p.Score >= threshold).Min(p => p.Shift);
            for (int shift = Math.Max(0, center - FineFrequencyStep);
                 shift <= Math.Min(lastValidShift, center + FineFrequencyStep) && !ct.IsCancellationRequested;
                 shift += FineFrequencyStep)
            {
                if (probeCores.Any(probe.Stopped.Contains)) break;
                if (observed.Any(p => p.Shift == shift)) continue;
                if (!SetShift(shift, L.F("CCD{0} all -{1}", ccd, shift))) return false;
                var point = MeasurePoint(probe, probeCores, shift, L.F("CCD{0} frequency fine-tune -{1}", ccd, shift));
                if (ct.IsCancellationRequested) break;
                if (point == null)
                {
                    stopReason = L.T("invalid measurement");
                    selectionLimit = Math.Min(selectionLimit, Math.Max(0, shift - FineFrequencyStep));
                    Log.Write(L.F("CCD{0}: invalid measurement, search stopped", ccd), "WARN");
                    break;
                }
                observed.Add(point);
                Log.Write(L.F("CCD{0}: all -{1}, {2:F0} MHz", ccd, shift, point.Peak));
            }

            if (ct.IsCancellationRequested) break;
            // Keep the early Fmax allowance, but cap longer searches one coarse step past the refined plateau.
            var valid = observed.Where(p => p.Shift <= selectionLimit).ToList();
            threshold = valid.Max(p => p.Score) - NearPeakMHz;
            int plateauStart = valid.Where(p => p.Score >= threshold).Min(p => p.Shift);
            int earlyLimit = FmaxRounds * CoarseFrequencyStep - FrequencyBackoff;
            int chosenShift = Math.Min(Math.Max(0, valid.Max(p => p.Shift) - FrequencyBackoff),
                                       Math.Max(earlyLimit, plateauStart + CoarseFrequencyStep));

            // The back-off can land between measured points. Never mix a stopped core at its starting CO
            // into a new sample of the original cohort.
            bool rejected = false;
            if (!probeCores.Any(probe.Stopped.Contains))
            {
                var candidate = valid.FirstOrDefault(p => p.Shift == chosenShift);
                if (candidate == null)
                {
                    if (!SetShift(chosenShift, L.F("CCD{0} all -{1}", ccd, chosenShift))) return false;
                    candidate = MeasurePoint(probe, probeCores, chosenShift, L.F("CCD{0} frequency fine-tune -{1}", ccd, chosenShift));
                    if (ct.IsCancellationRequested) break;
                    rejected = candidate == null;
                }
                if (candidate != null && chosenShift > 0)
                {
                    // The best point may lie beyond the back-off margin. Compare only with reachable alternatives.
                    var earlier = valid.Where(p => p.Shift < chosenShift).ToList();
                    double floor = earlier.Max(p => p.Score) - NearPeakMHz;
                    if (candidate.Score < floor)
                        chosenShift = earlier.Where(p => p.Score >= floor).Max(p => p.Shift);
                }
            }
            if (!SetShift(chosenShift, L.F("CCD{0} chosen all -{1}", ccd, chosenShift))) return false;
            var final = rejected ? null : probe.Measure(cores, L.F("CCD{0} re-measure all cores", ccd));
            if (ct.IsCancellationRequested) break;
            if (final == null || final.Count != cores.Count || final.Values.Any(r => !FvAnalysis.Usable(r)))
            {
                if (!SetShift(0, L.F("CCD{0} restore voltage alignment result", ccd))) return false;
                string skipped = L.F("CCD{0}: re-measurement invalid, voltage alignment result restored", ccd);
                Log.Write(skipped, "WARN");
                notes.Add(skipped);
                continue;
            }
            foreach (var (s, row) in final) latest[s] = row;
            double topMHz = final.Values.Max(r => r.Freq);
            string note = L.F("CCD{0}: chose all -{1} ({2}), peak {3:F0} MHz", ccd, chosenShift, stopReason, topMHz);
            Log.Write(note);
            notes.Add(note);

            if (!AlignCcdFrequencies(probe, ccd, cores, offsets, latest, coMin, ct, notes, lowered)) return false;
            if (ct.IsCancellationRequested) break;
            if (!realign(ccd)) return false;
        }
        return true;
    }

    /// <summary>
    /// Approximate frequency alignment inside one CCD: every core more than FreqAlignTolMHz below the CCD's best core
    /// gets FreqAlignStep more negative CO per round and only those cores are re-measured. One step gaining less than
    /// FreqAlignMinGainMHz is kept on probation, since a single short measurement is noisy near the plateau; if the
    /// next step still leaves the two-step gain under FreqAlignMinGain2StepMHz, both steps are undone and the core stops.
    /// An invalid / erroneous measurement, the CO floor or running out of rounds also undo an unconfirmed step.
    /// Returns false only when a CO write fails.
    /// </summary>
    private static bool AlignCcdFrequencies(FrequencyProbe probe, int ccd, List<int> cores, List<int> offsets,
                                            Dictionary<int, ScbRow> latest, int coMin,
                                            CancellationToken ct, List<string> notes, HashSet<int> lowered)
    {
        var valid = cores.Where(s => !probe.Stopped.Contains(s) && latest.TryGetValue(s, out var r) && FvAnalysis.Usable(r)).ToList();
        if (valid.Count < 2) return true;
        double targetMHz = valid.Max(s => latest[s].Freq);
        var startCo = cores.ToDictionary(s => s, s => offsets[s]);
        var startMHz = valid.ToDictionary(s => s, s => latest[s].Freq);
        var active = valid.Where(s => latest[s].Freq < targetMHz - FreqAlignTolMHz).ToHashSet();
        if (active.Count == 0)
        {
            if (valid.All(s => latest[s].Freq >= targetMHz - FreqAlignTolMHz))
                Log.Write(L.F("CCD{0}: every core reaches the target frequency", ccd));
            return true;
        }
        string activeList = string.Join(L.T(", "), active.OrderBy(s => s).Select(s => $"{s:D2}"));
        Log.Write(L.F("CCD{0} per-core frequency alignment: target {1:F0} MHz, Core {2}", ccd, targetMHz, activeList));

        // Core → CO and frequency before an unconfirmed weak step; the step is kept until the next one decides
        var pending = new Dictionary<int, (int Co, double MHz)>();
        var revertTo = new Dictionary<int, int>();

        bool ApplyReverts(string what)
        {
            if (revertTo.Count == 0) return true;
            var back = new List<int>(offsets);
            foreach (var (s, co) in revertTo) back[s] = co;
            revertTo.Clear();
            if (!probe.Apply(back, what)) return false;
            for (int i = 0; i < offsets.Count; i++) offsets[i] = back[i];
            return true;
        }

        for (int round = 1; round <= MaxFreqAlignRounds && active.Count > 0 && !ct.IsCancellationRequested; round++)
        {
            foreach (int s in active.Where(s => offsets[s] - FreqAlignStep < coMin).ToList())
            {
                if (pending.Remove(s, out var p))
                {
                    revertTo[s] = p.Co;
                    Log.Write(L.F("CCD{0} Core {1}: CO lower limit reached, back to {2}", ccd, $"{s:D2}", p.Co), "WARN");
                }
                else Log.Write(L.F("CCD{0} Core {1}: CO lower limit reached", ccd, $"{s:D2}"), "WARN");
                active.Remove(s);
            }
            if (!ApplyReverts(L.F("CCD{0} back-off", ccd))) return false;
            if (active.Count == 0) break;

            var stepped = active.OrderBy(s => s).ToList();
            var next = new List<int>(offsets);
            foreach (int s in stepped) next[s] = offsets[s] - FreqAlignStep;
            if (!probe.Apply(next, L.F("CCD{0} frequency alignment round {1}", ccd, round))) return false;
            for (int i = 0; i < offsets.Count; i++) offsets[i] = next[i];

            var pass = probe.Measure(stepped, L.F("CCD{0} per-core frequency alignment round {1}", ccd, round));
            if (ct.IsCancellationRequested) break;

            foreach (int s in stepped)
            {
                bool hasPending = pending.TryGetValue(s, out var p);
                if (!pass.TryGetValue(s, out var r) || !FvAnalysis.Usable(r))
                {
                    // Back to the last step that measured valid and actually helped
                    int back = hasPending ? p.Co : offsets[s] + FreqAlignStep;
                    Log.Write(L.F("CCD{0} Core {1}: invalid measurement, back to {2}", ccd, $"{s:D2}", back), "WARN");
                    revertTo[s] = back;
                    pending.Remove(s);
                    active.Remove(s);
                }
                else if (r.Freq >= targetMHz - FreqAlignTolMHz)
                {
                    latest[s] = r;
                    pending.Remove(s);
                    active.Remove(s);
                    Log.Write(L.F("CCD{0} Core {1}: {2}, {3:F0} MHz, on target", ccd, $"{s:D2}", offsets[s], r.Freq));
                }
                else if (hasPending)
                {
                    double gain2 = r.Freq - p.MHz;
                    pending.Remove(s);
                    if (gain2 < FreqAlignMinGain2StepMHz)
                    {
                        Log.Write(L.F("CCD{0} Core {1}: no frequency gain, back to {2}", ccd, $"{s:D2}", p.Co));
                        revertTo[s] = p.Co;
                        active.Remove(s);
                    }
                    else
                    {
                        latest[s] = r;
                        Log.Write(L.F("CCD{0} Core {1}: {2}, {3:F0} MHz", ccd, $"{s:D2}", offsets[s], r.Freq));
                    }
                }
                else if (r.Freq - latest[s].Freq < FreqAlignMinGainMHz)
                {
                    pending[s] = (offsets[s] + FreqAlignStep, latest[s].Freq);
                    Log.Write(L.F("CCD{0} Core {1}: {2}, {3:F0} MHz", ccd, $"{s:D2}", offsets[s], r.Freq));
                }
                else latest[s] = r;
            }
            if (!ApplyReverts(L.F("CCD{0} back-off", ccd))) return false;
        }

        // Rounds ran out before a weak step was confirmed: do not leave unconfirmed negative CO behind
        if (!ct.IsCancellationRequested && pending.Count > 0)
        {
            foreach (var (s, p) in pending)
            {
                revertTo[s] = p.Co;
                Log.Write(L.F("CCD{0} Core {1}: back to {2}", ccd, $"{s:D2}", p.Co));
            }
            pending.Clear();
            if (!ApplyReverts(L.F("CCD{0} back-off", ccd))) return false;
        }

        if (ct.IsCancellationRequested) return true;
        var changed = cores.Where(s => offsets[s] != startCo[s]).ToList();
        lowered.UnionWith(changed);
        var lines = new List<string> { changed.Count == 0 ? L.F("CCD{0} per-core frequency alignment: no changes", ccd)
                                                         : L.F("CCD{0} per-core frequency alignment:", ccd) };
        lines.AddRange(changed.Select(s =>
            $"Core {s:D2}  {startCo[s],3} → {offsets[s],3}   {startMHz[s]:F0} → {latest[s].Freq:F0} MHz"));
        var lagging = valid.Where(s => latest[s].Freq < targetMHz - FreqAlignTolMHz).OrderBy(s => s).ToList();
        if (lagging.Count > 0) lines.Add(L.T("Below target: Core ") + string.Join(L.T(", "), lagging.Select(s => $"{s:D2}")));
        Log.Write(string.Join("\n", lines));
        notes.Add(string.Join("\n", lines));
        return true;
    }

    // Last CO written in this run, so each write logs only the cores it changed
    private static List<int>? lastApplied;

    private static bool Apply(List<int> offsets, string what)
    {
        bool ok = Tuning.Apply(offsets, Mode, null, Reason);
        if (ok) Log.WriteCo(what + L.T(":"), offsets, lastApplied);
        else Log.Write(L.F("{0}: write failed", what), "ERROR");
        lastApplied = ok ? new List<int>(offsets) : null;
        return ok;
    }

    private static Dictionary<int, ScbRow> MeasurePass(SingleCoreBoost scb, List<int> slots, List<int> offsets, string tag, ResultsPanel win, CancellationToken ct)
    {
        win.SetTable(SingleCoreBoost.Columns);
        string title = L.F("Single Core Boost · {0}", tag);
        Log.Write($"—— {title} ——");   // one title per pass; the core rows below carry no tag
        int done = 0;
        var rows = scb.Measure(slots,
            s => win.SetStatus(L.F("{0}: Core {1} ({2}/{3})", title, s, done + 1, slots.Count)),
            r =>
            {
                done++;
                win.AddRow(scb.Cells(r), SingleCoreBoost.RowColor(r));
                scb.LogRow(r);
            }, ct);
        return rows.ToDictionary(r => r.Slot, r => r with { MeasuredCo = offsets[r.Slot] });
    }

    /// <summary>
    /// Compare the two hardware leaders at a common frequency. Only a missing hardware order uses CPPC.
    /// If both leaders have invalid measurements, this CCD has no reference.
    /// </summary>
    internal static int PickTarget(uint[] cppc, List<int> cores, Dictionary<int, ScbRow> baseline, double slope,
                                   IReadOnlyDictionary<int, int>? hardwareMedals = null)
    {
        var valid = cores.Where(s => baseline.TryGetValue(s, out var r) && FvAnalysis.Usable(r)).ToList();
        if (valid.Count == 0) return -1;

        double refMHz = valid.Max(s => baseline[s].Freq);
        double Norm(int s) => baseline[s].AlignV - slope * (baseline[s].Freq - refMHz);
        if (hardwareMedals != null)
            return valid.Where(s => hardwareMedals.GetValueOrDefault(s) is 1 or 2)
                        .OrderBy(Norm).ThenByDescending(s => baseline[s].Freq).ThenBy(s => hardwareMedals[s]).FirstOrDefault(-1);

        uint topCppc = valid.Max(s => cppc[s]);
        var top = topCppc > 0 ? valid.Where(s => cppc[s] == topCppc).ToList() : new List<int>();
        bool byCppc = top.Count > 0 && top.Count < valid.Count;   // all cores equal: CPPC cannot rank this CCD
        var candidates = byCppc ? top : valid;

        double best = candidates.Min(Norm);
        int pick = candidates.Where(s => FvAnalysis.Band((Norm(s) - best) * 1000) <= 0)
                             .OrderByDescending(s => baseline[s].Freq).ThenBy(s => s).First();

        return pick;
    }

    private static List<int> Finish(SingleCoreBoost scb, List<int> offsets, Dictionary<int, ScbRow> baseline,
                                    Dictionary<int, ScbRow> latest, Dictionary<int, int> targets, double slope, int coMin,
                                    HashSet<int> clamped, HashSet<int> stopped, int startCo, ResultsPanel win, MeasureReport report,
                                    bool cancelled, int iterations = 0, List<string>? frequencyNotes = null)
    {
        win.SetTable(ResultColumns(startCo));
        var sb = new StringBuilder();
        sb.Append(cancelled
            ? L.T("Voltage Alignment cancelled, current CO kept")
            : L.F("Voltage Alignment finished ({0} rounds)", iterations));
        if (startCo != 0) sb.Append(L.F(", start CO {0}", CoLabel(startCo)));

        var unconverged = new List<int>();
        var results = new List<AlignmentRow>();
        foreach (var core in scb.DisplayCores)
        {
            int s = core.Slot, ccd = core.Ccd;
            bool isTarget = targets.TryGetValue(ccd, out int t) && t == s;
            baseline.TryGetValue(s, out var r0);
            var r1 = MatchingSample(latest.GetValueOrDefault(s), offsets[s]);
            if (r1 != null) report.AddRow(r1);
            ScbRow? t0 = targets.ContainsKey(ccd) && baseline.TryGetValue(t, out var a) ? a : null;
            ScbRow? t1 = targets.ContainsKey(ccd) && !stopped.Contains(t) ? MatchingSample(latest.GetValueOrDefault(t), offsets[t]) : null;

            double? dv0 = AlignmentRow.Difference(r0, t0, slope);
            double? dv1 = AlignmentRow.Difference(r1, t1, slope);

            var row = new AlignmentRow(core, offsets[s], isTarget, stopped.Contains(s), r0, r1, dv0 * 1000, dv1 * 1000, "")
                { LowOk = report.Align?.LowOk.Contains(s) == true };
            row = row with { Note = row.Description(startCo, coMin, clamped.Contains(s), cancelled, FvAnalysis.Usable(t1)) };
            if (row.Status == "above_target" || (row.Status == "below_target" && !row.LowOk))
                unconverged.Add(s);
            results.Add(row);
            bool reference = row.Status == "reference";
            win.AddRow(row.Cells(), reference ? Theme.Gold : row.Abnormal ? Theme.Danger : null, reference ? Theme.GoldSoft : null);
        }
        if (!cancelled && results.Any(r => r.Gain.HasValue))
        {
            var pages = AlignmentPage.Group(results);
            report.SetAlignment(pages, startCo);
            win.SetAlignment(pages, startCo, report.Align);
        }

        if (frequencyNotes != null)
            foreach (string note in frequencyNotes) sb.Append($"\n{note}");
        // Per-core final CO is a table column, so the summary leaves it out; the log keeps it.
        string sep = L.T(", ");
        if (clamped.Count > 0) sb.Append(L.T("\nReached the CO lower limit: Core ") + string.Join(sep, clamped.OrderBy(s => s).Select(s => $"{s:D2}")));
        if (stopped.Count > 0) sb.Append(L.T("\nLowering stopped after computation errors: Core ") + string.Join(sep, stopped.OrderBy(s => s).Select(s => $"{s:D2}")));
        if (unconverged.Count > 0) sb.Append(L.T("\nNot converged: Core ") + string.Join(sep, unconverged.Select(s => $"{s:D2}")));
        sb.Append(L.T("\nThe result is in the CO editor (not saved); pass a stress test before saving it."));

        string text = sb.ToString();
        string level = cancelled || unconverged.Count > 0 ? "WARN" : "INFO";
        Log.Write(text, level);
        Log.WriteCo(L.T("Voltage Alignment final CO:"), offsets, level: level);
        win.SetSummary(text);
        return offsets;
    }
}
