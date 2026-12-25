using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace RyzenPboStudio;

/// <summary>Result table for Single Core Boost and voltage alignment, with a switch to the run log, hosted on the
/// TESTING page. Every public method except Begin may be called from the worker thread.</summary>
internal sealed class ResultsPanel : Panel
{
    private readonly SegmentToggle views;
    private readonly Label status;
    private readonly DataGridView grid;
    private readonly TextBox summary;
    private readonly TableLayoutPanel headerBar;
    private readonly Panel stage, resultsView, logView, headerDivider;
    private PageFade? _fade;
    private Font? _gridHdrFont;
    private Font? _gridCellFont;
    private const int GridRowH = 26, GridHeaderH = 36;

    /// <summary>Toolbar hosting the Single Core Boost and voltage alignment triggers; shown with the result table.</summary>
    public FlowLayoutPanel HeaderActions { get; }

    /// <summary>Run log mirror shown by the log view.</summary>
    public TextBox LogBox { get; }

    public ResultsPanel()
    {
        BackColor = Theme.Surface;
        ForeColor = Theme.TextHi;
        Font = new Font(Theme.FontFamily, 9F);

        views = new SegmentToggle(L.T("Voltage Align"), L.T("Run Log"))
        {
            Location = new Point(0, 2),
            Font = new Font(Theme.FontFamily, 10F, FontStyle.Bold),
        };
        views.SelectedIndexChanged += (_, _) => ShowView(views.SelectedIndex == 0);
        var toggleRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = Theme.Surface,
        };
        toggleRow.Controls.Add(views);

