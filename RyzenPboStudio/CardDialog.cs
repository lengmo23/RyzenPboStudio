using System.Drawing.Drawing2D;

namespace RyzenPboStudio;

/// <summary>Notice dialog built from rounded cards in the Voltage Alignment style, closed with a single OK button.</summary>
internal sealed class CardDialog : IDisposable
{
    public enum Tone { Plain, Warn, Risk }

    public readonly Font Body = new(Theme.FontFamily, 9.5F);
    public readonly Font Bold = new(Theme.FontFamily, 9.5F, FontStyle.Bold);
    public readonly Font Small = new(Theme.FontFamily, 8.5F);
    public readonly Font Strike = new(Theme.FontFamily, 9.5F, FontStyle.Strikeout);
    private readonly Font _pillFont = new(Theme.FontFamily, 8.5F, FontStyle.Bold);
    private readonly Font _badgeFont = new(Theme.FontFamily, 8.25F, FontStyle.Bold);

    private readonly DpiForm _dlg;
    private readonly TableLayoutPanel _root;
    private readonly int _width;

    public CardDialog(string title, int width = 520, TitleGlyph icon = TitleGlyph.Warning)
    {
        _width = width;
        _dlg = new DpiForm
        {
            Text = title,
            TitleIcon = icon,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Theme.Bg,
            ForeColor = Theme.TextHi,
            Font = Body,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        _dlg.HandleCreated += (_, _) => DarkTitleBar.Apply(_dlg.Handle);
        _root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Padding = new Padding(20, 16, 20, 18),
        };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
        // Added before the cards so they inherit the dialog font before their sizes are measured.
        _dlg.Controls.Add(_root);
    }

    /// <summary>Card fill and body text color for a tone.</summary>
    public static (Color Fill, Color Text) Colors(Tone tone) => tone switch
    {
        Tone.Risk => (Color.FromArgb(0x1B, 0x17, 0x1D), Color.FromArgb(0xD7, 0xDC, 0xE6)),
        Tone.Warn => (Color.FromArgb(0x1A, 0x1A, 0x18), Color.FromArgb(0xEE, 0xD4, 0x8A)),
        _ => (Theme.Surface, Color.FromArgb(0xDC, 0xE3, 0xEE)),
    };

    /// <summary>Adds a card: title with an optional pill on the right, then body text, numbered steps and
    /// any extra content, in that order.</summary>
    public void AddCard(Tone tone, string title, string? pill = null, string? body = null, string[]? steps = null,
                        Action<TableLayoutPanel, int>? extra = null)
    {
        var (fill, text) = Colors(tone);
        var (stroke, bar, titleColor) = tone switch
        {
            Tone.Risk => (Color.FromArgb(0x4E, 0x22, 0x25), Theme.Accent, Color.FromArgb(0xF8, 0x71, 0x71)),
            Tone.Warn => (Color.FromArgb(0x52, 0x45, 0x1A), Theme.Warn, Color.FromArgb(0xFA, 0xCC, 0x15)),
            _ => (Theme.Border, Color.Empty, Theme.TextHi),
        };

        const int padX = 16, padY = 12;
        int leftInset = bar != Color.Empty ? padX + 4 : padX;
        int innerW = _width - leftInset - padX;
        var card = new Card { Fill = fill, Stroke = stroke, Radius = 10, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 10) };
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
        _root.Controls.Add(card);

        bool more = body != null || steps != null || extra != null;
        var header = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Width = innerW,
            ColumnCount = 2,
            BackColor = fill,
            Margin = new Padding(0, 0, 0, more ? (steps != null && body == null ? 7 : 5) : 0),
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(Para(title, titleColor, fill, Bold), 0, 0);
        if (pill != null) header.Controls.Add(Pill(pill, fill), 1, 0);
        inner.Controls.Add(header);

        if (body != null)
            inner.Controls.Add(Para(body, text, fill, Body, innerW, new Padding(0, 0, 0, steps != null || extra != null ? 8 : 0)));
        if (steps != null)
            inner.Controls.Add(Steps(steps, fill, text, innerW));
        extra?.Invoke(inner, innerW);

