namespace RyzenPboStudio;

/// <summary>Two modeless tools available on every Studio page, including during a test.</summary>
internal sealed class StudioPluginBar : TableLayoutPanel
{
    private static readonly Color Mint = Color.FromArgb(78, 220, 172);
    private readonly Label _recording;
    internal PillButton Analyze { get; }
    internal PillButton Coverage { get; }

    internal StudioPluginBar()
    {
        bool zh = L.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        Dock = DockStyle.Top;
        Height = 68;
        BackColor = Theme.RailBg;
        Padding = new Padding(12, 1, 12, 8);
        Margin = Padding.Empty;
        RowCount = ColumnCount = 2;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        Controls.Add(new Label
        {
            Text = zh ? "分析插件" : "Analysis tools", Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.TextMid,
            Font = new Font(Theme.FontFamily, 8.25f, FontStyle.Bold), Margin = new Padding(2, 0, 0, 2)
        }, 0, 0);
        _recording = new Label
        {
            Text = zh ? "●  记录中" : "●  Recording", ForeColor = Mint, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight, Font = new Font(Theme.FontFamily, 8.25f),
            Margin = new Padding(0, 0, 2, 2), Visible = false
        };
        Controls.Add(_recording, 1, 0);
        Analyze = Tool("CurveShaperAnalyzer", zh ? "曲线分析" : "Analyze", PillIcon.Chart,
            Theme.Telemetry, Theme.TelemetrySoft, new Padding(0, 0, 3, 0));
        Coverage = Tool("StressCoverage", zh ? "压测覆盖" : "Coverage", PillIcon.Matrix,
            Mint, Color.FromArgb(17, 41, 39), new Padding(3, 0, 0, 0));
        Controls.Add(Analyze, 0, 1);
        Controls.Add(Coverage, 1, 1);
    }

    private static PillButton Tool(string name, string title, PillIcon icon, Color color, Color fill, Padding margin)
        => new()
        {
            Name = name, Text = title, AccessibleName = title, Icon = icon, Font = new Font(Theme.FontFamily, 8.75f, FontStyle.Bold),
            ForeColor = color, Normal = fill, Hover = Theme.SurfaceHover, HoverText = Theme.TextHi,
            BackColor = Theme.RailBg, Radius = 7, Margin = margin, Dock = DockStyle.Fill, TabStop = true
        };

    internal void SetRecording(bool recording)
    {
        _recording.Visible = recording;
        Coverage.Outline = recording ? Mint : Color.Empty;
        Coverage.Invalidate();
    }
}