        status = new Label
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0),
            Margin = new Padding(0),
            ForeColor = Theme.TextLo,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 8.5F),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = L.T("Per-core results appear here after Single Core Boost or Voltage Alignment"),
        };

        HeaderActions = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Surface,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 0, 0, 0),
        };

        headerBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 38,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Surface,
            Margin = new Padding(0),
        };
        headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        headerBar.Controls.Add(status, 0, 0);
        headerBar.Controls.Add(HeaderActions, 1, 0);

        headerDivider = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = Theme.BorderSubtle,
        };
        var topGap = new Panel
        {
            Dock = DockStyle.Top,
            Height = 8,
            BackColor = Theme.Surface,
        };

        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToResizeColumns = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            BackgroundColor = Theme.Surface,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            GridColor = Theme.SurfaceAlt,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = GridHeaderH,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.SurfaceAlt,
                ForeColor = Theme.TextMid,
                SelectionBackColor = Theme.SurfaceAlt,
                SelectionForeColor = Theme.TextMid,
                Alignment = DataGridViewContentAlignment.MiddleCenter,
                WrapMode = DataGridViewTriState.True,
                Font = (_gridHdrFont = new Font(Theme.FontFamily, 8.75F, FontStyle.Bold)),
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.Surface,
                ForeColor = Theme.TextHi,
                SelectionBackColor = Color.FromArgb(0x22, 0x2A, 0x38),
                SelectionForeColor = Theme.TextHi,
                Alignment = DataGridViewContentAlignment.MiddleCenter,
                Font = (_gridCellFont = new Font(Theme.FontFamily, 9.25F)),
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(0x1A, 0x20, 0x2B),
                ForeColor = Theme.TextHi,
                SelectionBackColor = Color.FromArgb(0x22, 0x2A, 0x38),
                SelectionForeColor = Theme.TextHi,
                Alignment = DataGridViewContentAlignment.MiddleCenter,
                Font = _gridCellFont,
            },
            RowTemplate = { Height = GridRowH },
        };
        typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(grid, true);

        summary = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.None,   // UpdateSummaryScroll turns it on only when the text overflows
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextHi,
            Font = new Font(Theme.FontFamily, 8.75F),
        };

        var summaryHost = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 76,
            BackColor = Theme.Surface,
            Padding = new Padding(2, 8, 2, 0),
        };
        summaryHost.Controls.Add(summary);

        var summaryDivider = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 1,
            BackColor = Theme.BorderSubtle,
        };

        var bottomGap = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 8,
            BackColor = Theme.Surface,
        };

        summary.Resize += (_, _) => UpdateSummaryScroll();
        summary.HandleCreated += (_, _) => DarkTitleBar.ApplyScrollBars(summary.Handle);
        // The grid's scrollbars are child controls with their own windows.
        foreach (var bar in grid.Controls.OfType<ScrollBar>())
            bar.HandleCreated += (_, _) => DarkTitleBar.ApplyScrollBars(bar.Handle);

        LogBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            MaxLength = 0,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.WellBg,
            ForeColor = Color.FromArgb(0xD8, 0xDE, 0xE9),
            Font = new Font("Consolas", 9.5F),
        };
        LogBox.HandleCreated += (_, _) => DarkTitleBar.ApplyScrollBars(LogBox.Handle);
        var logWell = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.WellBg,
            Padding = new Padding(10, 8, 4, 8),
        };
        logWell.Controls.Add(LogBox);
        logView = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Visible = false };
        logView.Controls.Add(logWell);

        // Dock order keeps divider + summary below the filling table.
        resultsView = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        resultsView.Controls.Add(grid);
        resultsView.Controls.Add(bottomGap);
        resultsView.Controls.Add(summaryDivider);
        resultsView.Controls.Add(summaryHost);

        // Everything below the switch cross-fades when the view changes, so the switch itself keeps animating.
        stage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        stage.Controls.Add(resultsView);
        stage.Controls.Add(logView);
        stage.Controls.Add(topGap);
        stage.Controls.Add(headerDivider);
        stage.Controls.Add(headerBar);

        Controls.Add(stage);
        Controls.Add(toggleRow);
    }

    /// <summary>Switches between the result table, with its measure buttons, and the run log.</summary>
    private void ShowView(bool results)
    {
        _fade?.Close();
        var form = FindForm();
        var fade = form is { Visible: true } && form.WindowState != FormWindowState.Minimized && Form.ActiveForm == form
            ? PageFade.FromScreen(stage) : null;
        if (fade != null)
        {
            _fade = fade;
            fade.FormClosed += (_, _) => { if (_fade == fade) _fade = null; };
            fade.Cover(form!);
        }
        resultsView.Visible = results;
        logView.Visible = !results;
        headerBar.Visible = results;   // status line and measure buttons belong to the result table
        headerDivider.Visible = results;
        if (!results)
        {
            LogBox.SelectionStart = LogBox.TextLength;
            LogBox.ScrollToCaret();
        }
        fade?.Reveal(stage);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (grid == null) return;
        float k = Theme.FontScale(Font.Size, 9f);
        var oldHdr = _gridHdrFont;
        var oldCell = _gridCellFont;
        _gridHdrFont = new Font(Theme.FontFamily, 8.75F * k, FontStyle.Bold);
        _gridCellFont = new Font(Theme.FontFamily, 9.25F * k);
        grid.ColumnHeadersDefaultCellStyle.Font = _gridHdrFont;
        // The DefaultCellStyle getter returns a copy while any property is unset; assign a whole style.
        grid.DefaultCellStyle = new DataGridViewCellStyle(grid.DefaultCellStyle) { Font = _gridCellFont };
        grid.AlternatingRowsDefaultCellStyle.Font = _gridCellFont;
        // Scale does not resize grid rows; size them with the font so enlarged text is not clipped.
        float px = k * MainForm.SystemDpi / 96f;   // fonts are sized relative to the system DPI
        grid.RowTemplate.Height = (int)Math.Round(GridRowH * px);
        foreach (DataGridViewRow row in grid.Rows) row.Height = grid.RowTemplate.Height;
        grid.ColumnHeadersHeight = (int)Math.Round(GridHeaderH * px);
        oldHdr?.Dispose();
        oldCell?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _gridHdrFont?.Dispose();
            _gridCellFont?.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>Shows the summary's scrollbar only when its text is taller than the box; an always-on bar shows an
    /// empty track while idle.</summary>
    private void UpdateSummaryScroll()
    {
        int width = Math.Max(1, summary.ClientSize.Width - SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi));
        int height = summary.Text.Length == 0 ? 0
            : TextRenderer.MeasureText(summary.Text, summary.Font, new Size(width, int.MaxValue),
                                       TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
        var want = height > summary.ClientSize.Height ? ScrollBars.Vertical : ScrollBars.None;
        if (summary.ScrollBars != want) summary.ScrollBars = want;
    }

    /// <summary>Clears the previous result for a new run (UI thread).</summary>
    public void Begin()
    {
        if (!IsHandleCreated) CreateHandle();
        status.Text = L.T("Preparing…");
        status.ForeColor = Theme.Warn;
        grid.Rows.Clear();
        grid.Columns.Clear();
        summary.Clear();
        UpdateSummaryScroll();
    }

    private void Post(Action a)
    {
        try
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(a);
        }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
    }

    public void SetStatus(string text) => Post(() => status.Text = text);

    /// <summary>Replaces the columns and clears all rows. wideLast doubles the last column for free text.</summary>
    public void SetTable(IReadOnlyList<string> columns, bool wideLast = false) => Post(() =>
    {
        grid.Rows.Clear();
        grid.Columns.Clear();
        for (int i = 0; i < columns.Count; i++)
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = columns[i],
                SortMode = DataGridViewColumnSortMode.NotSortable,
                FillWeight = wideLast && i == columns.Count - 1 ? 200 : 100,
            });
    });

    public void AddRow(IReadOnlyList<string> cells, Color? fore = null) => Post(() =>
    {
        int i = grid.Rows.Add(cells.Cast<object>().ToArray());
        if (fore is { } c) grid.Rows[i].DefaultCellStyle.ForeColor = c;
        try { grid.FirstDisplayedScrollingRowIndex = i; }
        catch (InvalidOperationException) { }   // no room to display rows
    });

    public void SetSummary(string text) => Post(() =>
    {
        summary.Text = text.Replace("\n", "\r\n");
        UpdateSummaryScroll();
    });

    public void Finish(string finalStatus, bool ok) => Post(() =>
    {
        status.Text = finalStatus;
        status.ForeColor = ok ? Theme.Success : Theme.Warn;
    });
}