        DpiForm.FitHeight(card, _width, inner, padY * 2);
        if (bar != Color.Empty)
        {
            // Card skips base painting, so the left accent strip is a child panel inset from the rounded corners.
            var strip = new Panel { Location = new Point(1, 10), Size = new Size(3, card.Height - 20), BackColor = bar };
            card.SizeChanged += (_, _) => strip.Height = card.Height - 2 * strip.Top;
            card.Controls.Add(strip);
            strip.BringToFront();
        }
    }

    public static Label Para(string text, Color fore, Color back, Font font, int maxWidth = 0, Padding? margin = null) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(maxWidth, 0),
        ForeColor = fore,
        BackColor = back,
        Font = font,
        Anchor = AnchorStyles.Left,
        Margin = margin ?? Padding.Empty,
    };

    private Panel Pill(string text, Color back)
    {
        var size = TextRenderer.MeasureText(text, _pillFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        // Painted with its own Font, which follows the DPI.
        var pill = new Panel { Size = new Size(DpiForm.DesignPx(size.Width) + 18, DpiForm.DesignPx(size.Height) + 6), BackColor = back, Font = _pillFont, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        pill.Paint += (_, e) =>
        {
            e.Graphics.Clear(back);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, pill.Width - 1, pill.Height - 1);
            using var path = Theme.RoundRect(r, r.Height / 2);
            using var bg = new SolidBrush(Theme.TelemetrySoft);
            using var pen = new Pen(Color.FromArgb(90, Theme.Telemetry));
            e.Graphics.FillPath(bg, path);
            e.Graphics.DrawPath(pen, path);
            TextRenderer.DrawText(e.Graphics, text, pill.Font, new Rectangle(0, 0, pill.Width, pill.Height), Theme.Telemetry,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        };
        return pill;
    }

    private TableLayoutPanel Steps(string[] steps, Color fill, Color text, int width)
    {
        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Width = width,
            ColumnCount = 2,
            BackColor = fill,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 26));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width - 26));
        for (int i = 0; i < steps.Length; i++)
        {
            string number = (i + 1).ToString();
            bool last = i == steps.Length - 1;
            var badge = new Panel { Size = new Size(18, 18), BackColor = fill, Font = _badgeFont, Margin = new Padding(0, 2, 8, last ? 0 : 4) };
            badge.Paint += (_, e) =>
            {
                e.Graphics.Clear(fill);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = Theme.RoundRect(new Rectangle(0, 0, badge.Width - 1, badge.Height - 1), badge.Height * 5 / 18);
                using var bg = new SolidBrush(Theme.SurfaceAlt);
                using var pen = new Pen(Theme.SpinBorder);
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(pen, path);
                TextRenderer.DrawText(e.Graphics, number, badge.Font, badge.ClientRectangle, Theme.Telemetry,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            };
            grid.Controls.Add(badge, 0, i);
            grid.Controls.Add(Para(steps[i], text, fill, Body, width - 26, new Padding(0, 1, 0, last ? 0 : 4)), 1, i);
        }
        return grid;
    }

    public void ShowDialog(IWin32Window owner)
    {
        var ok = new PillButton
        {
            Text = L.T("OK"),
            DialogResult = DialogResult.OK,
            Size = new Size(104, 34),
            Radius = 8,
            BackColor = Theme.Bg,
            Normal = Theme.Accent,
            Hover = Theme.AccentHover,
            ForeColor = Theme.AccentText,
            Font = Bold,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 4, 0, 0),
        };
        _root.Controls.Add(ok);
        _dlg.AcceptButton = ok;
        _dlg.CancelButton = ok;
        _dlg.ShowDialog(owner);
    }

    public void Dispose()
    {
        _dlg.Dispose();
        Body.Dispose();
        Bold.Dispose();
        Small.Dispose();
        Strike.Dispose();
        _pillFont.Dispose();
        _badgeFont.Dispose();
    }
}