/// <summary>Option switch whose highlight slides to the clicked option; sized to its text.</summary>
internal sealed class SegmentToggle : Control
{
    private const int Pad = 3, SegPadX = 22, SlideMs = 180;
    private readonly string[] _items;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private RectangleF _from;
    private int _hover = -1;

    public int SelectedIndex { get; private set; }
    public event EventHandler? SelectedIndexChanged;

    public SegmentToggle(params string[] items)
    {
        _items = items;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Cursor = Cursors.Hand;
        TabStop = false;
        _timer.Tick += (_, _) =>
        {
            if (_clock.ElapsedMilliseconds >= SlideMs) _timer.Stop();
            Invalidate();
        };
    }

    private int Px(int px) => Theme.Px(px, Theme.ScaleOf(this));

    private int SegWidth(int i) => TextRenderer.MeasureText(_items[i], Font).Width + 2 * Px(SegPadX);

    private Rectangle Segment(int i)
    {
        int x = Px(Pad);
        for (int k = 0; k < i; k++) x += SegWidth(k);
        return new Rectangle(x, Px(Pad), SegWidth(i), Height - 2 * Px(Pad));
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(Enumerable.Range(0, _items.Length).Sum(SegWidth) + 2 * Px(Pad), Font.Height + Px(14) + 2 * Px(Pad));

    // The size follows the font, not the layout scale factor.
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Size = GetPreferredSize(Size.Empty);
    }

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        base.ScaleControl(factor, specified);
        Size = GetPreferredSize(Size.Empty);
    }

    /// <summary>Highlight bounds, eased from where it was toward the selected option while sliding.</summary>
    private RectangleF Highlight()
    {
        RectangleF to = Segment(SelectedIndex);
        if (!_timer.Enabled) return to;
        double t = Math.Min(1.0, _clock.ElapsedMilliseconds / (double)SlideMs);
        float k = (float)(1 - Math.Pow(1 - t, 3));
        return new RectangleF(_from.X + (to.X - _from.X) * k, to.Y, _from.Width + (to.Width - _from.Width) * k, to.Height);
    }

    private int HitTest(Point p)
    {
        for (int i = 0; i < _items.Length; i++)
            if (Segment(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = HitTest(e.Location);
        if (h != _hover) { _hover = h; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int i = e.Button == MouseButtons.Left ? HitTest(e.Location) : -1;
        if (i < 0 || i == SelectedIndex) return;
        _from = Highlight();
        SelectedIndex = i;
        _clock.Restart();
        _timer.Start();
        Invalidate();
        SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        if (Width <= 1 || Height <= 1) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var track = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), Px(9)))
        using (var fill = new SolidBrush(Theme.WellBg))
        using (var pen = new Pen(Theme.Border, Theme.Stroke(Theme.ScaleOf(this))))
        {
            g.FillPath(fill, track);
            g.DrawPath(pen, track);
        }
        using (var pill = Theme.RoundRect(Rectangle.Round(Highlight()), Px(7)))
        using (var fill = new SolidBrush(Theme.SurfaceHover))
            g.FillPath(fill, pill);
        for (int i = 0; i < _items.Length; i++)
        {
            Color c = i == SelectedIndex ? Theme.TextHi : i == _hover ? Theme.TextMid : Theme.TextLo;
            TextRenderer.DrawText(g, _items[i], Font, Segment(i), c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
